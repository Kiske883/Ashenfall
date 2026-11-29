using System.Diagnostics;
using Ashenfall.Domain;
using Xunit;

namespace Ashenfall.Tests;

public sealed class EquipmentSynchronizationTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact] public void AllLocalHandTransitionsAreAtomicAndPreserveOwnedIdentitiesAndQuantities()
    {
        var b=GameSessionTests.Fixture();var sword=b.Items[0].OwnedItemId;
        var axe=b.Definitions[0] with { Id=Guid.NewGuid(),Code="synthetic_axe",HandRequirement=2 };
        var shield=b.Definitions[0] with { Id=Guid.NewGuid(),Code="synthetic_shield",Category="armor",EquipSlot="off_hand",HandRequirement=null };
        var replacement=b.Definitions[0] with { Id=Guid.NewGuid(),Code="synthetic_replacement" };
        var axeItem=new SessionItem(Guid.NewGuid(),axe.Id,axe.Id,1,1);var shieldItem=new SessionItem(Guid.NewGuid(),shield.Id,shield.Id,1,1);var other=new SessionItem(Guid.NewGuid(),replacement.Id,replacement.Id,1,1);
        b=b with { Definitions=b.Definitions.Concat([axe,shield,replacement]).ToArray(),Items=b.Items.Concat([axeItem,shieldItem,other]).ToArray() };
        var game=GameSession.Initialize(b,b.Character.Id);var initial=game.State;
        game.ApplyLocal(new(sword,"main_hand"));game.ApplyLocal(new(shieldItem.OwnedItemId,"off_hand"));Assert.Equal(121,game.State.EffectiveStats.MaxHealth);
        game.ApplyLocal(new(other.OwnedItemId,"main_hand"));Assert.Equal(2,game.State.Equipment.Count);Assert.Contains(game.State.Equipment,e=>e.OwnedItemId==shieldItem.OwnedItemId);
        game.ApplyLocal(new(axeItem.OwnedItemId,"main_hand"));Assert.Single(game.State.Equipment);
        var accepted=game.State;Assert.ThrowsAny<Exception>(()=>game.ApplyLocal(new(shieldItem.OwnedItemId,"off_hand")));Assert.Same(accepted,game.State);
        Assert.ThrowsAny<Exception>(()=>game.ApplyLocal(new(Guid.NewGuid(),"head")));Assert.Same(accepted,game.State);
        game.ApplyLocal(new(sword,"main_hand"));Assert.Single(game.State.Equipment);
        for(int i=0;i<100;i++) { game.ApplyLocal(new(sword,null));game.ApplyLocal(new(sword,"main_hand")); }
        Assert.Equal(initial.Items,game.State.Items);Assert.Equal(initial.Character,game.State.Character);Assert.Empty(game.Confirmed.Equipment);Assert.True(game.Dirty);
    }
    static EquipmentSetOutcome Ack(EquipmentSetRequest r,Guid character,bool changed=true)=>new(1,character,r.OperationId,EquipmentSetProtocol.Fingerprint(r),r.ExpectedRevision+(changed?1:0),r.CatalogReleaseId,r.CatalogHash,changed,r.Equipment);
    [Fact] public void OutOfBoundsEffectiveStatsAreRejectedByHintsAndAtomicApplication()
    {
        var b=GameSessionTests.Fixture();b=b with { Modifiers=[new(b.Definitions[0].Id,"max_health","flat",100000)] };
        var game=GameSession.Initialize(b,b.Character.Id);var before=game.State;
        Assert.False(game.CanEquip(new(b.Items[0].OwnedItemId,"main_hand")));
        Assert.ThrowsAny<Exception>(()=>game.ApplyLocal(new(b.Items[0].OwnedItemId,"main_hand")));Assert.Same(before,game.State);
    }
    [Theory][InlineData(250)][InlineData(2000)][InlineData(5000)]
    public async Task LocalChangesAreImmediateAndLaterChoicesSurviveOldAcknowledgement(int delay)
    {
        var b=GameSessionTests.Fixture();var game=GameSession.Initialize(b,b.Character.Id);int calls=0,active=0,max=0;
        var dispatched=new TaskCompletionSource<EquipmentSetRequest>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sync=new EquipmentSynchronization(game,async(r,ct)=> {
            calls++;int concurrent=Interlocked.Increment(ref active);max=Math.Max(max,concurrent);dispatched.TrySetResult(r);
            await Task.Delay(delay,ct);await release.Task.WaitAsync(ct);Interlocked.Decrement(ref active);return Ack(r,b.Character.Id);
        });
        var clock=Stopwatch.StartNew();game.ApplyLocal(new(b.Items[0].OwnedItemId,"main_hand"));clock.Stop();
        Assert.Equal(121,game.State.EffectiveStats.MaxHealth);Assert.Equal(105,game.Confirmed.EffectiveStats.MaxHealth);Assert.Equal(0,calls);
        var worker=sync.RequestSync();var first=await dispatched.Task;
        game.ApplyLocal(new(b.Items[0].OwnedItemId,null));Assert.Empty(game.State.Equipment);
        for(int i=0;i<100;i++) Assert.Same(worker,sync.RequestSync());
        release.SetResult();await worker;
        Assert.Empty(game.State.Equipment);Assert.Empty(game.Confirmed.Equipment);Assert.Equal(3,game.ConfirmedDatabaseRevision);
        Assert.True(sync.Bankable);Assert.Equal(2,calls);Assert.Equal(1,max);Assert.NotEqual(Guid.Empty,first.OperationId);
        output.WriteLine($"Transport {delay}ms: local publication {clock.Elapsed.TotalMilliseconds:F3}ms; two requests; max in-flight {max}.");
    }
    [Fact] public async Task OfflineRetriesAreBoundedAndKeepTheSamePayloadAndOperation()
    {
        var b=GameSessionTests.Fixture();var game=GameSession.Initialize(b,b.Character.Id);var requests=new List<EquipmentSetRequest>();bool online=false;
        var sync=new EquipmentSynchronization(game,(r,_)=> { requests.Add(r);return online?Task.FromResult(Ack(r,b.Character.Id)):Task.FromException<EquipmentSetOutcome>(new EquipmentSyncException("offline",true)); });
        game.ApplyLocal(new(b.Items[0].OwnedItemId,"main_hand"));await sync.RequestSync();
        Assert.Equal(3,requests.Count);Assert.Equal(EquipmentSyncStatus.Offline,sync.Status);Assert.False(sync.Bankable);Assert.NotNull(sync.InFlight);
        await sync.RequestSync();Assert.Equal(3,requests.Count);online=true;await sync.RequestSync(true);
        Assert.Equal(4,requests.Count);Assert.All(requests,r=>Assert.Same(requests[0],r));Assert.True(sync.Bankable);
        await sync.RequestSync();Assert.Equal(4,requests.Count);
    }
    [Theory][InlineData("revision_conflict")][InlineData("catalog_conflict")][InlineData("validation_rejected")]
    public async Task DefinitiveRejectionStopsAutomaticWritesAndRetainsBothStates(string code)
    {
        var b=GameSessionTests.Fixture();var game=GameSession.Initialize(b,b.Character.Id);int calls=0;
        var sync=new EquipmentSynchronization(game,(r,_)=> { calls++;throw new EquipmentSyncException(code,false,true); });
        game.ApplyLocal(new(b.Items[0].OwnedItemId,"main_hand"));await sync.RequestSync();await sync.RequestSync(true);
        Assert.Equal(1,calls);Assert.Equal(EquipmentSyncStatus.Conflict,sync.Status);Assert.True(sync.CanDiscardRejected);Assert.False(sync.Bankable);
        Assert.Empty(game.Confirmed.Equipment);Assert.Single(game.State.Equipment);
    }
    [Fact] public async Task MalformedAcknowledgementCannotAdvanceBaselineOrDiscardUnknownOutcome()
    {
        var b=GameSessionTests.Fixture();var game=GameSession.Initialize(b,b.Character.Id);
        var sync=new EquipmentSynchronization(game,(r,_)=>Task.FromResult(Ack(r,b.Character.Id) with { OperationId=Guid.NewGuid() }));
        game.ApplyLocal(new(b.Items[0].OwnedItemId,"main_hand"));await sync.RequestSync();
        Assert.Equal(1,game.ConfirmedDatabaseRevision);Assert.NotNull(sync.InFlight);Assert.False(sync.CanDiscardRejected);Assert.False(sync.CanReinitialize);
    }
    [Fact] public async Task AutosaveDirtyOnlyAndShutdownHaveBoundedLifetime()
    {
        var b=GameSessionTests.Fixture();var game=GameSession.Initialize(b,b.Character.Id);int calls=0;
        var sync=new EquipmentSynchronization(game,async(r,ct)=> { calls++;await Task.Delay(5000,ct);return Ack(r,b.Character.Id); });
        sync.Advance(TimeSpan.FromSeconds(30));Assert.Equal(0,calls);
        game.ApplyLocal(new(b.Items[0].OwnedItemId,"main_hand"));sync.Advance(TimeSpan.FromSeconds(14));Assert.Equal(0,calls);
        var clock=Stopwatch.StartNew();Assert.False(await sync.ShutdownAsync(TimeSpan.FromMilliseconds(40)));clock.Stop();Assert.True(clock.ElapsedMilliseconds<1000);
        Assert.NotNull(sync.InFlight);Assert.False(sync.Bankable);
    }
    [Fact] public void CanonicalRequestIgnoresAssignmentOrderingButBindsAllPreconditions()
    {
        var r=new EquipmentSetRequest(1,1,Guid.NewGuid(),31,Guid.NewGuid(),new('a',64),[new("main_hand",Guid.NewGuid()),new("off_hand",Guid.NewGuid())]);
        var hash=EquipmentSetProtocol.Fingerprint(r);Assert.Equal(hash,EquipmentSetProtocol.Fingerprint(r with { Equipment=r.Equipment.Reverse().ToArray() }));
        Assert.NotEqual(hash,EquipmentSetProtocol.Fingerprint(r with { ExpectedRevision=32 }));Assert.NotEqual(hash,EquipmentSetProtocol.Fingerprint(r with { CatalogReleaseId=Guid.NewGuid() }));
        Assert.Throws<ArgumentException>(()=>EquipmentSetProtocol.Fingerprint(r with { Equipment=[r.Equipment[0],r.Equipment[0]] }));
    }
}
