using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Ashenfall.Api.Characters;
using Ashenfall.CatalogPublisher;
using Ashenfall.CatalogPublisher.Balance;
using Ashenfall.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Ashenfall.Tests;

public sealed class PhysicalCommittedReceiptFactAttribute:FactAttribute
{
    public PhysicalCommittedReceiptFactAttribute()
    {
        if(Environment.GetEnvironmentVariable("ASHENFALL_09D3C3C_COMMITTED")!="1" ||
            Environment.GetEnvironmentVariable("ASHENFALL_09D3C3C_AUTHORIZATION")!="publish-approved-and-clean-own-fixture")
            Skip="C.3C ONLY: intentionally committed catalog transition and private exact-plan approval required; never part of rollback-only C.3B.";
    }
}
[Collection("PhysicalBalance")]
public sealed class PhysicalCommittedReceiptLiveTests
{
    static async Task Exec(NpgsqlConnection c,NpgsqlTransaction tx,string sql,params (string,object)[] values)
    { await using var q=new NpgsqlCommand(sql,c,tx);foreach(var (k,v) in values)q.Parameters.AddWithValue(k,v);await q.ExecuteNonQueryAsync(); }
    [PhysicalCommittedReceiptFact]
    public async Task ApprovedCommittedTransitionReplaysOriginalReceiptAndCleansOnlyItsOwnLedger()
    {
        if(Environment.GetEnvironmentVariable("ASHENFALL_09D3C3C_COMMITTED")!="1" ||
            Environment.GetEnvironmentVariable("ASHENFALL_09D3C3C_AUTHORIZATION")!="publish-approved-and-clean-own-fixture")throw new InvalidOperationException("No committed acceptance authorization.");
        var path=Environment.GetEnvironmentVariable("ASHENFALL_09D3C3C_APPROVED_PLAN")??throw new InvalidOperationException("Exact approved plan required.");
        var expected=Environment.GetEnvironmentVariable("ASHENFALL_09D3C3C_APPROVED_SHA256");
        Assert.True(Path.IsPathFullyQualified(path));Assert.False(Path.GetFullPath(path).StartsWith(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../")),StringComparison.OrdinalIgnoreCase));
        var bytes=File.ReadAllBytes(path);Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        var plan=JsonSerializer.Deserialize<BalancePlan>(bytes,BalanceJson.Options)!;Assert.Equal(2,plan.FormatVersion);Assert.False(plan.NoOp);
        var evidencePath=Environment.GetEnvironmentVariable("ASHENFALL_09D3C3C_EVIDENCE")??throw new InvalidOperationException("Fresh private backup/baseline evidence required.");
        var evidence=PhysicalBalanceLiveTests.ReadEvidence(evidencePath);
        var service=new BalanceManagementService();var baseline=await service.InspectAsync();
        Assert.Equal(plan.ExpectedActiveId,baseline.Active.Catalog.Release.Id);Assert.Equal(plan.ExpectedActiveHash,baseline.Active.Hash);Assert.Equal(1,baseline.Active.Ruleset);
        BalancePlanner.Materialize(baseline,plan); // Full exact candidate validation before this test's first write.
        var account=Guid.NewGuid();var character=Guid.NewGuid();var owned=Guid.NewGuid();var subject="c3c-receipt-"+Guid.NewGuid().ToString("N");
        Assert.NotEqual(Guid.Parse("d9a62a3c-4996-4276-8ab8-2c4d6f2ec988"),character);
        var cls=baseline.Active.Catalog.Classes.Single(x=>x.Code=="dwarf_warrior");var sword=baseline.Active.Catalog.Items.Single(x=>x.Code=="guardian_sword");
        var request=new EquipmentSetRequest(1,1,Guid.NewGuid(),1,baseline.Active.Catalog.Release.Id,baseline.Active.Hash,[new("main_hand",owned)]);
        await using var c=new NpgsqlConnection(BalanceManagementService.LocalConnection);V2CatalogPublication.RequireIsolatedConnection(c.ConnectionString);await c.OpenAsync();
        // Independent server identity check, including cluster, before fixture writes.
        await using(var q=new NpgsqlCommand("SELECT current_database()='ashenfall_09b3_test' AND current_user='postgres' AND inet_server_port()=5432 AND inet_server_addr() IN ('127.0.0.1'::inet,'::1'::inet) AND (SELECT system_identifier::text FROM pg_control_system())='7708337984335018212' AND current_setting('server_version_num')::integer BETWEEN 180000 AND 189999",c))Assert.True(await q.ExecuteScalarAsync() is true);
        Assert.Equal(evidence.ActiveRelease,baseline.Active.Catalog.Release.Id);Assert.Equal(evidence.ActiveHash,baseline.Active.Hash);
        Assert.Equal(evidence.DataFingerprint,await PhysicalBalanceLiveTests.Fingerprint(c));
        var ledgerPath=Path.Combine(Path.GetDirectoryName(evidencePath)!,"c3c-receipt-"+character.ToString("N")+".json");
        using(var ledger=new FileStream(ledgerPath,FileMode.CreateNew,FileAccess.Write))
        {
            JsonSerializer.Serialize(ledger,new { account,character,owned,subject,request.OperationId,OriginalRequest=request,OriginalRequestHash=EquipmentSetProtocol.Fingerprint(request),ApprovedRelease=plan.OperationId,ApprovedHash=plan.TargetHash,Disposition="Verify exact IDs after interruption; commit may have an unknown outcome." });
            ledger.Flush(true);
        }
        var progress=new CommittedAcceptanceProgress(phase=>{
            using var entry=new FileStream(ledgerPath+"."+(int)phase+".json",FileMode.CreateNew,FileAccess.Write);
            JsonSerializer.Serialize(entry,new { Phase=phase.ToString(),Release=plan.OperationId,Character=character });entry.Flush(true);
        });
        try {
            EquipmentSetOutcome original;
            await using(var tx=await c.BeginTransactionAsync(IsolationLevel.ReadCommitted)) {
                await Exec(c,tx,"INSERT INTO public.accounts(id,identity_provider,provider_subject,created_at,updated_at) VALUES(@a,'local_development',@s,now(),now()); INSERT INTO public.player_characters(id,account_id,class_definition_id,character_name,experience,row_revision,created_at,updated_at) VALUES(@c,@a,@cls,'C3C Receipt Dwarf',100,1,now(),now()); INSERT INTO public.owned_items(id,character_id,item_definition_id,quantity,row_revision,created_at) VALUES(@i,@c,@d,1,1,now())",("a",account),("s",subject),("c",character),("cls",cls.Id),("i",owned),("d",sword.Id));
                await using var db=new CharacterDbContext(new DbContextOptionsBuilder<CharacterDbContext>().UseNpgsql(c).Options);await db.Database.UseTransactionAsync(tx);
                original=await new EquipmentSetService(db).ApplyInTransactionAsync("local_development",subject,request);
                progress.Advance(AcceptanceCommitPhase.FixtureCommitPending);
                await tx.CommitAsync();
                using(var outcome=new FileStream(ledgerPath+".original-outcome.json",FileMode.CreateNew,FileAccess.Write))
                {JsonSerializer.Serialize(outcome,original);outcome.Flush(true);}
                progress.Advance(AcceptanceCommitPhase.FixtureCommitted);
            }
            // INTENTIONAL PERSISTENT PUBLICATION: only this separately authorized C.3C test calls ApplyAsync.
            progress.Advance(AcceptanceCommitPhase.PublicationCommitPending);
            var published=await service.ApplyAsync(plan,true);progress.Advance(AcceptanceCommitPhase.PublicationCommitted);
            Assert.Equal("Published",published.Result);Assert.Equal(plan.TargetHash,published.Hash); // A concurrent/previous normal apply is not this acceptance path.
            await using var fresh=new CharacterDbContext(new DbContextOptionsBuilder<CharacterDbContext>().UseNpgsql(BalanceManagementService.LocalConnection).Options);
            var replay=await new EquipmentSetService(fresh).ApplyAsync("local_development",subject,request);
            Assert.Equal(JsonSerializer.Serialize(original),JsonSerializer.Serialize(replay));
            await Assert.ThrowsAsync<EquipmentSetConflictException>(()=>new EquipmentSetService(fresh).ApplyAsync("local_development",subject,request with { Equipment=[] }));
            progress.Advance(AcceptanceCommitPhase.ReplayVerified);
        } finally {
            // An uncertain fixture/publication commit must retain its fixture/receipt and exact ledger for reconciliation.
            if(progress.MayCleanup) {
                progress.Advance(AcceptanceCommitPhase.CleanupCommitPending);
                await using var cleanup=await c.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                // Exact ledger and ownership checks; never broaden cleanup after a mismatch.
                await using(var verify=new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM public.accounts a JOIN public.player_characters p ON p.account_id=a.id JOIN public.owned_items i ON i.character_id=p.id WHERE a.id=@a AND a.provider_subject=@s AND a.identity_provider='local_development' AND p.id=@c AND i.id=@i AND i.item_definition_id=@d) AND (SELECT count(*) FROM public.owned_items WHERE character_id=@c)=1 AND (SELECT count(*) FROM public.player_characters WHERE account_id=@a)=1 AND (SELECT count(*) FROM public.equipment_operation_receipts WHERE character_id=@c)=1 AND EXISTS(SELECT 1 FROM public.equipment_operation_receipts WHERE character_id=@c AND operation_id=@op AND request_sha256=@h) AND (SELECT count(*) FROM public.character_equipment WHERE character_id=@c)=1 AND EXISTS(SELECT 1 FROM public.character_equipment WHERE character_id=@c AND owned_item_id=@i AND slot_code='main_hand')",c,cleanup)) {
                    foreach(var (k,v) in new (string,object)[]{("a",account),("s",subject),("c",character),("i",owned),("d",sword.Id),("op",request.OperationId),("h",EquipmentSetProtocol.Fingerprint(request))})verify.Parameters.AddWithValue(k,v);Assert.True(await verify.ExecuteScalarAsync() is true);
                }
                foreach(var sql in new[]{
                    "DELETE FROM public.equipment_operation_receipts WHERE character_id=@c AND operation_id=@op AND request_sha256=@h",
                    "DELETE FROM public.character_equipment WHERE character_id=@c AND owned_item_id=@i AND slot_code='main_hand'",
                    "DELETE FROM public.owned_items WHERE id=@i AND character_id=@c AND item_definition_id=@d",
                    "DELETE FROM public.player_characters WHERE id=@c AND account_id=@a",
                    "DELETE FROM public.accounts WHERE id=@a AND provider_subject=@s AND identity_provider='local_development'"}) {
                    await using var delete=new NpgsqlCommand(sql,c,cleanup);
                    foreach(var (k,v) in new (string,object)[]{("c",character),("i",owned),("a",account),("s",subject),("d",sword.Id),("op",request.OperationId),("h",EquipmentSetProtocol.Fingerprint(request))})delete.Parameters.AddWithValue(k,v);
                    Assert.Equal(1,await delete.ExecuteNonQueryAsync()); // Any mismatch rolls back the complete cleanup transaction.
                }
                await cleanup.CommitAsync();
                progress.Advance(AcceptanceCommitPhase.Complete);
            }
        }
        var after=await service.InspectAsync();Assert.Equal(plan.OperationId,after.Active.Catalog.Release.Id);
        Assert.DoesNotContain(after.Characters,x=>x.Id==character);Assert.DoesNotContain(after.OwnedItems,x=>x.Id==owned);
        foreach(var old in baseline.Characters)Assert.Equal(JsonSerializer.Serialize(old),JsonSerializer.Serialize(after.Characters.Single(x=>x.Id==old.Id)));
        Assert.Equal(JsonSerializer.Serialize(baseline.OwnedItems.OrderBy(x=>x.Id)),JsonSerializer.Serialize(after.OwnedItems.OrderBy(x=>x.Id)));
        Assert.Equal(JsonSerializer.Serialize(baseline.Equipment.OrderBy(x=>x.CharacterId).ThenBy(x=>x.SlotCode)),JsonSerializer.Serialize(after.Equipment.OrderBy(x=>x.CharacterId).ThenBy(x=>x.SlotCode)));
        await using var finalRead=await c.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        await Exec(c,finalRead,"SET TRANSACTION READ ONLY");Assert.Equal(evidence.PlayerFingerprint,(await BalanceAcceptanceEvidence.FingerprintAsync(c,finalRead)).Players);
        await finalRead.CommitAsync(); // Read-only verification, not fixture/catalog mutation.
    }
}
