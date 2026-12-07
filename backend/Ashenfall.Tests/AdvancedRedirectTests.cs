using System.Net;
using Ashenfall.Characters;
using Ashenfall.Domain;
using Ashenfall.Validation;
using Xunit;

namespace Ashenfall.Tests;

public sealed partial class PersistedCharacterClientTests
{
    [Fact]
    public async Task AdvancedLoopbackFixtureShutdownAcceptRaceIsBounded()
    {
        // Windows may complete a cancelled Accept with ObjectDisposedException after Stop.
        // The helper must suppress only cancellation-related teardown, never assertion/transport failures.
        for(int i=0;i<64;i++){
            var listener=new LoopbackHttpServer(_=>new WireResponse(200,"{}"));
            await listener.DisposeAsync();
        }
    }
    [Theory]
    [InlineData(301, false)] [InlineData(302, false)] [InlineData(303, false)] [InlineData(307, false)] [InlineData(308, false)]
    [InlineData(301, true)] [InlineData(302, true)] [InlineData(303, true)] [InlineData(307, true)] [InlineData(308, true)]
    public async Task AdvancedTransportUsesRedirectDisabledProductionFactory(int status, bool command)
    {
        const string token = "synthetic-advanced-redirect-token";
        await using var target = new LoopbackHttpServer(_ => new WireResponse(200, "{}"));
        await using var origin = new LoopbackHttpServer(_ => new WireResponse(status, "", new Uri(target.BaseUri, "should-not-arrive").AbsoluteUri));
        using var http = PersistedCharacterClient.CreateHttpClient();
        var client = new PersistedCharacterClient(http);
        var f = AdvancedFixture.Create();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            if (command) await client.SendAdvancedAsync(origin.BaseUri, token, f.World.Session.Character.Id, AdvancedFixture.Command(f.World, "begin"));
            else await client.LoadAdvancedAsync(origin.BaseUri, token, f.World.Session.Character.Id);
        });
        Assert.Contains("redirects are not allowed", error.Message);
        Assert.Equal(token, Assert.Single(origin.Requests).Token);
        Assert.Empty(target.Requests);
        using var probe = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false });
        using var response = await probe.GetAsync(new Uri(target.BaseUri, "listener-probe"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(Assert.Single(target.Requests).Token);
        Assert.DoesNotContain(target.Requests, r => r.Path == "/should-not-arrive");
    }
}
