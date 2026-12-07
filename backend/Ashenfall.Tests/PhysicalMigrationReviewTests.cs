using Xunit;

namespace Ashenfall.Tests;

public sealed class PhysicalMigrationReviewTests
{
    static string Source(string suffix="")=>File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"MigrationReview","PhysicalCombat09D3C2.Test"+suffix+".sql"));
    [Theory][InlineData("")][InlineData(".Rollback")]
    public void SourcePinsIdentityBoundedTransactionAndNoApplicationDataWrites(string suffix)
    {
        var sql=Source(suffix);
        foreach(var token in new[]{"current_database()<>'ashenfall_09b3_test'","current_user<>'postgres'","7708337984335018212","5432","127.0.0.1","::1","BEGIN;","COMMIT;","lock_timeout","statement_timeout","pg_advisory_xact_lock(1095977030,1128354865)"})Assert.Contains(token,sql);
        foreach(var token in new[]{"pg_stat_activity","pg_stat_clear_snapshot()","pid<>pg_backend_pid()","Required guard identity/events mismatch","pg_get_expr(i.indpred","tgtype=e.event_type","pg_has_role"})Assert.Contains(token,sql);
        Assert.DoesNotContain("ashenfall_dev",sql);Assert.DoesNotContain("DISABLE TRIGGER",sql,StringComparison.OrdinalIgnoreCase);
        foreach(var table in new[]{"accounts","player_characters","owned_items","character_equipment","equipment_operation_receipts"})
            foreach(var verb in new[]{"INSERT INTO ","UPDATE ","DELETE FROM ","TRUNCATE "})Assert.DoesNotContain(verb+"public."+table,sql,StringComparison.OrdinalIgnoreCase);
    }
    [Fact] public void ForwardSourceRecordsSchemaReviewAndUsesExactNumericChecksAndRestrictedPrivileges()
    {
        var sql=Source();Assert.Contains("mitigation_k numeric NOT NULL CHECK",sql);Assert.DoesNotContain("numeric(12,4)",sql);
        Assert.Contains("mitigation_k=round(mitigation_k,4)",sql);Assert.Contains("BETWEEN 94 AND 9400",sql);Assert.Contains("BETWEEN 76 AND 7600",sql);
        Assert.Contains("physical_combat_schema_review",sql);Assert.Contains("09D.3C.2.physical.v1",sql);
        Assert.Contains("ON DELETE RESTRICT",sql);Assert.Contains("SET search_path=pg_catalog,public",sql);
        Assert.Contains("FROM PUBLIC,ashenfall_app,ashenfall_publisher",sql);Assert.Contains("GRANT SELECT ON public.catalog_combat_rules,public.item_combat_timing TO ashenfall_app",sql);
        foreach(var token in new[]{"TRUNCATE,REFERENCES,TRIGGER,MAINTAIN","has_function_privilege","aclexplode","Unexpected role flags or inherited membership"})Assert.Contains(token,sql);
        Assert.DoesNotContain("ALTER ROLE",sql);Assert.DoesNotContain("CREATE ROLE",sql);
    }
    [Fact] public void RollbackRefusesAnyDependentContentBeforeDroppingObjects()
    {
        var sql=Source(".Rollback");int refusal=sql.IndexOf("V3 content exists",StringComparison.Ordinal);
        Assert.True(refusal>0 && refusal<sql.IndexOf("DROP TABLE",StringComparison.Ordinal));
        foreach(var token in new[]{"EXISTS(SELECT 1 FROM public.item_combat_timing)","EXISTS(SELECT 1 FROM public.catalog_combat_rules)","Missing reviewed migration marker"})Assert.Contains(token,sql);
        Assert.DoesNotContain("CASCADE",sql);Assert.DoesNotContain("DELETE FROM",sql);
    }
}
