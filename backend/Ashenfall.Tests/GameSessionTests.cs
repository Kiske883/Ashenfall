using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ashenfall.Api.Characters;
using Ashenfall.CatalogPublisher.Balance;
using Ashenfall.Domain;
using Ashenfall.Characters;
using Ashenfall.Inventory;
using Xunit;

namespace Ashenfall.Tests;

public sealed class GameSessionTests(Xunit.Abstractions.ITestOutputHelper output)
{
    internal static SessionBootstrap Fixture(bool equipped=false,bool historical=false)
    {
        var state=BalanceManagementTests.Fixture(true);state.Characters[0].CharacterName="Synthetic Dwarf";
        if(!equipped) state.Equipment.Clear();
        if(historical)
        {
            var plan=BalancePlanner.Plan(state,Guid.NewGuid(),"session-test",[new BalanceEdit("class/dwarf_warrior/critical_chance_percent",15)]);
            BalanceManagementTests.ActivateInMemory(state,BalancePlanner.Materialize(state,plan));
        }
        var a=state.Active;
        var view=new EffectiveCharacterCatalog(a.Catalog,state.Catalogs.SelectMany(x=>x.Catalog.Classes).ToArray(),
            state.Catalogs.SelectMany(x=>x.Catalog.Items).ToArray(),state.Catalogs.Select(x=>x.Catalog.Release).ToArray(),
            a.Combat,a.Levels,a.Modifiers,a.ClassLinks.Select(x=>(x.SourceId,x.TargetId)).ToArray(),a.ItemLinks.Select(x=>(x.SourceId,x.TargetId)).ToArray(),a.Hash);
        return SessionBootstrapFactory.Create(view,state.Characters[0],state.OwnedItems,state.Equipment);
    }
    static byte[] Encode(SessionBootstrap b)=>JsonSerializer.SerializeToUtf8Bytes(b,new JsonSerializerOptions(JsonSerializerDefaults.Web));
    static SessionBootstrap Equipped(SessionBootstrap b,long revision=2)
    {
        var next=b with { Character=b.Character with { Revision=revision },Equipment=[new("main_hand",b.Items[0].OwnedItemId)] };
        var (s,f)=GameSession.Calculate(next,next.Equipment);return next with { EffectiveStats=s,Combat=f };
    }
    sealed class Handler(Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> send):HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken c)=>send(r,c); }
    static HttpResponseMessage Reply(SessionBootstrap b)=>new(HttpStatusCode.OK) { Content=new ByteArrayContent(Encode(b)) };
    [Theory][InlineData(false,105,27)][InlineData(true,121,30)]
    public void BackendProjectionAndSharedRulesAgreeWithKnownVectors(bool equipped,int hp,int damage)
    {
        var b=Fixture(equipped,true);var session=GameSession.Initialize(b,b.Character.Id);
        Assert.Equal(hp,session.State.EffectiveStats.MaxHealth);Assert.Equal(damage,session.State.Combat.MinDamage);
        Assert.Equal(15,session.State.Combat.CriticalChancePercent);Assert.NotEqual(b.Character.HistoricalClassId,b.Character.EffectiveClassId);
        Assert.Single(b.ClassMappings);Assert.Single(b.ItemMappings);Assert.Equal(100,b.Character.Values.Experience);Assert.Equal(1,b.Character.Revision);
        var json=Encoding.UTF8.GetString(Encode(b));Assert.DoesNotContain("accountId",json);Assert.DoesNotContain("providerSubject",json);Assert.DoesNotContain("token",json,StringComparison.OrdinalIgnoreCase);
    }
    [Theory][InlineData("contractVersion")][InlineData("rulesetVersion")][InlineData("missing-input")][InlineData("missing-zero")]
    [InlineData("class")][InlineData("mapping")][InlineData("owned")][InlineData("equipment")][InlineData("catalog")][InlineData("hashFormat")][InlineData("parity")][InlineData("duplicate")]
    public void BootstrapRejectsUnsupportedMissingMalformedAndIncoherentInputs(string failure)
    {
        var b=Fixture();var root=JsonNode.Parse(Encode(b))!.AsObject();
        switch(failure)
        {
            case "contractVersion":root["contractVersion"]=9;break;
            case "rulesetVersion":root["rulesetVersion"]=9;break;
            case "missing-input":root.Remove("class");break;
            case "missing-zero":root["class"]!.AsObject().Remove("armor");break;
            case "class":root["character"]!["effectiveClassId"]=Guid.NewGuid().ToString();break;
            case "mapping":root["itemMappings"]=new JsonArray();root["items"]![0]!["historicalDefinitionId"]=Guid.NewGuid().ToString();break;
            case "owned":root["items"]![0]!["effectiveDefinitionId"]=Guid.NewGuid().ToString();break;
            case "equipment":root["equipment"]=JsonSerializer.SerializeToNode(new[]{new SessionEquipment("off_hand",b.Items[0].OwnedItemId)},new JsonSerializerOptions(JsonSerializerDefaults.Web));break;
            case "catalog":root["catalog"]!["releaseId"]=Guid.Empty.ToString();break;
            case "hashFormat":root["catalog"]!["hashFormat"]="V1";break;
            case "parity":root["effectiveStats"]!["maxHealth"]=999;break;
            case "duplicate":
                var duplicate=Encoding.UTF8.GetString(Encode(b)).Replace("\"contractVersion\":1","\"contractVersion\":1,\"contractVersion\":1");
                Assert.Throws<InvalidOperationException>(()=>PersistedCharacterClient.DecodeBootstrap(Encoding.UTF8.GetBytes(duplicate),b.Character.Id));return;
        }
        Assert.Throws<InvalidOperationException>(()=>PersistedCharacterClient.DecodeBootstrap(Encoding.UTF8.GetBytes(root.ToJsonString()),b.Character.Id));
    }
    [Fact] public void CatalogCollectionsAreDefensivelyCopiedAndConfirmedPublicationIsAtomic()
    {
        var b=Fixture();var source=b.Items.ToArray();var session=GameSession.Initialize(b with { Items=source },b.Character.Id);
        source[0]=source[0] with { Quantity=999 };Assert.Equal(1,session.State.Items[0].Quantity);
        Assert.Throws<NotSupportedException>(()=>((IList<SessionItem>)session.State.Items)[0]=source[0]);
        var old=session.State;var next=Equipped(b);session.AcceptConfirmed(next);
        Assert.Equal(1,old.Character.Revision);Assert.Equal(105,old.EffectiveStats.MaxHealth);Assert.Empty(old.Equipment);
        Assert.Equal(2,session.ConfirmedDatabaseRevision);Assert.Equal(2,session.StateVersion);Assert.Equal(121,session.State.EffectiveStats.MaxHealth);
        var accepted=session.State;
        Assert.Throws<ArgumentException>(()=>session.AcceptConfirmed(next with { EffectiveStats=next.EffectiveStats with { MaxHealth=1 } }));Assert.Same(accepted,session.State);
        Assert.Throws<SessionCatalogChangedException>(()=>session.AcceptConfirmed(next with { Catalog=next.Catalog with { ReleaseId=Guid.NewGuid() } }));Assert.Same(accepted,session.State);
        session.AcceptConfirmed(next);Assert.Same(accepted,session.State);Assert.Equal(2,session.StateVersion);
    }
    [Fact] public void V1CapabilityFailsWhileLegacyInventoryAndSnapshotRemainAvailable()
    {
        var s=BalanceManagementTests.Fixture(true);s.Characters[0].CharacterName="Synthetic Dwarf";var a=s.Active;
        var view=new EffectiveCharacterCatalog(a.Catalog,a.Catalog.Classes,a.Catalog.Items,[a.Catalog.Release],[],a.Levels,a.Modifiers,[],[],null);
        Assert.Throws<SessionCapabilityException>(()=>SessionBootstrapFactory.Create(view,s.Characters[0],s.OwnedItems,s.Equipment));
        Assert.NotNull(CharacterInventoryViewFactory.Create(view,s.Characters[0],s.OwnedItems,s.Equipment));
    }
    [Theory][InlineData(250)][InlineData(2000)][InlineData(5000)]
    public async Task InitializedPresentationDoesNotAwaitDelayedOrOfflineTransport(int simulatedDelay)
    {
        var b=Fixture();int calls=0;bool unavailable=false;
        using var http=new HttpClient(new Handler(async (_,ct)=> { calls++;if(unavailable) { await Task.Delay(simulatedDelay,ct);throw new HttpRequestException(); }return Reply(b); }));
        var adapter=new InventorySession(new(http),new Uri("http://127.0.0.1/"),"synthetic-session-token",b.Character.Id) { MutationsAllowed=true };
        Assert.True(await adapter.InitializeAsync());Assert.True(await adapter.InitializeAsync());Assert.Equal(1,calls);
        unavailable=true;var refresh=adapter.RefreshAsync();Assert.True(adapter.Busy);
        var clock=Stopwatch.StartNew();
        for(int i=0;i<100;i++) { var view=adapter.Confirmed!;_ = InventoryPresentation.Tooltip(view.Items[0]);Assert.Single(view.Items); }
        clock.Stop();Assert.False(refresh.IsCompleted);Assert.Equal(2,calls);
        Assert.False(await refresh);Assert.True(adapter.IsStale);Assert.Single(adapter.Confirmed!.Items);
        output.WriteLine($"Delayed backend {simulatedDelay}ms: 100 cached projections/inspections {clock.Elapsed.TotalMilliseconds:F3}ms, 0 additional requests.");
    }
    [Fact] public async Task LocalCommandsDoNotWaitForHttpAndFailedPersistenceRetainsDesiredState()
    {
        var b=Fixture();int writes=0;
        using var http=new HttpClient(new Handler((r,_)=> {
            if(r.Method==HttpMethod.Put) { writes++;return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)); }
            return Task.FromResult(Reply(b));
        }));
        var adapter=new InventorySession(new(http),new Uri("http://127.0.0.1/"),"synthetic-session-token",b.Character.Id) { MutationsAllowed=true };
        Assert.True(await adapter.InitializeAsync());
        Assert.True(await adapter.ChangeAsync(b.Items[0].OwnedItemId,"main_hand"));
        Assert.Equal(0,writes);Assert.Equal(121,adapter.Game!.State.EffectiveStats.MaxHealth);
        Assert.Equal(105,adapter.Game.Confirmed.EffectiveStats.MaxHealth);Assert.True(adapter.Game.Dirty);
        Assert.False(await adapter.RefreshAsync());await adapter.SynchronizeAsync();
        Assert.Equal(1,writes);Assert.Equal(EquipmentSyncStatus.Conflict,adapter.Synchronization!.Status);
        Assert.Equal(121,adapter.Game.State.EffectiveStats.MaxHealth);
        Assert.True(await adapter.DiscardRejectedAndReconcileAsync());Assert.Equal(105,adapter.Game.State.EffectiveStats.MaxHealth);
        adapter.MutationsAllowed=false;Assert.False(await adapter.ChangeAsync(b.Items[0].OwnedItemId,"main_hand"));
    }
    [Theory][InlineData(301)][InlineData(302)][InlineData(303)][InlineData(307)][InlineData(308)]
    public async Task BootstrapRealTransportRejectsRelativeSameOriginAndCrossOriginRedirects(int code)
    {
        using var source=new TcpListener(IPAddress.Loopback,0);using var destination=new TcpListener(IPAddress.Loopback,0);source.Start();destination.Start();
        int port=((IPEndPoint)source.LocalEndpoint).Port,to=((IPEndPoint)destination.LocalEndpoint).Port;
        using var http=PersistedCharacterClient.CreateHttpClient();var client=new PersistedCharacterClient(http);
        foreach(var location in new[]{"/destination",$"http://127.0.0.1:{port}/destination",$"http://127.0.0.1:{to}/destination"})
        {
            using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var serve=Task.Run(async()=> { using var socket=await source.AcceptTcpClientAsync(limit.Token);var stream=socket.GetStream();var bytes=new byte[8192];await stream.ReadAsync(bytes,limit.Token);var response=Encoding.ASCII.GetBytes($"HTTP/1.1 {code} Redirect\r\nLocation: {location}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");await stream.WriteAsync(response,limit.Token); });
            await Assert.ThrowsAsync<InvalidOperationException>(()=>client.LoadBootstrapAsync(new Uri($"http://127.0.0.1:{port}/"),"synthetic-session-token",Guid.NewGuid()));
            await serve;Assert.False(source.Pending());Assert.False(destination.Pending());
        }
    }
    [Theory][InlineData(0)][InlineData(4)][InlineData(45)][InlineData(85)]
    public void MeasureSharedBootstrapCalculationForCurrentInventorySizes(int count)
    {
        var b=Fixture();var definitions=Enumerable.Range(0,count).Select(i=>b.Definitions[0] with { Id=Guid.NewGuid(),Code="benchmark_"+i }).ToArray();
        b=b with { Items=definitions.Select(d=>new SessionItem(Guid.NewGuid(),d.Id,d.Id,1,1)).ToArray(),Definitions=definitions,
            Modifiers=definitions.SelectMany(d=>b.Modifiers.Select(m=>m with { ItemDefinitionId=d.Id })).ToArray() };
        var timings=new double[200];
        for(int i=0;i<timings.Length;i++)
        {
            var clock=Stopwatch.StartNew();GameSession.Validate(b,b.Character.Id);clock.Stop();timings[i]=clock.Elapsed.TotalMilliseconds;
        }
        Array.Sort(timings);output.WriteLine($"{count} owned items, full validation + shared calculations: p50={timings[100]:F3}ms p95={timings[190]:F3}ms p99={timings[198]:F3}ms (200 samples).");
    }
    [Fact] public void SharedAssemblyHasNoInfrastructureDependenciesAndStackChecksRemainPure()
    {
        var names=typeof(GameSession).Assembly.GetReferencedAssemblies().Select(x=>x.Name!).ToArray();
        Assert.Equal(Ashenfall.Api.Catalog.Services.CombatCatalogHashV2.Format,GameSession.HashFormat);
        Assert.DoesNotContain(names,x=>x.Contains("Godot") || x.Contains("EntityFramework") || x.Contains("Npgsql") || x.Contains("AspNetCore") || x.Contains("Http"));
        StackRules.Validate(true,5,5);StackRules.Validate(false,1,1);
        Assert.Throws<ArgumentException>(()=>StackRules.Validate(true,5,6));Assert.Throws<ArgumentException>(()=>StackRules.Validate(false,1,2));
    }
    [Fact] public void SessionEquipmentHintsUseSharedRulesAndAllowAtomicTwoHandDisplacement()
    {
        var b=Fixture();var axe=b.Definitions[0] with { Id=Guid.NewGuid(),Code="synthetic_axe",HandRequirement=2 };
        var shield=b.Definitions[0] with { Id=Guid.NewGuid(),Code="synthetic_shield",Category="armor",EquipSlot="off_hand",HandRequirement=null };
        var axeItem=new SessionItem(Guid.NewGuid(),axe.Id,axe.Id,1,1);var shieldItem=new SessionItem(Guid.NewGuid(),shield.Id,shield.Id,1,1);
        b=b with { Definitions=b.Definitions.Append(axe).Append(shield).ToArray(),Items=b.Items.Append(axeItem).Append(shieldItem).ToArray() };
        var game=GameSession.Initialize(b,b.Character.Id);Assert.True(game.CanEquip(new(axeItem.OwnedItemId,"main_hand")));Assert.True(game.CanEquip(new(shieldItem.OwnedItemId,"off_hand")));
        Assert.False(game.CanEquip(new(axeItem.OwnedItemId,"head")));
        var two=b with { Character=b.Character with { Revision=2 },Equipment=[new("main_hand",axeItem.OwnedItemId)] };
        game.AcceptConfirmed(two);Assert.False(game.CanEquip(new(shieldItem.OwnedItemId,"off_hand")));Assert.True(game.CanEquip(new(axeItem.OwnedItemId,null)));
        var withShield=b with { Character=b.Character with { Revision=3 },Equipment=[new("off_hand",shieldItem.OwnedItemId)] };
        game.AcceptConfirmed(withShield);Assert.True(game.CanEquip(new(axeItem.OwnedItemId,"main_hand")));
        game.ApplyLocal(new(axeItem.OwnedItemId,"main_hand"));Assert.Single(game.State.Equipment);Assert.Equal("main_hand",game.State.Equipment[0].Slot);
    }
}
