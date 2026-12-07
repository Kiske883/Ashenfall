using System.Text.Json;
using System.Text.RegularExpressions;
using Ashenfall.Domain;
using Ashenfall.Validation;
using Xunit;
namespace Ashenfall.Tests;

public sealed class AdvancedArtifactTests
{
    static string Sql(string suffix = "") => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MigrationReview", "AdvancedEquipment09D4.Test" + suffix + ".sql"));

    [Fact]
    public void ProposedPolicyIsStrictVersionedSyntheticDataMatchingExecutedFixtures()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "advanced-gameplay-policy.synthetic-v1.json"));
        var p = AdvancedCodec.Read<AdvancedGameplayPolicy>(json);
        var f = AdvancedFixture.Create();
        AdvancedGameplay.ValidateCatalog(p, f.World.Session, f.Catalog);
        Assert.Equal(AdvancedCodec.Hash(f.Policy), AdvancedCodec.Hash(p));
        Assert.Equal(3000, p.Rewards.Single().DropBasisPoints);
    }

    [Fact]
    public void AdditiveArtifactAndEmptyOnlyRollbackRetainIsolationAndIntegrityGuards()
    {
        foreach (var sql in new[] { Sql(), Sql(".Rollback") })
        {
            Assert.Contains("current_database()<>'ashenfall_09b3_test'", sql);
            Assert.Contains("7708337984335018212", sql);
            Assert.Contains("inet_server_port() IS DISTINCT FROM 5432", sql);
            Assert.Contains("180000 AND 189999", sql);
            Assert.Contains("pg_stat_activity WHERE datname=current_database()", sql);
            Assert.Contains("pg_advisory_xact_lock(1095977030,1128354865)", sql);
            Assert.DoesNotContain("DISABLE TRIGGER", sql);
            Assert.DoesNotContain("ALTER ROLE", sql);
            Assert.DoesNotContain("CASCADE;", sql);
        }
        Assert.Equal(6, Regex.Matches(Sql(), @"(?m)^CREATE TABLE public\.advanced_").Count);
        Assert.DoesNotContain("DROP TABLE", Sql());
        Assert.Contains("DEFERRABLE INITIALLY DEFERRED", Sql());
        Assert.Contains("NEW.generation_sha256 IS DISTINCT FROM OLD.generation_sha256", Sql());
        Assert.Contains("retain advanced data: disable feature instead of schema rollback", Sql(".Rollback"));
        foreach (var table in new[] { "gameplay_policies", "item_instances", "item_sockets", "encounter_runs", "ground_drops", "operation_receipts" })
            Assert.Contains("EXISTS(SELECT 1 FROM public.advanced_" + table + ")", Sql(".Rollback"));
    }

    [Fact]
    public void ReceiptAndInstanceRequiredSqlFieldsMatchActualTypedSerialization()
    {
        var f = AdvancedFixture.Create();
        var result = AdvancedGameplay.Apply(f.World, AdvancedFixture.Command(f.World, "begin"), f.Policy, f.Catalog, new FixedRandom(), true);
        using var outcome = JsonDocument.Parse(AdvancedCodec.Write(result.Outcome));
        string receiptCheck = Sql().Split("CREATE TABLE public.advanced_operation_receipts")[1].Split("CREATE FUNCTION")[0];
        foreach (var p in outcome.RootElement.EnumerateObject()) Assert.Contains("'" + p.Name + "'", receiptCheck);
        using var instance = JsonDocument.Parse(AdvancedCodec.Write(new ItemInstanceState(Guid.NewGuid(), null, 0, null, 1)));
        string itemCheck = Sql().Split("CREATE TABLE public.advanced_item_instances")[1].Split("CREATE TABLE")[0];
        foreach (var p in instance.RootElement.EnumerateObject()) Assert.Contains("'" + p.Name + "'", itemCheck);
    }

    sealed class FixedRandom : Ashenfall.Combat.ICombatRandom
    { public int NextIntInclusive(int min, int max) => min; public double NextUnit() => .99; }
}
