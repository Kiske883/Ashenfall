using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Ashenfall.Characters;
using Ashenfall.Inventory;
using Xunit;

namespace Ashenfall.Tests;

public sealed class InventoryClientTests
{
    static readonly Guid Actor=Guid.Parse("11111111-1111-4111-8111-111111111111");
    static readonly Guid Class=Guid.Parse("22222222-2222-4222-8222-222222222222"),Release=Guid.Parse("33333333-3333-4333-8333-333333333333");
    static readonly Uri Endpoint=new("http://127.0.0.1/");
    const string Token="synthetic-inventory-test-token";
    internal static InventoryView Fixture(int count=1,long revision=1,bool equipped=false)
    {
        var items=Enumerable.Range(0,count).Select(i=>new InventoryItem(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),"test_sword","Test sword","weapon","rare",false,1,1,"main_hand",1,i==0&&equipped,i==0&&equipped?"main_hand":null,[new("fixed_damage","flat",3,true),new("armor","flat",7,false)],"guardian_sword",1)).ToArray();
        EquippedSlot[] equipment=equipped?[new("main_hand",items[0].OwnedItemId,items[0].EffectiveDefinitionId)]:[];
        var stats=new InventoryStats(2,105,27,0,0,0,0);
        return new(1,Actor,revision,Class,Class,Release,"synthetic-inventory",new string('a',64),items,equipment,stats,new(2,Actor,revision,Class,Release,"synthetic-inventory",new string('a',64),new(2,105,27,27,27,5,100)));
    }
    static string Encode(InventoryView value)=>JsonSerializer.Serialize(value,new JsonSerializerOptions(JsonSerializerDefaults.Web));
    static HttpResponseMessage Reply(InventoryView value)=>new(HttpStatusCode.OK) { Content=new StringContent(Encode(value)) };
    sealed class Handler(Func<HttpRequestMessage,Task<HttpResponseMessage>> send):HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancel)=>send(request); }

    [Fact] public void CompleteAggregateDecodesAndMalformedOrForeignDataFailsClosed()
    {
        var fixture=Fixture(45);var json=Encode(fixture);var decoded=InventoryView.Decode(Encoding.UTF8.GetBytes(json),Actor);Assert.Equal(45,decoded.Items.Count);
        foreach(var invalid in new[]{json.Replace("\"schemaVersion\":1","\"schemaVersion\":9"),json.Replace("\"characterRevision\":1,",""),json.Replace("\"quantity\":1","\"quantity\":0"),json.Replace(",\"gameplaySupported\":true",""),json.Replace("\"criticalChancePercent\":5","\"criticalChancePercent\":101"),"null","{}"})
            Assert.Throws<InvalidOperationException>(()=>InventoryView.Decode(Encoding.UTF8.GetBytes(invalid),Actor));
        Assert.Throws<InvalidOperationException>(()=>InventoryView.Decode(Encoding.UTF8.GetBytes(json),Guid.NewGuid()));
        Assert.Equal(40,InventoryPresentation.CellCount(0));Assert.Equal(40,InventoryPresentation.CellCount(40));Assert.Equal(48,InventoryPresentation.CellCount(45));
    }
    [Fact] public async Task CommandUsesConfirmedRevisionAndRefreshesOnlyAfterSuccessfulResponse()
    {
        var fixture=Fixture();var calls=new List<string>();
        using var http=new HttpClient(new Handler(async request=> {
            Assert.Equal(Token,request.Headers.GetValues("X-Ashenfall-Dev-Token").Single());calls.Add(request.Method+" "+request.RequestUri!.PathAndQuery);
            if(request.Method==HttpMethod.Put) {
                using var body=JsonDocument.Parse(await request.Content!.ReadAsStringAsync());Assert.Equal(1,body.RootElement.GetProperty("expectedRevision").GetInt64());Assert.Equal(fixture.Items[0].OwnedItemId,body.RootElement.GetProperty("ownedItemId").GetGuid());Assert.Equal("main_hand",body.RootElement.GetProperty("slot").GetString());
                var item=fixture.Items[0] with { IsEquipped=true,EquippedSlot="main_hand" };
                fixture=fixture with { CharacterRevision=2,Items=[item],Equipment=[new("main_hand",item.OwnedItemId,item.EffectiveDefinitionId)],GameplaySnapshot=fixture.GameplaySnapshot! with { CharacterRevision=2 } };return new(HttpStatusCode.NoContent);
            }
            if(request.Method==HttpMethod.Delete) {
                Assert.EndsWith("equipment/main_hand?expectedRevision=2",request.RequestUri!.ToString());fixture=fixture with { CharacterRevision=3,Items=[fixture.Items[0] with { IsEquipped=false,EquippedSlot=null }],Equipment=[],GameplaySnapshot=fixture.GameplaySnapshot! with { CharacterRevision=3 } };return new(HttpStatusCode.NoContent);
            }
            return Reply(fixture);
        }));
        var session=new InventorySession(new(http),Endpoint,Token,Actor,useBootstrap:false) { MutationsAllowed=true };Assert.True(await session.RefreshAsync());Assert.True(await session.ChangeAsync(fixture.Items[0].OwnedItemId,"main_hand"));Assert.True(session.Confirmed!.Items[0].IsEquipped);Assert.Equal(2,session.Confirmed.CharacterRevision);Assert.Equal(3,calls.Count);
        Assert.True(await session.ChangeAsync(fixture.Items[0].OwnedItemId,null));Assert.Equal(5,calls.Count);Assert.False(session.Confirmed.Items[0].IsEquipped);
    }
    [Fact] public async Task ConflictRefreshesWithoutRetryingMutationAndOfflinePreservesLastConfirmed()
    {
        int reads=0,writes=0;bool offline=false;var fixture=Fixture();
        using var http=new HttpClient(new Handler(request=> {
            if(offline) throw new HttpRequestException();
            if(request.Method==HttpMethod.Put) { writes++;return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict)); }
            reads++;return Task.FromResult(Reply(fixture));
        }));
        var session=new InventorySession(new(http),Endpoint,Token,Actor,useBootstrap:false) { MutationsAllowed=true };await session.RefreshAsync();var before=session.Confirmed;
        Assert.False(await session.ChangeAsync(fixture.Items[0].OwnedItemId,"main_hand"));Assert.Equal(1,writes);Assert.Equal(2,reads);Assert.Contains("changed elsewhere",session.Status);Assert.False(session.IsStale);
        offline=true;Assert.False(await session.RefreshAsync());Assert.Equal(before!.Items.Select(x=>x.OwnedItemId),session.Confirmed!.Items.Select(x=>x.OwnedItemId));Assert.Equal(before.CharacterRevision,session.Confirmed.CharacterRevision);Assert.True(session.IsStale);Assert.False(session.CanEquip(fixture.Items[0].OwnedItemId,"main_hand"));
    }
    [Fact] public async Task BusyGateRejectsDuplicateInteractionsAndEncounterScopeBlocksMutations()
    {
        var pending=new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);var fixture=Fixture();int writes=0;
        using var http=new HttpClient(new Handler(request=> { if(request.Method==HttpMethod.Put) { writes++;return pending.Task; }return Task.FromResult(Reply(fixture)); }));
        var session=new InventorySession(new(http),Endpoint,Token,Actor,useBootstrap:false) { MutationsAllowed=true };await session.RefreshAsync();var first=session.ChangeAsync(fixture.Items[0].OwnedItemId,"main_hand");Assert.True(session.Busy);Assert.False(await session.ChangeAsync(fixture.Items[0].OwnedItemId,"main_hand"));Assert.False(await session.RefreshAsync());Assert.Equal(1,writes);
        fixture=fixture with { CharacterRevision=2,GameplaySnapshot=fixture.GameplaySnapshot! with { CharacterRevision=2 } };
        pending.SetResult(new(HttpStatusCode.NoContent));Assert.True(await first);session.MutationsAllowed=false;Assert.False(await session.ChangeAsync(fixture.Items[0].OwnedItemId,"main_hand"));Assert.Equal(1,writes);
    }
    [Theory] [InlineData(401)] [InlineData(404)] [InlineData(500)] [InlineData(503)]
    public async Task ServiceFailuresDoNotFabricateInventory(int code)
    {
        using var http=new HttpClient(new Handler(_=>Task.FromResult(new HttpResponseMessage((HttpStatusCode)code))));
        var session=new InventorySession(new(http),Endpoint,Token,Actor,useBootstrap:false);Assert.False(await session.RefreshAsync());Assert.Null(session.Confirmed);Assert.True(session.IsStale);
    }
    [Fact] public void TooltipsExplainInactiveBonusesAndInformationalAttributes()
    {
        var item=Fixture().Items[0];var text=InventoryPresentation.Tooltip(item);Assert.Contains("bonuses are inactive",text);Assert.Contains("informational; no combat effect",text);Assert.Contains("+3 Fixed Damage",text);Assert.DoesNotContain("Level requirement",text);
        var quest=item with { Category="quest",EquipSlot=null,HandRequirement=null };
        Assert.Contains("Cannot be equipped",InventoryPresentation.Tooltip(quest));Assert.DoesNotContain("Right-click to equip",InventoryPresentation.Tooltip(quest));
    }
    [Theory] [InlineData(0)] [InlineData(40)] [InlineData(41)] [InlineData(80)]
    public void EmptyAndOverflowInventoriesRetainEveryOwnedIdentity(int count)
    {
        var value=Fixture(count);var decoded=InventoryView.Decode(Encoding.UTF8.GetBytes(Encode(value)),Actor);
        Assert.Equal(value.Items.Select(x=>x.OwnedItemId),decoded.Items.Select(x=>x.OwnedItemId));Assert.True(InventoryPresentation.CellCount(count)>=Math.Max(40,count));
    }
    [Fact] public async Task SuccessfulMutationWithFailedOrOldRefreshKeepsLastConfirmedAndRequiresRefresh()
    {
        var fixture=Fixture();int writes=0;
        using var http=new HttpClient(new Handler(request=> { if(request.Method==HttpMethod.Put) { writes++;return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent)); }return Task.FromResult(Reply(fixture)); }));
        var session=new InventorySession(new(http),Endpoint,Token,Actor,useBootstrap:false) { MutationsAllowed=true };await session.RefreshAsync();var confirmed=session.Confirmed;
        Assert.False(await session.ChangeAsync(fixture.Items[0].OwnedItemId,"main_hand"));Assert.True(session.IsStale);Assert.Same(confirmed,session.Confirmed);Assert.Equal(1,writes);Assert.False(await session.ChangeAsync(fixture.Items[0].OwnedItemId,"main_hand"));
    }
    [Fact] public async Task UnsafeUrlsAndMalformedTokensAreRejectedBeforeTransport()
    {
        int calls=0;using var http=new HttpClient(new Handler(_=> { calls++;throw new InvalidOperationException("Transport must not run"); }));var client=new PersistedCharacterClient(http);
        foreach(var url in new[]{"https://localhost/","http://example.com/","http://user@localhost/","http://localhost/path","http://localhost/?query=x"})
            await Assert.ThrowsAsync<InvalidOperationException>(()=>client.LoadInventoryAsync(new Uri(url),Token,Actor));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>client.LoadInventoryAsync(Endpoint,"invalid\r\nvalue",Actor));Assert.Equal(0,calls);
    }
    [Fact] public async Task EquipmentHintsRespectQuantityAndTwoHandRestrictions()
    {
        var fixture=Fixture(3);var main=fixture.Items[0] with { HandRequirement=2 };
        var off=fixture.Items[1] with { Category="armor",EquipSlot="off_hand",HandRequirement=null };
        var stacked=fixture.Items[2] with { Stackable=true,Quantity=2,MaximumStack=5 };
        fixture=fixture with { Items=[main,off,stacked] };
        using var http=new HttpClient(new Handler(_=>Task.FromResult(Reply(fixture))));
        var session=new InventorySession(new(http),Endpoint,Token,Actor,useBootstrap:false) { MutationsAllowed=true };await session.RefreshAsync();
        Assert.True(session.CanEquip(main.OwnedItemId,"main_hand"));Assert.True(session.CanEquip(off.OwnedItemId,"off_hand"));Assert.False(session.CanEquip(stacked.OwnedItemId,"main_hand"));
        fixture=fixture with { CharacterRevision=2,Items=[main with { IsEquipped=true,EquippedSlot="main_hand" },off,stacked],Equipment=[new("main_hand",main.OwnedItemId,main.EffectiveDefinitionId)],GameplaySnapshot=fixture.GameplaySnapshot! with { CharacterRevision=2 } };
        await session.RefreshAsync();Assert.False(session.CanEquip(off.OwnedItemId,"off_hand"));Assert.True(session.CanEquip(main.OwnedItemId,null));
    }
    [Theory] [InlineData(301)] [InlineData(302)] [InlineData(303)] [InlineData(307)] [InlineData(308)]
    public async Task RealTransportDoesNotFollowInventoryOrEquipmentRedirects(int status)
    {
        var source=new TcpListener(IPAddress.Loopback,0);var destination=new TcpListener(IPAddress.Loopback,0);source.Start();destination.Start();
        int from=((IPEndPoint)source.LocalEndpoint).Port,to=((IPEndPoint)destination.LocalEndpoint).Port;
        using var http=PersistedCharacterClient.CreateHttpClient();var client=new PersistedCharacterClient(http);
        try {
            foreach(var location in new[]{"/redirect-destination",$"http://127.0.0.1:{from}/redirect-destination",$"http://127.0.0.1:{to}/redirect-destination"})
            foreach(var operation in new[]{0,1,2}) {
                using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var server=Task.Run(async()=> { using var connection=await source.AcceptTcpClientAsync(deadline.Token);var stream=connection.GetStream();var buffer=new byte[8192];int count=await stream.ReadAsync(buffer,deadline.Token);Assert.Contains("X-Ashenfall-Dev-Token",Encoding.ASCII.GetString(buffer,0,count));var bytes=Encoding.ASCII.GetBytes($"HTTP/1.1 {status} Redirect\r\nLocation: {location}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");await stream.WriteAsync(bytes,deadline.Token); });
                var endpoint=new Uri($"http://127.0.0.1:{from}/");
                await Assert.ThrowsAsync<InvalidOperationException>(async()=> { if(operation==0) await client.LoadInventoryAsync(endpoint,Token,Actor);else if(operation==1) await client.EquipAsync(endpoint,Token,Actor,Guid.NewGuid(),"main_hand",1);else await client.UnequipAsync(endpoint,Token,Actor,"main_hand",1); });
                await server;Assert.False(destination.Pending());Assert.False(source.Pending());
            }
        } finally { source.Stop();destination.Stop(); }
    }
}
