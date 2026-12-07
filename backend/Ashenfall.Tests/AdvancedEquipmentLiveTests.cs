using System.Data;
using System.Security.Cryptography;
using System.Text;
using Ashenfall.Api.Advanced;
using Ashenfall.Api.Characters;
using Ashenfall.Domain;
using Ashenfall.CatalogPublisher;
using Ashenfall.CatalogPublisher.Balance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Xunit;

namespace Ashenfall.Tests;

public sealed class AdvancedLiveFactAttribute:FactAttribute
{
    public AdvancedLiveFactAttribute(string phase){if(!AdvancedLiveGate.Enabled(phase))Skip="09D.4.1 PREPARED ONLY: explicit rollback-only authorization, phase and verified private evidence required.";}
}
public sealed class AdvancedLiveTheoryAttribute:TheoryAttribute
{
    public AdvancedLiveTheoryAttribute(string phase){if(!AdvancedLiveGate.Enabled(phase))Skip="09D.4.1 PREPARED ONLY: explicit rollback-only authorization, phase and verified private evidence required.";}
}
internal static class AdvancedLiveGate
{
    public static bool Enabled(string phase)=>Environment.GetEnvironmentVariable("ASHENFALL_09D4_LIVE")=="1"&&Environment.GetEnvironmentVariable("ASHENFALL_09D4_AUTHORIZATION")=="rollback-only"&&Environment.GetEnvironmentVariable("ASHENFALL_09D4_PHASE")==phase;
}
[CollectionDefinition("AdvancedEquipmentLive",DisableParallelization=true)] public sealed class AdvancedEquipmentLiveCollection { }

