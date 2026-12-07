using Xunit;
namespace Ashenfall.Tests;

public sealed class AdvancedPreflightSourceTests
{
    [Theory]
    [InlineData("AdvancedEquipment09D4.Test.sql")]
    [InlineData("AdvancedEquipment09D4.Test.Rollback.sql")]
    public void BothScriptsRequireSessionAndEffectiveAdminIdentity(string filename)
    {
        string sql=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"MigrationReview",filename));
        Assert.Contains("current_user<>'postgres'",sql);Assert.Contains("session_user<>'postgres'",sql);
        Assert.True(sql.IndexOf("session_user<>'postgres'",StringComparison.Ordinal)<sql.IndexOf("LOCK TABLE",StringComparison.Ordinal));
    }
    [Fact] public void RollbackRequiresAllThreeExactMarkerIdentitiesAndVersionsUnderLock()
    {
        string sql=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"MigrationReview","AdvancedEquipment09D4.Test.Rollback.sql"));
        foreach(var id in new[]{"20261115111756_InitialRpgCatalog","20261128000100_EquipmentOperationReceipts","20261206000100_AdvancedEquipmentAndLoot"})Assert.Contains("('"+id+"','8.0.11')",sql);
        Assert.Contains("actual.\"MigrationId\"=expected.id AND actual.\"ProductVersion\"=expected.version",sql);
        Assert.Contains("count(*) FROM public.\"__EFMigrationsHistory\")<>3",sql);
        Assert.True(sql.IndexOf("IN ACCESS EXCLUSIVE MODE",StringComparison.Ordinal)<sql.IndexOf("expected(id,version)",StringComparison.Ordinal));
    }
    [Fact] public void RuntimePrivilegesAreCheckedBeforeAnyDuplicatePublicationReturn()
    {
        string source=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"SourceReview","AdvancedPolicyProvisioner.cs.txt"));
        int check=source.IndexOf("Policy runtime privileges differ.",StringComparison.Ordinal);
        Assert.True(check>0&&check<source.IndexOf("var existing=",StringComparison.Ordinal));
        Assert.True(check<source.IndexOf("return result with{NoOp=true}",StringComparison.Ordinal));
        Assert.Contains("INSERT,UPDATE,DELETE,TRUNCATE",source);
    }
}
