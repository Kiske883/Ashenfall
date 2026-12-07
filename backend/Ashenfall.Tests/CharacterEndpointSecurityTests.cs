using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.EntityFrameworkCore;
using Ashenfall.Api.Characters;
using Xunit;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Ashenfall.Tests;

public sealed class CharacterEndpointSecurityTests
{
    [Theory][InlineData(false,500)][InlineData(true,503)]
    public async Task EquipmentSetUnexpectedErrorsAreSanitized(bool wrapped,int status)
    {
        Exception failure=wrapped?new InvalidOperationException("synthetic",new NpgsqlException("synthetic")):new Exception(TestToken);
        using var factory=new GatedFactory(failure:failure);using var client=factory.CreateClient();
        using var request=new HttpRequestMessage(HttpMethod.Put,"/api/v1/dev/character/equipment-set");
        request.Headers.Add("X-Ashenfall-Dev-Token",TestToken);
        request.Content=new StringContent(System.Text.Json.JsonSerializer.Serialize(new Ashenfall.Domain.EquipmentSetRequest(1,1,Guid.NewGuid(),1,Guid.NewGuid(),new('a',64),[])),System.Text.Encoding.UTF8,"application/json");
        using var response=await client.SendAsync(request);Assert.Equal(status,(int)response.StatusCode);
        Assert.DoesNotContain(TestToken,await response.Content.ReadAsStringAsync());
    }
    [Fact] public async Task EquipmentSetRetainsAuthenticationAndRejectsMalformedContractsBeforeDatabaseUse()
    {
        using var factory=new GatedFactory(failure:new NpgsqlException("synthetic unavailable"));using var client=factory.CreateClient();
        var body=System.Text.Json.JsonSerializer.Serialize(new Ashenfall.Domain.EquipmentSetRequest(1,1,Guid.NewGuid(),1,Guid.NewGuid(),new('a',64),[]));
        HttpRequestMessage Request(string payload,bool authorized=true) {
            var request=new HttpRequestMessage(HttpMethod.Put,"/api/v1/dev/character/equipment-set") { Content=new StringContent(payload,System.Text.Encoding.UTF8,"application/json") };
            if(authorized)request.Headers.Add("X-Ashenfall-Dev-Token",TestToken);return request;
        }
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.SendAsync(Request(body,false))).StatusCode);
        var nonlocal=Request(body);nonlocal.Headers.Add("X-Test-Remote","1");Assert.Equal(HttpStatusCode.NotFound,(await client.SendAsync(nonlocal)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.SendAsync(Request("{}"))).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable,(await client.SendAsync(Request(body))).StatusCode);
    }
    private const string TestToken = "test-only-token-with-more-than-32-characters";

    private sealed class LoopbackFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, following) =>
            {
                context.Connection.RemoteIpAddress = context.Request.Headers.ContainsKey("X-Test-Remote")
                    ? IPAddress.Parse("192.0.2.1") : IPAddress.Loopback;
                return following();
            });
            next(app);
        };
    }

    private sealed class FailBeforeConnection(Exception failure) : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
            => throw failure;
    }

    private sealed class GatedFactory(bool development = true, Exception? failure = null) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(development ? "Development" : "Production");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ASHENFALL_DB_CONNECTION"] = "Host=invalid.local;Database=not_used;Username=ashenfall_app",
                    ["ASHENFALL_CHARACTERS_ENABLED"] = "1",
                    ["ASHENFALL_DEV_IDENTITY_TOKEN"] = TestToken,
                    ["ASHENFALL_DEV_IDENTITY_SUBJECT"] = "test-subject"
                }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<CharacterDbContext>>();
                services.RemoveAll<CharacterDbContext>();
                services.AddDbContext<CharacterDbContext>(o => {
                    o.UseNpgsql("Host=127.0.0.1;Port=1;Database=not_used;Username=ashenfall_app;Timeout=1");
                    if(failure is not null) o.AddInterceptors(new FailBeforeConnection(failure));
                });
                services.AddTransient<IStartupFilter, LoopbackFilter>();
            });
        }
    }

    [Fact]
    public async Task LocalDevelopmentEndpointRejectsAbsentWrongAndNonlocalTokensBeforeDatabaseUse()
    {
        using var factory = new GatedFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/dev/character/")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/dev/character/gameplay-snapshot")).StatusCode);
        using var wrong = new HttpRequestMessage(HttpMethod.Get, "/api/v1/dev/character/");
        wrong.Headers.Add("X-Ashenfall-Dev-Token", "wrong");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(wrong)).StatusCode);
        using var remote = new HttpRequestMessage(HttpMethod.Get, "/api/v1/dev/character/");
        remote.Headers.Add("X-Ashenfall-Dev-Token", TestToken);
        remote.Headers.Add("X-Test-Remote", "1");
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(remote)).StatusCode);
        using var remoteSnapshot = new HttpRequestMessage(HttpMethod.Get, "/api/v1/dev/character/gameplay-snapshot");
        remoteSnapshot.Headers.Add("X-Ashenfall-Dev-Token", TestToken);
        remoteSnapshot.Headers.Add("X-Test-Remote", "1");
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(remoteSnapshot)).StatusCode);
    }

    [Fact]
    public async Task GameplaySnapshotIsNotMappedOutsideDevelopment()
    {
        using var factory = new GatedFactory(false);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/dev/character/gameplay-snapshot");
        request.Headers.Add("X-Ashenfall-Dev-Token", TestToken);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(request)).StatusCode);
    }
    [Theory]
    [InlineData(false,"inventory-view")]
    [InlineData(true,"inventory-view")]
    [InlineData(false,"session-bootstrap")]
    [InlineData(true,"session-bootstrap")]
    [InlineData(false,"gameplay-snapshot-v3")]
    [InlineData(true,"gameplay-snapshot-v3")]
    public async Task InventoryViewRetainsAuthenticationAndDevelopmentGate(bool development,string route)
    {
        using var factory=new GatedFactory(development);using var client=factory.CreateClient();
        Assert.Equal(development?HttpStatusCode.Unauthorized:HttpStatusCode.NotFound,(await client.GetAsync("/api/v1/dev/character/"+route)).StatusCode);
        using var wrong=new HttpRequestMessage(HttpMethod.Get,"/api/v1/dev/character/"+route);
        wrong.Headers.Add("X-Ashenfall-Dev-Token","synthetic-wrong");
        Assert.Equal(development?HttpStatusCode.Unauthorized:HttpStatusCode.NotFound,(await client.SendAsync(wrong)).StatusCode);
        using var remote=new HttpRequestMessage(HttpMethod.Get,"/api/v1/dev/character/"+route);
        remote.Headers.Add("X-Ashenfall-Dev-Token",TestToken);remote.Headers.Add("X-Test-Remote","1");
        Assert.Equal(HttpStatusCode.NotFound,(await client.SendAsync(remote)).StatusCode);
    }

    [Fact]
    public async Task GameplaySnapshotDatabaseFailureIsControlled()
    {
        using var factory = new GatedFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/dev/character/gameplay-snapshot");
        request.Headers.Add("X-Ashenfall-Dev-Token", TestToken);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("127.0.0.1", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("provider",503)]
    [InlineData("wrapped",503)]
    [InlineData("catalog",500)]
    [InlineData("invalid-operation",500)]
    [InlineData("timeout",503)]
    public async Task ReadEndpointsClassifyFailuresWithoutExposingProviderDetails(string kind,int status)
    {
        Exception failure=kind switch {
            "provider"=>new NpgsqlException("synthetic-private-provider-detail"),
            "wrapped"=>new InvalidOperationException("synthetic-wrapper",new NpgsqlException("synthetic-private-provider-detail")),
            "catalog"=>new InvalidGameplaySnapshotException(),
            "timeout"=>new TimeoutException("synthetic-private-provider-detail"),
            _=>new InvalidOperationException("synthetic-private-provider-detail")
        };
        using var factory=new GatedFactory(failure:failure);
        using var client=factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect=false });
        foreach(var route in new[]{"stats","inventory-view","session-bootstrap","gameplay-snapshot-v3"})
        {
            Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/v1/dev/character/"+route)).StatusCode);
            using var request=new HttpRequestMessage(HttpMethod.Get,"/api/v1/dev/character/"+route);
            request.Headers.Add("X-Ashenfall-Dev-Token",TestToken);
            using var response=await client.SendAsync(request);
            Assert.Equal(status,(int)response.StatusCode);
            var body=await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("synthetic-",body);
            Assert.Contains(status==503?"Character data unavailable.":"Invalid active catalog data.",body);
        }
    }
}
