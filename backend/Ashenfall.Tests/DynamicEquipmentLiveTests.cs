using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Ashenfall.Api.Catalog.Persistence;
using Ashenfall.Api.Catalog.Services;
using Ashenfall.Api.Characters;
using Ashenfall.Characters;
using Ashenfall.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;

namespace Ashenfall.Tests;

public sealed class DynamicEquipmentFactAttribute : FactAttribute
{
    public DynamicEquipmentFactAttribute() { if(Environment.GetEnvironmentVariable("ASHENFALL_09D3B3_LIVE")!="1") Skip="Explicit B.3 live authorization, verified private backup and exact fixture cleanup required."; }
}
public sealed record EquipmentAcceptanceFixture(Guid AccountId,Guid CharacterId,string Subject,Guid Sword,Guid Axe,Guid Shield);

/// <summary>Opt-in acceptance only. Never seed during API startup. No catalog mutations.</summary>
[Collection("V2Publication")]
public sealed class DynamicEquipmentLiveTests(Xunit.Abstractions.ITestOutputHelper output)
{
    public const string AppConnection="Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username=ashenfall_app;Pooling=false;Timeout=5;Command Timeout=20;Application Name=09d3b3_acceptance";
    const string AdminConnection="Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username=postgres;Pooling=false;Timeout=5;Command Timeout=20;Application Name=09d3b3_acceptance_admin";
    public static CharacterDbContext Context(params IInterceptor[] interceptors)=>new(new DbContextOptionsBuilder<CharacterDbContext>().UseNpgsql(AppConnection).AddInterceptors(interceptors).Options);
    static CatalogDbContext Catalog()=>new(new DbContextOptionsBuilder<CatalogDbContext>().UseNpgsql(AppConnection).Options);
    public static async Task Guard()
    {
        if(Environment.GetEnvironmentVariable("ASHENFALL_09D3B3_LIVE")!="1") throw new InvalidOperationException("Explicit live opt-in required.");
        string path=Environment.GetEnvironmentVariable("ASHENFALL_ACCEPTANCE_DIRECTORY")??throw new InvalidOperationException("Private evidence directory required.");
        using var manifest=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(path,"backup-verified.json")));
        var root=manifest.RootElement;string backup=root.GetProperty("path").GetString()!;
        Assert.Equal("ashenfall_09b3_test",root.GetProperty("database").GetString());
        Assert.True(root.GetProperty("listingVerified").GetBoolean() && root.GetProperty("decodeVerified").GetBoolean());
        Assert.Equal(root.GetProperty("sha256").GetString(),Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(backup))));
        await using var c=new NpgsqlConnection(AdminConnection);await c.OpenAsync();
        await using var q=new NpgsqlCommand("SELECT current_database()='ashenfall_09b3_test' AND current_user='postgres' AND inet_server_port()=5432 AND inet_server_addr() IN ('127.0.0.1'::inet,'::1'::inet) AND (SELECT system_identifier::text FROM pg_control_system())='7708337984335018212'",c);
        Assert.True((bool)(await q.ExecuteScalarAsync())!);
    }
    public static async Task<EquipmentAcceptanceFixture> CreateFixture()
    {
        await Guard();await using var db=Context();await using var catalog=Catalog();var service=new CharacterService(db,catalog);
        EffectiveCharacterCatalog view;
        await using(var read=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead))
        { await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY");view=await ActiveCatalogReader.LoadAsync(db,default);await read.CommitAsync(); }
        string subject="09d3b3-"+Guid.NewGuid().ToString("N");
        var account=await service.GetOrCreateAccountAsync("local_development",subject,default);
        var character=await service.CreateAsync(account.Id,view.Active.Classes.Single(x=>x.Code=="dwarf_warrior").Id,"B3 Test Dwarf",default);
        var ledger=new EquipmentAcceptanceFixture(account.Id,character.Id,subject,Guid.Empty,Guid.Empty,Guid.Empty);
        string ledgerPath=Path.Combine(Environment.GetEnvironmentVariable("ASHENFALL_ACCEPTANCE_DIRECTORY")!,subject+"-ledger.json");
        await File.WriteAllTextAsync(ledgerPath,JsonSerializer.Serialize(ledger));
        try
        {
            await service.SaveAsync(account.Id,1,100,0,0,0,default);
            var sword=await service.GrantItemAsync(character.Id,view.Active.Items.Single(x=>x.Code=="guardian_sword").Id,1,default);
            ledger=ledger with { Sword=sword.Id };await File.WriteAllTextAsync(ledgerPath,JsonSerializer.Serialize(ledger));
            var axe=await service.GrantItemAsync(character.Id,view.Active.Items.Single(x=>x.Code=="training_battle_axe").Id,1,default);
            ledger=ledger with { Axe=axe.Id };await File.WriteAllTextAsync(ledgerPath,JsonSerializer.Serialize(ledger));
            var shield=await service.GrantItemAsync(character.Id,view.Active.Items.Single(x=>x.Category=="armor" && x.EquipSlot=="off_hand").Id,1,default);
            ledger=ledger with { Sword=sword.Id,Axe=axe.Id,Shield=shield.Id };
            await File.WriteAllTextAsync(ledgerPath,JsonSerializer.Serialize(ledger));return ledger;
        }
        catch { await Cleanup(ledger);throw; }
    }
    public static async Task Cleanup(EquipmentAcceptanceFixture f)
    {
        await Guard();Assert.StartsWith("09d3b3-",f.Subject);Assert.NotEqual(Guid.Parse("d9a62a3c-4996-4276-8ab8-2c4d6f2ec988"),f.CharacterId);
        await using var c=new NpgsqlConnection(AdminConnection);await c.OpenAsync();await using var tx=await c.BeginTransactionAsync();
        await using(var verify=new NpgsqlCommand("SELECT count(*) FROM accounts a JOIN player_characters p ON p.account_id=a.id WHERE a.id=@a AND a.identity_provider='local_development' AND a.provider_subject=@s AND p.id=@c",c,tx))
        { verify.Parameters.AddWithValue("a",f.AccountId);verify.Parameters.AddWithValue("s",f.Subject);verify.Parameters.AddWithValue("c",f.CharacterId);Assert.Equal(1L,await verify.ExecuteScalarAsync()); }
        var expectedItems=new[]{f.Sword,f.Axe,f.Shield}.Where(x=>x!=Guid.Empty).OrderBy(x=>x).ToArray();
        await using(var verify=new NpgsqlCommand("SELECT id FROM owned_items WHERE character_id=@c ORDER BY id",c,tx))
        {
            verify.Parameters.AddWithValue("c",f.CharacterId);var actual=new List<Guid>();await using var rows=await verify.ExecuteReaderAsync();while(await rows.ReadAsync())actual.Add(rows.GetGuid(0));
            Assert.Equal(expectedItems,actual.OrderBy(x=>x));
        }
        await using(var ledger=new NpgsqlCommand("SELECT coalesce(jsonb_agg(operation_id),'[]'::jsonb)::text FROM equipment_operation_receipts WHERE character_id=@c",c,tx))
        { ledger.Parameters.AddWithValue("c",f.CharacterId);await File.WriteAllTextAsync(Path.Combine(Environment.GetEnvironmentVariable("ASHENFALL_ACCEPTANCE_DIRECTORY")!,f.Subject+"-cleaned-receipts.json"),(string)(await ledger.ExecuteScalarAsync())!); }
        foreach(string sql in new[]{"DELETE FROM equipment_operation_receipts WHERE character_id=@c","DELETE FROM character_equipment WHERE character_id=@c","DELETE FROM owned_items WHERE character_id=@c","DELETE FROM player_characters WHERE id=@c AND account_id=@a","DELETE FROM accounts WHERE id=@a AND provider_subject=@s"})
        {
            await using var q=new NpgsqlCommand(sql,c,tx);q.Parameters.AddWithValue("c",f.CharacterId);q.Parameters.AddWithValue("a",f.AccountId);q.Parameters.AddWithValue("s",f.Subject);int changed=await q.ExecuteNonQueryAsync();
            if(sql.StartsWith("DELETE FROM player_characters") || sql.StartsWith("DELETE FROM accounts")) Assert.Equal(1,changed);
            if(sql.StartsWith("DELETE FROM owned_items")) Assert.Equal(expectedItems.Length,changed);
        }
        await tx.CommitAsync();
    }
    public static async Task<SessionBootstrap> Read(EquipmentAcceptanceFixture f)
    { await using var db=Context();return (await new CharacterSessionBootstrapReader(db).ReadAsync("local_development",f.Subject,default))!; }
    static async Task<SessionBootstrap> ReadManual()
    { await using var db=Context();return (await new CharacterSessionBootstrapReader(db).ReadAsync("local_development","manual-09c2b1-d9a62a3c-4996-4276-8ab8-2c4d6f2ec988",default))!; }
    public static EquipmentSetRequest Request(SessionBootstrap b,params SessionEquipment[] set)=>new(1,1,Guid.NewGuid(),b.Character.Revision,b.Catalog.ReleaseId,b.Catalog.Hash,Array.AsReadOnly(set));
    public static async Task<EquipmentSetOutcome> Apply(EquipmentAcceptanceFixture f,EquipmentSetRequest r,params IInterceptor[] interceptors)
    { await using var db=Context(interceptors);return await new EquipmentSetService(db).ApplyAsync("local_development",f.Subject,r); }
    sealed class FailReceipt : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData e,InterceptionResult<int> result,CancellationToken ct=default)
        { if(e.Context!.ChangeTracker.Entries<EquipmentReceiptRow>().Any(x=>x.State==EntityState.Added)) throw new InvalidOperationException("Injected receipt failure");return ValueTask.FromResult(result); }
    }
    sealed class PauseReader : DbCommandInterceptor
    {
        int reads;
        string? snapshot;
        public TaskCompletionSource Paused { get; }=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume { get; }=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData data,InterceptionResult<DbDataReader> result,CancellationToken ct=default)
        {
            await using(var query=command.Connection!.CreateCommand())
            {
                query.Transaction=command.Transaction;query.CommandText="SELECT current_setting('transaction_isolation'),current_setting('transaction_read_only'),txid_current_snapshot()::text";
                await using var row=await query.ExecuteReaderAsync(ct);Assert.True(await row.ReadAsync(ct));
                Assert.Equal("repeatable read",row.GetString(0));Assert.Equal("on",row.GetString(1));
                snapshot??=row.GetString(2);Assert.Equal(snapshot,row.GetString(2));
            }
            if(Interlocked.Increment(ref reads)==2) { Paused.TrySetResult();await Resume.Task.WaitAsync(ct); }return result;
        }
    }
    [DynamicEquipmentFact]
    public async Task RealReceiptsAtomicHandsReplayConcurrencyRollbackAndReadIsolation()
    {
        await Guard();var manual=await ReadManual();
        Assert.Equal(31,manual.Character.Revision);Assert.Equal(100,manual.Character.Values.Experience);
        Assert.Equal(121,manual.EffectiveStats.MaxHealth);Assert.Equal(30,manual.Combat.MinDamage);
        var f=await CreateFixture();
        try
        {
            var original=await Read(f);var sword=Request(original,new SessionEquipment("main_hand",f.Sword),new SessionEquipment("off_hand",f.Shield));
            var first=await Apply(f,sword);Assert.Equal(original.Character.Revision+1,first.Revision);Assert.True(first.Changed);
            var b=await Read(f);Assert.Equal(121,b.EffectiveStats.MaxHealth);Assert.Equal(30,b.Combat.MinDamage);
            var axe=Request(b,new SessionEquipment("main_hand",f.Axe));var results=await Task.WhenAll(Apply(f,axe),Apply(f,axe));
            Assert.Equal(JsonSerializer.Serialize(results[0]),JsonSerializer.Serialize(results[1]));Assert.True(results[0].Changed);
            var after=await Read(f);Assert.Single(after.Equipment);Assert.Equal(f.Axe,after.Equipment[0].OwnedItemId);Assert.Equal(105,after.EffectiveStats.MaxHealth);
            // Replay the lost sword response after revision advancement: old receipt wins, no new mutation.
            Assert.Equal(JsonSerializer.Serialize(first),JsonSerializer.Serialize(await Apply(f,sword)));
            Assert.Equal(after.Character.Revision,(await Read(f)).Character.Revision);
            var different=await Assert.ThrowsAsync<EquipmentSetConflictException>(()=>Apply(f,axe with { Equipment=[] }));Assert.Equal("operation_payload_conflict",different.Code);
            var stale=await Assert.ThrowsAsync<EquipmentSetConflictException>(()=>Apply(f,sword with { OperationId=Guid.NewGuid() }));Assert.Equal("revision_conflict",stale.Code);
            var catalog=await Assert.ThrowsAsync<EquipmentSetConflictException>(()=>Apply(f,Request(after) with { CatalogHash=new('a',64) }));Assert.Equal("catalog_conflict",catalog.Code);
            await Assert.ThrowsAnyAsync<Exception>(()=>Apply(f,Request(after,new SessionEquipment("main_hand",f.Axe),new SessionEquipment("off_hand",f.Shield))));
            await Assert.ThrowsAnyAsync<Exception>(()=>Apply(f,Request(after,new SessionEquipment("main_hand",Guid.Parse("7e68a246-066b-426d-bac3-9e49ce67c647")))));
            var noop=await Apply(f,Request(after,after.Equipment.ToArray()));Assert.False(noop.Changed);Assert.Equal(after.Character.Revision,noop.Revision);
            var failure=Request(after,new SessionEquipment("main_hand",f.Sword));
            await Assert.ThrowsAsync<InvalidOperationException>(()=>Apply(f,failure,new FailReceipt()));
            var rolled=await Read(f);Assert.Equal(after.Character.Revision,rolled.Character.Revision);Assert.Equal(after.Equipment,rolled.Equipment);
            await using(var db=Context()) Assert.False(await db.EquipmentReceipts.AnyAsync(x=>x.CharacterId==f.CharacterId && x.OperationId==failure.OperationId));
            var pause=new PauseReader();await using(var reader=Context(pause))
            {
                var read=new CharacterSessionBootstrapReader(reader).ReadAsync("local_development",f.Subject,default);
                await pause.Paused.Task.WaitAsync(TimeSpan.FromSeconds(5));
                await Apply(f,Request(after,new SessionEquipment("main_hand",f.Sword)));pause.Resume.SetResult();
                var old=(await read)!;Assert.Equal(after.Character.Revision,old.Character.Revision);Assert.Equal(after.Equipment,old.Equipment);
            }
            b=await Read(f);Assert.Equal(121,b.EffectiveStats.MaxHealth);
            await using(var lockConnection=new NpgsqlConnection(AdminConnection))
            {
                await lockConnection.OpenAsync();await using var tx=await lockConnection.BeginTransactionAsync();
                await using var q=new NpgsqlCommand($"SELECT pg_advisory_xact_lock({CatalogPublicationSynchronization.Namespace},{CatalogPublicationSynchronization.Resource})",lockConnection,tx);await q.ExecuteNonQueryAsync();
                var command=Apply(f,Request(b));await Task.Delay(200);Assert.False(command.IsCompleted);await tx.RollbackAsync();await command;
            }
            var end=await Read(f);Assert.Equal(original.Items,end.Items);Assert.Equal(original.Character.Values,end.Character.Values);Assert.Equal(original.Character.HistoricalClassId,end.Character.HistoricalClassId);
            output.WriteLine("PASS: atomic hands; durable replay after revision advance; concurrent duplicates; different payload rejection; stale revision/catalog; invalid hands; no-op; injected failure rollback; repeatable-read concurrent writer; publication lock serialization; owned identities/XP preserved.");
        }
        finally { await Cleanup(f); }
        var preserved=await ReadManual();Assert.Equal(JsonSerializer.Serialize(manual),JsonSerializer.Serialize(preserved));
        await File.WriteAllTextAsync(Path.Combine(Environment.GetEnvironmentVariable("ASHENFALL_ACCEPTANCE_DIRECTORY")!,"manual-preservation-bootstrap.json"),JsonSerializer.Serialize(preserved));
        output.WriteLine("PASS: manual bootstrap unchanged, revision 31 / XP 100 / HP 121 / damage 30, sword and shield preserved.");
    }
}
