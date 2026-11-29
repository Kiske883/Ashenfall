using System.Diagnostics;
using Ashenfall.Domain;
using Xunit;

namespace Ashenfall.Tests;

/// <summary>Pure synthetic-domain measurements. These do not prove rendered or PostgreSQL latency acceptance.</summary>
public sealed class EquipmentLatencyLoadTests(Xunit.Abstractions.ITestOutputHelper output)
{
    static GameSession Fixture(int count)
    {
        var b=GameSessionTests.Fixture();
        var definitions=Enumerable.Range(0,count).Select(i=>b.Definitions[0] with {
            Id=Guid.NewGuid(),Code="latency_load_"+i,Category=i<2?"weapon":"quest",EquipSlot=i<2?"main_hand":null,
            HandRequirement=i==0?(short)1:i==1?(short)2:null }).ToArray();
        b=b with { Definitions=definitions,Items=definitions.Select(d=>new SessionItem(Guid.NewGuid(),d.Id,d.Id,1,1)).ToArray(),Modifiers=[] };
        return GameSession.Initialize(b,b.Character.Id);
    }
    void Report(string name,List<double> samples,double elapsed)
    {
        samples.Sort();double At(double p)=>samples[Math.Min(samples.Count-1,(int)Math.Ceiling(samples.Count*p)-1)];
        output.WriteLine($"DOMAIN ONLY {name}: {samples.Count} intents, elapsed={elapsed:F3}ms; p50={At(.5):F4}ms p95={At(.95):F4}ms p99={At(.99):F4}ms max={samples[^1]:F4}ms. No HTTP transport or database constructed.");
    }
    [Theory][InlineData(0)][InlineData(4)][InlineData(45)][InlineData(85)]
    public void HundredIntentBurstPreservesInventoryAndPublishesAtomicStates(int count)
    {
        var game=Fixture(count);var original=game.State;var timings=new List<double>();var elapsed=Stopwatch.StartNew();
        var weapons=game.State.Items.Where(i=>game.State.Definitions.Single(d=>d.Id==i.EffectiveDefinitionId).Category=="weapon").ToArray();
        for(int i=0;i<100;i++)
        {
            var clock=Stopwatch.StartNew();
            if(count==0)Assert.False(game.CanEquip(new(Guid.NewGuid(),"main_hand")));
            else game.ApplyLocal(new(weapons[i%2].OwnedItemId,"main_hand"));
            timings.Add(clock.Elapsed.TotalMilliseconds);
            Assert.Equal(original.Items,game.State.Items);Assert.True(game.State.Equipment.Count<=1);
        }
        Assert.Equal(count==0?1:101,game.StateVersion);Report(count+"-item 100-intent burst",timings,elapsed.Elapsed.TotalMilliseconds);
    }
    [Fact] public async Task TenIntentsPerSecondForThirtySecondsHasBoundedLocalState()
    {
        var game=Fixture(4);var original=game.State;var weapons=game.State.Items.Where(i=>game.State.Definitions.Single(d=>d.Id==i.EffectiveDefinitionId).Category=="weapon").ToArray();
        var elapsed=Stopwatch.StartNew();var samples=new List<double>();
        for(int i=0;i<300;i++)
        {
            var wait=TimeSpan.FromMilliseconds(i*100)-elapsed.Elapsed;if(wait>TimeSpan.Zero)await Task.Delay(wait);
            var clock=Stopwatch.StartNew();game.ApplyLocal(new(weapons[i%2].OwnedItemId,"main_hand"));samples.Add(clock.Elapsed.TotalMilliseconds);
        }
        var remaining=TimeSpan.FromSeconds(30)-elapsed.Elapsed;if(remaining>TimeSpan.Zero)await Task.Delay(remaining);
        Assert.Equal(301,game.StateVersion);Assert.Equal(original.Items,game.State.Items);Assert.Empty(game.Confirmed.Equipment);
        Assert.True(game.Dirty);Report("4-item 10Hz / 30-second load",samples,elapsed.Elapsed.TotalMilliseconds);
    }
}
