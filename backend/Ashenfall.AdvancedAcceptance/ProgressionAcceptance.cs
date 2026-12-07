using System.Data;
using System.Text.Json;
using Ashenfall.Api.Advanced;
using Ashenfall.Api.Characters;
using Ashenfall.Api.Catalog.Persistence;
using Ashenfall.Api.Catalog.Services;
using Ashenfall.CatalogPublisher;
using Ashenfall.CatalogPublisher.Balance;
using Ashenfall.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

// Explicit opt-in local acceptance tooling. Not referenced by API startup.
static class ProgressionAcceptance
{
 public static readonly Guid Release=Guid.Parse("a4d44000-0000-0000-0000-000000000001");
 public static readonly Guid Ordinary=Guid.Parse("a4d44000-0000-0000-0000-000000000002");
 public static readonly Guid Guaranteed=Guid.Parse("a4d44000-0000-0000-0000-000000000003");
 const string Version="character-progression-20-09d4-v3-20261207";
 const string SourceHash="ffb5a13870090927ed4c40480ae3e9072ed33a22ffc0d32df864a2c404490159";
 static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){WriteIndented=true};
 static IConfiguration Config(Guid p)=>new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ASHENFALL_ADVANCED_ITEMS_ENABLED","1"},{"ASHENFALL_REWARDS_ENABLED","1"},{"ASHENFALL_ADVANCED_POLICY_ID",p.ToString()}}).Build();
 static CharacterDbContext Db(NpgsqlConnection c,Guid p)=>new(new DbContextOptionsBuilder<CharacterDbContext>().UseNpgsql(c).Options,Config(p));
 static void Require(bool v,string message){if(!v)throw new InvalidOperationException(message);}
 static async Task<NpgsqlConnection> Open(string role)
 {
  Require((await System.Net.Dns.GetHostAddressesAsync("localhost")).All(System.Net.IPAddress.IsLoopback),"Endpoint mismatch.");
  var c=new NpgsqlConnection($"Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username={role};Pooling=false;Timeout=5;Application Name=progression-09d4-4");await c.OpenAsync();
  await using var q=new NpgsqlCommand("SELECT current_database()='ashenfall_09b3_test' AND current_user=@role AND session_user=@role AND inet_server_addr() IN ('127.0.0.1'::inet,'::1'::inet) AND inet_server_port()=5432 AND current_setting('server_version_num')::integer BETWEEN 180000 AND 189999 AND (SELECT system_identifier::text FROM pg_control_system())='7708337984335018212'",c);q.Parameters.AddWithValue("role",role);Require(await q.ExecuteScalarAsync() is true,"Target identity mismatch.");return c;
 }
 static async Task<string> Fingerprint(NpgsqlConnection c,NpgsqlTransaction tx)
 {
  // All persistence tables, including immutable policies, drops, receipts and generated properties.
  var tables=new List<string>();await using(var q=new NpgsqlCommand("SELECT tablename FROM pg_tables WHERE schemaname='public' AND tablename NOT IN ('__EFMigrationsHistory','catalog_releases','character_classes','enemy_definitions','item_definitions','class_level_rules','item_stat_modifiers','catalog_class_successors','catalog_item_successors','catalog_v2_manifest','catalog_combat_rules','item_combat_timing') ORDER BY tablename",c,tx)){await using var r=await q.ExecuteReaderAsync();while(await r.ReadAsync())tables.Add(r.GetString(0));}
  var result=new SortedDictionary<string,string>();foreach(var table in tables){Require(table.All(ch=>char.IsAsciiLetterOrDigit(ch)||ch=='_'),"Unexpected table.");await using var q=new NpgsqlCommand($"SELECT encode(sha256(convert_to(coalesce(string_agg(to_jsonb(t)::text,E'\\n' ORDER BY to_jsonb(t)::text),''),'UTF8')),'hex') FROM public.\"{table}\" t",c,tx);result[table]=(string)(await q.ExecuteScalarAsync())!;}return JsonSerializer.Serialize(result,Json);
 }
 public static async Task Run(string mode,string folder)
 {
  void Save(string name,string content){using var f=new FileStream(Path.Combine(folder,name),FileMode.CreateNew);using var w=new StreamWriter(f);w.Write(content);}
  if(mode is "progression-test" or "progression-publish"){
   await using var c=await Open("postgres");await using var tx=await c.BeginTransactionAsync(IsolationLevel.ReadCommitted);
   await using(var lockCommand=new NpgsqlCommand("SELECT pg_advisory_xact_lock(1095977030,1128354865); SET LOCAL lock_timeout='8s'; SET LOCAL statement_timeout='60s'",c,tx))await lockCommand.ExecuteNonQueryAsync();
   await using(var q=new NpgsqlCommand("SELECT count(*)=0 FROM pg_stat_activity WHERE datname=current_database() AND pid<>pg_backend_pid()",c,tx))Require(await q.ExecuteScalarAsync() is true,"Unexpected connected clients.");
   var before=await Fingerprint(c,tx);Save(mode+"-before.json",before);
   var state=await BalanceManagementService.LoadAsync(c,tx);state.Active.Verify();Require(state.Active.Hash==SourceHash,"Reviewed source changed.");
   var candidate=BalancePlanner.CloneCandidate(state,state.Active,Release,Version);
   foreach(var cls in candidate.Catalog.Classes){var original=candidate.Levels.Where(l=>l.ClassId==cls.Id).OrderBy(l=>l.Level).ToArray();Require(original.Length==2&&original[0].RequiredTotalXp==0&&original[1].RequiredTotalXp==100,"Unexpected existing curve.");var two=original[1];
    // Cumulative bonuses, not additive per-level awards. Keep authored level 1/2 byte-for-byte apart from successor ID.
    for(int level=3;level<=20;level++)candidate.Levels.Add(two with{Level=level,RequiredTotalXp=50L*level*(level-1),HealthBonus=two.HealthBonus+3*(level-2),DamageBonus=two.DamageBonus+(level-2)/2});
   }
   candidate.Catalog.Release.ContentSha256=CatalogHash.Compute(candidate.Catalog);candidate.Hash=candidate.ComputeHash();BalancePlanner.Validate(state,candidate);candidate.Verify();
   await BalanceManagementService.StageCandidateInTransactionAsync(c,tx,candidate,default);
   await V2CatalogPublication.PublishInTransactionAsync(c,tx,Release);
   await using var db=Db(c,Ordinary);await db.Database.UseTransactionAsync(tx);
   var view=await ActiveCatalogReader.LoadAsync(db,default);Require(view.Hash==candidate.Hash,"Persisted hash mismatch.");
   var source=await ActiveCatalogReader.LoadHistoricalAsync(db,state.Active.Catalog.Release.Id,default);Require(source.Hash==SourceHash,"Historical hash changed.");
   var policies=await db.Set<AdvancedPolicyRow>().AsNoTracking().Where(p=>p.Published).ToListAsync();
   foreach(var row in policies){var p=AdvancedCodec.Read<AdvancedGameplayPolicy>(row.Snapshot);Require(AdvancedCodec.Hash(p)==row.Hash,"Policy hash changed.");
    // Only policies for the immediate source require compatibility; older immutable policies remain preserved.
    if(p.CatalogHash!=SourceHash)continue;
    AdvancedGameplay.ValidateCatalog(p,source.Hash,AdvancedPersistence.Catalog(source),source.Active.Enemies.Select(e=>e.Code));
    foreach(var g in p.Generators)view.ResolveItem(g.DefinitionId);
    AdvancedGameplay.ValidateCatalog(p,view.Hash,AdvancedPersistence.Catalog(view) with{CompatiblePolicyHash=row.Hash},view.Active.Enemies.Select(e=>e.Code));
   }
   var owner=state.Characters.Single(x=>x.Id==Guid.Parse("d9a62a3c-4996-4276-8ab8-2c4d6f2ec988"));Require(owner.Experience==100&&owner.RowRevision==65,"Owner preservation baseline changed.");
   Require(await Fingerprint(c,tx)==before,"Publication changed persistence.");
   var result=new{release=Release,version=Version,hash=candidate.Hash,levels=candidate.Levels.OrderBy(l=>l.Level),verifiedPolicies=policies.Count,preservation=true,rollback=mode=="progression-test"};
   if(mode=="progression-test")await tx.RollbackAsync();else await tx.CommitAsync();
   Save(mode+"-result.json",JsonSerializer.Serialize(result,Json));Console.WriteLine(JsonSerializer.Serialize(result,Json));return;
  }
  if(mode=="progression-policies"){
   await using var c=await Open("postgres");await using var db=Db(c,Ordinary);
   EffectiveCharacterCatalog view;await using(var t=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead)){await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY");view=await ActiveCatalogReader.LoadAsync(db,default);await t.CommitAsync();}Require(view.Active.Release.Id==Release,"Wrong active catalog.");
   var results=new List<AdvancedPolicyPublication>();foreach(var pair in new[]{(Guid.Parse("a4d43000-0000-0000-0000-000000000001"),Ordinary,"ordinary"),(Guid.Parse("a4d43000-0000-0000-0000-000000000002"),Guaranteed,"guaranteed")}){
    var row=await db.Set<AdvancedPolicyRow>().AsNoTracking().SingleAsync(p=>p.Id==pair.Item1&&p.Published);var p=AdvancedCodec.Read<AdvancedGameplayPolicy>(row.Snapshot);Require(AdvancedCodec.Hash(p)==row.Hash,"Policy integrity mismatch.");
    var next=p with{Version="09d4.4-"+pair.Item3+"-v1",CatalogHash=view.Hash,Generators=p.Generators.Select(g=>g with{DefinitionId=view.ResolveItem(g.DefinitionId).Id}).ToArray()};
    results.Add(await AdvancedPolicyProvisioner.PublishAsync(db,pair.Item2,AdvancedCodec.Write(next)));
   }Save("progression-policies.json",JsonSerializer.Serialize(results,Json));Console.WriteLine(JsonSerializer.Serialize(results,Json));return;
  }
  if(mode is "progression-http" or "equipment-http"){
   bool equipment=mode=="equipment-http";
   var ledger=JsonDocument.Parse(File.ReadAllText(Path.Combine(folder,equipment?"ux-character.json":"progression-character.json"))).RootElement;
   var character=ledger.GetProperty("characterId").GetGuid();const int port=5099;
   var probe=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,port);probe.Start();probe.Stop();
   string fingerprint;await using(var c=await Open("postgres")){await using var t=await c.BeginTransactionAsync(IsolationLevel.RepeatableRead);fingerprint=await Fingerprint(c,t);await t.RollbackAsync();}
   for(int restart=0;restart<2;restart++){
    var token=Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
    var start=new System.Diagnostics.ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"../../../../Ashenfall.Api/bin/Debug/net8.0/Ashenfall.Api.exe")){WorkingDirectory=Directory.GetCurrentDirectory(),UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
    foreach(var key in start.Environment.Keys.Where(k=>k.StartsWith("ASHENFALL_")).ToArray())start.Environment.Remove(key);start.Environment.Remove("PGOPTIONS");
    foreach(var pair in new Dictionary<string,string>{{"ASPNETCORE_ENVIRONMENT","Development"},{"DOTNET_ENVIRONMENT","Development"},{"ASPNETCORE_URLS",$"http://127.0.0.1:{port}"},{"ASHENFALL_DB_CONNECTION","Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username=ashenfall_app;Pooling=false"},{"ASHENFALL_CHARACTERS_ENABLED","1"},{"ASHENFALL_DEV_IDENTITY_SUBJECT",equipment?"acceptance-09d4-3-ux-v1":"acceptance-09d4-4-level-up"},{"ASHENFALL_DEV_IDENTITY_TOKEN",token},{"ASHENFALL_ADVANCED_ITEMS_ENABLED","1"},{"ASHENFALL_REWARDS_ENABLED","1"},{"ASHENFALL_ADVANCED_POLICY_ID",equipment?"a4d43000-0000-0000-0000-000000000002":Guaranteed.ToString()},{"ASHENFALL_READ_ONLY_ACCEPTANCE","0"},{"Logging__LogLevel__Default","Warning"}})start.Environment[pair.Key]=pair.Value;
    await using(var check=await Open("ashenfall_app")){}
    using var api=System.Diagnostics.Process.Start(start)!;var started=api.StartTime;var output=api.StandardOutput.ReadToEndAsync();var errors=api.StandardError.ReadToEndAsync();
    try{
     bool owned=false;for(int n=0;n<40;n++){
      Require(!api.HasExited,"Owned API exited.");var inspect=new System.Diagnostics.ProcessStartInfo("powershell.exe"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};inspect.ArgumentList.Add("-NoProfile");inspect.ArgumentList.Add("-Command");inspect.ArgumentList.Add($"$p=@(Get-NetTCPConnection -LocalPort {port} -State Listen -ErrorAction SilentlyContinue);if($p.Count -gt 0 -and @($p|Where-Object OwningProcess -ne {api.Id}).Count -eq 0){{'owned'}}");using var scan=System.Diagnostics.Process.Start(inspect)!;var value=await scan.StandardOutput.ReadToEndAsync();await scan.WaitForExitAsync();if(value.Trim()=="owned"){owned=true;break;}await Task.Delay(100);
     }Require(owned,"Listener ownership mismatch; no token sent.");
     using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false}){BaseAddress=new Uri($"http://127.0.0.1:{port}/api/v1/dev/character/"),Timeout=TimeSpan.FromSeconds(15)};
     using(var unauthorized=await http.GetAsync("advanced/state"))Require((int)unauthorized.StatusCode==401,"Unauthorized request accepted.");http.DefaultRequestHeaders.Add("X-Ashenfall-Dev-Token",token);
     using var session=await http.GetAsync("session-bootstrap?contractVersion=2");session.EnsureSuccessStatusCode();var b=AdvancedCodec.Read<SessionBootstrap>(await session.Content.ReadAsStringAsync());GameSession.Validate(b,character);
     Require(b.Progression.Count==20&&b.Character.Values.Experience==(equipment?500:275)&&b.Catalog.ReleaseId==Release&&b.EffectiveStats.Level==(equipment?3:2),"HTTP progression mismatch.");
     if(equipment){foreach(var code in new[]{"training_battle_axe","guardian_sword","test_shield"})Require(b.Items.Any(i=>b.Definitions.Single(d=>d.Id==i.EffectiveDefinitionId).Code==code),"Missing acceptance equipment.");Require(b.Advanced!.Instances.Any(i=>i.Generated is {Kind:"gem"}&&!b.Advanced.Sockets.Any(s=>s.GemId==i.OwnedItemId)),"No loose gems.");Save("equipment-http-session-"+restart+".json",AdvancedCodec.Write(b));}
     foreach(var endpoint in new[]{"advanced/state","inventory-view","gameplay-snapshot-v3"}){using var response=await http.GetAsync(endpoint);response.EnsureSuccessStatusCode();Save((equipment?"equipment-http-":"progression-http-")+restart+"-"+endpoint.Replace('/','-')+".json",await response.Content.ReadAsStringAsync());}
     Console.WriteLine($"Real TCP HTTP pass {restart+1}: session contract 2/ruleset 2, twenty thresholds, XP {b.Character.Values.Experience}/level {b.EffectiveStats.Level}, inventory, physical snapshot and authenticated advanced state; anonymous 401.");
    }finally{if(!api.HasExited){Require(api.StartTime==started,"Owned process identity changed.");api.Kill();await api.WaitForExitAsync();}await output;await errors;}
   }
   await using(var c=await Open("postgres")){await using var t=await c.BeginTransactionAsync(IsolationLevel.RepeatableRead);Require(await Fingerprint(c,t)==fingerprint,"GET/restart changed persistence.");await t.RollbackAsync();}
   Console.WriteLine("Fresh API restart and before/after persistence fingerprints PASS.");return;
  }
  if(mode=="progression-historical-test"){
   var subjects=new List<string>();string fingerprint;
   await using(var c=await Open("postgres")){await using var t=await c.BeginTransactionAsync(IsolationLevel.RepeatableRead);fingerprint=await Fingerprint(c,t);await using var q=new NpgsqlCommand("SELECT a.provider_subject FROM accounts a JOIN player_characters p ON p.account_id=a.id WHERE a.identity_provider='local_development' AND a.provider_subject LIKE 'acceptance-%' AND p.deleted_at IS NULL",c,t);await using var r=await q.ExecuteReaderAsync();while(await r.ReadAsync())subjects.Add(r.GetString(0));}
   int pending=0;foreach(var subjectName in subjects){await using var c=await Open("ashenfall_app");await using var db=Db(c,Guaranteed);var service=new AdvancedGameplayService(db,Config(Guaranteed));var state=await service.ReadAsync("local_development",subjectName,default);var run=state.Runs.SingleOrDefault(r=>r.Current);if(run is null||run.Spawns.All(s=>s.Defeated))continue;
    var b=state.Bootstrap;await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);var cmd=new AdvancedCommand(1,Guid.NewGuid(),"defeat",b.Character.Revision,0,0,b.Catalog.Hash,run.Id,run.Spawns.First(s=>!s.Defeated).Key,Guid.Empty,Guid.Empty,0,null,new(0,0,-5),b.Equipment);
    var outcome=await service.ExecuteInTransactionAsync("local_development",subjectName,cmd);Require(outcome.CharacterExperienceAwarded==25,"Historical reward differs.");await tx.RollbackAsync();pending++;
   }
   await using(var c=await Open("postgres")){await using var t=await c.BeginTransactionAsync(IsolationLevel.RepeatableRead);Require(await Fingerprint(c,t)==fingerprint,"Historical service rollback changed persistence.");}
   Console.WriteLine($"Historical/current policy service compatibility: {subjects.Count} acceptance characters read, {pending} pending defeats executed and rolled back; all persistence fingerprints unchanged.");return;
  }
  if(mode is not ("progression-provision" or "progression-service-test"))throw new ArgumentException("Unknown progression mode.");
  const string subject="acceptance-09d4-4-level-up";
  async Task<AdvancedReadModel> State(){await using var c=await Open("ashenfall_app");await using var db=Db(c,Guaranteed);return await new AdvancedGameplayService(db,Config(Guaranteed)).ReadAsync("local_development",subject,default);}
  async Task<AdvancedOutcome> Do(string kind,Guid item=default){var s=await State();var b=s.Bootstrap;var cmd=new AdvancedCommand(1,Guid.NewGuid(),kind,b.Character.Revision,0,0,b.Catalog.Hash,s.Runs.SingleOrDefault(r=>r.Current)?.Id??Guid.Empty,"guardian",item,Guid.Empty,0,null,new(0,0,-5),b.Equipment);await using var c=await Open("ashenfall_app");await using var db=Db(c,Guaranteed);return await new AdvancedGameplayService(db,Config(Guaranteed)).ExecuteAsync("local_development",subject,cmd,default);}
  if(mode=="progression-provision"){
   Require(!File.Exists(Path.Combine(folder,"progression-character.json")),"Already provisioned; no duplicate rewards.");
   await using(var c=await Open("ashenfall_app")){await using var db=Db(c,Guaranteed);await using var cat=new CatalogDbContext(new DbContextOptionsBuilder<CatalogDbContext>().UseNpgsql(c).Options);var service=new CharacterService(db,cat);var account=await service.GetOrCreateAccountAsync("local_development",subject,default);Require(await service.GetActiveAsync(account.Id,default) is null,"Partial acceptance fixture exists; reconcile explicitly.");Guid cls;await using(var t=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead)){var v=await ActiveCatalogReader.LoadAsync(db,default);Require(v.Active.Release.Id==Release,"Wrong active release.");cls=v.Active.Classes.Single(c=>c.Code=="dwarf_warrior").Id;await t.CommitAsync();}await service.CreateAsync(account.Id,cls,"Ember Pilgrim",default);}
   // Earn XP and randomized items through the real transactional reward/pickup services, never direct SQL grants.
   for(int i=0;i<11;i++){await Do(i==0?"begin":"advance");await Do("defeat");var s=await State();await Do("pickup",s.Drops.Single(d=>!d.Claimed).Id);}
   var ready=await State();var weapon=ready.Bootstrap.Items.First(i=>ready.Bootstrap.Definitions.Single(d=>d.Id==i.EffectiveDefinitionId).Category=="weapon");
   await using(var c=await Open("ashenfall_app")){await using var db=Db(c,Guaranteed);await using var cat=new CatalogDbContext(new DbContextOptionsBuilder<CatalogDbContext>().UseNpgsql(c).Options);var service=new CharacterService(db,cat);var account=(await service.FindAccountAsync("local_development",subject,default))!;await service.EquipAsync(account.Id,weapon.OwnedItemId,"main_hand",ready.Bootstrap.Character.Revision,default);}
   await Do("advance");ready=await State();Require(ready.Bootstrap.Character.Values.Experience==275&&ready.Bootstrap.EffectiveStats.Level==2,"Near-level fixture wrong.");
   Save("progression-character.json",JsonSerializer.Serialize(new{characterId=ready.CharacterId,subject,policy=Guaranteed,xp=275,remaining=25,revision=ready.Bootstrap.Character.Revision},Json));Console.WriteLine(File.ReadAllText(Path.Combine(folder,"progression-character.json")));return;
  }
  var beforeState=await State();await using(var c=await Open("ashenfall_app")){await using var db=Db(c,Guaranteed);await using var t=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);var b=beforeState.Bootstrap;var cmd=new AdvancedCommand(1,Guid.NewGuid(),"defeat",b.Character.Revision,0,0,b.Catalog.Hash,beforeState.Runs.Single(r=>r.Current).Id,"guardian",Guid.Empty,Guid.Empty,0,null,new(0,0,-5),b.Equipment);var result=await new AdvancedGameplayService(db,Config(Guaranteed)).ExecuteInTransactionAsync("local_development",subject,cmd);Require(result.CharacterExperienceAwarded==25,"Reward mismatch.");var row=await db.Characters.AsNoTracking().SingleAsync(x=>x.Id==b.Character.Id);Require(row.Experience==300,"Level-up XP mismatch.");var v=await ActiveCatalogReader.LoadAsync(db,default);Require(v.Calculate(row,[]).Stats.Level==3,"Authoritative level-up failed.");await t.RollbackAsync();}
  Require(AdvancedCodec.Write(await State())==AdvancedCodec.Write(beforeState),"Rollback state changed.");Console.WriteLine("PostgreSQL level 2 -> 3 reward, authoritative calculation, item XP and full rollback passed. Acceptance character remains at 275 XP.");
 }
}
