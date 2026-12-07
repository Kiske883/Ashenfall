using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Ashenfall.Characters;
using Ashenfall.Domain;
using Ashenfall.Validation;
using Xunit;

namespace Ashenfall.Tests;

public sealed partial class PersistedCharacterClientTests
{
    static string PhysicalPayload(Guid id) => JsonSerializer.Serialize(
        PhysicalGameplaySnapshot.FromSession(PhysicalSessionFixture.Create()) with {CharacterId=id},
        new JsonSerializerOptions(JsonSerializerDefaults.Web));

    public static IEnumerable<object[]> PhysicalRedirectCases() =>
        from status in new[]{301,302,303,307,308} from destination in new[]{"relative","same-origin","cross-origin"} select new object[]{status,destination};

    [Theory][MemberData(nameof(PhysicalRedirectCases))]
    public async Task PhysicalSnapshotTransportRejectsEveryRedirectWithoutDestinationRequest(int status,string destination)
    {
        const string synthetic="synthetic-physical-safety-only";
        var id=Guid.NewGuid();
        await using var target=new LoopbackHttpServer(_=>new WireResponse(200,PhysicalPayload(id)));
        string? location=null;
        await using var origin=new LoopbackHttpServer(request=>request.Path=="/destination"?
            new WireResponse(200,PhysicalPayload(id)):new WireResponse(status,"",location));
        var destinationUrl=new Uri(destination=="cross-origin"?target.BaseUri:origin.BaseUri,"destination");
        location=destination=="relative"?"/destination":destinationUrl.AbsoluteUri;
        using var http=PersistedCharacterClient.CreateHttpClient();
        var error=await Assert.ThrowsAsync<InvalidOperationException>(()=>new PersistedCharacterClient(http).LoadPhysicalSnapshotAsync(origin.BaseUri,synthetic,id));
        Assert.Contains("redirects are not allowed",error.Message);Assert.DoesNotContain(synthetic,error.Message);
        var first=Assert.Single(origin.Requests);Assert.Equal("/api/v1/dev/character/gameplay-snapshot-v3",first.Path);Assert.Equal(synthetic,first.Token);
        Assert.Empty(target.Requests);Assert.DoesNotContain(origin.Requests,r=>r.Path=="/destination");
        using var control=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false});
        using var positive=await control.GetAsync(destinationUrl);Assert.Equal(HttpStatusCode.OK,positive.StatusCode);
        Assert.Null(Assert.Single(destination=="cross-origin"?target.Requests:origin.Requests.Where(r=>r.Path=="/destination")).Token);
    }

    [Fact] public async Task PhysicalSnapshotSuccessUsesExistingAuthenticatedTransport()
    {
        var id=Guid.NewGuid();await using var origin=new LoopbackHttpServer(_=>new WireResponse(200,PhysicalPayload(id)));
        using var http=PersistedCharacterClient.CreateHttpClient();
        var snapshot=await new PersistedCharacterClient(http).LoadPhysicalSnapshotAsync(origin.BaseUri,"synthetic-only",id);
        Assert.Equal(3,snapshot.SchemaVersion);Assert.Equal(2,snapshot.RulesetVersion);Assert.Equal(105,snapshot.EffectiveStats.MaxHealth);
        Assert.Equal("synthetic-only",Assert.Single(origin.Requests).Token);
    }

    [Theory][InlineData(204,"")][InlineData(200,"{}")] [InlineData(401,"")][InlineData(503,"")]
    public async Task PhysicalSnapshotUnexpectedAndUnavailableResponsesNeverBecomeAcceptedData(int status,string body)
    {
        await using var origin=new LoopbackHttpServer(_=>new WireResponse(status,body));using var http=PersistedCharacterClient.CreateHttpClient();
        var error=await Assert.ThrowsAsync<InvalidOperationException>(()=>new PersistedCharacterClient(http).LoadPhysicalSnapshotAsync(origin.BaseUri,"synthetic-only",Guid.NewGuid()));
        Assert.DoesNotContain("synthetic-only",error.Message);Assert.Single(origin.Requests);
    }

    [Fact] public async Task PhysicalSnapshotTimeoutIsBoundedAndListenerIsCleanedUp()
    {
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();var port=((IPEndPoint)listener.LocalEndpoint).Port;
        using var lifetime=new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var serving=Task.Run(async()=>{
            try { using var accepted=await listener.AcceptTcpClientAsync(lifetime.Token);await Task.Delay(Timeout.Infinite,lifetime.Token); }
            catch(OperationCanceledException)when(lifetime.IsCancellationRequested){}
        });
        try {
            using var http=PersistedCharacterClient.CreateHttpClient();http.Timeout=TimeSpan.FromMilliseconds(150);
            var pending=new PersistedCharacterClient(http).LoadPhysicalSnapshotAsync(new Uri($"http://127.0.0.1:{port}/"),"synthetic-only",Guid.NewGuid());
            var error=await Assert.ThrowsAsync<InvalidOperationException>(()=>pending.WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.Contains("timed out",error.Message);
        } finally {lifetime.Cancel();listener.Stop();await serving.WaitAsync(TimeSpan.FromSeconds(2));}
        var rebound=new TcpListener(IPAddress.Loopback,port);try{rebound.Start();}finally{rebound.Stop();}
    }
}
