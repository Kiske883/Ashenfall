using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ashenfall.Api.Characters;
using Ashenfall.CatalogPublisher;
using Ashenfall.CatalogPublisher.Balance;
using Ashenfall.Api.Catalog.Services;
using Ashenfall.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Ashenfall.Tests;

public sealed class PhysicalBalanceLiveFactAttribute:FactAttribute
{
    public PhysicalBalanceLiveFactAttribute()
    {
        if(Environment.GetEnvironmentVariable("ASHENFALL_09D3C3B_LIVE")!="1" ||
            Environment.GetEnvironmentVariable("ASHENFALL_09D3C3B_AUTHORIZATION")!="rollback-only")
            Skip="C.3B separate authorization, verified private backup/baseline/specification and rollback-only opt-in required.";
    }
}
[CollectionDefinition("PhysicalBalance",DisableParallelization=true)] public sealed class PhysicalBalanceCollection { }

/// <summary>PREPARED ONLY in C.3A. Every write uses a caller-owned transaction and finally rollback.</summary>
[Collection("PhysicalBalance")]
public sealed class PhysicalBalanceLiveTests
{
    internal sealed record Evidence(string Database,string Cluster,string BackupArchive,string BackupSha256,
        Guid ActiveRelease,string ActiveHash,string DataFingerprint,string PreparationFile,string PreparationSha256,string PlayerFingerprint);
    static readonly string[] Tables=["catalog_releases","character_classes","enemy_definitions","item_definitions","class_level_rules",
        "item_stat_modifiers","catalog_v2_manifest","catalog_class_successors","catalog_item_successors","accounts","player_characters",
        "owned_items","character_equipment","equipment_operation_receipts","catalog_combat_rules","item_combat_timing","physical_combat_schema_review"];
    static string Digest(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    static Evidence Authorization()
    {
        if(Environment.GetEnvironmentVariable("ASHENFALL_09D3C3B_LIVE")!="1" || Environment.GetEnvironmentVariable("ASHENFALL_09D3C3B_AUTHORIZATION")!="rollback-only")
            throw new InvalidOperationException("No C.3B execution authorization.");
        var path=Environment.GetEnvironmentVariable("ASHENFALL_09D3C3B_EVIDENCE")??throw new InvalidOperationException("Private evidence required.");
        return ReadEvidence(path);
    }
    internal static Evidence ReadEvidence(string path)
    {
        RequirePrivate(path);
        var e=JsonSerializer.Deserialize<Evidence>(File.ReadAllText(path))??throw new InvalidOperationException("Invalid evidence.");
        RequirePrivate(e.BackupArchive);RequirePrivate(e.PreparationFile);BalanceAcceptanceEvidence.VerifyArchive(e.BackupArchive);
        static bool Hash(string? value)=>value is {Length:64} && value.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
        if(!Hash(e.BackupSha256) || !Hash(e.PreparationSha256) || !Hash(e.ActiveHash) || !Hash(e.DataFingerprint) || !Hash(e.PlayerFingerprint) || e.Database!="ashenfall_09b3_test" || e.Cluster!="7708337984335018212" || e.ActiveRelease==Guid.Empty ||
            Digest(File.ReadAllBytes(e.BackupArchive))!=e.BackupSha256 || Digest(File.ReadAllBytes(e.PreparationFile))!=e.PreparationSha256)
            throw new InvalidOperationException("Private backup/specification evidence mismatch.");
        return e;
    }
    static void RequirePrivate(string path)
    {
        if(!Path.IsPathFullyQualified(path) || !File.Exists(path))throw new InvalidOperationException("Private absolute existing evidence path required.");
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        if(Path.GetFullPath(path).StartsWith(root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Evidence/backups must be outside the repository.");
    }
    static async Task<NpgsqlConnection> Open()
    {
        Authorization();var c=new NpgsqlConnection(BalanceManagementService.LocalConnection);await c.OpenAsync();
        try {
            await using var check=new NpgsqlCommand("SELECT current_database()='ashenfall_09b3_test' AND current_user='postgres' AND inet_server_port()=5432 AND inet_server_addr() IN ('127.0.0.1'::inet,'::1'::inet) AND (SELECT system_identifier::text FROM pg_control_system())='7708337984335018212' AND current_setting('server_version_num')::integer BETWEEN 180000 AND 189999",c);
            Assert.True(await check.ExecuteScalarAsync() is true);return c;
        } catch { await c.DisposeAsync();throw; }
    }
    static async Task Exec(NpgsqlConnection c,NpgsqlTransaction t,string sql,params (string Name,object Value)[] args)
    { await using var command=new NpgsqlCommand(sql,c,t);foreach(var a in args)command.Parameters.AddWithValue(a.Name,a.Value);await command.ExecuteNonQueryAsync(); }
    internal static async Task<string> Fingerprint(NpgsqlConnection c)
    {
        await using var tx=await c.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        await Exec(c,tx,"SET TRANSACTION READ ONLY");var result=await BalanceAcceptanceEvidence.FingerprintAsync(c,tx);
        await tx.CommitAsync();return result.All; // Read-only fingerprint connection.
    }

    static async Task<string> Before(NpgsqlConnection c)
    {
        var evidence=Authorization();var state=await new BalanceManagementService().InspectAsync();
        Assert.Equal(evidence.ActiveRelease,state.Active.Catalog.Release.Id);Assert.Equal(evidence.ActiveHash,state.Active.Hash);
        Assert.Equal(CombatCatalogHashV2.Format,state.Active.IntegrityFormat); // C.3B stops before persistent V3 activation.
        var fingerprint=await Fingerprint(c);Assert.Equal(evidence.DataFingerprint,fingerprint);return fingerprint;
    }
    static BalancePlan Prepare(BalanceState s)=>BalancePlanner.Plan(s,Guid.NewGuid(),"c3b-rollback-"+Guid.NewGuid().ToString("N"),[],
        preparation:JsonSerializer.Deserialize<V3DraftPreparation>(File.ReadAllText(Authorization().PreparationFile),BalanceJson.Options)!);
    static async Task After(string before)
    { await using var fresh=await Open();Assert.Equal(before,await Fingerprint(fresh)); }
    static string Script(string name)
    {
        var lines=File.ReadAllLines(Path.Combine(AppContext.BaseDirectory,"MigrationReview",name));
        Assert.Single(lines,l=>l=="BEGIN;");Assert.Single(lines,l=>l=="COMMIT;");
        return string.Join("\n",lines.Where(l=>!l.StartsWith('\\') && l!="BEGIN;" && l!="COMMIT;"));
    }
    [PhysicalBalanceLiveFact] public async Task MigrationRollbackReapplyAndInjectedFailurePreserveBaseline()
    {
        await using var c=await Open();var before=await Before(c);await using var tx=await c.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try {
            var down=Script("PhysicalCombat09D3C2.Test.Rollback.sql");var up=Script("PhysicalCombat09D3C2.Test.sql");
            // Verify a real second session is rejected, then refresh statistics after it closes.
            await tx.SaveAsync("other_session");
            await using(var other=await Open()) {
                var busy=await Assert.ThrowsAsync<PostgresException>(()=>Exec(c,tx,down));
                Assert.Equal("P0001",busy.SqlState);Assert.Equal("Unexpected database session: quiescence required",busy.MessageText);
                await tx.RollbackAsync("other_session");
            }
            bool quiet=false;
            for(int i=0;i<100;i++) {
                await Exec(c,tx,"SELECT pg_stat_clear_snapshot()");
                await using var sessions=new NpgsqlCommand("SELECT NOT EXISTS(SELECT 1 FROM pg_stat_activity WHERE datname=current_database() AND pid<>pg_backend_pid())",c,tx);
                if(await sessions.ExecuteScalarAsync() is true){quiet=true;break;}await Task.Delay(20);
            }
            Assert.True(quiet);await Exec(c,tx,down);await tx.SaveAsync("before_forward");
            var ddlFailure=await Assert.ThrowsAsync<PostgresException>(()=>Exec(c,tx,up+"\nSELECT 1/0;"));
            Assert.Equal("22012",ddlFailure.SqlState);await tx.RollbackAsync("before_forward");
            await using(var absent=new NpgsqlCommand("SELECT to_regclass('public.item_combat_timing') IS NULL",c,tx))Assert.True(await absent.ExecuteScalarAsync() is true);
            await Exec(c,tx,up);
            await using(var permissions=new NpgsqlCommand("SELECT has_table_privilege('ashenfall_app','public.item_combat_timing','SELECT') AND NOT has_table_privilege('ashenfall_app','public.item_combat_timing','INSERT') AND NOT has_function_privilege('public.catalog_guard_physical_definition()','EXECUTE')",c,tx))
            { // PUBLIC permissions are verified through ACL inspection, not the administrative current identity.
                permissions.CommandText="SELECT has_table_privilege('ashenfall_app','public.item_combat_timing','SELECT') AND NOT has_table_privilege('ashenfall_app','public.item_combat_timing','INSERT') AND NOT EXISTS(SELECT 1 FROM pg_proc p, LATERAL aclexplode(p.proacl) a WHERE p.oid='public.catalog_guard_physical_definition()'::regprocedure AND a.grantee=0 AND a.privilege_type='EXECUTE')";
                Assert.True(await permissions.ExecuteScalarAsync() is true);
            }
            await Exec(c,tx,down);await Exec(c,tx,up);
        } finally { await tx.RollbackAsync(); }
        await After(before);
    }
    [PhysicalBalanceLiveFact] public async Task PublishRestoreNoopDuplicateAndPublishedGuardsAreRollbackOnly()
    {
        await using var c=await Open();var before=await Before(c);await using var tx=await c.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try {
            var service=new BalanceManagementService();var s=await BalanceManagementService.LoadAsync(c,tx);var plan=Prepare(s);
            var stalePlan=Prepare(s);
            var result=await service.ApplyInTransactionAsync(c,tx,plan);Assert.Equal("Published",result.Result);
            var stale=await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ApplyInTransactionAsync(c,tx,stalePlan));
            Assert.Equal("Stale or unsupported plan; replan against the active catalog.",stale.Message);
            var v3=await BalanceManagementService.LoadAsync(c,tx);Assert.Single(v3.Catalogs,x=>x.Catalog.Release.Status=="published");
            Assert.Equal(plan.TargetHash,v3.Active.Hash);Assert.Equal(CombatCatalogHashV3.Format,v3.Active.IntegrityFormat);
            Assert.StartsWith("AlreadyApplied",(await service.ApplyInTransactionAsync(c,tx,plan)).Result);
            var noop=BalancePlanner.Plan(v3,Guid.NewGuid(),"noop-"+Guid.NewGuid().ToString("N"),[]);
            Assert.Equal("NoOp",(await service.ApplyInTransactionAsync(c,tx,noop)).Result);
            var changed=BalancePlanner.Plan(v3,Guid.NewGuid(),"k-"+Guid.NewGuid().ToString("N"),[new("rules/mitigation_k",101)]);
            await service.ApplyInTransactionAsync(c,tx,changed);
            var current=await BalanceManagementService.LoadAsync(c,tx);
            var restore=BalancePlanner.Plan(current,Guid.NewGuid(),"restore-"+Guid.NewGuid().ToString("N"),[],v3.Active.Catalog.Release.Id);
            await service.ApplyInTransactionAsync(c,tx,restore);
            Assert.Equal(100,(await BalanceManagementService.LoadAsync(c,tx)).Active.Physical!.Rules.MitigationK);
            await tx.SaveAsync("guard");
            var immutable=await Assert.ThrowsAsync<PostgresException>(()=>Exec(c,tx,"UPDATE public.catalog_combat_rules SET mitigation_k=102 WHERE release_id=@id",("id",restore.OperationId)));
            Assert.Equal("P0001",immutable.SqlState);Assert.Equal("Published/retired physical content immutable",immutable.MessageText);
            await tx.RollbackAsync("guard");
            await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ApplyInTransactionAsync(c,tx,changed with {TargetHash=new('0',64)}));
        } finally { await tx.RollbackAsync(); }
        await After(before);
    }
    [PhysicalBalanceLiveFact] public async Task InvalidPersistedCandidatesAndDependentRollbackAreRejected()
    {
        await using var c=await Open();var before=await Before(c);await using var tx=await c.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try {
            var s=await BalanceManagementService.LoadAsync(c,tx);Assert.NotEmpty(s.OwnedItems);
            foreach(var failure in new[]{"timing","rules","hash","manifest","mapping","item-mapping","unsupported","precision","invalid-time"}) {
                await tx.SaveAsync("invalid_case");
                var data=BalancePlanner.Materialize(s,Prepare(s));
                if(failure=="mapping") { data.ClassLinks.Clear();data.Hash=data.ComputeHash(); }
                if(failure=="item-mapping") { data.ItemLinks.Clear();data.Hash=data.ComputeHash(); }
                await BalanceManagementService.StageCandidateInTransactionAsync(c,tx,data,CancellationToken.None);
                string sql=failure switch {
                    "timing"=>"DELETE FROM public.item_combat_timing WHERE item_definition_id=(SELECT id FROM public.item_definitions WHERE catalog_release_id=@r AND category='weapon' LIMIT 1)",
                    "rules"=>"DELETE FROM public.catalog_combat_rules WHERE release_id=@r",
                    "hash"=>"UPDATE public.catalog_v2_manifest SET content_sha256=repeat('0',64) WHERE release_id=@r",
                    "manifest"=>"DELETE FROM public.catalog_v2_manifest WHERE release_id=@r",
                    "unsupported"=>"INSERT INTO public.item_stat_modifiers SELECT id,'attack_speed','flat',1 FROM public.item_definitions WHERE catalog_release_id=@r AND category='weapon' LIMIT 1",
                    "precision"=>"UPDATE public.catalog_combat_rules SET mitigation_k=1.00001 WHERE release_id=@r",
                    "invalid-time"=>"UPDATE public.item_combat_timing SET impact_ms=1 WHERE item_definition_id IN (SELECT id FROM public.item_definitions WHERE catalog_release_id=@r)",
                    _=>"SELECT 1" };
                if(failure is "precision" or "invalid-time") { var check=await Assert.ThrowsAsync<PostgresException>(()=>Exec(c,tx,sql,("r",data.Catalog.Release.Id)));Assert.Equal("23514",check.SqlState);Assert.Equal(failure=="precision"?"catalog_combat_rules_mitigation_k_check":"item_combat_timing_check",check.ConstraintName); }
                else { await Exec(c,tx,sql,("r",data.Catalog.Release.Id));var rejected=await Record.ExceptionAsync(()=>V2CatalogPublication.PublishInTransactionAsync(c,tx,data.Catalog.Release.Id));Assert.True(rejected is ArgumentException or InvalidOperationException);
                    var expected=failure switch {
                        "timing"=>"Complete unique weapon timing is required.","rules"=>"Missing physical rules.",
                        "hash" or "manifest"=>"Candidate V2 manifest hash mismatch.",
                        "mapping"=>"No unique active class successor.","item-mapping"=>"Missing item successor.",
                        "unsupported"=>"V3 requires explicit timing, not unsupported attack_speed modifiers.",_=>throw new InvalidOperationException("Unknown rejection case.") };
                    Assert.Equal(expected,rejected!.Message); }
                await tx.RollbackAsync("invalid_case");
            }
            var complete=BalancePlanner.Materialize(s,Prepare(s));await BalanceManagementService.StageCandidateInTransactionAsync(c,tx,complete,CancellationToken.None);
            await tx.SaveAsync("dependent");var dependent=await Assert.ThrowsAsync<PostgresException>(()=>Exec(c,tx,Script("PhysicalCombat09D3C2.Test.Rollback.sql")));
            Assert.Equal("P0001",dependent.SqlState);Assert.Equal("V3 content exists: retain schema; restore through a new reviewed release",dependent.MessageText);await tx.RollbackAsync("dependent");
            Assert.Equal(s.Active.Catalog.Release.Id,(await BalanceManagementService.LoadAsync(c,tx)).Active.Catalog.Release.Id);
            // Additional rejecting guard, never a disabled/weakened integrity guard. It exists only in this outer rollback.
            await Exec(c,tx,$"CREATE FUNCTION pg_temp.c3b_fail_activation() RETURNS trigger LANGUAGE plpgsql AS $probe$ BEGIN IF NEW.id='{complete.Catalog.Release.Id:D}'::uuid AND NEW.status='published' THEN RAISE EXCEPTION 'c3b injected activation failure'; END IF; RETURN NEW; END; $probe$; CREATE TRIGGER c3b_fail_activation AFTER UPDATE ON public.catalog_releases FOR EACH ROW EXECUTE FUNCTION pg_temp.c3b_fail_activation()");
            var injected=await Assert.ThrowsAsync<PostgresException>(()=>V2CatalogPublication.PublishInTransactionAsync(c,tx,complete.Catalog.Release.Id));
            Assert.Equal("c3b injected activation failure",injected.MessageText);
            var preserved=await BalanceManagementService.LoadAsync(c,tx);Assert.Equal(s.Active.Catalog.Release.Id,preserved.Active.Catalog.Release.Id);
            Assert.Equal("draft",preserved.Catalogs.Single(x=>x.Catalog.Release.Id==complete.Catalog.Release.Id).Catalog.Release.Status);
        } finally { await tx.RollbackAsync(); }
        await After(before);
    }
    [PhysicalBalanceLiveFact] public async Task PublicationSerializesWithCommandEntryAndReadersSeeOldCompleteCatalog()
    {
        await using var first=await Open();var before=await Before(first);await using var second=await Open();
        await using var tx=await first.BeginTransactionAsync(IsolationLevel.ReadCommitted);bool ended=false;
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await using var db=new CharacterDbContext(new DbContextOptionsBuilder<CharacterDbContext>().UseNpgsql(second).Options);
        try {
            var s=await BalanceManagementService.LoadAsync(first,tx);await new BalanceManagementService().ApplyInTransactionAsync(first,tx,Prepare(s));
            var pending=CatalogPublicationSynchronization.BeginCommandAsync(db,timeout.Token);
            bool blocked=false;
            for(int i=0;i<100 && !pending.IsCompleted;i++) {
                await using var cmd=new NpgsqlCommand("SELECT @holder=ANY(pg_blocking_pids(@waiter))",first,tx);
                cmd.Parameters.AddWithValue("holder",first.ProcessID);cmd.Parameters.AddWithValue("waiter",second.ProcessID);
                if(await cmd.ExecuteScalarAsync() is true) {blocked=true;break;}await Task.Delay(20);
            }
            Assert.True(blocked);
            await using(var reader=await Open()) {
                var visible=await new BalanceManagementService().InspectAsync();Assert.Equal(s.Active.Hash,visible.Active.Hash);
                var manual=Guid.Parse("d9a62a3c-4996-4276-8ab8-2c4d6f2ec988");
                Assert.Equal(JsonSerializer.Serialize(BalancePlanner.Snapshot(s,s.Active,manual)),JsonSerializer.Serialize(BalancePlanner.Snapshot(visible,visible.Active,manual)));
            }
            await tx.RollbackAsync();ended=true;
            await using var commandTx=await pending;await commandTx.RollbackAsync();
        } finally { if(!ended)await tx.RollbackAsync(); }
        await After(before);
    }
    [PhysicalBalanceLiveFact] public async Task HistoricalAndVersionTwoReceiptsSurviveTransactionalTransitionWithoutCommits()
    {
        await using var c=await Open();var before=await Before(c);await using var tx=await c.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var account=Guid.NewGuid();var character=Guid.NewGuid();var owned=Guid.NewGuid();var subject="c3b-"+Guid.NewGuid().ToString("N");
        try {
            var s=await BalanceManagementService.LoadAsync(c,tx);var cls=s.Active.Catalog.Classes.Single(x=>x.Code=="dwarf_warrior");var sword=s.Active.Catalog.Items.Single(x=>x.Code=="guardian_sword");
            Assert.NotEqual(Guid.Parse("d9a62a3c-4996-4276-8ab8-2c4d6f2ec988"),character);
            await Exec(c,tx,"INSERT INTO public.accounts(id,identity_provider,provider_subject,created_at,updated_at) VALUES(@a,'local_development',@s,now(),now()); INSERT INTO public.player_characters(id,account_id,class_definition_id,character_name,experience,row_revision,created_at,updated_at) VALUES(@c,@a,@cls,'C3B Rollback Dwarf',100,1,now(),now()); INSERT INTO public.owned_items(id,character_id,item_definition_id,quantity,row_revision,created_at) VALUES(@i,@c,@d,1,1,now())",("a",account),("s",subject),("c",character),("cls",cls.Id),("i",owned),("d",sword.Id));
            await using var db=new CharacterDbContext(new DbContextOptionsBuilder<CharacterDbContext>().UseNpgsql(c).Options);await db.Database.UseTransactionAsync(tx);
            var equipment=new EquipmentSetService(db);var request=new EquipmentSetRequest(1,1,Guid.NewGuid(),1,s.Active.Catalog.Release.Id,s.Active.Hash,[new("main_hand",owned)]);
            var original=await equipment.ApplyInTransactionAsync("local_development",subject,request);
            s=await BalanceManagementService.LoadAsync(c,tx);var plan=Prepare(s);await new BalanceManagementService().ApplyInTransactionAsync(c,tx,plan);
            var replay=await equipment.ApplyInTransactionAsync("local_development",subject,request);
            Assert.Equal(JsonSerializer.Serialize(original),JsonSerializer.Serialize(replay));
            await Assert.ThrowsAsync<EquipmentSetConflictException>(()=>equipment.ApplyInTransactionAsync("local_development",subject,request with { Equipment=[] }));
            await Assert.ThrowsAsync<EquipmentSetConflictException>(()=>equipment.ApplyInTransactionAsync("local_development",subject,request with { OperationId=Guid.NewGuid(),ExpectedRevision=2 }));
            var r2=new EquipmentSetRequest(2,2,Guid.NewGuid(),2,plan.OperationId,plan.TargetHash,[]);
            await tx.SaveAsync("atomic_equipment");await equipment.ApplyInTransactionAsync("local_development",subject,r2);
            var arithmetic=await Assert.ThrowsAsync<PostgresException>(()=>Exec(c,tx,"SELECT 1/0"));Assert.Equal("22012",arithmetic.SqlState);await tx.RollbackAsync("atomic_equipment");db.ChangeTracker.Clear();
            Assert.False(await db.EquipmentReceipts.AnyAsync(x=>x.CharacterId==character && x.OperationId==r2.OperationId));
            Assert.Equal(2,(await db.Characters.AsNoTracking().SingleAsync(x=>x.Id==character)).RowRevision);
            var accepted=await equipment.ApplyInTransactionAsync("local_development",subject,r2);
            Assert.Equal(3,accepted.Revision);Assert.Equal(accepted.RequestHash,(await equipment.ApplyInTransactionAsync("local_development",subject,r2)).RequestHash);
        } finally { await tx.RollbackAsync(); }
        await After(before);
    }
}
