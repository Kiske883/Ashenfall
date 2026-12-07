using System.Text.Json;
using System.Text.Json.Nodes;
using Ashenfall.Api.Catalog.Services;
using Ashenfall.CatalogPublisher.Balance;
using Ashenfall.Api.Characters;
using Ashenfall.Domain;
using Xunit;

namespace Ashenfall.Tests;

public sealed class BalancePhysicalTests
{
    [Fact] public void LegacyReferenceComparisonUsesSharedRulesWithoutChangingEquipment()
    {
        var state=Fixture();var original=System.Text.Json.JsonSerializer.Serialize(state);
        var profiles=BalancePhysicalPreparation.LegacyProfiles(state,state.Active,state.Characters[0].Id);
        Assert.Equal(4,profiles.Count);
        var sword=profiles.Single(x=>x.Configuration=="guardian_sword");
        Assert.Equal((121,30,30),(sword.MaxHealth,sword.Minimum,sword.Maximum));
        Assert.Equal(105,profiles.Single(x=>x.Configuration=="unarmed").MaxHealth);
        Assert.Equal(original,System.Text.Json.JsonSerializer.Serialize(state));
    }
    internal static BalanceState Fixture()
    {
        var s=BalanceManagementTests.Fixture();var c=s.Characters.Single();c.CharacterName="V3 Test Dwarf";
        foreach(var item in s.Active.Catalog.Items.Where(x=>x.Category is "weapon" or "armor"))
            s.OwnedItems.Add(new() { Id=Guid.NewGuid(),CharacterId=c.Id,ItemDefinitionId=item.Id,Quantity=1 });
        return s;
    }
    internal static V3DraftPreparation Specification(BalanceCatalog source)
    {
        var sword=source.Catalog.Items.Single(x=>x.Code=="guardian_sword").Id;
        var axe=source.Catalog.Items.Single(x=>x.Code=="training_battle_axe").Id;
        var shield=source.Catalog.Items.Single(x=>x.Code=="test_shield").Id;
        return new(source.Catalog.Release.Id,source.Hash,100,
            [new(sword,new(1400,774)),new(axe,new(2000,1106))],
            [new("remove",sword,"fixed_damage","flat",3),new("remove",sword,"max_health","flat",5),new("remove",sword,"max_health","percent",10),
             new("add",sword,"min_damage","flat",8),new("add",sword,"max_damage","flat",13),
             new("add",axe,"min_damage","flat",23),new("add",axe,"max_damage","flat",43),new("add",shield,"armor","flat",20)]);
    }
    internal static BalancePlan Prepare(BalanceState s)=>BalancePlanner.Plan(s,Guid.NewGuid(),"physical-test",[],characterId:s.Characters[0].Id,preparation:Specification(s.Active));
    internal static BalanceState Activate()
    {
        var s=Fixture();var candidate=BalancePlanner.Materialize(s,Prepare(s));BalanceManagementTests.ActivateInMemory(s,candidate);return s;
    }
    [Fact] public void StructuralPreparationIsDeterministicPureAndMatchesReferenceProfiles()
    {
        var s=Fixture();var before=JsonSerializer.Serialize(s);var spec=Specification(s.Active);var operation=Guid.NewGuid();
        var p=BalancePlanner.Plan(s,operation,"v3-plan",[],characterId:s.Characters[0].Id,preparation:spec);
        var reordered=spec with { WeaponTimings=spec.WeaponTimings.Reverse().ToArray(),Modifiers=spec.Modifiers.Reverse().ToArray() };
        var repeated=BalancePlanner.Plan(s,operation,"v3-plan",[],characterId:s.Characters[0].Id,preparation:reordered);
        Assert.Equal(JsonSerializer.Serialize(p),JsonSerializer.Serialize(repeated));Assert.Equal(before,JsonSerializer.Serialize(s));
        Assert.Equal(2,p.FormatVersion);Assert.Equal(2,p.V3!.TargetRuleset);Assert.Equal(CombatCatalogHashV3.Format,p.V3.TargetIntegrityFormat);
        Assert.Equal(4,p.V3.ExpectedProfiles.Count);Assert.Equal(27,p.V3.ExpectedSnapshot!.EffectiveStats.MinDamage);
        var unarmed=p.V3.ExpectedProfiles.Single(x=>x.Configuration=="unarmed");
        var sword=p.V3.ExpectedProfiles.Single(x=>x.Configuration=="guardian_sword");
        var shield=p.V3.ExpectedProfiles.Single(x=>x.Configuration=="guardian_sword + test_shield");
        var axe=p.V3.ExpectedProfiles.Single(x=>x.Configuration=="training_battle_axe");
        Assert.Equal((35,40,1400,774),(sword.Offense.Minimum,sword.Offense.Maximum,sword.Offense.Timing.CycleMs,sword.Offense.Timing.ImpactMs));
        Assert.Equal((50,70,2000,1106),(axe.Offense.Minimum,axe.Offense.Maximum,axe.Offense.Timing.CycleMs,axe.Offense.Timing.ImpactMs));
        Assert.Equal(20,shield.Defense.Armor);Assert.All(p.V3.ExpectedProfiles,x=> { Assert.Equal(105,x.MaxHealth);Assert.Equal(100,x.Defense.Rules.MitigationK); });
        Assert.Equal(28.125m,sword.TheoreticalDps);Assert.Equal(31.5m,axe.TheoreticalDps);Assert.Equal(.12m,axe.TheoreticalDps/sword.TheoreticalDps-1);
        Assert.Equal(27,unarmed.Offense.Minimum);
        var copy=JsonSerializer.Deserialize<BalancePlan>(JsonSerializer.Serialize(p,BalanceJson.Options),BalanceJson.Options)!;
        var candidate=BalancePlanner.Materialize(s,copy);candidate.Verify();Assert.Equal(p.TargetHash,candidate.Hash);
        Assert.All(candidate.Physical!.Weapons,w=>Assert.Contains(candidate.Catalog.Items,i=>i.Id==w.ItemDefinitionId));
        Assert.DoesNotContain(candidate.Catalog.Items,i=>s.Active.Catalog.Items.Any(old=>old.Id==i.Id));
        Assert.All(s.Active.Catalog.Items,i=>Assert.Single(candidate.ItemLinks,l=>l.SourceId==i.Id));
        Assert.Contains(p.Differences,d=>d.ChangeKind=="Removed" && d.Parameter.Contains("max_health"));
        Assert.Contains(p.Differences,d=>d.ChangeKind=="Added" && d.Parameter.Contains("min_damage"));
    }
    [Fact] public void DiscoveryShowsUnitsDerivedPropertiesAndStructuralRequirements()
    {
        var s=Activate();var parameters=BalanceParameters.Discover(s.Active);
        var k=parameters.Single(x=>x.Key=="rules/mitigation_k");Assert.Equal(4,k.Scale);Assert.Equal(1,k.Minimum);Assert.Equal(1000000,k.Maximum);
        var timing=parameters.Single(x=>x.Key=="weapon/guardian_sword/cycle_ms");Assert.Equal("ms",timing.Unit);Assert.Equal(170,timing.Minimum);
        var recovery=parameters.Single(x=>x.Key=="weapon/guardian_sword/recovery_ms");Assert.False(recovery.Editable);Assert.Equal(626,recovery.Value);
        Assert.DoesNotContain(parameters,p=>p.Key.Contains("ruleset") || p.Key.Contains("integrity"));
        Assert.NotEmpty(BalancePhysicalPreparation.Requirements(Fixture().Active));
        var numericNoop=BalancePlanner.Plan(s,Guid.NewGuid(),"scale-noop",[new("rules/mitigation_k",100.0000m)]);
        Assert.True(numericNoop.NoOp);
        var legacy=Fixture();var old=legacy.Active;old.Modifiers.Add(new(old.Catalog.Items.First().Id,"attack_speed","flat",2));
        var unsupported=BalanceParameters.Discover(old).Single(x=>x.Key.Contains("attack_speed"));Assert.False(unsupported.Editable);Assert.Equal("unsupported",unsupported.Support);
        old.Hash=old.ComputeHash();var specification=Specification(old);
        var migrated=BalancePlanner.Plan(legacy,Guid.NewGuid(),"remove-dormant",[],preparation:specification with { Modifiers=specification.Modifiers.Append(new BalanceModifierChange("remove",old.Catalog.Items.First().Id,"attack_speed","flat",2)).ToArray() });
        Assert.Contains(migrated.Differences,d=>d.ChangeKind=="Removed" && d.Parameter.Contains("attack_speed"));
    }
    [Theory][InlineData("rules/mitigation_k",0)][InlineData("rules/mitigation_k",1000001)][InlineData("rules/mitigation_k",1.00001)]
    [InlineData("weapon/guardian_sword/cycle_ms",169)][InlineData("weapon/guardian_sword/impact_ms",9401)]
    [InlineData("weapon/guardian_sword/cycle_ms",800)][InlineData("weapon/guardian_sword/recovery_ms",500)]
    public void NumericEditsRejectInvalidWholeConfigurations(string key,decimal value)
    {
        var s=Activate();Assert.ThrowsAny<ArgumentException>(()=>BalancePlanner.Plan(s,Guid.NewGuid(),"bad",[new(key,value)]));
    }
    [Theory][InlineData("rules/mitigation_k",101)][InlineData("weapon/guardian_sword/cycle_ms",1450)][InlineData("weapon/guardian_sword/impact_ms",800)]
    public void TimingAndKChangesAreNotNoOps(string key,decimal value)
    {
        var s=Activate();var old=BalancePlanner.ConfigurationSignature(s.Active);
        var p=BalancePlanner.Plan(s,Guid.NewGuid(),"numeric",[new(key,value)]);Assert.False(p.NoOp);Assert.Single(p.Differences,d=>d.Parameter==key);
        Assert.Equal(key.StartsWith("weapon/")?2:1,p.Differences.Count);
        var c=BalancePlanner.Materialize(s,p);Assert.NotEqual(old,BalancePlanner.ConfigurationSignature(c));Assert.NotEqual(s.Active.Hash,c.Hash);
        var noop=BalancePlanner.Plan(s,Guid.NewGuid(),"noop",[]);Assert.True(noop.NoOp);Assert.Equal(s.Active.Hash,noop.TargetHash);
    }
    [Theory][InlineData("duplicate")][InlineData("unknown-item")][InlineData("wrong-removal")][InlineData("missing-timing")][InlineData("wrong-source")][InlineData("unknown-action")]
    public void StructuralPreparationFailsClosed(string error)
    {
        var s=Fixture();var p=Specification(s.Active);
        p=error switch {
            "duplicate"=>p with { Modifiers=p.Modifiers.Append(p.Modifiers[0]).ToArray() },
            "unknown-item"=>p with { WeaponTimings=[p.WeaponTimings[0] with { ItemDefinitionId=Guid.NewGuid() },p.WeaponTimings[1]] },
            "wrong-removal"=>p with { Modifiers=p.Modifiers.Select((m,i)=>i==0?m with { Amount=4 }:m).ToArray() },
            "missing-timing"=>p with { WeaponTimings=[] },
            "wrong-source"=>p with { SourceHash=new('0',64) },
            _=>p with { Modifiers=p.Modifiers.Select((m,i)=>i==0?m with { Action="upsert" }:m).ToArray() } };
        Assert.ThrowsAny<ArgumentException>(()=>BalancePlanner.Plan(s,Guid.NewGuid(),"invalid",[],preparation:p));
    }
    [Fact] public void PlanTamperingStalenessAndDowngradesAreRejected()
    {
        var s=Fixture();var p=Prepare(s);
        foreach(var modified in new[]{p with {FormatVersion=1},p with {FormatVersion=99},p with {V3=null},p with {V3=p.V3! with {CandidateSignature="changed"}},p with {V3=p.V3! with {TargetRuleset=1}}})
            Assert.Throws<InvalidOperationException>(()=>BalancePlanner.Materialize(s,modified));
        BalanceManagementTests.ActivateInMemory(s,BalancePlanner.Materialize(s,p));
        Assert.Throws<InvalidOperationException>(()=>BalancePlanner.Materialize(s,p));
        Assert.Throws<ArgumentException>(()=>BalancePlanner.Plan(s,Guid.NewGuid(),"restore-v2",[],s.Catalogs[0].Catalog.Release.Id));
        var explicitRestore=BalancePlanner.Plan(s,Guid.NewGuid(),"restore-compatible",[],s.Catalogs[0].Catalog.Release.Id,preparation:Specification(s.Catalogs[0]));
        Assert.Equal(2,explicitRestore.FormatVersion);Assert.True(explicitRestore.NoOp);
    }
    [Fact] public void HistoricalPlanJsonWithoutNewOptionalFieldsRemainsMaterializable()
    {
        var s=Fixture();var p=BalancePlanner.Plan(s,Guid.NewGuid(),"legacy-plan",[new("class/dwarf_warrior/critical_chance_percent",15)]);
        var json=JsonSerializer.SerializeToNode(p)!.AsObject();json.Remove("V3");
        foreach(var difference in json["Differences"]!.AsArray())difference!.AsObject().Remove("ChangeKind");
        var old=JsonSerializer.Deserialize<BalancePlan>(json.ToJsonString())!;
        Assert.Equal(p.TargetHash,BalancePlanner.Materialize(s,old).Hash);
    }
    [Fact] public async Task EvidenceRejectsUnsafePathsBeforeOpeningAnyConnection()
    {
        await Assert.ThrowsAsync<ArgumentException>(()=>BalanceAcceptanceEvidence.ExportAsync("relative.dump","relative.json","relative-out.json"));
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        await Assert.ThrowsAsync<ArgumentException>(()=>BalanceAcceptanceEvidence.ExportAsync(Path.Combine(root,"forbidden.dump"),Path.Combine(root,"forbidden.json"),Path.Combine(root,"evidence.json")));
    }
    [Fact] public void ForwardRestorationClonesV3AndPreservesHistoricalContentAndReferences()
    {
        var s=Activate();var baseline=s.Active;var hash=baseline.Hash;
        var p=BalancePlanner.Plan(s,Guid.NewGuid(),"changed-k",[new("rules/mitigation_k",120)]);
        BalanceManagementTests.ActivateInMemory(s,BalancePlanner.Materialize(s,p));
        var restore=BalancePlanner.Plan(s,Guid.NewGuid(),"restore-k",[],baseline.Catalog.Release.Id);
        var c=BalancePlanner.Materialize(s,restore);Assert.Equal(100,c.Physical!.Rules.MitigationK);Assert.NotEqual(baseline.Catalog.Release.Id,c.Catalog.Release.Id);
        Assert.Equal(hash,baseline.ComputeHash());Assert.Equal("retired",baseline.Catalog.Release.Status);
        BalancePlanner.ValidateReplay(s.Active,p);
        Assert.Throws<InvalidOperationException>(()=>BalancePlanner.ValidateReplay(s.Active,p with { V3=p.V3! with { TargetRuleset=1 } }));
        Assert.Equal(BalancePlanner.ConfigurationSignature(baseline),BalancePlanner.ConfigurationSignature(c));
        Assert.Equal(100,s.Characters[0].Experience);Assert.Equal(1,s.Characters[0].RowRevision);
    }
}
