using System.Data;
using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ashenfall.Api.Catalog.Persistence;
using Ashenfall.Api.Catalog.Services;
using Ashenfall.Api.Characters;
using Ashenfall.CatalogPublisher;
using Ashenfall.CatalogPublisher.Balance;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace Ashenfall.Tests;

public sealed class Acceptance09D2BFactAttribute : FactAttribute
{
    public Acceptance09D2BFactAttribute()
    {
        if(Environment.GetEnvironmentVariable("ASHENFALL_09D2B_ACCEPTANCE")!="1")
            Skip="Requires explicit 09D.2B authorization, verified native backup and exact fixture cleanup.";
    }
}

/// <summary>Explicit acceptance only. No migrations, role changes or committed catalog activation.</summary>
[Collection("V2Publication")]
public sealed class CharacterAcceptance09D2BLiveTests(ITestOutputHelper output)
{
    const string Admin="Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username=postgres;Pooling=false;Timeout=5;Command Timeout=20";
    const string Active="a5897962-2202-4fe1-b7bb-99a12597ab5d";
    const string ActiveHash="af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e";
    static readonly Guid Manual=Guid.Parse("d9a62a3c-4996-4276-8ab8-2c4d6f2ec988");
    static readonly ConcurrentDictionary<int,byte> OwnAdminPids=new();
    static readonly string[] Tables=["accounts","player_characters","owned_items","character_equipment","catalog_releases","character_classes","enemy_definitions","item_definitions","class_level_rules","item_stat_modifiers","catalog_v2_manifest","catalog_class_successors","catalog_item_successors","__EFMigrationsHistory"];
    readonly string run="09d2b-"+Guid.NewGuid().ToString("N");
    readonly Guid a=Guid.NewGuid(),b=Guid.NewGuid(),c=Guid.NewGuid(),d=Guid.NewGuid();
    readonly Guid sword=Guid.NewGuid(),axe=Guid.NewGuid(),shield=Guid.NewGuid(),stack=Guid.NewGuid(),other=Guid.NewGuid();
    readonly string token=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    readonly List<string> checks=[];
    string evidence=""; bool created;
    string App=>"Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username=ashenfall_app;Pooling=false;Timeout=5;Command Timeout=15;Application Name="+run;
    string Subject=>run+"-a";
    void Passed(string message) { checks.Add(message);output.WriteLine("PASS: "+message);File.WriteAllText(Path.Combine(evidence,"checks.json"),JsonSerializer.Serialize(checks)); }
    static async Task<object?> Scalar(NpgsqlConnection conn,NpgsqlTransaction? tx,string sql,params (string,object)[] parameters)
    {
        await using var cmd=new NpgsqlCommand(sql,conn,tx);
        foreach(var (key,value) in parameters) cmd.Parameters.AddWithValue(key,value);
        return await cmd.ExecuteScalarAsync();
    }
    static async Task<int> Exec(NpgsqlConnection conn,NpgsqlTransaction tx,string sql,params (string,object)[] parameters)
    {
        await using var cmd=new NpgsqlCommand(sql,conn,tx);
        foreach(var (key,value) in parameters) cmd.Parameters.AddWithValue(key,value);
        return await cmd.ExecuteNonQueryAsync();
    }
    static async Task<NpgsqlConnection> Open()
    {
        var conn=new NpgsqlConnection(Admin);await conn.OpenAsync();
        try {
            Assert.Equal(true,await Scalar(conn,null,"""
                SELECT current_database()='ashenfall_09b3_test' AND current_user='postgres'
                AND inet_server_addr() IN ('127.0.0.1'::inet,'::1'::inet) AND inet_server_port()=5432
                AND current_setting('server_version_num')::int BETWEEN 180000 AND 189999
                AND (SELECT system_identifier::text FROM pg_control_system())='7708337984335018212'
                """));
            var pid=conn.ProcessID;OwnAdminPids[pid]=0;
            conn.StateChange+=(sender,eventArgs)=> { if(eventArgs.CurrentState==ConnectionState.Closed) OwnAdminPids.TryRemove(pid,out _); };
            return conn;
        } catch { await conn.DisposeAsync();throw; }
    }
    static async Task<Dictionary<string,string>> Fingerprint()
    {
        await using var conn=await Open();await using var tx=await conn.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        await Exec(conn,tx,"SET TRANSACTION READ ONLY");var result=new Dictionary<string,string>();
        foreach(var table in Tables) result[table]=(string)(await Scalar(conn,tx,$"SELECT count(*)::text||':'||encode(sha256(convert_to(coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text)::text,'[]'),'UTF8')),'hex') FROM public.\"{table}\" t"))!;
        result["schemaAndGrants"]=(string)(await Scalar(conn,tx,"""
            SELECT encode(sha256(convert_to(jsonb_build_object(
            'columns',(SELECT jsonb_agg(to_jsonb(x) ORDER BY table_name,ordinal_position) FROM information_schema.columns x WHERE table_schema='public'),
            'relations',(SELECT jsonb_agg(jsonb_build_array(c.relname,c.relkind,c.relowner,c.relacl) ORDER BY c.relname) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public'),
            'constraints',(SELECT jsonb_agg(jsonb_build_array(c.relname,k.conname,pg_get_constraintdef(k.oid),k.convalidated) ORDER BY c.relname,k.conname) FROM pg_constraint k JOIN pg_class c ON c.oid=k.conrelid JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public'),
            'indexes',(SELECT jsonb_agg(to_jsonb(x) ORDER BY tablename,indexname) FROM pg_indexes x WHERE schemaname='public'),
            'triggers',(SELECT jsonb_agg(jsonb_build_array(c.relname,t.tgname,t.tgenabled,pg_get_triggerdef(t.oid)) ORDER BY c.relname,t.tgname) FROM pg_trigger t JOIN pg_class c ON c.oid=t.tgrelid JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND NOT t.tgisinternal),
            'functions',(SELECT jsonb_agg(jsonb_build_array(p.proname,pg_get_function_identity_arguments(p.oid),pg_get_functiondef(p.oid),p.proacl,p.proowner) ORDER BY p.proname,p.oid) FROM pg_proc p JOIN pg_namespace n ON n.oid=p.pronamespace WHERE n.nspname='public' AND p.prokind='f'),
            'database',(SELECT jsonb_build_array(datdba,datacl) FROM pg_database WHERE datname=current_database()),
            'namespace',(SELECT jsonb_build_array(nspowner,nspacl) FROM pg_namespace WHERE nspname='public'),
            'defaults',(SELECT jsonb_agg(to_jsonb(x) ORDER BY oid) FROM pg_default_acl x),
            'memberships',(SELECT jsonb_agg(to_jsonb(x) ORDER BY roleid,member) FROM pg_auth_members x),
            'roles',(SELECT jsonb_agg(jsonb_build_array(rolname,rolsuper,rolcreatedb,rolcreaterole,rolreplication,rolbypassrls,rolcanlogin) ORDER BY rolname) FROM pg_roles WHERE rolname IN ('postgres','ashenfall_app','ashenfall_publisher'))
            )::text,'UTF8')),'hex')
            """))!;
        await tx.RollbackAsync();return result;
    }
    static void EqualFingerprints(Dictionary<string,string> first,Dictionary<string,string> second)
    { Assert.Equal(first.Count,second.Count);foreach(var pair in first) Assert.Equal(pair.Value,second[pair.Key]); }
    async Task<BalanceState> Baseline()
    {
        var state=await new BalanceManagementService(Admin).InspectAsync();state.Active.Verify();
        Assert.Equal(Guid.Parse(Active),state.Active.Catalog.Release.Id);Assert.Equal("critical-validation-restored-20261125",state.Active.Catalog.Release.VersionKey);Assert.Equal(ActiveHash,state.Active.Hash);
        var manual=state.Characters.Single(x=>x.Id==Manual);Assert.Equal(Guid.Parse("90000000-0000-0000-0000-000000000002"),manual.ClassDefinitionId);
        Assert.Equal((100L,1L),(manual.Experience,manual.RowRevision));var stats=BalancePlanner.Snapshot(state,state.Active,Manual).EffectiveStats;
        Assert.Equal((2,105,27,27,5m,100m),(stats.Level,stats.MaxHealth,stats.MinDamage,stats.MaxDamage,stats.CriticalChancePercent,stats.CriticalDamageBonusPercent));return state;
    }
    async Task Ownership()
    {
        await using var conn=await Open();
        Assert.Equal(2L,await Scalar(conn,null,"SELECT count(*) FROM player_characters p JOIN accounts a ON a.id=p.account_id WHERE (p.id=@c AND a.id=@a AND a.provider_subject=@s) OR (p.id=@d AND a.id=@b AND a.provider_subject=@t)",("c",c),("a",a),("s",Subject),("d",d),("b",b),("t",run+"-b")));
        Assert.Equal(0L,await Scalar(conn,null,"SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND pid<>ALL(@pids) AND backend_xid IS NOT NULL AND application_name NOT LIKE @own",("pids",OwnAdminPids.Keys.ToArray()),("own",run+"%")));
    }
    async Task Setup(BalanceState state)
    {
        var backup=Environment.GetEnvironmentVariable("ASHENFALL_09D2B_BACKUP_EVIDENCE") ?? throw new InvalidOperationException("Verified backup evidence is required.");
        using var doc=JsonDocument.Parse(File.ReadAllText(backup));var root=doc.RootElement;
        var path=root.GetProperty("path").GetString()!;Assert.True(root.GetProperty("fullArchiveReadVerified").GetBoolean());Assert.True(root.GetProperty("privateAclVerified").GetBoolean());
        Assert.Equal(root.GetProperty("sha256").GetString(),Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));
        evidence=Path.Combine(Path.GetDirectoryName(path)!,run);Directory.CreateDirectory(evidence);
        var probe=Service(out var runtime,out var unused);
        await using(runtime) await using(unused) {
            await runtime.Database.OpenConnectionAsync();var connection=(NpgsqlConnection)runtime.Database.GetDbConnection();
            Assert.Equal(true,await Scalar(connection,null,"SELECT has_schema_privilege(current_user,'public','USAGE') AND NOT has_schema_privilege(current_user,'public','CREATE') AND NOT EXISTS(SELECT 1 FROM pg_roles WHERE rolname=current_user AND (rolsuper OR rolcreatedb OR rolcreaterole OR rolreplication OR rolbypassrls)) AND has_table_privilege(current_user,'player_characters','UPDATE') AND has_table_privilege(current_user,'owned_items','UPDATE') AND has_table_privilege(current_user,'character_equipment','INSERT,UPDATE,DELETE') AND NOT has_table_privilege(current_user,'catalog_releases','UPDATE')"));
            foreach(var table in Tables.Where(x=>x!="__EFMigrationsHistory")) Assert.Equal(true,await Scalar(connection,null,$"SELECT has_table_privilege(current_user,'public.{table}','SELECT')"));
        }
        var cls=state.Active.Catalog.Classes.Single(x=>x.Code=="dwarf_warrior");var items=state.Active.Catalog.Items;
        var definitions=new Dictionary<Guid,Guid> { [sword]=items.Single(x=>x.Code=="guardian_sword").Id,[axe]=items.Single(x=>x.Code=="training_battle_axe").Id,[shield]=items.Single(x=>x.EquipSlot=="off_hand").Id,[stack]=items.Single(x=>x.Stackable).Id,[other]=items.Single(x=>x.Code=="guardian_sword").Id };
        File.WriteAllText(Path.Combine(evidence,"ledger.json"),JsonSerializer.Serialize(new { run,accounts=new[]{a,b},characters=new[]{c,d},subjects=new[]{Subject,run+"-b"},owned=definitions,equipmentKeys=new[]{new { character=c,slots=new[]{"main_hand","off_hand"}},new { character=d,slots=new[]{"main_hand","off_hand"}}}}));
        await using var conn=await Open();
        Assert.Equal(0L,await Scalar(conn,null,"SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND pid<>ALL(@pids) AND backend_xid IS NOT NULL",("pids",OwnAdminPids.Keys.ToArray())));
        await using var tx=await conn.BeginTransactionAsync();
        foreach(var actor in new[]{(a,c,Subject),(b,d,run+"-b")}) {
            Assert.Equal(1,await Exec(conn,tx,"INSERT INTO accounts(id,identity_provider,provider_subject) VALUES(@a,'local_development',@s)",("a",actor.Item1),("s",actor.Item3)));
            Assert.Equal(1,await Exec(conn,tx,"INSERT INTO player_characters(id,account_id,class_definition_id,character_name,experience) VALUES(@c,@a,@cls,'09D2B fixture',100)",("c",actor.Item2),("a",actor.Item1),("cls",cls.Id)));
        }
        foreach(var pair in definitions) Assert.Equal(1,await Exec(conn,tx,"INSERT INTO owned_items(id,character_id,item_definition_id,quantity) VALUES(@id,@c,@def,@q)",("id",pair.Key),("c",pair.Key==other?d:c),("def",pair.Value),("q",pair.Key==stack?2:1)));
        await tx.CommitAsync();created=true;Passed("Committed exact-ledger setup: 2 accounts, 2 characters, 5 owned items; existing rows untouched");
    }
    async Task Cleanup()
    {
        if(!created) return;await Ownership();await using var conn=await Open();await using var tx=await conn.BeginTransactionAsync();
        var ids=new[]{sword,axe,shield,stack,other};
        Assert.Equal(5L,await Scalar(conn,tx,"SELECT count(*) FROM owned_items WHERE character_id=ANY(@chars) AND id=ANY(@ids)",("chars",new[]{c,d}),("ids",ids)));
        Assert.Equal(5L,await Scalar(conn,tx,"SELECT count(*) FROM owned_items WHERE character_id=ANY(@chars)",("chars",new[]{c,d})));
        var gear=(long)(await Scalar(conn,tx,"SELECT count(*) FROM character_equipment WHERE character_id=ANY(@chars)",("chars",new[]{c,d})))!;
        Assert.Equal(gear,await Exec(conn,tx,"DELETE FROM character_equipment WHERE character_id=ANY(@chars)",("chars",new[]{c,d})));
        Assert.Equal(5,await Exec(conn,tx,"DELETE FROM owned_items WHERE id=ANY(@ids) AND character_id=ANY(@chars)",("ids",ids),("chars",new[]{c,d})));
        Assert.Equal(2,await Exec(conn,tx,"DELETE FROM player_characters WHERE (id=@c AND account_id=@a) OR (id=@d AND account_id=@b)",("c",c),("a",a),("d",d),("b",b)));
        Assert.Equal(2,await Exec(conn,tx,"DELETE FROM accounts WHERE (id=@a AND provider_subject=@s) OR (id=@b AND provider_subject=@t)",("a",a),("s",Subject),("b",b),("t",run+"-b")));
        await tx.CommitAsync();created=false;Passed("Scoped cleanup committed with exact row counts and ownership checks");
    }
    CharacterService Service(out CharacterDbContext db,out CatalogDbContext catalog,IInterceptor? interceptor=null)
    {
        var options=new DbContextOptionsBuilder<CharacterDbContext>().UseNpgsql(App).AddInterceptors(new RuntimeGuard());if(interceptor is not null) options.AddInterceptors(interceptor);
        db=new(options.Options);catalog=new(new DbContextOptionsBuilder<CatalogDbContext>().UseNpgsql(App).Options);return new(db,catalog);
    }
    async Task Call(Func<CharacterService,Task> action,IInterceptor? interceptor=null)
    { await Ownership();var service=Service(out var db,out var catalog,interceptor);await using(db) await using(catalog) await action(service); }
    sealed class RuntimeGuard : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,ConnectionEventData eventData,InterceptionResult result,CancellationToken cancellationToken=default)
        { var settings=new NpgsqlConnectionStringBuilder(connection.ConnectionString);Assert.Equal("ashenfall_09b3_test",settings.Database);Assert.Equal("localhost",settings.Host);Assert.Equal(5432,settings.Port);Assert.Equal("ashenfall_app",settings.Username);return ValueTask.FromResult(result); }
        public override async Task ConnectionOpenedAsync(DbConnection connection,ConnectionEndEventData eventData,CancellationToken cancellationToken=default)
        {
            await using var cmd=connection.CreateCommand();cmd.CommandText="SELECT current_database()='ashenfall_09b3_test' AND current_user='ashenfall_app' AND inet_server_port()=5432 AND inet_server_addr() IN ('127.0.0.1'::inet,'::1'::inet)";Assert.Equal(true,await cmd.ExecuteScalarAsync(cancellationToken));
            await using var admin=await Open();Assert.Equal(1L,await Scalar(admin,null,"SELECT count(*) FROM pg_stat_activity WHERE pid=@pid AND datname='ashenfall_09b3_test' AND usename='ashenfall_app'",("pid",((NpgsqlConnection)connection).ProcessID)));
        }
    }
    sealed class Gate(bool read=false) : DbCommandInterceptor
    {
        public TaskCompletionSource Seen=new(TaskCreationOptions.RunContinuationsAsynchronously),Continue=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool VerifiedSettings;public int Pid;
        public override async ValueTask<int> NonQueryExecutedAsync(DbCommand command,CommandExecutedEventData eventData,int result,CancellationToken cancellationToken=default)
        {
            if(command.CommandText=="SET TRANSACTION READ ONLY") {
                await using var check=command.Connection!.CreateCommand();check.Transaction=command.Transaction;check.CommandText="SELECT current_database()='ashenfall_09b3_test' AND current_user='ashenfall_app' AND current_setting('transaction_read_only')='on' AND current_setting('transaction_isolation')='repeatable read'";VerifiedSettings=await check.ExecuteScalarAsync(cancellationToken) is true;
            }
            if(!read && command.CommandText.Contains("pg_advisory_xact_lock_shared")) { Pid=((NpgsqlConnection)command.Connection!).ProcessID;Seen.TrySetResult();await Continue.Task.WaitAsync(TimeSpan.FromSeconds(15),cancellationToken); }
            return result;
        }
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,CommandExecutedEventData eventData,DbDataReader result,CancellationToken cancellationToken=default)
        {
            if(read && command.CommandText.Contains("FROM player_characters AS")) { Pid=((NpgsqlConnection)command.Connection!).ProcessID;Seen.TrySetResult();await Continue.Task.WaitAsync(TimeSpan.FromSeconds(15),cancellationToken); }
            return result;
        }
    }
    sealed class BeforeCommitFailure : DbTransactionInterceptor
    {
        public bool Reached;
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,TransactionEventData eventData,InterceptionResult result,CancellationToken cancellationToken=default)
        { Reached=true;throw new InvalidOperationException("Injected test-only precommit failure"); }
    }
    sealed class Loopback : IStartupFilter
    { public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)=>app=> { app.Use((context,following)=> { context.Connection.RemoteIpAddress=IPAddress.Loopback;return following(); });next(app); }; }
    sealed class Factory(string connection,string subject,string token,IInterceptor? interceptor=null) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");builder.ConfigureAppConfiguration((_,config)=>config.AddInMemoryCollection(new Dictionary<string,string?> { ["ASHENFALL_DB_CONNECTION"]=connection,["ASHENFALL_CHARACTERS_ENABLED"]="1",["ASHENFALL_DEV_IDENTITY_SUBJECT"]=subject,["ASHENFALL_DEV_IDENTITY_TOKEN"]=token,["Logging:LogLevel:Default"]="None" }));
            builder.ConfigureTestServices(services=> {
                services.RemoveAll<DbContextOptions<CharacterDbContext>>();services.RemoveAll<DbContextOptions<CatalogDbContext>>();services.RemoveAll<CharacterDbContext>();services.RemoveAll<CatalogDbContext>();
                services.AddDbContext<CharacterDbContext>(options=> { options.UseNpgsql(connection).AddInterceptors(new RuntimeGuard());if(interceptor is not null) options.AddInterceptors(interceptor); });
                services.AddDbContext<CatalogDbContext>(options=>options.UseNpgsql(connection).AddInterceptors(new RuntimeGuard()));services.AddTransient<IStartupFilter,Loopback>();
            });
        }
    }
    HttpClient Client(Factory factory) { var client=factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect=false });client.DefaultRequestHeaders.Add("X-Ashenfall-Dev-Token",token);return client; }
    async Task<CharacterInventoryView> View(HttpClient client)
    {
        var aggregate=(await client.GetFromJsonAsync<CharacterInventoryView>("/api/v1/dev/character/inventory-view"))!;
        var stats=await client.GetFromJsonAsync<EffectiveCharacterStats>("/api/v1/dev/character/stats");Assert.Equal(aggregate.EffectiveStats,stats);
        var snapshot=await client.GetFromJsonAsync<CharacterGameplaySnapshotV2>("/api/v1/dev/character/gameplay-snapshot");Assert.Equal(aggregate.GameplaySnapshot,snapshot);
        Assert.Equal(c,aggregate.CharacterId);return aggregate;
    }
    async Task WaitBlocked(int holder,int waiter=0,int count=1)
    {
        await using var observer=await Open();using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(6));
        while(true) {
            await using var cmd=new NpgsqlCommand("""
                WITH RECURSIVE edges AS (
                  SELECT pid,unnest(pg_blocking_pids(pid)) AS blocker FROM pg_stat_activity
                  WHERE datname=current_database() AND wait_event_type='Lock'
                ), paths(pid,blocker) AS (
                  SELECT pid,blocker FROM edges UNION SELECT p.pid,e.blocker FROM paths p JOIN edges e ON p.blocker=e.pid
                ) SELECT count(DISTINCT pid) FROM paths WHERE blocker=@holder AND (@waiter=0 OR pid=@waiter)
                """,observer);
            cmd.Parameters.AddWithValue("holder",holder);cmd.Parameters.AddWithValue("waiter",waiter);
            if((long)(await cmd.ExecuteScalarAsync(timeout.Token))!>=count) {
                var kind=waiter==0?"transitive lock chain":Convert.ToString(await Scalar(observer,null,"SELECT wait_event FROM pg_stat_activity WHERE pid=@pid",("pid",waiter)));
                Passed($"PostgreSQL observed {kind}: blocker {holder}, waiter {(waiter==0?"selected sessions":waiter.ToString())}, count {count}");return;
            }
            await Task.Delay(20,timeout.Token);
        }
    }
    async Task TcpCommands()
    {
        await Ownership();var probe=new TcpListener(IPAddress.Loopback,0);probe.Start();int port=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();
        var start=new ProcessStartInfo("dotnet") { UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=AppContext.BaseDirectory,RedirectStandardOutput=true,RedirectStandardError=true };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory,"Ashenfall.Api.dll"));
        foreach(var key in start.Environment.Keys.Where(x=>x.StartsWith("ASHENFALL_") || x is "ASPNETCORE_HOSTINGSTARTUPASSEMBLIES" or "DOTNET_STARTUP_HOOKS").ToArray()) start.Environment.Remove(key);
        start.Environment["ASPNETCORE_ENVIRONMENT"]="Development";start.Environment["DOTNET_ENVIRONMENT"]="Development";start.Environment["ASPNETCORE_URLS"]=$"http://127.0.0.1:{port}";
        start.Environment["ASHENFALL_DB_CONNECTION"]=App.Replace("Pooling=false","Pooling=true")+"-tcp";
        start.Environment["ASHENFALL_CHARACTERS_ENABLED"]="1";start.Environment["ASHENFALL_DEV_IDENTITY_SUBJECT"]=Subject;start.Environment["ASHENFALL_DEV_IDENTITY_TOKEN"]=token;start.Environment["Logging__LogLevel__Default"]="None";
        using var api=Process.Start(start)!;var stdout=api.StandardOutput.ReadToEndAsync();var stderr=api.StandardError.ReadToEndAsync();
        try {
            bool ready=false;
            for(int poll=0;poll<30;poll++) {
                Assert.False(api.HasExited,"Isolated API exited during startup");
                var lookup=new ProcessStartInfo("powershell.exe") { UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true };
                lookup.ArgumentList.Add("-NoProfile");lookup.ArgumentList.Add("-Command");lookup.ArgumentList.Add($"@(Get-NetTCPConnection -LocalPort {port} -State Listen -ErrorAction SilentlyContinue | Select-Object -ExpandProperty OwningProcess) -join ','");
                using var process=Process.Start(lookup)!;var owners=(await process.StandardOutput.ReadToEndAsync()).Trim().Split(',',StringSplitOptions.RemoveEmptyEntries);await process.WaitForExitAsync();
                Assert.All(owners,x=>Assert.Equal(api.Id.ToString(),x));
                if(owners.Length>0) { ready=true;break; }await Task.Delay(100);
            }
            Assert.True(ready,"Isolated API did not own its listener");
            using var client=new HttpClient(new HttpClientHandler { AllowAutoRedirect=false,UseProxy=false }) { BaseAddress=new Uri($"http://127.0.0.1:{port}"),Timeout=TimeSpan.FromSeconds(15) };
            using(var response=await client.GetAsync("/api/v1/dev/character/inventory-view")) Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
            client.DefaultRequestHeaders.Add("X-Ashenfall-Dev-Token",token);var first=await View(client);
            var owned=(await client.GetFromJsonAsync<OwnedItemRow[]>("/api/v1/dev/character/inventory"))!;Assert.Equal(4,owned.Length);
            var gear=(await client.GetFromJsonAsync<EquipmentRow[]>("/api/v1/dev/character/equipment"))!;Assert.Single(gear);
            await Ownership();using(var response=await client.DeleteAsync($"/api/v1/dev/character/equipment/main_hand?expectedRevision={first.CharacterRevision}")) Assert.Equal(HttpStatusCode.NoContent,response.StatusCode);
            var empty=await View(client);Assert.Equal((first.CharacterRevision+1,105,27),(empty.CharacterRevision,empty.EffectiveStats.MaxHealth,empty.EffectiveStats.Damage));
            await Ownership();using(var response=await client.PutAsJsonAsync("/api/v1/dev/character/equipment",new EquipmentRequest(sword,"main_hand",empty.CharacterRevision))) Assert.Equal(HttpStatusCode.NoContent,response.StatusCode);
            var equipped=await View(client);Assert.Equal((empty.CharacterRevision+1,121,30),(equipped.CharacterRevision,equipped.EffectiveStats.MaxHealth,equipped.EffectiveStats.Damage));
            Assert.All(equipped.Items,item=>Assert.Equal(owned.Single(x=>x.Id==item.OwnedItemId).ItemDefinitionId,item.HistoricalDefinitionId));
            await using var observer=await Open();Assert.True((long)(await Scalar(observer,null,"SELECT count(*) FROM pg_stat_activity WHERE datname='ashenfall_09b3_test' AND usename='ashenfall_app' AND application_name=@tag",("tag",run+"-tcp")))!>0);
            Passed($"External loopback TCP API PID {api.Id}, port {port}, owned listener and observed test-database sessions: 11 authenticated GETs=200, missing-token GET=401, unequip/equip=204; 105/27 -> 121/30 and historical IDs preserved");
        }
        finally { if(!api.HasExited) { api.Kill();await api.WaitForExitAsync(); }await Task.WhenAll(stdout,stderr); }
    }

    [Acceptance09D2BFact]
    public async Task HttpInventoryCommandsAndAggregateIsolationPreserveAllExistingData()
    {
        var before=await Fingerprint();var baseline=await Baseline();
        try {
            await Setup(baseline);File.WriteAllText(Path.Combine(evidence,"before.json"),JsonSerializer.Serialize(before));
            using var factory=new Factory(App,Subject,token);using var client=Client(factory);var initial=await View(client);Assert.Equal((105,27),(initial.EffectiveStats.MaxHealth,initial.EffectiveStats.Damage));
            var originalIds=initial.Items.ToDictionary(x=>x.OwnedItemId,x=>x.HistoricalDefinitionId);
            async Task Equip(Guid item,string slot,long revision,HttpStatusCode status) { await Ownership();using var response=await client.PutAsJsonAsync("/api/v1/dev/character/equipment",new EquipmentRequest(item,slot,revision));Assert.Equal(status,response.StatusCode); }
            await Equip(sword,"main_hand",1,HttpStatusCode.NoContent);var equipped=await View(client);Assert.Equal((2L,121,30),(equipped.CharacterRevision,equipped.EffectiveStats.MaxHealth,equipped.EffectiveStats.Damage));
            var beforeRejectedEquipment=await Fingerprint();
            await Equip(other,"main_hand",2,HttpStatusCode.BadRequest);await Equip(sword,"head",2,HttpStatusCode.BadRequest);await Equip(axe,"main_hand",1,HttpStatusCode.Conflict);Assert.Equal(equipped.GameplaySnapshot,(await View(client)).GameplaySnapshot);
            EqualFingerprints(beforeRejectedEquipment,await Fingerprint());
            await Ownership();using(var response=await client.DeleteAsync("/api/v1/dev/character/equipment/main_hand?expectedRevision=2")) Assert.Equal(HttpStatusCode.NoContent,response.StatusCode);
            await Equip(axe,"main_hand",3,HttpStatusCode.NoContent);await Equip(shield,"off_hand",4,HttpStatusCode.BadRequest);
            await Ownership();using(var response=await client.DeleteAsync("/api/v1/dev/character/equipment/main_hand?expectedRevision=4")) Assert.Equal(HttpStatusCode.NoContent,response.StatusCode);
            await Call(s=>s.SetQuantityAsync(c,stack,1,3,default));var beforeRejectedInventory=await Fingerprint();
            await Call(async s=>await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>s.SetQuantityAsync(c,stack,1,4,default)));
            await Call(async s=>await Assert.ThrowsAsync<ArgumentException>(()=>s.SetQuantityAsync(c,stack,2,0,default)));
            var maximum=initial.Items.Single(x=>x.OwnedItemId==stack).MaximumStack;
            await Call(async s=>await Assert.ThrowsAsync<ArgumentException>(()=>s.SetQuantityAsync(c,stack,2,maximum+1,default)));
            var current=await View(client);await Ownership();using(var response=await client.PutAsJsonAsync("/api/v1/dev/character/",new SaveCharacterRequest(current.CharacterRevision,100,1,0,0))) Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);
            EqualFingerprints(beforeRejectedInventory,await Fingerprint());
            await Ownership();using(var response=await client.PutAsJsonAsync("/api/v1/dev/character/",new SaveCharacterRequest(current.CharacterRevision,100,0,0,0))) Assert.Equal(HttpStatusCode.OK,response.StatusCode);
            var allocated=await View(client);Assert.Equal(current.CharacterRevision+1,allocated.CharacterRevision);
            Passed("Authenticated HTTP equip/unequip, owner/slot/two-hand/stale rejection, stack limits, allocation, revisions and recalculated stats");
            var beforeFailure=await Fingerprint();var failure=new BeforeCommitFailure();await Call(async s=>await Assert.ThrowsAsync<InvalidOperationException>(()=>s.EquipAsync(a,sword,"main_hand",allocated.CharacterRevision,default)),failure);Assert.True(failure.Reached);EqualFingerprints(beforeFailure,await Fingerprint());Passed("Injected failure after SaveChanges but before commit rolled back every logical row change");
            await Equip(sword,"main_hand",allocated.CharacterRevision,HttpStatusCode.NoContent);var old=await View(client);
            var gate=new Gate(read:true);using(var pausedFactory=new Factory(App,Subject,token,gate)) using(var paused=Client(pausedFactory)) {
                var read=paused.GetFromJsonAsync<CharacterInventoryView>("/api/v1/dev/character/inventory-view");
                try { await gate.Seen.Task.WaitAsync(TimeSpan.FromSeconds(6));Assert.True(gate.VerifiedSettings);await Call(s=>s.UnequipAsync(a,"main_hand",old.CharacterRevision,default)); }
                finally { gate.Continue.TrySetResult(); }
                var snapshot=(await read)!;Assert.Equal((old.CharacterRevision,121,30),(snapshot.CharacterRevision,snapshot.EffectiveStats.MaxHealth,snapshot.EffectiveStats.Damage));
                var fresh=await View(client);Assert.Equal((old.CharacterRevision+1,105,27),(fresh.CharacterRevision,fresh.EffectiveStats.MaxHealth,fresh.EffectiveStats.Damage));
                Passed($"Actual aggregate HTTP transaction: backend {gate.Pid}, read_only=on, isolation=repeatable read; old equipped view and fresh unequipped view consistent");
            }
            var revision=(await View(client)).CharacterRevision;
            await using(var holder=await Open()) await using(var tx=await holder.BeginTransactionAsync()) {
                await Scalar(holder,tx,"SELECT id FROM player_characters WHERE id=@id FOR UPDATE",("id",c));
                var first=client.PutAsJsonAsync("/api/v1/dev/character/equipment",new EquipmentRequest(sword,"main_hand",revision));var second=client.PutAsJsonAsync("/api/v1/dev/character/equipment",new EquipmentRequest(axe,"main_hand",revision));
                try { await WaitBlocked(holder.ProcessID,count:2);await Call(s=>s.EquipAsync(b,other,"main_hand",1,default));Assert.False(first.IsCompleted);Assert.False(second.IsCompleted); }
                finally { await tx.RollbackAsync();await Task.WhenAll(first,second); }
                var replies=await Task.WhenAll(first,second);Assert.Equal(new[]{204,409},replies.Select(x=>(int)x.StatusCode).Order().ToArray());foreach(var response in replies) response.Dispose();
            }
            var final=await View(client);Assert.Equal(revision+1,final.CharacterRevision);foreach(var item in final.Items) Assert.Equal(originalIds[item.OwnedItemId],item.HistoricalDefinitionId);
            Passed("Observed same-character serialization gives one 204 and one 409; different character completes while both wait; definition identities unchanged");
            await TcpCommands();
        }
        finally { await Cleanup();var after=await Fingerprint();EqualFingerprints(before,after);await Baseline();if(evidence!="") { File.WriteAllText(Path.Combine(evidence,"after.json"),JsonSerializer.Serialize(after));Passed("Fresh final identity, all 14 fingerprints, schema/grants, catalog and manual character match baseline"); } }
    }

    [Acceptance09D2BFact]
    public async Task RollbackOnlyCatalogTransitionsAndPublicationCoordination()
    {
        var before=await Fingerprint();var baseline=await Baseline();
        try {
            await Setup(baseline);File.WriteAllText(Path.Combine(evidence,"before.json"),JsonSerializer.Serialize(before));
            await Call(s=>s.EquipAsync(a,sword,"main_hand",1,default));
            var state=await new BalanceManagementService(Admin).InspectAsync();
            BalancePlan Plan()=>BalancePlanner.Plan(state,Guid.NewGuid(),run+"-catalog",[new BalanceEdit("modifier/guardian_sword/fixed_damage/flat/amount",8),new BalanceEdit("level/dwarf_warrior/2/attribute_points",2)],characterId:c);
            var plan=Plan();var service=new BalanceManagementService();
            var gate=new Gate();var command=Call(s=>s.SaveAsync(a,2,100,0,0,0,default),gate);
            await using(var publisher=await Open()) await using(var tx=await publisher.BeginTransactionAsync(IsolationLevel.ReadCommitted)) {
                try {
                    await gate.Seen.Task.WaitAsync(TimeSpan.FromSeconds(6));var publish=service.ApplyInTransactionAsync(publisher,tx,plan);
                    try { await WaitBlocked(gate.Pid,publisher.ProcessID); }
                    finally { gate.Continue.TrySetResult(); }
                    await command;var stale=await Assert.ThrowsAsync<InvalidOperationException>(()=>publish);Assert.Contains("Plan content changed",stale.Message);
                    Passed("Publisher waited for shared command; committed fixture revision invalidated the old plan safely");
                }
                finally { gate.Continue.TrySetResult();await tx.RollbackAsync(); }
            }
            state=await new BalanceManagementService(Admin).InspectAsync();plan=Plan();
            await using(var publisher=await Open()) await using(var tx=await publisher.BeginTransactionAsync(IsolationLevel.ReadCommitted)) {
                try {
                    var result=await service.ApplyInTransactionAsync(publisher,tx,plan);Assert.Equal("Published",result.Result);
                    await using var db=new CharacterDbContext(new DbContextOptionsBuilder<CharacterDbContext>().UseNpgsql(publisher).Options);await db.Database.UseTransactionAsync(tx);
                    var view=await ActiveCatalogReader.LoadAsync(db,default);var character=await db.Characters.AsNoTracking().SingleAsync(x=>x.Id==c);
                    var owned=await db.OwnedItems.AsNoTracking().Where(x=>x.CharacterId==c).ToListAsync();var gear=await db.Equipment.AsNoTracking().Where(x=>x.CharacterId==c).ToListAsync();
                    var dto=CharacterInventoryViewFactory.Create(view,character,owned,gear);Assert.Equal((121,35),(dto.EffectiveStats.MaxHealth,dto.EffectiveStats.Damage));Assert.Equal(35,dto.GameplaySnapshot!.EffectiveStats.MinDamage);
                    Assert.Equal(state.Characters.Single(x=>x.Id==c).ClassDefinitionId,dto.HistoricalClassId);Assert.NotEqual(dto.HistoricalClassId,dto.EffectiveClassId);Assert.All(dto.Items,x=>Assert.NotEqual(x.HistoricalDefinitionId,x.EffectiveDefinitionId));
                    Assert.Equal(8,Assert.Single(dto.Items.Single(x=>x.OwnedItemId==sword).Modifiers,x=>x.StatCode=="fixed_damage").Amount);
                    CharacterRules.ValidateAllocation(100,2,0,0,view.Rules(view.ResolveClass(character.ClassDefinitionId).Id));Assert.Throws<ArgumentException>(()=>CharacterRules.ValidateAllocation(100,3,0,0,view.Rules(view.ResolveClass(character.ClassDefinitionId).Id)));
                    Passed("Real rollback-only active candidate: historical class/items resolve; modifier +3 -> +8; HP121/damage35; active progression budget 2 vs previous 0");
                }
                finally { await tx.RollbackAsync(); }
            }
            await Baseline();Passed("Rollback-only activation reverted; no committed publication or restoration");
            // Persist drafts using the existing insertion routine, then validate with the real publisher.
            // Reflection is test-only reuse of that private helper; database guards and publication checks remain active.
            var insert=typeof(BalanceManagementService).GetMethod("Insert",BindingFlags.Static|BindingFlags.NonPublic)!;
            foreach(var broken in new[]{"class","item","max_stack"}) {
                var current=await new BalanceManagementService(Admin).InspectAsync();var candidate=BalancePlanner.Materialize(current,BalancePlanner.Plan(current,Guid.NewGuid(),run+"-"+broken,[new BalanceEdit("modifier/guardian_sword/fixed_damage/flat/amount",8)]));
                if(broken=="class") candidate.ClassLinks.Clear();
                if(broken=="item") candidate.ItemLinks.RemoveAll(x=>x.SourceId==current.OwnedItems.Single(x=>x.Id==sword).ItemDefinitionId);
                if(broken=="max_stack") candidate.Catalog.Items.Single(x=>x.Stackable).MaxStack++;
                candidate.Catalog.Release.ContentSha256=CatalogHash.Compute(candidate.Catalog);candidate.Hash=candidate.ComputeHash();
                await using var conn=await Open();await using var tx=await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                try {
                    await (Task)insert.Invoke(null,[conn,tx,candidate,CancellationToken.None])!;
                    var error=await Assert.ThrowsAnyAsync<Exception>(()=>V2CatalogPublication.PublishInTransactionAsync(conn,tx,candidate.Catalog.Release.Id));
                    Assert.Contains(broken switch { "class"=>"class successor","item"=>"Missing item successor",_=>"incompatible historical item mapping" },error.Message);
                    Assert.Equal(Active,Convert.ToString(await Scalar(conn,tx,"SELECT id FROM catalog_releases WHERE status='published'")));
                } finally { await tx.RollbackAsync(); }
                Passed("Real candidate publication rejected invalid "+broken+" compatibility with previous release preserved and outer rollback");
            }
            // Exclusive holder must block a shared command, and command's built-in eight-second wait is bounded.
            await using(var holder=await Open()) await using(var tx=await holder.BeginTransactionAsync()) {
                await Scalar(holder,tx,"SELECT pg_advisory_xact_lock(@n,@r)",("n",CatalogPublication.LockNamespace),("r",CatalogPublication.LockResource));
                var revision=(await new BalanceManagementService(Admin).InspectAsync()).Characters.Single(x=>x.Id==c).RowRevision;
                var beforeTimeout=await Fingerprint();
                var watch=Stopwatch.StartNew();var waiting=Call(s=>s.SaveAsync(a,revision,100,0,0,0,default));
                await WaitBlocked(holder.ProcessID);var error=await Assert.ThrowsAnyAsync<Exception>(()=>waiting);
                Assert.True(watch.Elapsed<TimeSpan.FromSeconds(14));Assert.Contains("55P03",error.ToString());
                EqualFingerprints(beforeTimeout,await Fingerprint());
                await tx.RollbackAsync();Passed("Exclusive publisher-key holder blocks shared command; built-in lock timeout gives PostgreSQL 55P03 within bound without partial mutation");
            }
        }
        finally { await Cleanup();var after=await Fingerprint();EqualFingerprints(before,after);await Baseline();if(evidence!="") { File.WriteAllText(Path.Combine(evidence,"after.json"),JsonSerializer.Serialize(after));Passed("Fresh final catalog, manual character, 14 tables and schema/grants preserved after publication experiments"); } }
    }
}
