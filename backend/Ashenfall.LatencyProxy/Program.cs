using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Ashenfall.LatencyProxy;

public sealed record ProxySettings(Uri Upstream,Uri Listen,int DelayMilliseconds,string Token,string? MetricsFile=null,string? DelayFile=null)
{
    public void Validate()
    {
        foreach(var uri in new[]{Upstream,Listen})
            if(!uri.IsAbsoluteUri || uri.Scheme!="http" || !IPAddress.TryParse(uri.Host,out var address) || !IPAddress.IsLoopback(address) ||
                uri.Port<1024 || uri.AbsolutePath!="/" || uri.UserInfo.Length!=0 || uri.Query.Length!=0 || uri.Fragment.Length!=0)
                throw new ArgumentException("Explicit literal loopback HTTP endpoints required.");
        if(Upstream.Port==Listen.Port || DelayMilliseconds is <0 or >5000 || string.IsNullOrWhiteSpace(Token) || Token.Length is <32 or >4096 || Token.Any(char.IsControl))
            throw new ArgumentException("Invalid latency proxy configuration.");
        foreach(var file in new[]{MetricsFile,DelayFile})
            if(file is not null && !Path.IsPathFullyQualified(file)) throw new ArgumentException("Private evidence paths must be absolute.");
    }
}

/// <summary>Explicit acceptance tool only. No database dependency, startup mutation or runtime game override.</summary>
public static class Program
{
    public static async Task Main()
    {
        string Required(string key)=>Environment.GetEnvironmentVariable(key)??throw new InvalidOperationException("Explicit latency proxy configuration required.");
        if(!int.TryParse(Required("ASHENFALL_LATENCY_MS"),out int delay))throw new InvalidOperationException("Invalid latency configuration.");
        var settings=new ProxySettings(new(Required("ASHENFALL_LATENCY_UPSTREAM")),new(Required("ASHENFALL_LATENCY_BIND")),delay,
            Required("ASHENFALL_CHARACTER_DEV_TOKEN"),Environment.GetEnvironmentVariable("ASHENFALL_LATENCY_METRICS"),Environment.GetEnvironmentVariable("ASHENFALL_LATENCY_DELAY_FILE"));
        await using var app=Build(settings);await app.RunAsync();
    }
    public static WebApplication Build(ProxySettings settings)
    {
        settings.Validate();
        var builder=WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName="Production",Args=[] });
        // Instance extension invocation avoids the old private runner's ambiguous fully qualified extension type.
        builder.Logging.ClearProviders();builder.WebHost.UseUrls(settings.Listen.GetLeftPart(UriPartial.Authority));
        builder.WebHost.ConfigureKestrel(options=>options.Limits.MaxRequestBodySize=65536);
        var app=builder.Build();
        var http=new HttpClient(new HttpClientHandler { AllowAutoRedirect=false,UseProxy=false }) { Timeout=TimeSpan.FromSeconds(20) };
        app.Lifetime.ApplicationStopped.Register(http.Dispose);
        var metrics=new SemaphoreSlim(1,1);int pending=0;long ordinal=0;
        byte[] expected=SHA256.HashData(Encoding.UTF8.GetBytes(settings.Token));
        string[] reads=["session-bootstrap","inventory-view","gameplay-snapshot","stats","inventory","equipment"];
        app.Run(async context=>
        {
            if(!IPAddress.IsLoopback(context.Connection.RemoteIpAddress??IPAddress.None)) { context.Response.StatusCode=404;return; }
            string route=context.Request.Path.Value??"";
            bool command=context.Request.Method=="PUT" && route=="/api/v1/dev/character/equipment-set";
            bool read=context.Request.Method=="GET" && reads.Any(x=>route=="/api/v1/dev/character/"+x);
            if((!command && !read) || context.Request.QueryString.HasValue) { context.Response.StatusCode=404;return; }
            var actual=SHA256.HashData(Encoding.UTF8.GetBytes(context.Request.Headers["X-Ashenfall-Dev-Token"].ToString()));
            if(!CryptographicOperations.FixedTimeEquals(expected,actual)) { context.Response.StatusCode=401;return; }
            var clock=Stopwatch.StartNew();int active=command?Interlocked.Increment(ref pending):0;long number=Interlocked.Increment(ref ordinal);
            Guid? operation=null;int appliedDelay=0,status=503;
            try
            {
                byte[]? body=null;
                if(command)
                {
                    using var buffer=new MemoryStream();byte[] chunk=new byte[4096];int size;
                    while((size=await context.Request.Body.ReadAsync(chunk,context.RequestAborted))>0)
                    { if(buffer.Length+size>65536) { status=413;context.Response.StatusCode=status;return; }buffer.Write(chunk,0,size); }
                    body=buffer.ToArray();
                    try { using var json=JsonDocument.Parse(body);if(json.RootElement.TryGetProperty("operationId",out var id) && id.TryGetGuid(out var parsed))operation=parsed; }catch(JsonException) { }
                    appliedDelay=settings.DelayMilliseconds;
                    if(settings.DelayFile is not null)
                    {
                        if(!int.TryParse(await File.ReadAllTextAsync(settings.DelayFile,context.RequestAborted),out appliedDelay) || appliedDelay is <0 or >5000)
                            throw new InvalidOperationException("Invalid test delay control.");
                    }
                    // Exactly one request-side delay for equipment writes. Bootstrap/read traffic is deliberately undelayed.
                    await Task.Delay(appliedDelay,context.RequestAborted);
                }
                using var request=new HttpRequestMessage(new HttpMethod(context.Request.Method),new Uri(settings.Upstream,route.TrimStart('/')));
                request.Headers.Add("X-Ashenfall-Dev-Token",settings.Token);
                if(body is not null) { request.Content=new ByteArrayContent(body);request.Content.Headers.ContentType=new("application/json"); }
                using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,context.RequestAborted);
                if((int)response.StatusCode is >=300 and <400) { status=502;context.Response.StatusCode=status;return; }
                status=(int)response.StatusCode;context.Response.StatusCode=status;context.Response.ContentType="application/json";
                // API character responses are bounded by the normal client; proxy imposes the same 1 MiB ceiling.
                await using var stream=await response.Content.ReadAsStreamAsync(context.RequestAborted);
                using var output=new MemoryStream();byte[] bytes=new byte[8192];int readCount;
                while((readCount=await stream.ReadAsync(bytes,context.RequestAborted))>0)
                { if(output.Length+readCount>1048576)throw new InvalidOperationException("Oversized upstream response.");output.Write(bytes,0,readCount); }
                await context.Response.Body.WriteAsync(output.ToArray(),context.RequestAborted);
            }
            catch(Exception e) when(e is HttpRequestException or IOException or OperationCanceledException or InvalidOperationException)
            { if(!context.Response.HasStarted) { status=503;context.Response.StatusCode=status; } }
            finally
            {
                if(command)Interlocked.Decrement(ref pending);
                if(settings.MetricsFile is not null)
                {
                    // No headers, tokens, bodies, account names or connection strings.
                    var line=JsonSerializer.Serialize(new { number,method=context.Request.Method,route,operationId=operation,delayMs=appliedDelay,
                        elapsedMs=clock.Elapsed.TotalMilliseconds,status,simultaneousEquipmentRequests=active,finishedUtc=DateTimeOffset.UtcNow });
                    await metrics.WaitAsync();try { await File.AppendAllTextAsync(settings.MetricsFile,line+Environment.NewLine); }finally { metrics.Release(); }
                }
            }
        });
        return app;
    }
}
