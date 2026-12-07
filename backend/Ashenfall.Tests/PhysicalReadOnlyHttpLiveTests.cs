using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Ashenfall.Api.Safety;
using Ashenfall.CatalogPublisher.Balance;
using Ashenfall.Characters;
using Npgsql;
using Xunit;

namespace Ashenfall.Tests;
public sealed class PhysicalReadOnlyHttpFactAttribute:FactAttribute
{
    public PhysicalReadOnlyHttpFactAttribute()
    {
        if(Environment.GetEnvironmentVariable("ASHENFALL_09D3C3C_HTTP")!="1" ||
            Environment.GetEnvironmentVariable("ASHENFALL_09D3C3C_HTTP_AUTHORIZATION")!="read-only-owned-process")
            Skip="Explicit C.3C read-only native API acceptance authorization required.";
    }
}
[Collection("NativeAcceptance")]
public sealed class PhysicalReadOnlyHttpLiveTests
{
    const string PlanHash="df17ba6fa7edc2e134ec95d896160060734f4c82a86b864942f7c4a49dab7b26";
    const string V3Hash="48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a";
    const string V2Hash="af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e";
    static readonly Guid Manual=Guid.Parse("d9a62a3c-4996-4276-8ab8-2c4d6f2ec988");
    public sealed record Probe(int ProcessId,bool InTransaction,ReadOnlyAcceptance.Observation Observed);
    public sealed record Session(int BackendPid,string User,string Database,string Application,bool InTransaction);
    static void Save(string path,object value)
    {using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write);JsonSerializer.Serialize(file,value,new JsonSerializerOptions{WriteIndented=true});file.Flush(true);}
    static async Task<NpgsqlConnection> OpenAdmin()
    {
        var c=new NpgsqlConnection(BalanceManagementService.LocalConnection);await c.OpenAsync();
        try {
            await using var tx=await c.BeginTransactionAsync(IsolationLevel.RepeatableRead);
            await using(var ro=new NpgsqlCommand("SET TRANSACTION READ ONLY",c,tx))await ro.ExecuteNonQueryAsync();
            await using var q=new NpgsqlCommand("SELECT current_database()='ashenfall_09b3_test' AND current_user='postgres' AND inet_server_addr() IN ('127.0.0.1'::inet,'::1'::inet) AND inet_server_port()=5432 AND current_setting('server_version_num')::integer BETWEEN 180000 AND 189999 AND (SELECT system_identifier::text FROM pg_control_system())='7708337984335018212'",c,tx);
            Assert.True(await q.ExecuteScalarAsync() is true);await tx.CommitAsync();return c;
        }catch{await c.DisposeAsync();throw;}
    }
    [PhysicalReadOnlyHttpFact] public async Task OwnedReadOnlyApiReturnsExpectedSnapshotAndPreservesAllDatabaseRows()
    {
        var stage=Environment.GetEnvironmentVariable("ASHENFALL_09D3C3C_HTTP_STAGE");Assert.True(stage is "prepublication-v2" or "published-v3");
        var planPath=Environment.GetEnvironmentVariable("ASHENFALL_09D3C3C_HTTP_PLAN")!;
        Assert.Equal(PlanHash,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(planPath))).ToLowerInvariant());
        var directory=Environment.GetEnvironmentVariable("ASHENFALL_09D3C3C_HTTP_DIRECTORY")!;
        var probePath=AcceptanceProbeEvidence.ValidatePath(Path.Combine(directory,"api-probes.jsonl"))!;
        Assert.False(File.Exists(probePath));var exe=Environment.GetEnvironmentVariable("ASHENFALL_09D3C3C_HTTP_EXE")!;
        var run=Guid.NewGuid().ToString("N");var appName="c3c-readonly-"+run;
        var before=await new BalanceManagementService().InspectAsync();
        Assert.Equal(stage=="prepublication-v2"?V2Hash:V3Hash,before.Active.Hash);
        string subject;
        await using(var c=await OpenAdmin())
        {
            await using var tx=await c.BeginTransactionAsync(IsolationLevel.RepeatableRead);
            await using(var ro=new NpgsqlCommand("SET TRANSACTION READ ONLY",c,tx))await ro.ExecuteNonQueryAsync();
            await using var q=new NpgsqlCommand("SELECT a.provider_subject FROM public.accounts a JOIN public.player_characters p ON p.account_id=a.id WHERE p.id=@id AND p.deleted_at IS NULL AND a.identity_provider='local_development'",c,tx);
            q.Parameters.AddWithValue("id",Manual);subject=(string?)await q.ExecuteScalarAsync()??throw new InvalidOperationException("Authorized manual identity absent.");
            await tx.CommitAsync();
        }
        string fingerprint;
        await using(var c=await OpenAdmin())fingerprint=await PhysicalBalanceLiveTests.Fingerprint(c);
        var environment=new AcceptanceEnvironment();environment.AddSetting("SystemRoot",Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        environment.AddSetting("APPDATA",Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
        environment.AddSetting("ASPNETCORE_ENVIRONMENT","Development");environment.AddSetting("DOTNET_ENVIRONMENT","Development");
        environment.AddSetting("ASPNETCORE_URLS","http://127.0.0.1:5093");environment.AddSetting("ASHENFALL_CHARACTERS_ENABLED","1");
        environment.AddSetting("ASHENFALL_DB_CONNECTION","Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username=ashenfall_app");
        environment.AddSetting("ASHENFALL_READ_ONLY_ACCEPTANCE","1");environment.AddSetting("ASHENFALL_READ_ONLY_ACCEPTANCE_RUN_ID",run);
        environment.AddSetting("ASHENFALL_READ_ONLY_ACCEPTANCE_EVIDENCE",probePath);
        environment.AddSecret("ASHENFALL_DEV_IDENTITY_SUBJECT",subject);
        string? token=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));environment.AddSecret("ASHENFALL_DEV_IDENTITY_TOKEN",token);
        WindowsAcceptanceChild? child=null;var sessions=new List<Session>();object? snapshot=null;
        try {
            await AcceptanceEnvironment.RunAsync(environment,e=>AcceptanceLifetime.RunAsync(()=>child=WindowsAcceptanceChild.Launch(exe,e),
                (c,ct)=>((WindowsAcceptanceChild)c).WaitForListenerAsync(ct),async ct=>{
                    await using var observer=await OpenAdmin();await using var tx=await observer.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                    await using(var ro=new NpgsqlCommand("SET TRANSACTION READ ONLY",observer,tx))await ro.ExecuteNonQueryAsync();
                    using var watch=CancellationTokenSource.CreateLinkedTokenSource(ct);watch.CancelAfter(TimeSpan.FromSeconds(10));
                    async Task Monitor()
                    {
                        try {
                            while(!watch.IsCancellationRequested) {
                                await using(var clear=new NpgsqlCommand("SELECT pg_stat_clear_snapshot()",observer,tx))await clear.ExecuteNonQueryAsync(watch.Token);
                                await using(var q=new NpgsqlCommand("SELECT pid,usename,datname,application_name,xact_start IS NOT NULL FROM pg_stat_activity WHERE datname='ashenfall_09b3_test' AND application_name=@app",observer,tx)) {
                                    q.Parameters.AddWithValue("app",appName);await using var row=await q.ExecuteReaderAsync(watch.Token);
                                    while(await row.ReadAsync(watch.Token))sessions.Add(new(row.GetInt32(0),row.GetString(1),row.GetString(2),row.GetString(3),row.GetBoolean(4)));
                                }
                                await Task.Delay(1,watch.Token);
                            }
                        } catch(OperationCanceledException)when(watch.IsCancellationRequested){}
                    }
                    var monitoring=Monitor();
                    try {
                        using var http=PersistedCharacterClient.CreateHttpClient();var client=new PersistedCharacterClient(http);
                        if(stage=="prepublication-v2") {
                            var s=await client.LoadSnapshotAsync(new Uri("http://127.0.0.1:5093/"),token!,Manual,ct);
                            Assert.Equal(2,s.SchemaVersion);Assert.Equal(54,s.CharacterRevision);Assert.Equal(V2Hash,s.CatalogHash);Assert.Equal(105,s.EffectiveStats.MaxHealth);snapshot=s;
                        } else {
                            var s=await client.LoadPhysicalSnapshotAsync(new Uri("http://127.0.0.1:5093/"),token!,Manual,ct);
                            Assert.Equal(3,s.SchemaVersion);Assert.Equal(2,s.RulesetVersion);Assert.Equal(54,s.CharacterRevision);
                            Assert.Equal(Guid.Parse("90000000-0000-0000-0000-000000000002"),s.ClassDefinitionId);
                            Assert.Equal(Guid.Parse("8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c"),s.CatalogReleaseId);Assert.Equal(V3Hash,s.CatalogHash);
                            Assert.Equal((2,105,50,70,0),(s.EffectiveStats.Level,s.EffectiveStats.MaxHealth,s.Offense.Minimum,s.Offense.Maximum,s.Defense.Armor));
                            Assert.Equal((2000,1106,894),(s.Offense.Timing.CycleMs,s.Offense.Timing.ImpactMs,s.Offense.Timing.RecoveryMs));
                            Assert.Equal((5m,100m,100m),(s.Offense.CriticalChancePercent,s.Offense.CriticalDamageBonusPercent,s.Defense.Rules.MitigationK));snapshot=s;
                        }
                    } finally {watch.Cancel();await monitoring;await tx.RollbackAsync();} // Read-only observation transaction.
                },TimeSpan.FromSeconds(10),TimeSpan.FromSeconds(5),CancellationToken.None));
        } finally {token=null;subject="";environment.Dispose();}
        Assert.True(child!.IsDisposed);Assert.True(environment.IsDisposed);Assert.Empty(WindowsAcceptanceChild.Listeners());
        var probes=File.ReadAllLines(probePath).Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>JsonSerializer.Deserialize<Probe>(x)!).ToArray();
        Assert.Contains(probes,p=>p.InTransaction);Assert.Contains(probes,p=>!p.InTransaction);
        foreach(var probe in probes) {
            Assert.Equal(child.Id,probe.ProcessId);Assert.Equal(appName,probe.Observed.Application);
            Assert.Equal("ashenfall_app",probe.Observed.User);Assert.True(probe.Observed.DefaultReadOnly);Assert.True(probe.Observed.TransactionReadOnly);
            if(probe.InTransaction)Assert.Equal("repeatable read",probe.Observed.Isolation);
            Assert.Contains(sessions,s=>s.BackendPid==probe.Observed.BackendPid && s.Application==appName && s.User=="ashenfall_app" && s.Database=="ashenfall_09b3_test");
        }
        Save(Path.Combine(directory,"independent-api-sessions.json"),sessions);
        Save(Path.Combine(directory,"snapshot.json"),snapshot!);
        await using(var c=await OpenAdmin())Assert.Equal(fingerprint,await PhysicalBalanceLiveTests.Fingerprint(c));
        var after=await new BalanceManagementService().InspectAsync();Assert.Equal(JsonSerializer.Serialize(before.Characters),JsonSerializer.Serialize(after.Characters));
        Save(Path.Combine(directory,"http-result.json"),new {Stage=stage,Result="PASS",child.Id,Run=appName,ProbeCount=probes.Length,SessionObservations=sessions.Count,DataPreserved=true,ProcessStopped=true,TemporaryInputsDisposed=true});
    }
}
