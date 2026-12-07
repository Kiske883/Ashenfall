using System.Text.Json;
using Ashenfall.Api.Advanced;
using Ashenfall.Api.Characters;
using Ashenfall.Domain;
using Ashenfall.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;
namespace Ashenfall.Tests;

public sealed class AdvancedIntegrityHardeningTests
{
    static string Sql(string suffix="")=>File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"MigrationReview","AdvancedEquipment09D4.Test"+suffix+".sql"));
    internal static AdvancedAcceptancePolicies Proposal()=>AdvancedCodec.Read<AdvancedAcceptancePolicies>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","advanced-equipment-acceptance.synthetic-v1.json")));
    sealed class Minimum:Ashenfall.Combat.ICombatRandom{public int NextIntInclusive(int min,int max)=>min;public double NextUnit()=>.99;}

    [Fact] public void MutablePreflightChecksAndRollbackEmptinessAreProtectedByTableLocks()
    {
        var up=Sql();Assert.True(up.IndexOf("pg_advisory_xact_lock(")<up.IndexOf("exact migration prerequisites"));
        Assert.True(up.IndexOf("IN ACCESS EXCLUSIVE MODE")<up.IndexOf("reviewed baseline differs"));
        foreach(var identity in new[]{"t.tgrelid","t.tgfoid","t.tgtype=expected.event_type","fn.nspname='public'","NOT f.prosecdef"})Assert.Contains(identity,up);
        var down=Sql(".Rollback");Assert.True(down.IndexOf("IN ACCESS EXCLUSIVE MODE")<down.IndexOf("IF EXISTS(SELECT 1 FROM public.advanced_operation_receipts)"));
        Assert.True(down.IndexOf("IN ACCESS EXCLUSIVE MODE")<down.IndexOf("advanced marker required"));
        Assert.DoesNotContain("CASCADE;",down);
    }
    [Fact] public void SqlRequiresNonemptyUuidAndDeferredTwoWayRevisionAndClaimChecks()
    {
        var sql=Sql();Assert.Contains("ADD CONSTRAINT advanced_generation_uuid",sql);Assert.Contains("::uuid IS NOT NULL",sql);
        Assert.Contains("advanced_generated_identity ON public.advanced_ground_drops(((snapshot_json#>>'{item,generationId}')::uuid))",sql);
        foreach(var guard in new[]{"advanced_owned_consistency","advanced_claim_consistency","advanced_socket_consistency"})Assert.Contains("CREATE CONSTRAINT TRIGGER "+guard,sql);
        Assert.Contains("a.generation_sha256=d.generation_sha256",sql);Assert.Contains("NOT OLD.claimed AND NEW.claimed",sql);
        Assert.Contains("definition.code=d.snapshot_json#>>'{item,definitionCode}'",sql);Assert.Contains("m.target_item_id=definition.id",sql);
        Assert.Contains("remove instance only through owned item lifecycle",sql);Assert.Contains("extract gems before removing host or gem",sql);
        Assert.Contains("published policy and matching run hash required",sql);
    }
    [Fact] public void CanonicalPolicyValidationIsIndependentOfJsonWhitespaceAndPropertyOrdering()
    {
        var f=AdvancedFixture.Create();var json=AdvancedCodec.Write(f.Policy);
        using var doc=JsonDocument.Parse(json);var reordered="{"+string.Join(",",doc.RootElement.EnumerateObject().Reverse().Select(p=>JsonSerializer.Serialize(p.Name)+":"+p.Value.GetRawText()))+"}";
        var id=Guid.NewGuid();var a=AdvancedPolicyProvisioner.Validate(id,json,f.World.Session.Catalog.Hash,f.Catalog,["fallen_guardian"]);
        var b=AdvancedPolicyProvisioner.Validate(id,reordered,f.World.Session.Catalog.Hash,f.Catalog,["fallen_guardian"]);
        Assert.Equal(a,b);Assert.Equal(AdvancedCodec.Hash(f.Policy),a.Hash);
        Assert.ThrowsAny<Exception>(()=>AdvancedPolicyProvisioner.Validate(id,json,new string('b',64),f.Catalog,["fallen_guardian"]));
        Assert.ThrowsAny<Exception>(()=>AdvancedPolicyProvisioner.Validate(id,json.Replace("\"schemaVersion\":1","\"schemaVersion\":9"),f.World.Session.Catalog.Hash,f.Catalog,["fallen_guardian"]));
        Assert.ThrowsAny<Exception>(()=>AdvancedPolicyProvisioner.Validate(Guid.Empty,json,f.World.Session.Catalog.Hash,f.Catalog,["fallen_guardian"]));
    }
    [Fact] public async Task CallerOwnedPathRejectsAbsentTransactionBeforeOpeningAnyDatabaseConnection()
    {
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ASHENFALL_ADVANCED_ITEMS_ENABLED","1"},{"ASHENFALL_REWARDS_ENABLED","1"}}).Build();
        await using var db=new CharacterDbContext(new DbContextOptionsBuilder<CharacterDbContext>().UseNpgsql("Host=127.0.0.1;Port=1;Database=not_used;Username=synthetic").Options,config);
        var fixture=AdvancedFixture.Create();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>new AdvancedGameplayService(db,config).ExecuteInTransactionAsync("local_development","synthetic",AdvancedFixture.Command(fixture.World,"begin")));
        Assert.Equal(System.Data.ConnectionState.Closed,db.Database.GetDbConnection().State);
    }
    [Fact] public void RepresentativePoliciesDemonstrateAllRaritiesSlotsAndRecoverableSupportedGemsWithoutReplacingRegressionPolicy()
    {
        var p=Proposal();Assert.Equal(1,p.SchemaVersion);Assert.Equal(19,p.Deterministic.Count);
        var catalog=AdvancedAcceptanceFixture.Catalog(p);var w=AdvancedFixture.Create().World;var rng=new Minimum();
        AdvancedGameplay.ValidateCatalog(p.Ordinary,w.Session,catalog);
        Assert.Contains(p.Ordinary.Rewards.Single().Choices,c=>c.GenerationVersion.Contains("gem"));
        foreach(var policy in p.Deterministic){
            AdvancedGameplay.ValidateCatalog(policy,w.Session,catalog);
            var kind=w.Runs.Any(r=>r.Current)?"advance":"begin";
            w=AdvancedGameplay.Apply(w,AdvancedFixture.Command(w,kind),policy,catalog,rng,true).World;
            w=AdvancedGameplay.Apply(w,AdvancedFixture.Command(w,"defeat"),policy,catalog,rng,true).World;
            var drop=w.Drops.Single(d=>d.RunId==w.Runs.Single(r=>r.Current).Id);
            var before=AdvancedCodec.Hash(drop.Item);w=AdvancedGameplay.Apply(w,AdvancedFixture.Command(w,"pickup",drop.Id),policy,catalog,rng,true).World;
            Assert.Equal(before,AdvancedCodec.Hash(w.Session.Advanced!.Instances.Single(i=>i.OwnedItemId==drop.Item.GenerationId).Generated));
        }
        var generated=w.Session.Advanced!.Instances.Select(i=>i.Generated!).ToArray();
        Assert.Equal(4,generated.Where(i=>i.Kind=="equipment").Select(i=>i.Rarity).Distinct().Count());
        Assert.Contains(generated,i=>i.HandRequirement==2);Assert.Contains(generated,i=>i.EquipSlot=="off_hand");Assert.Contains(generated,i=>i.EquipSlot=="chest");
        Assert.Equal(new[]{"critical_chance","strength","vitality"},generated.Where(i=>i.Kind=="gem").SelectMany(i=>i.BaseStats).Select(v=>v.Stat).Order().ToArray());
        Assert.Equal(3000,AdvancedFixture.Create().Policy.Rewards.Single().DropBasisPoints);
    }
}
