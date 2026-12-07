using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ashenfall.Combat;
using Ashenfall.Api.Characters;
using Ashenfall.Domain;
using Ashenfall.Characters;
using Ashenfall.Validation;
using Xunit;

namespace Ashenfall.Tests;

public sealed class PhysicalCombatTests(Xunit.Abstractions.ITestOutputHelper output)
{
    sealed class RandomInput(int roll,double chance):ICombatRandom
    { public int NextIntInclusive(int min,int max)=>roll;public double NextUnit()=>chance; }
    static OffensiveProfile Attack(int damage,decimal chance=0,decimal bonus=100)=>new(damage,damage,chance,bonus,new(1700,940),2);
    [Theory]
    [InlineData(30,0,0,100,30)][InlineData(30,20,0,100,25)][InlineData(40,100,0,100,20)]
    [InlineData(40,300,0,100,10)][InlineData(40,100,100,100,40)][InlineData(1,100,100,150,1)]
    [InlineData(1,2147483647,0,100,1)][InlineData(0,20,100,100,0)][InlineData(5,100,0,100,3)]
    public void OneFinalRoundingAndMinimumDamage(int damage,int armor,int chance,int bonus,int expected)
        =>Assert.Equal(expected,PhysicalCombat.Resolve(Attack(damage,chance,bonus),new(armor,new(2,100)),new RandomInput(damage,0)).FinalDamage);
    [Theory][InlineData(0,0,false)][InlineData(5,.049,true)][InlineData(5,.05,false)]
    [InlineData(15,.149,true)][InlineData(15,.15,false)][InlineData(100,.999,true)]
    public void CriticalChanceUsesEffectivePercentage(int chance,double unit,bool critical)
        =>Assert.Equal(critical,PhysicalCombat.Resolve(Attack(10,chance),new(0,new(2,100)),new RandomInput(10,unit)).Critical);
    [Theory][InlineData(100,20)][InlineData(150,25)][InlineData(200,30)][InlineData(300,40)]
    public void CriticalBonusIsAdditivePercentage(int bonus,int expected)
        =>Assert.Equal(expected,PhysicalCombat.Resolve(Attack(10,100,bonus),new(0,new(2,100)),new RandomInput(10,0)).FinalDamage);
    [Theory][InlineData(0)][InlineData(-1)][InlineData(1000001)]
    public void InvalidKRejected(int k)=>Assert.Throws<ArgumentException>(()=>new PhysicalRules(2,k).Validate());
    [Fact] public void InvalidPrecisionRangesArmorOverflowAndRandomRejected()
    {
        Assert.Throws<ArgumentException>(()=>new PhysicalRules(2,1.00001m).Validate());
        Assert.True(PhysicalCombat.Resolve(Attack(10,5),new(0,new(2,100)),new RandomInput(10,Math.BitDecrement(.05))).Critical);
        Assert.Throws<ArgumentException>(()=>Attack(10,-1).Validate());
        Assert.Throws<ArgumentException>(()=>Attack(10,101).Validate());
        Assert.Throws<ArgumentException>(()=>Attack(10,0,-1).Validate());
        var variable=Attack(10) with { Maximum=20 };
        Assert.Equal(10,PhysicalCombat.Resolve(variable,new(0,new(2,100)),new RandomInput(10,.5)).FinalDamage);
        Assert.Equal(20,PhysicalCombat.Resolve(variable,new(0,new(2,100)),new RandomInput(20,.5)).FinalDamage);
        Assert.Throws<ArgumentException>(()=>new DefensiveProfile(-1,new(2,100)).Validate());
        Assert.Throws<ArgumentException>(()=>(Attack(1) with { Maximum=0 }).Validate());
        Assert.Throws<ArgumentException>(()=>Attack(int.MaxValue).Validate());
        Assert.Throws<ArgumentException>(()=>Attack(int.MaxValue-1,100,100).Validate());
        Assert.Throws<InvalidOperationException>(()=>PhysicalCombat.Resolve(Attack(10),new(0,new(2,100)),new RandomInput(9,0)));
        Assert.Throws<InvalidOperationException>(()=>PhysicalCombat.Resolve(Attack(10),new(0,new(2,100)),new RandomInput(10,double.NaN)));
        Assert.Equal(int.MaxValue-1,PhysicalCombat.Resolve(Attack(int.MaxValue-1,0,0),new(0,new(2,100)),new RandomInput(int.MaxValue-1,0)).FinalDamage);
    }
    [Theory][InlineData(0,0)][InlineData(169,50)][InlineData(17001,940)][InlineData(1700,1700)][InlineData(1700,-1)]
    public void InvalidTimingsRejected(int cycle,int impact)=>Assert.Throws<ArgumentException>(()=>new AttackTiming(cycle,impact).Validate());
    [Fact] public void ArmorAndDamageAreMonotonic()
    {
        int previous=1000;
        for(int armor=0;armor<10000;armor+=7) { int next=PhysicalCombat.Resolve(Attack(1000),new(armor,new(2,100)),new RandomInput(1000,.5)).FinalDamage;Assert.True(next<=previous);previous=next; }
        previous=0;
        for(int damage=0;damage<1000;damage++) { int next=PhysicalCombat.Resolve(Attack(damage),new(20,new(2,100)),new RandomInput(damage,.5)).FinalDamage;Assert.True(next>=previous);previous=next; }
    }
    [Fact] public void AtomicEquipmentProfilesCaptureOffenseButUseCurrentDefense()
    {
        var b=PhysicalSessionFixture.Create();var game=GameSession.Initialize(b,b.Character.Id);
        Assert.Equal(27,game.CombatView.Offense!.Minimum);Assert.Equal(105,game.State.EffectiveStats.MaxHealth);
        game.ApplyLocal(new(PhysicalSessionFixture.Sword,"main_hand"));game.ApplyLocal(new(PhysicalSessionFixture.Shield,"off_hand"));
        var committed=game.CombatView.Offense!;
        Assert.Equal((35,40,1400,774),(committed.Minimum,committed.Maximum,committed.Timing.CycleMs,committed.Timing.ImpactMs));
        Assert.Equal(8,PhysicalCombat.Resolve(Attack(10),game.CombatView.Defense!,new RandomInput(10,.5)).FinalDamage);
        game.ApplyLocal(new(PhysicalSessionFixture.Axe,"main_hand"));
        Assert.Equal((50,70,2000),(game.CombatView.Offense!.Minimum,game.CombatView.Offense.Maximum,game.CombatView.Offense.Timing.CycleMs));
        Assert.Single(game.State.Equipment);Assert.Equal(35,committed.Minimum);
        Assert.Equal(10,PhysicalCombat.Resolve(Attack(10),game.CombatView.Defense!,new RandomInput(10,.5)).FinalDamage);
        Assert.False(game.CanEquip(new(PhysicalSessionFixture.Shield,"off_hand")));
        game.ApplyLocal(new(PhysicalSessionFixture.Sword,"main_hand"));Assert.Single(game.State.Equipment);
        game.ApplyLocal(new(PhysicalSessionFixture.Shield,"off_hand"));Assert.Equal(20,game.CombatView.Defense!.Armor);
        Assert.Equal(100,game.State.Character.Values.Experience);Assert.Equal(1,game.State.Character.Revision);
    }
    [Theory][InlineData(30)][InlineData(60)][InlineData(120)]
    public void CadenceSurvivesCancellationAndEquipmentChanges(int fps)
    {
        var cadence=new AttackCadence();Assert.True(cadence.Commit(new(2000,1106)));
        for(int tick=0;tick<fps*2-1;tick++) { Assert.False(cadence.Commit(new(1400,774)));cadence.Advance(1d/fps); }
        Assert.False(cadence.Ready);cadence.Advance(1d/fps);Assert.True(cadence.Commit(new(1400,774)));
        Assert.InRange(cadence.Remaining,1.39999,1.40001);
    }
    [Fact] public void StrictPhysicalBootstrapAndSnapshotContracts()
    {
        var b=PhysicalSessionFixture.Create();var options=new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var bytes=JsonSerializer.SerializeToUtf8Bytes(b,options);Assert.Equal(2,PersistedCharacterClient.DecodeBootstrap(bytes,b.Character.Id).ContractVersion);
        var root=JsonNode.Parse(bytes)!;root.AsObject().Remove("physical");
        Assert.Throws<InvalidOperationException>(()=>PersistedCharacterClient.DecodeBootstrap(Encoding.UTF8.GetBytes(root.ToJsonString()),b.Character.Id));
        root=JsonNode.Parse(bytes)!;root["physical"]!["unarmedTiming"]!["recoveryMs"]=0;
        Assert.Throws<InvalidOperationException>(()=>PersistedCharacterClient.DecodeBootstrap(Encoding.UTF8.GetBytes(root.ToJsonString()),b.Character.Id));
        var session=GameSession.Initialize(b,b.Character.Id);
        session.AcceptConfirmed(b with { Physical=b.Physical! with { Weapons=b.Physical.Weapons.Reverse().ToArray() } });
        var snapshot=PhysicalGameplaySnapshot.FromSession(b);snapshot.Validate(b.Character.Id);
        Assert.Throws<ArgumentException>(()=>(snapshot with { RulesetVersion=1 }).Validate(b.Character.Id));
        Assert.Throws<ArgumentException>(()=>(b with { ContractVersion=1 }).LetValidate());
    }
    [Fact] public void HistoricalAndNewEquipmentFingerprintsAndReceiptReplayRemainStable()
    {
        var request=new EquipmentSetRequest(1,1,Guid.Parse("aa000000-0000-0000-0000-000000000001"),1,
            Guid.Parse("aa000000-0000-0000-0000-000000000002"),new string('a',64),[]);
        var canonical=$"equipment-set:1\n1\n{request.OperationId:D}\n1\n{request.CatalogReleaseId:D}\n{request.CatalogHash}\n";
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant(),EquipmentSetProtocol.Fingerprint(request));
        foreach(var r in new[]{request,request with { ContractVersion=2,RulesetVersion=2 }})
        {
            var outcome=new EquipmentSetOutcome(r.ContractVersion,Guid.NewGuid(),r.OperationId,EquipmentSetProtocol.Fingerprint(r),2,r.CatalogReleaseId,r.CatalogHash,true,[]);
            EquipmentSetProtocol.ValidateOutcome(r,outcome,outcome.CharacterId);
            var receipt=new EquipmentReceiptRow { CharacterId=outcome.CharacterId,OperationId=r.OperationId,RequestHash=outcome.RequestHash,Outcome=JsonSerializer.Serialize(outcome) };
            Assert.Equal(outcome.RequestHash,EquipmentSetService.ReplayReceipt(r,outcome.CharacterId,receipt).RequestHash);
            Assert.Throws<EquipmentSetConflictException>(()=>EquipmentSetService.ReplayReceipt(r with { CatalogHash=new string('b',64) },outcome.CharacterId,receipt));
            // Replay identity is independent of subsequently advanced character revision/active catalog.
            Assert.Throws<InvalidOperationException>(()=>EquipmentSetProtocol.ValidateOutcome(r with { ExpectedRevision=3 },outcome,outcome.CharacterId));
            Assert.Throws<InvalidOperationException>(()=>EquipmentSetProtocol.ValidateOutcome(r with { CatalogHash=new string('b',64) },outcome,outcome.CharacterId));
        }
        Assert.Throws<ArgumentException>(()=>EquipmentSetProtocol.Validate(request with { RulesetVersion=2 }));
    }
    [Fact] public async Task RulesetTwoSynchronizationCoalescesWithoutOverwritingCommittedOrLocalProfiles()
    {
        var b=PhysicalSessionFixture.Create();var game=GameSession.Initialize(b,b.Character.Id);
        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);int calls=0;
        var sync=new EquipmentSynchronization(game,async (r,ct)=> {
            Assert.Equal(2,r.ContractVersion);Assert.Equal(2,r.RulesetVersion);
            if(Interlocked.Increment(ref calls)==1) { entered.SetResult();await release.Task.WaitAsync(ct); }
            return new EquipmentSetOutcome(2,b.Character.Id,r.OperationId,EquipmentSetProtocol.Fingerprint(r),r.ExpectedRevision+1,r.CatalogReleaseId,r.CatalogHash,true,r.Equipment);
        });
        game.ApplyLocal(new(PhysicalSessionFixture.Sword,"main_hand"));var captured=game.CombatView.Offense!;
        var pending=sync.RequestSync();await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        game.ApplyLocal(new(PhysicalSessionFixture.Axe,"main_hand"));Assert.Equal(50,game.CombatView.Offense!.Minimum);
        release.SetResult();await pending.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2,calls);Assert.True(sync.Bankable);Assert.Equal(3,game.State.Character.Revision);
        Assert.Equal(50,game.CombatView.Offense!.Minimum);Assert.Equal(35,captured.Minimum);
    }
    [Fact] public void ReferenceDpsAndSyntheticImpactCost()
    {
        Assert.Equal(16.676470588235294m,27m*1.05m/1.7m,10);Assert.Equal(28.125m,37.5m*1.05m/1.4m);
        Assert.Equal(31.5m,60m*1.05m/2m);Assert.Equal(.12m,31.5m/28.125m-1);
        var offense=Attack(40,5);var defense=new DefensiveProfile(20,new(2,100));var random=new RandomInput(40,.5);
        for(int i=0;i<1000;i++) PhysicalCombat.Resolve(offense,defense,random);
        long before=GC.GetAllocatedBytesForCurrentThread();var watch=Stopwatch.StartNew();
        for(int i=0;i<100000;i++) PhysicalCombat.Resolve(offense,defense,random);
        watch.Stop();output.WriteLine($"100000 synthetic impacts: {watch.Elapsed.TotalMilliseconds:F3} ms; allocation delta {GC.GetAllocatedBytesForCurrentThread()-before} bytes (includes stopwatch).");
    }
}
internal static class PhysicalTestExtensions { internal static void LetValidate(this SessionBootstrap b)=>GameSession.Validate(b,b.Character.Id); }
