using System.Net;
using System.Net.Sockets;
using System.Text;
using Ashenfall.LatencyProxy;
using Xunit;

namespace Ashenfall.Tests;

public sealed class LatencyProxyTests
{
    const string Token="synthetic-latency-token-with-32-characters";
    static int Port() { using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();return ((IPEndPoint)listener.LocalEndpoint).Port; }
    static async Task Serve(TcpListener listener,int status,string? location=null)
    {
        using var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(10));using var socket=await listener.AcceptTcpClientAsync(cancel.Token);
        var stream=socket.GetStream();using var reader=new StreamReader(stream,Encoding.UTF8,false,8192,true);string? line;int length=0;bool authenticated=false;
        while(!string.IsNullOrEmpty(line=await reader.ReadLineAsync(cancel.Token))) {
            if(line.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))length=int.Parse(line.Split(':')[1]);
            if(line.StartsWith("X-Ashenfall-Dev-Token:",StringComparison.OrdinalIgnoreCase))authenticated=line.EndsWith(Token);
        }
        Assert.True(authenticated);char[] body=new char[length];int read=0;while(read<length)read+=await reader.ReadAsync(body.AsMemory(read),cancel.Token);
        var response=Encoding.ASCII.GetBytes($"HTTP/1.1 {status} Test\r\n"+(location is null?"":$"Location: {location}\r\n")+"Content-Length: 2\r\nConnection: close\r\n\r\n{}");
        await stream.WriteAsync(response,cancel.Token);
    }
    [Theory][InlineData(301)][InlineData(302)][InlineData(303)][InlineData(307)][InlineData(308)]
    public async Task ProxyNeverFollowsUpstreamRedirectsOrRelaysThemToTheClient(int code)
    {
        using var source=new TcpListener(IPAddress.Loopback,0);using var destination=new TcpListener(IPAddress.Loopback,0);source.Start();destination.Start();
        int sourcePort=((IPEndPoint)source.LocalEndpoint).Port,destinationPort=((IPEndPoint)destination.LocalEndpoint).Port,proxyPort=Port();
        await using var app=Ashenfall.LatencyProxy.Program.Build(new(new($"http://127.0.0.1:{sourcePort}/"),new($"http://127.0.0.1:{proxyPort}/"),0,Token));await app.StartAsync();
        using var http=new HttpClient(new HttpClientHandler { AllowAutoRedirect=false,UseProxy=false });http.DefaultRequestHeaders.Add("X-Ashenfall-Dev-Token",Token);
        foreach(string location in new[]{"/destination",$"http://127.0.0.1:{sourcePort}/destination",$"http://127.0.0.1:{destinationPort}/destination"}) {
            var serve=Serve(source,code,location);using var response=await http.GetAsync($"http://127.0.0.1:{proxyPort}/api/v1/dev/character/session-bootstrap");
            Assert.Equal(HttpStatusCode.BadGateway,response.StatusCode);await serve;Assert.False(source.Pending());Assert.False(destination.Pending());
        }
        await app.StopAsync();
    }
    [Fact] public async Task ProxyAuthenticatesBeforeForwardingAndMeasuresRequestDelayWithoutSecrets()
    {
        using var source=new TcpListener(IPAddress.Loopback,0);source.Start();int port=((IPEndPoint)source.LocalEndpoint).Port,proxy=Port();string file=Path.Combine(Path.GetTempPath(),"ashenfall-proxy-test-"+Guid.NewGuid()+".jsonl");
        await using var app=Ashenfall.LatencyProxy.Program.Build(new(new($"http://127.0.0.1:{port}/"),new($"http://127.0.0.1:{proxy}/"),250,Token,file));await app.StartAsync();
        try {
            using var http=new HttpClient(new HttpClientHandler { AllowAutoRedirect=false,UseProxy=false });
            Assert.Equal(HttpStatusCode.Unauthorized,(await http.GetAsync($"http://127.0.0.1:{proxy}/api/v1/dev/character/session-bootstrap")).StatusCode);Assert.False(source.Pending());
            http.DefaultRequestHeaders.Add("X-Ashenfall-Dev-Token",Token);
            Assert.Equal(HttpStatusCode.NotFound,(await http.PostAsync($"http://127.0.0.1:{proxy}/api/v1/dev/character/",new StringContent("{}"))).StatusCode);Assert.False(source.Pending());
            var serve=Serve(source,200);var clock=System.Diagnostics.Stopwatch.StartNew();
            using var response=await http.PutAsync($"http://127.0.0.1:{proxy}/api/v1/dev/character/equipment-set",new StringContent("{}"));await serve;
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.True(clock.ElapsedMilliseconds>=240);
            await app.StopAsync();var metrics=await File.ReadAllTextAsync(file);Assert.Contains("\"delayMs\":250",metrics);Assert.DoesNotContain(Token,metrics);Assert.DoesNotContain("X-Ashenfall-Dev-Token",metrics);
        } finally { await app.StopAsync();if(File.Exists(file))File.Delete(file); }
    }
    [Theory][InlineData("https://127.0.0.1:5219/")][InlineData("http://192.0.2.1:5219/")][InlineData("http://localhost:5219/")][InlineData("http://127.0.0.1:5219/path")]
    public void UnsafeOrAmbiguousDestinationsAreRejected(string value)
    { Assert.Throws<ArgumentException>(()=>new ProxySettings(new(value),new("http://127.0.0.1:5220/"),0,Token).Validate()); }
}