/// <summary>Future tests only. No constructor opens a connection. Every mutation below uses an outer rollback.
/// Fixture policies/characters must already be separately authorized/provisioned; these tests never seed persistent data.</summary>
[Collection("AdvancedEquipmentLive")]
public sealed class AdvancedEquipmentLiveTests(Xunit.Abstractions.ITestOutputHelper output)
{
    public sealed record Fixture(Guid CharacterId,string Subject,Guid RunId,string SpawnKey,Guid HostId,Guid LooseGemId,Guid SocketedGemId,Guid DropId);
    public sealed record Evidence(int SchemaVersion,string Database,string Cluster,string BackupPath,string BackupHash,string BaselineHash,Guid PolicyId,string PolicyHash,Fixture Defeat,Fixture Pickup);
    static readonly Guid Owner=Guid.Parse("d9a62a3c-4996-4276-8ab8-2c4d6f2ec988");
    static readonly string[] Tables=["accounts","player_characters","owned_items","character_equipment","catalog_releases","character_classes","enemy_definitions","item_definitions","class_level_rules","item_stat_modifiers","catalog_v2_manifest","catalog_class_successors","catalog_item_successors","catalog_combat_rules","item_combat_timing","physical_combat_schema_review","equipment_operation_receipts","__EFMigrationsHistory","advanced_gameplay_policies","advanced_item_instances","advanced_item_sockets","advanced_encounter_runs","advanced_ground_drops","advanced_operation_receipts"];
    static void Private(string path){if(!Path.IsPathFullyQualified(path)||!File.Exists(path))throw new InvalidOperationException("Private existing evidence/backup file required.");var repo=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));if(Path.GetFullPath(path).StartsWith(repo,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Evidence/backup must be outside repository.");}
    static bool Hash(string s)=>s.Length==64&&s.All(c=>char.IsAsciiHexDigit(c));
    static Evidence Authorization(string phase){
        if(!AdvancedLiveGate.Enabled(phase))throw new InvalidOperationException("No advanced live authorization.");
        var path=Environment.GetEnvironmentVariable("ASHENFALL_09D4_EVIDENCE")??throw new InvalidOperationException("Private evidence required.");Private(path);
        var e=AdvancedCodec.Read<Evidence>(File.ReadAllText(path));Private(e.BackupPath);
        using var backup=File.OpenRead(e.BackupPath);var magic=new byte[5];backup.ReadExactly(magic);if(Encoding.ASCII.GetString(magic)!="PGDMP")throw new InvalidOperationException("Custom-format backup required.");backup.Position=0;
        if(!Hash(e.BackupHash)||Convert.ToHexString(SHA256.HashData(backup)).ToLowerInvariant()!=e.BackupHash||!Hash(e.BaselineHash)||e.SchemaVersion!=1||e.Database!="ashenfall_09b3_test"||e.Cluster!="7708337984335018212")throw new InvalidOperationException("Evidence/backup differs.");
        if(phase=="installed"){
            if(e.Defeat.CharacterId==e.Pickup.CharacterId||e.PolicyId==Guid.Empty||!Hash(e.PolicyHash))throw new InvalidOperationException("Distinct fixture characters and policy evidence required.");
            foreach(var f in new[]{e.Defeat,e.Pickup})if(f.CharacterId==Guid.Empty||f.CharacterId==Owner||!f.Subject.StartsWith("acceptance-09d4-",StringComparison.Ordinal)||f.RunId==Guid.Empty)throw new InvalidOperationException("Dedicated non-owner fixture ledger required.");
        }
        return e;
    }
    static async Task<NpgsqlConnection> Open(string role="postgres"){
        // Use the existing localhost pgpass identity; verify DNS before authentication and server identity afterward.
        var addresses=await System.Net.Dns.GetHostAddressesAsync("localhost");
        if(addresses.Length==0||addresses.Any(a=>!System.Net.IPAddress.IsLoopback(a)))throw new InvalidOperationException("Local authentication endpoint is not loopback.");
        var c=new NpgsqlConnection(new NpgsqlConnectionStringBuilder{Host="localhost",Port=5432,Database="ashenfall_09b3_test",Username=role,Pooling=false,Timeout=3,ApplicationName="acceptance-09d4-rollback"}.ConnectionString);await c.OpenAsync();
        try{await using var q=new NpgsqlCommand("SELECT current_database()='ashenfall_09b3_test' AND current_user=@role AND session_user=@role AND inet_server_addr() IN ('127.0.0.1'::inet,'::1'::inet) AND inet_server_port()=5432 AND current_setting('server_version_num')::integer BETWEEN 180000 AND 189999 AND (SELECT system_identifier::text FROM pg_control_system())='7708337984335018212'",c);q.Parameters.AddWithValue("role",role);Assert.True(await q.ExecuteScalarAsync() is true);return c;}catch{await c.DisposeAsync();throw;}
    }
    static async Task Exec(NpgsqlConnection c,NpgsqlTransaction t,string sql,params (string Name,object Value)[] parameters){await using var q=new NpgsqlCommand(sql,c,t){CommandTimeout=10};foreach(var p in parameters)q.Parameters.AddWithValue(p.Name,p.Value);await q.ExecuteNonQueryAsync();}
    static async Task<string> Fingerprint(){
        await using var c=await Open();await using var t=await c.BeginTransactionAsync(IsolationLevel.RepeatableRead);await Exec(c,t,"SET TRANSACTION READ ONLY");using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Add(string s)=>hash.AppendData(Encoding.UTF8.GetBytes(s+"\n"));
        foreach(var table in Tables){await using var exists=new NpgsqlCommand("SELECT to_regclass(@name) IS NOT NULL",c,t);exists.Parameters.AddWithValue("name","public.\""+table+"\"");Add(table);if(await exists.ExecuteScalarAsync() is not true){Add("absent");continue;}
            // Fixed whitelist above, never an externally interpolated SQL identifier. Do not log plaintext rows.
            await using var q=new NpgsqlCommand("SELECT to_jsonb(t)::text FROM public.\""+table+"\" t ORDER BY to_jsonb(t)::text",c,t);await using var rows=await q.ExecuteReaderAsync();while(await rows.ReadAsync())Add(rows.GetString(0));}
        await using(var q=new NpgsqlCommand("SELECT pg_get_triggerdef(t.oid),t.tgenabled::text,pg_get_functiondef(t.tgfoid) FROM pg_trigger t JOIN pg_class c ON c.oid=t.tgrelid JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND NOT t.tgisinternal ORDER BY c.relname,t.tgname",c,t))await using(var r=await q.ExecuteReaderAsync()){while(await r.ReadAsync())for(int i=0;i<3;i++)Add(r.GetString(i));}
        await using(var q=new NpgsqlCommand("SELECT c.relname,coalesce(c.relacl::text,''),pg_get_userbyid(c.relowner),pg_get_constraintdef(k.oid) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace LEFT JOIN pg_constraint k ON k.conrelid=c.oid WHERE n.nspname='public' AND c.relkind='r' ORDER BY c.relname,k.conname",c,t))await using(var r=await q.ExecuteReaderAsync()){while(await r.ReadAsync())for(int i=0;i<4;i++)Add(r.IsDBNull(i)?"null":r.GetString(i));}
        await t.CommitAsync();return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }
    static async Task VerifyFixtureOwnership(Evidence e){
        await using var c=await Open();await using var t=await c.BeginTransactionAsync(IsolationLevel.RepeatableRead);await Exec(c,t,"SET TRANSACTION READ ONLY");
        foreach(var f in new[]{e.Defeat,e.Pickup}){
            await using var q=new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM public.player_characters p JOIN public.accounts a ON a.id=p.account_id WHERE p.id=@id AND p.deleted_at IS NULL AND a.identity_provider='local_development' AND a.provider_subject=@subject) AND EXISTS(SELECT 1 FROM public.advanced_encounter_runs WHERE id=@run AND character_id=@id)",c,t);q.Parameters.AddWithValue("id",f.CharacterId);q.Parameters.AddWithValue("subject",f.Subject);q.Parameters.AddWithValue("run",f.RunId);Assert.True(await q.ExecuteScalarAsync() is true);
            foreach(var id in new[]{f.HostId,f.LooseGemId,f.SocketedGemId}.Where(i=>i!=Guid.Empty)){
                await using var item=new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM public.owned_items WHERE id=@item AND character_id=@owner)",c,t);item.Parameters.AddWithValue("item",id);item.Parameters.AddWithValue("owner",f.CharacterId);Assert.True(await item.ExecuteScalarAsync() is true);
            }
        }
        await using(var db=Context(c,e)){
            await db.Database.UseTransactionAsync(t);var view=await Ashenfall.Api.Characters.ActiveCatalogReader.LoadAsync(db,default);Assert.True(view.IsV3);
            var stored=await db.Set<AdvancedPolicyRow>().AsNoTracking().SingleAsync(p=>p.Id==e.PolicyId&&p.Published);
            var policy=AdvancedCodec.Read<AdvancedGameplayPolicy>(stored.Snapshot);Assert.Equal(e.PolicyHash,AdvancedCodec.Hash(policy));Assert.Equal(stored.Hash,e.PolicyHash);
            if(policy.CatalogHash!=view.Hash){
                await using var find=new NpgsqlCommand("SELECT release_id FROM catalog_v2_manifest WHERE content_sha256=@hash",c,t);find.Parameters.AddWithValue("hash",policy.CatalogHash);
                var historical=await ActiveCatalogReader.LoadHistoricalAsync(db,(Guid)(await find.ExecuteScalarAsync())!,default);
                Assert.Equal(policy.CatalogHash,historical.Hash);
                AdvancedGameplay.ValidateCatalog(policy,historical.Hash,AdvancedPersistence.Catalog(historical),historical.Active.Enemies.Select(n=>n.Code));
                foreach(var generator in policy.Generators)view.ResolveItem(generator.DefinitionId);
                AdvancedGameplay.ValidateCatalog(policy,view.Hash,AdvancedPersistence.Catalog(view) with{CompatiblePolicyHash=stored.Hash},view.Active.Enemies.Select(n=>n.Code));
            }else AdvancedGameplay.ValidateCatalog(policy,view.Hash,AdvancedPersistence.Catalog(view),view.Active.Enemies.Select(n=>n.Code));Assert.All(policy.Rewards,r=>{Assert.Equal(25,r.CharacterExperience);Assert.Equal(10000,r.DropBasisPoints);});
            var f=e.Pickup;var host=AdvancedCodec.Read<ItemInstanceState>((await db.Set<AdvancedItemRow>().AsNoTracking().SingleAsync(i=>i.ItemId==f.HostId&&i.CharacterId==f.CharacterId)).Snapshot);Assert.True(host.Generated?.SocketCount>=2);Assert.False(await db.Equipment.AnyAsync(s=>s.OwnedItemId==f.HostId));
            Assert.True(await db.Set<AdvancedSocketRow>().AnyAsync(s=>s.ItemId==f.HostId&&s.SocketIndex==1&&s.GemId==f.SocketedGemId));Assert.False(await db.Set<AdvancedSocketRow>().AnyAsync(s=>s.ItemId==f.HostId&&s.SocketIndex==0||s.GemId==f.LooseGemId));
            Assert.True(await db.Set<AdvancedDropRow>().AnyAsync(d=>d.Id==f.DropId&&d.CharacterId==f.CharacterId&&d.RunId==f.RunId&&!d.Claimed));
        }
        await t.CommitAsync();
    }
    static async Task Preserve(string phase,Func<Evidence,Task> test){var e=Authorization(phase);Assert.Equal(e.BaselineHash,await Fingerprint());if(phase=="installed")await VerifyFixtureOwnership(e);try{await test(e);}finally{Assert.Equal(e.BaselineHash,await Fingerprint());}}
    static IConfiguration Config(Evidence e)=>new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ASHENFALL_ADVANCED_ITEMS_ENABLED","1"},{"ASHENFALL_REWARDS_ENABLED","1"},{"ASHENFALL_ADVANCED_POLICY_ID",e.PolicyId.ToString()}}).Build();
    static CharacterDbContext Context(NpgsqlConnection c,Evidence e,params IInterceptor[] interceptors)=>new(new DbContextOptionsBuilder<CharacterDbContext>().UseNpgsql(c).AddInterceptors(interceptors).Options,Config(e));
    static async Task<AdvancedCommand> Request(NpgsqlConnection c,Evidence e,Fixture f,string kind){
        await using var db=Context(c,e);var state=await new AdvancedGameplayService(db,Config(e)).ReadAsync("local_development",f.Subject,default);Assert.Equal(f.CharacterId,state.CharacterId);Assert.Equal(e.PolicyHash,AdvancedCodec.Hash(state.Policy));
        Assert.Equal(f.RunId,Assert.Single(state.Runs,r=>r.Current).Id);var b=state.Bootstrap;
        Guid item=kind=="pickup"?f.DropId:f.HostId,gem=kind=="extract"?f.SocketedGemId:f.LooseGemId;
        int socket=kind=="extract"?1:0;var position=kind=="pickup"?state.Drops.Single(d=>d.Id==f.DropId).Position:new WorldPoint(0,0,-5);
        return new(1,Guid.NewGuid(),kind,b.Character.Revision,b.Items.SingleOrDefault(i=>i.OwnedItemId==item)?.ItemRevision??0,b.Items.SingleOrDefault(i=>i.OwnedItemId==gem)?.ItemRevision??0,b.Catalog.Hash,f.RunId,f.SpawnKey,item,gem,socket,null,position,b.Equipment);
    }
    static string Script(string suffix)=>string.Join('\n',File.ReadAllLines(Path.Combine(AppContext.BaseDirectory,"MigrationReview","AdvancedEquipment09D4.Test"+suffix+".sql")).Where(l=>!l.StartsWith('\\')&&l!="BEGIN;"&&l!="COMMIT;"));

    [AdvancedLiveFact("read-only")] public async Task ReadOnlyBaselineCandidateForOwnerReview(){Authorization("read-only");output.WriteLine("09D4 baseline candidate SHA-256: "+await Fingerprint());}

    [AdvancedLiveFact("migration")] public async Task ForwardFailureAndEmptyRollbackPreserveExactBaseline()=>await Preserve("migration",async _=>{
        await using var c=await Open();await using var t=await c.BeginTransactionAsync();try{
            await t.SaveAsync("forward");await Assert.ThrowsAsync<PostgresException>(()=>Exec(c,t,Script("")+"\nSELECT 1/0;"));await t.RollbackAsync("forward");
            await Exec(c,t,Script(""));await Exec(c,t,Script(".Rollback"));await Exec(c,t,Script(""));
            await using var grants=new NpgsqlCommand("SELECT has_table_privilege('ashenfall_app','public.advanced_gameplay_policies','SELECT') AND NOT has_table_privilege('ashenfall_app','public.advanced_gameplay_policies','INSERT,UPDATE,DELETE,TRUNCATE')",c,t);Assert.True(await grants.ExecuteScalarAsync() is true);
        }finally{await t.RollbackAsync();}});

    [AdvancedLiveTheory("installed")]
    [InlineData("generation-missing")][InlineData("generation-null")][InlineData("generation-empty")][InlineData("generation-zero")][InlineData("generation-malformed")][InlineData("generation-duplicate")]
    [InlineData("claim-no-owner")][InlineData("hash-mismatch")][InlineData("claim-wrong-definition")][InlineData("revision-drift")][InlineData("metadata-revision-drift")][InlineData("metadata-unversioned-name")][InlineData("quantity")][InlineData("metadata-delete")][InlineData("metadata-downgrade")]
    [InlineData("policy-immutable")][InlineData("run-hash")][InlineData("draft-policy")][InlineData("socket-index")][InlineData("socket-cross-owner")][InlineData("occupied-host-delete")][InlineData("gem-equip")][InlineData("gem-double-socket")]
    public async Task DatabaseGuardMatrixRejectsInvalidFinalState(string scenario)=>await Preserve("installed",async e=>{
        await using var c=await Open();await using var t=await c.BeginTransactionAsync();try{
            var f=e.Pickup;await using var get=new NpgsqlCommand("SELECT snapshot_json::text,generation_sha256 FROM public.advanced_ground_drops WHERE id=@id AND character_id=@owner AND NOT claimed",c,t);get.Parameters.AddWithValue("id",f.DropId);get.Parameters.AddWithValue("owner",f.CharacterId);
            string json,hash;await using(var r=await get.ExecuteReaderAsync()){Assert.True(await r.ReadAsync());json=r.GetString(0);hash=r.GetString(1);}var d=AdvancedCodec.Read<GroundLootState>(json);var instance=new ItemInstanceState(d.Item.GenerationId,d.Item,0,null,1);
            await t.SaveAsync("invalid");
            var error=await Assert.ThrowsAsync<PostgresException>(async()=>{
                if(scenario.StartsWith("generation-")){
                    string expression=scenario switch{"generation-duplicate"=>"@j::jsonb","generation-missing"=>"@j::jsonb #- '{item,generationId}'","generation-null"=>"jsonb_set(@j::jsonb,'{item,generationId}','null')","generation-zero"=>"jsonb_set(@j::jsonb,'{item,generationId}','\"00000000-0000-0000-0000-000000000000\"')","generation-empty"=>"jsonb_set(@j::jsonb,'{item,generationId}','\"\"')",_=>"jsonb_set(@j::jsonb,'{item,generationId}','\"invalid\"')"};
                    var copy=d with{Id=Guid.NewGuid(),SpawnKey="invalid-probe"};await Exec(c,t,"INSERT INTO public.advanced_ground_drops(id,character_id,run_id,spawn_key,generation_sha256,snapshot_json) VALUES(@id,@owner,@run,'invalid-probe',@hash,"+expression+")",("id",copy.Id),("owner",f.CharacterId),("run",f.RunId),("hash",hash),("j",AdvancedCodec.Write(copy)));
                }else if(scenario is "hash-mismatch" or "claim-wrong-definition"){
                    var definitionId=d.Item.DefinitionId;
                    if(scenario=="claim-wrong-definition"){await using var wrong=new NpgsqlCommand("SELECT i.id FROM public.item_definitions i JOIN public.catalog_releases r ON r.id=i.catalog_release_id WHERE r.status='published' AND NOT i.stackable AND i.max_stack=1 AND i.code<>@code ORDER BY i.id LIMIT 1",c,t);wrong.Parameters.AddWithValue("code",d.Item.DefinitionCode);definitionId=(Guid)(await wrong.ExecuteScalarAsync()??throw new InvalidOperationException("Incompatible acceptance definition missing."));}
                    await Exec(c,t,"INSERT INTO public.owned_items(id,character_id,item_definition_id,quantity,row_revision) VALUES(@id,@owner,@definition,1,1)",("id",instance.OwnedItemId),("owner",f.CharacterId),("definition",definitionId));
                    string instanceHash=scenario=="claim-wrong-definition"?hash:hash==new string('b',64)?new string('c',64):new string('b',64);
                    await Exec(c,t,"INSERT INTO public.advanced_item_instances(item_id,character_id,snapshot_json,generation_sha256) VALUES(@id,@owner,@j::jsonb,@hash)",("id",instance.OwnedItemId),("owner",f.CharacterId),("j",AdvancedCodec.Write(instance)),("hash",instanceHash));
                    await Exec(c,t,"UPDATE public.advanced_ground_drops SET claimed=true,snapshot_json=jsonb_set(snapshot_json,'{claimed}','true') WHERE id=@id",("id",f.DropId));
                }else if(scenario=="claim-no-owner")await Exec(c,t,"UPDATE public.advanced_ground_drops SET claimed=true,snapshot_json=jsonb_set(snapshot_json,'{claimed}','true') WHERE id=@id",("id",f.DropId));
                else if(scenario=="revision-drift")await Exec(c,t,"UPDATE public.owned_items SET row_revision=row_revision+1 WHERE id=@id",("id",f.HostId));
                else if(scenario=="metadata-revision-drift")await Exec(c,t,"UPDATE public.advanced_item_instances SET snapshot_json=jsonb_set(snapshot_json,'{revision}',to_jsonb((snapshot_json->>'revision')::bigint+1)) WHERE item_id=@id",("id",f.HostId));
                else if(scenario=="metadata-unversioned-name")await Exec(c,t,"UPDATE public.advanced_item_instances SET snapshot_json=jsonb_set(snapshot_json,'{customName}','\"unversioned-probe\"') WHERE item_id=@id",("id",f.HostId));
                else if(scenario=="quantity")await Exec(c,t,"UPDATE public.owned_items SET quantity=2,row_revision=row_revision+1 WHERE id=@id",("id",f.HostId));
                else if(scenario=="metadata-delete")await Exec(c,t,"DELETE FROM public.advanced_item_instances WHERE item_id=@id",("id",f.HostId));
                else if(scenario=="metadata-downgrade")await Exec(c,t,"UPDATE public.advanced_item_instances SET snapshot_json=jsonb_set(snapshot_json,'{generated}','null'),generation_sha256=null WHERE item_id=@id",("id",f.HostId));
                else if(scenario=="policy-immutable")await Exec(c,t,"UPDATE public.advanced_gameplay_policies SET content_sha256=repeat('0',64) WHERE id=@id",("id",e.PolicyId));
                else if(scenario is "run-hash" or "draft-policy"){
                    Guid policy=e.PolicyId;string policyHash=new string('0',64);
                    if(scenario=="draft-policy"){policy=Guid.NewGuid();await Exec(c,t,"INSERT INTO public.advanced_gameplay_policies SELECT @id,version_key||'-draft',content_sha256,jsonb_set(snapshot_json,'{version}',to_jsonb(version_key||'-draft')),false FROM public.advanced_gameplay_policies WHERE id=@source",("id",policy),("source",e.PolicyId));policyHash=e.PolicyHash;}
                    var run=new EncounterRunState(Guid.NewGuid(),policyHash,false,[new("guardian","fallen_guardian",new(0,0,-5),false,[])]);
                    await Exec(c,t,"INSERT INTO public.advanced_encounter_runs(id,character_id,policy_id,is_current,snapshot_json) VALUES(@id,@owner,@policy,false,@j::jsonb)",("id",run.Id),("owner",f.CharacterId),("policy",policy),("j",AdvancedCodec.Write(run)));
                }else{
                    if(scenario=="socket-cross-owner")await Exec(c,t,"INSERT INTO public.advanced_item_sockets VALUES(@host,@owner,0,@gem)",("host",f.HostId),("owner",e.Defeat.CharacterId),("gem",f.LooseGemId));
                    else if(scenario=="socket-index")await Exec(c,t,"INSERT INTO public.advanced_item_sockets VALUES(@host,@owner,999,@gem)",("host",f.HostId),("owner",f.CharacterId),("gem",f.LooseGemId));
                    else if(scenario=="occupied-host-delete")await Exec(c,t,"DELETE FROM public.owned_items WHERE id=@id",("id",f.HostId));
                    else if(scenario=="gem-equip")await Exec(c,t,"INSERT INTO public.character_equipment(character_id,slot_code,owned_item_id,equipped_at) VALUES(@owner,'off_hand',@gem,now())",("owner",f.CharacterId),("gem",f.SocketedGemId));
                    else await Exec(c,t,"INSERT INTO public.advanced_item_sockets VALUES(@host,@owner,0,@gem)",("host",f.HostId),("owner",f.CharacterId),("gem",f.SocketedGemId));
                }
                await Exec(c,t,"SET CONSTRAINTS ALL IMMEDIATE");
            });
            Assert.Contains(error.SqlState,new[]{"P0001","23514","23505","23503","22P02"});await t.RollbackAsync("invalid");
        }finally{await t.RollbackAsync();}});

    sealed class InjectedFailure:Exception { }
    sealed class FailAfterSave(int at):SaveChangesInterceptor{int count;public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data,int result,CancellationToken ct=default){if(++count==at)throw new InjectedFailure();return ValueTask.FromResult(result);}}
    [AdvancedLiveTheory("installed")][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)]
    public async Task ProductionServiceFailureBetweenSavePhasesRollsBackXpItemsAndReceipts(int phase)=>await Preserve("installed",async e=>{
        await using var c=await Open("ashenfall_app");var request=await Request(c,e,e.Defeat,"defeat");await using var db=Context(c,e,new FailAfterSave(phase));await using var t=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try{await Assert.ThrowsAsync<InjectedFailure>(()=>new AdvancedGameplayService(db,Config(e)).ExecuteInTransactionAsync("local_development",e.Defeat.Subject,request));}finally{await t.RollbackAsync();}});

    [AdvancedLiveTheory("installed")][InlineData("defeat")][InlineData("pickup")][InlineData("insert")][InlineData("extract")]
    public async Task IndependentConnectionsSerializeAndRollbackWithoutPersistentChanges(string kind)=>await Preserve("installed",async e=>{
        var f=kind=="defeat"?e.Defeat:e.Pickup;await using var a=await Open("ashenfall_app");await using var b=await Open("ashenfall_app");var request=await Request(a,e,f,kind);
        await using var da=Context(a,e);await using var db=Context(b,e);await using var ta=await da.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);await using var tb=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(15));bool released=false;
        try{
            var first=await new AdvancedGameplayService(da,Config(e)).ExecuteInTransactionAsync("local_development",f.Subject,request,deadline.Token);
            await da.Database.ExecuteSqlRawAsync("SET CONSTRAINTS ALL IMMEDIATE",deadline.Token);
            var second=new AdvancedGameplayService(db,Config(e)).ExecuteInTransactionAsync("local_development",f.Subject,request,deadline.Token);
            bool blocked=false;await using(var observer=await Open())for(int n=0;n<100&&!second.IsCompleted;n++){
                await using var q=new NpgsqlCommand("SELECT @first=ANY(pg_blocking_pids(@second))",observer);q.Parameters.AddWithValue("first",a.ProcessID);q.Parameters.AddWithValue("second",b.ProcessID);if(await q.ExecuteScalarAsync(deadline.Token) is true){blocked=true;break;}await Task.Delay(20,deadline.Token);}
            Assert.True(blocked);await ta.RollbackAsync();released=true;var next=await second;
            await db.Database.ExecuteSqlRawAsync("SET CONSTRAINTS ALL IMMEDIATE",deadline.Token);
            Assert.Equal(first.CharacterExperienceAwarded,next.CharacterExperienceAwarded);Assert.Equal(first.Revision,next.Revision);
        }finally{if(!released)await ta.RollbackAsync();await tb.RollbackAsync();}});

    [AdvancedLiveFact("installed")] public async Task TrainingRefusesRewardsAndRuntimeCannotPublishPolicies()=>await Preserve("installed",async e=>{
        await using var c=await Open("ashenfall_app");var request=await Request(c,e,e.Defeat,"defeat");
        var config=new ConfigurationBuilder().AddConfiguration(Config(e)).AddInMemoryCollection(new Dictionary<string,string?>{{"ASHENFALL_REWARDS_ENABLED","0"}}).Build();await using var db=new CharacterDbContext(new DbContextOptionsBuilder<CharacterDbContext>().UseNpgsql(c).Options,config);
        await using var tx=await db.Database.BeginTransactionAsync();try{await Assert.ThrowsAsync<AdvancedConflictException>(()=>new AdvancedGameplayService(db,config).ExecuteInTransactionAsync("local_development",e.Defeat.Subject,request));}finally{await tx.RollbackAsync();}
        await using var t=await c.BeginTransactionAsync();try{var ex=await Assert.ThrowsAsync<PostgresException>(()=>Exec(c,t,"UPDATE public.advanced_gameplay_policies SET published=false WHERE id=@id",("id",e.PolicyId)));Assert.Equal("42501",ex.SqlState);}finally{await t.RollbackAsync();}});

    [AdvancedLiveFact("installed")] public async Task PopulatedRollbackRefusesAndPreservesAllRows()=>await Preserve("installed",async _=>{
        await using var c=await Open();await using var t=await c.BeginTransactionAsync();try{await Assert.ThrowsAsync<PostgresException>(()=>Exec(c,t,Script(".Rollback")));}finally{await t.RollbackAsync();}});

    [AdvancedLiveFact("installed")] public async Task ActualRewardReplayAndCharacterItemXpAreAtomic()=>await Preserve("installed",async e=>{
        await using var c=await Open("ashenfall_app");var request=await Request(c,e,e.Defeat,"defeat");await using var db=Context(c,e);var before=await db.Characters.AsNoTracking().SingleAsync(p=>p.Id==e.Defeat.CharacterId);await using var t=await db.Database.BeginTransactionAsync();
        try{var service=new AdvancedGameplayService(db,Config(e));var first=await service.ExecuteInTransactionAsync("local_development",e.Defeat.Subject,request);var replay=await service.ExecuteInTransactionAsync("local_development",e.Defeat.Subject,request);Assert.Equal(AdvancedCodec.Hash(first),AdvancedCodec.Hash(replay));Assert.Equal(25,first.CharacterExperienceAwarded);Assert.NotEmpty(first.EquipmentExperienceRecipients);await db.Database.ExecuteSqlRawAsync("SET CONSTRAINTS ALL IMMEDIATE");var after=await db.Characters.AsNoTracking().SingleAsync(p=>p.Id==before.Id);Assert.Equal(before.Experience+25,after.Experience);Assert.Equal(before.RowRevision+1,after.RowRevision);Assert.Equal(1,await db.Set<AdvancedReceiptRow>().CountAsync(r=>r.CharacterId==before.Id&&r.OperationId==request.OperationId));Assert.All(first.ItemAwards!,a=>Assert.True(a.Awarded>=0));}finally{await t.RollbackAsync();}});

    [AdvancedLiveFact("installed")] public async Task ValidPickupThenLaterRemovalKeepsClaimedHistoryWithoutPermanentOwnershipFk()=>await Preserve("installed",async e=>{
        await using var c=await Open("ashenfall_app");var request=await Request(c,e,e.Pickup,"pickup");await using var db=Context(c,e);await using var t=await db.Database.BeginTransactionAsync();
        try{var result=await new AdvancedGameplayService(db,Config(e)).ExecuteInTransactionAsync("local_development",e.Pickup.Subject,request);await db.Database.ExecuteSqlRawAsync("SET CONSTRAINTS ALL IMMEDIATE");await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM public.owned_items WHERE id={result.ItemId} AND character_id={e.Pickup.CharacterId}");Assert.False(await db.Set<AdvancedItemRow>().AnyAsync(i=>i.ItemId==result.ItemId));Assert.True(await db.Set<AdvancedDropRow>().AnyAsync(d=>d.Id==e.Pickup.DropId&&d.Claimed));await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE public.advanced_ground_drops SET claimed=true WHERE id={e.Pickup.DropId}");}finally{await t.RollbackAsync();}});

    [AdvancedLiveFact("installed")] public async Task PolicyDraftCanonicalVerificationAndPublicationAreRollbackOnly()=>await Preserve("installed",async e=>{
        await using var c=await Open();await using var db=Context(c,e);await using var t=await db.Database.BeginTransactionAsync();try{
            var source=await db.Set<AdvancedPolicyRow>().AsNoTracking().SingleAsync(p=>p.Id==e.PolicyId);var historical=AdvancedCodec.Read<AdvancedGameplayPolicy>(source.Snapshot);Assert.Equal(source.Hash,AdvancedCodec.Hash(historical));var active=await ActiveCatalogReader.LoadAsync(db,default);var policy=historical with{Version="acceptance-"+Guid.NewGuid().ToString("N"),CatalogHash=active.Hash,Generators=historical.Generators.Select(g=>g with{DefinitionId=active.ResolveItem(g.DefinitionId).Id}).ToArray()};var id=Guid.NewGuid();var result=await AdvancedPolicyProvisioner.PublishInTransactionAsync(db,id,AdvancedCodec.Write(policy));Assert.Equal(AdvancedCodec.Hash(policy),result.Hash);Assert.True((await db.Set<AdvancedPolicyRow>().AsNoTracking().SingleAsync(p=>p.Id==id)).Published);Assert.True((await AdvancedPolicyProvisioner.PublishInTransactionAsync(db,id,AdvancedCodec.Write(policy))).NoOp);
        }finally{await t.RollbackAsync();}});

    [AdvancedLiveFact("installed")] public async Task PendingDropMappingsAreValidatedDuringRealTransactionalPublication()=>await Preserve("installed",async e=>{
        await using var c=await Open();await using var t=await c.BeginTransactionAsync(IsolationLevel.ReadCommitted);try{
            await Exec(c,t,"SELECT pg_advisory_xact_lock(1095977030,1128354865)");var state=await BalanceManagementService.LoadAsync(c,t);
            await using var q=new NpgsqlCommand("SELECT (snapshot_json#>>'{item,definitionId}')::uuid FROM public.advanced_ground_drops WHERE id=@id AND character_id=@owner AND NOT claimed",c,t);q.Parameters.AddWithValue("id",e.Pickup.DropId);q.Parameters.AddWithValue("owner",e.Pickup.CharacterId);var source=(Guid)(await q.ExecuteScalarAsync()??throw new InvalidOperationException("Pending fixture drop missing."));
            var bad=BalancePlanner.CloneCandidate(state,state.Active,Guid.NewGuid(),"acceptance-bad-"+Guid.NewGuid().ToString("N"));bad.ItemLinks.RemoveAll(m=>m.SourceId==source);bad.Hash=bad.ComputeHash();
            await t.SaveAsync("bad_mapping");await BalanceManagementService.StageCandidateInTransactionAsync(c,t,bad,default);await Assert.ThrowsAnyAsync<Exception>(()=>V2CatalogPublication.PublishInTransactionAsync(c,t,bad.Catalog.Release.Id));await t.RollbackAsync("bad_mapping");Assert.Equal(state.Active.Catalog.Release.Id,(await BalanceManagementService.LoadAsync(c,t)).Active.Catalog.Release.Id);
            var good=BalancePlanner.CloneCandidate(state,state.Active,Guid.NewGuid(),"acceptance-good-"+Guid.NewGuid().ToString("N"));await BalanceManagementService.StageCandidateInTransactionAsync(c,t,good,default);await V2CatalogPublication.PublishInTransactionAsync(c,t,good.Catalog.Release.Id);var after=await BalanceManagementService.LoadAsync(c,t);after.Active.Verify();Assert.Equal(good.Hash,after.Active.Hash);Assert.Single(after.Catalogs,r=>r.Catalog.Release.Status=="published");
        }finally{await t.RollbackAsync();}});
}
