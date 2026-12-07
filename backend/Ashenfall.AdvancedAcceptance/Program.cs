using System.Data;
using System.Text.Json;
using Ashenfall.Api.Advanced;
using Ashenfall.Api.Characters;
using Ashenfall.Api.Catalog.Domain;
using Ashenfall.Api.Catalog.Persistence;
using Ashenfall.Api.Catalog.Services;
using Ashenfall.CatalogPublisher;
using Ashenfall.CatalogPublisher.Balance;
using Ashenfall.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

// Explicit test-only administration. Never referenced by API startup. No credentials in arguments/files.
if(args.Length!=3||args[0] is not ("publish" or "provision" or "http" or "http-inventory" or "http-ux" or "play" or "expand-play" or "provision-regression" or "ux-publish" or "ux-provision" or "ux-provision-ordinary" or "ux-reconcile" or "ux-audit" or "progression-test" or "progression-publish" or "progression-policies" or "progression-provision" or "progression-service-test" or "progression-http" or "progression-historical-test" or "equipment-http"))throw new ArgumentException("Explicit acceptance mode, repository root and private directory required.");
var mode=args[0];var repo=Path.GetFullPath(args[1]);var folder=Path.GetFullPath(args[2]);
if(!Directory.Exists(folder)||folder.StartsWith(repo,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Existing private directory outside repository required.");
if(mode=="equipment-http"||mode.StartsWith("progression-",StringComparison.Ordinal)){await ProgressionAcceptance.Run(mode,folder);return;}
if(mode.StartsWith("ux-",StringComparison.Ordinal)){await UxAcceptance.Run(mode,folder);return;}
var addresses=await System.Net.Dns.GetHostAddressesAsync("localhost");
if(addresses.Length==0||addresses.Any(a=>!System.Net.IPAddress.IsLoopback(a)))throw new InvalidOperationException("Non-loopback endpoint.");
var json=new JsonSerializerOptions(JsonSerializerDefaults.Web){WriteIndented=true};
const string version="advanced-equipment-09d4-v3-20261207";
var release=Guid.Parse("a4d40000-0000-0000-0000-000000000001");
var ordinaryId=Guid.Parse("a4d40000-0000-0000-0000-000000000002");
var hostId=Guid.Parse("a4d40000-0000-0000-0000-000000000003");
var gemId=Guid.Parse("a4d40000-0000-0000-0000-000000000004");
IConfiguration Config(Guid policy)=>new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ASHENFALL_ADVANCED_ITEMS_ENABLED","1"},{"ASHENFALL_REWARDS_ENABLED","1"},{"ASHENFALL_ADVANCED_POLICY_ID",policy.ToString()}}).Build();
async Task<NpgsqlConnection> Open(string role){
 var c=new NpgsqlConnection(new NpgsqlConnectionStringBuilder{Host="localhost",Port=5432,Database="ashenfall_09b3_test",Username=role,Pooling=false,Timeout=5,ApplicationName="advanced-09d4-acceptance"}.ConnectionString);await c.OpenAsync();
 await using var q=new NpgsqlCommand("SELECT current_database()='ashenfall_09b3_test' AND current_user=@role AND session_user=@role AND inet_server_addr() IN ('127.0.0.1'::inet,'::1'::inet) AND inet_server_port()=5432 AND current_setting('server_version_num')::integer BETWEEN 180000 AND 189999 AND (SELECT system_identifier::text FROM pg_control_system())='7708337984335018212'",c);q.Parameters.AddWithValue("role",role);
 if(await q.ExecuteScalarAsync() is not true){await c.DisposeAsync();throw new InvalidOperationException("Acceptance target mismatch.");}return c;
}
CharacterDbContext Context(NpgsqlConnection c,Guid policy)=>new(new DbContextOptionsBuilder<CharacterDbContext>().UseNpgsql(c).Options,Config(policy));
void Save<T>(string name,T value){var path=Path.Combine(folder,name);using var f=new FileStream(path,FileMode.CreateNew);JsonSerializer.Serialize(f,value,json);}
T Read<T>(string name)=>JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(folder,name)),json)!;
if(mode=="publish"){
 await using var c=await Open("postgres");await using var tx=await c.BeginTransactionAsync(IsolationLevel.ReadCommitted);
 await using(var sync=new NpgsqlCommand("SELECT pg_advisory_xact_lock(1095977030,1128354865)",c,tx))await sync.ExecuteNonQueryAsync();
 var state=await BalanceManagementService.LoadAsync(c,tx);state.Active.Verify();
 if(state.Active.Catalog.Release.Id!=release){
  if(state.Active.Catalog.Release.Id!=Guid.Parse("8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c")||state.Active.Hash!="48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a")throw new InvalidOperationException("Reviewed source changed.");
  var clone=BalancePlanner.CloneCandidate(state,state.Active,release,version);var items=clone.Catalog.Items.ToList();
  foreach(var entry in new[]{("acceptance_chest","armor","chest"),("acceptance_gem_strength","consumable",(string?)null),("acceptance_gem_critical","consumable",(string?)null),("acceptance_gem_vitality","consumable",(string?)null)}){
   if(items.Any(i=>i.Code==entry.Item1))throw new InvalidOperationException("Unexpected duplicate addition.");
   items.Add(new(){Id=BalanceJson.Identity(release,Guid.Parse("a4d40000-0000-0000-0000-"+(items.Count+10).ToString("D12"))),CatalogReleaseId=release,Code=entry.Item1,DisplayName=entry.Item1.Replace('_',' '),Category=entry.Item2,Rarity="common",Stackable=false,MaxStack=1,EquipSlot=entry.Item3});
  }
  var candidate=new BalanceCatalog{Catalog=clone.Catalog with{Items=items},Combat=clone.Combat,Levels=clone.Levels,Modifiers=clone.Modifiers,ClassLinks=clone.ClassLinks,ItemLinks=clone.ItemLinks,IntegrityFormat=clone.IntegrityFormat,Physical=clone.Physical};
  candidate.Catalog.Release.ContentSha256=CatalogHash.Compute(candidate.Catalog);candidate.Hash=candidate.ComputeHash();
  BalancePlanner.Validate(state,candidate);
  await BalanceManagementService.StageCandidateInTransactionAsync(c,tx,candidate,default);
  await V2CatalogPublication.PublishInTransactionAsync(c,tx,release);
 }
 await tx.CommitAsync();
 await using var db=Context(c,ordinaryId);EffectiveCharacterCatalog active;
 await using(var reading=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead)){
  await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY");active=await ActiveCatalogReader.LoadAsync(db,default);await reading.CommitAsync();
 }
 using var proposal=JsonDocument.Parse(File.ReadAllText(Path.Combine(repo,"tests/fixtures/advanced-equipment-acceptance.synthetic-v1.json")));
 AdvancedGameplayPolicy Adapt(JsonElement element,string key)=>AdvancedCodec.Read<AdvancedGameplayPolicy>(element.GetRawText()) is {} p?p with{Version=key,CatalogHash=active.Hash,Generators=p.Generators.Select(g=>g with{DefinitionId=active.Active.Items.Single(d=>d.Code==g.DefinitionCode).Id}).ToArray()}:throw new InvalidOperationException();
 var ordinary=Adapt(proposal.RootElement.GetProperty("ordinary"),"09d4-random-20261207");
 var deterministic=proposal.RootElement.GetProperty("deterministic").EnumerateArray().ToArray();
 var host=Adapt(deterministic.Single(p=>p.GetProperty("version").GetString()=="synthetic-guardian_sword-legendary"),"09d4-host-20261207");
 var gem=Adapt(deterministic.Single(p=>p.GetProperty("version").GetString()=="acceptance-gem-strength-normal"),"09d4-gem-20261207");
 var publications=new List<AdvancedPolicyPublication>();
 foreach(var pair in new[]{(ordinaryId,ordinary),(hostId,host),(gemId,gem)})publications.Add(await AdvancedPolicyProvisioner.PublishAsync(db,pair.Item1,AdvancedCodec.Write(pair.Item2)));
 var additional=new List<AdvancedPolicyPublication>();
 foreach(var element in deterministic){var source=element.GetProperty("version").GetString()!;
  if(source is "synthetic-guardian_sword-legendary" or "acceptance-gem-strength-normal")continue;
  var id=new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("09d4-live:"+source)).AsSpan(0,16));
  additional.Add(await AdvancedPolicyProvisioner.PublishAsync(db,id,AdvancedCodec.Write(Adapt(element,"09d4-"+source))));
 }
 if(!File.Exists(Path.Combine(folder,"additional-policies.json")))Save("additional-policies.json",additional);
 if(!File.Exists(Path.Combine(folder,"advanced-publication.json")))Save("advanced-publication.json",new{release,version,hash=active.Hash,policies=publications});
 Console.WriteLine(JsonSerializer.Serialize(new{release,version,hash=active.Hash,policies=publications},json));return;
}

async Task<AdvancedReadModel> State(string subject,Guid policy){await using var c=await Open("ashenfall_app");await using var db=Context(c,policy);return await new AdvancedGameplayService(db,Config(policy)).ReadAsync("local_development",subject,default);}
async Task<AdvancedOutcome> Do(string subject,Guid policy,string key,string kind,Guid item=default,Guid gem=default,int socket=0,string? name=null){
 string file=subject+"-"+key+".command.json";AdvancedCommand command;
 if(File.Exists(Path.Combine(folder,file)))command=AdvancedCodec.Read<AdvancedCommand>(File.ReadAllText(Path.Combine(folder,file)));
 else {var s=await State(subject,policy);var b=s.Bootstrap;command=new(1,Guid.NewGuid(),kind,b.Character.Revision,b.Items.SingleOrDefault(i=>i.OwnedItemId==item)?.ItemRevision??0,b.Items.SingleOrDefault(i=>i.OwnedItemId==gem)?.ItemRevision??0,b.Catalog.Hash,s.Runs.SingleOrDefault(r=>r.Current)?.Id??Guid.Empty,"guardian",item,gem,socket,name,new(0,0,-5),b.Equipment);using var f=new FileStream(Path.Combine(folder,file),FileMode.CreateNew);JsonSerializer.Serialize(f,command,AdvancedCodec.Options);}
 await using var c=await Open("ashenfall_app");await using var db=Context(c,policy);return await new AdvancedGameplayService(db,Config(policy)).ExecuteAsync("local_development",subject,command,default);
}
async Task<Guid> Harvest(string subject,Guid policy,string step){
 var s=await State(subject,policy);await Do(subject,policy,step+"-start",s.Runs.Any(r=>r.Current)?"advance":"begin");
 await Do(subject,policy,step+"-defeat","defeat");s=await State(subject,policy);
 var drop=s.Drops.Single(d=>d.RunId==s.Runs.Single(r=>r.Current).Id&&!d.Claimed);
 return (await Do(subject,policy,step+"-pickup","pickup",drop.Id)).ItemId;
}
async Task<Guid> Create(string subject){
 await using var c=await Open("ashenfall_app");await using var db=Context(c,hostId);await using var catalog=new CatalogDbContext(new DbContextOptionsBuilder<CatalogDbContext>().UseNpgsql(c).Options);
 var service=new CharacterService(db,catalog);var account=await service.GetOrCreateAccountAsync("local_development",subject,default);var existing=await service.GetActiveAsync(account.Id,default);if(existing is not null)return existing.Id;
 Guid classId;
 await using(var reading=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead)){
  await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY");var view=await ActiveCatalogReader.LoadAsync(db,default);classId=view.Active.Classes.Single(x=>x.Code=="dwarf_warrior").Id;await reading.CommitAsync();
 }
 return (await service.CreateAsync(account.Id,classId,"Acceptance Dwarf",default)).Id;
}
async Task Equip(string subject,Guid item){
 await using var c=await Open("ashenfall_app");await using var db=Context(c,hostId);await using var catalog=new CatalogDbContext(new DbContextOptionsBuilder<CatalogDbContext>().UseNpgsql(c).Options);var service=new CharacterService(db,catalog);
 var account=(await service.FindAccountAsync("local_development",subject,default))!;var character=(await service.GetActiveAsync(account.Id,default))!;
 if(!await db.Equipment.AnyAsync(e=>e.CharacterId==character.Id&&e.OwnedItemId==item))await service.EquipAsync(account.Id,item,"main_hand",character.RowRevision,default);
}
async Task<object> Fixture(string label,bool pickup){
 string subject=(mode=="provision-regression"?"acceptance-09d4-3-regression-":"acceptance-09d4-20261207-")+label;var character=await Create(subject);
 var host=await Harvest(subject,hostId,"host");Guid loose=Guid.Empty,occupied=Guid.Empty,drop=Guid.Empty;
 if(pickup){occupied=await Harvest(subject,gemId,"gem-occupied");loose=await Harvest(subject,gemId,"gem-loose");await Do(subject,hostId,"socket-one","insert",host,occupied,1);}
 else await Equip(subject,host);
 await Do(subject,hostId,"final-start","advance");
 if(pickup){await Do(subject,hostId,"final-defeat","defeat");var pending=await State(subject,hostId);drop=pending.Drops.Single(d=>!d.Claimed).Id;}
 var state=await State(subject,hostId);
 return new{characterId=character,subject,runId=state.Runs.Single(r=>r.Current).Id,spawnKey="guardian",hostId=host,looseGemId=loose,socketedGemId=occupied,dropId=drop};
}
if(mode is "http" or "http-inventory" or "http-ux"){await HttpAcceptance(mode=="http-inventory",mode=="http-ux");return;}
if(mode=="expand-play"){
 if(File.Exists(Path.Combine(folder,"playable-preview-expanded.json")))throw new InvalidOperationException("Playable inventory already expanded; no duplicate awards.");
 var playable=Read<JsonElement>("playable-preview.json");var subject=playable.GetProperty("subject").GetString()!;
 await Do(subject,ordinaryId,"expansion-finish-ordinary","defeat");var old=await State(subject,ordinaryId);
 foreach(var d in old.Drops.Where(d=>!d.Claimed))await Do(subject,ordinaryId,"expansion-claim-"+d.Id,"pickup",d.Id);
 var additional=Read<List<AdvancedPolicyPublication>>("additional-policies.json");var granted=new List<Guid>();
 foreach(var key in new[]{"synthetic-guardian_sword-normal","synthetic-guardian_sword-magic","synthetic-guardian_sword-extraordinary","acceptance-training_battle_axe-legendary","acceptance-shield-magic","acceptance-chest-extraordinary","acceptance-gem-critical-normal","acceptance-gem-vitality-normal"}){
  var policy=additional.Single(p=>p.Version=="09d4-"+key);granted.Add(await Harvest(subject,policy.Id,"showcase-"+key));
 }
 await Do(subject,ordinaryId,"showcase-resume-ordinary","advance");Save("playable-preview-expanded.json",new{characterId=playable.GetProperty("characterId").GetGuid(),subject,generatedItems=granted});Console.WriteLine("Playable fixture now includes all four rarities, generated axe/shield/chest and three gem types; ordinary random encounter resumed.");return;
}
if(mode=="play"){
 if(File.Exists(Path.Combine(folder,"playable-preview.json")))throw new InvalidOperationException("Playable fixture already prepared; do not duplicate.");
 var fixture=JsonSerializer.SerializeToElement(await Fixture("play",true),json);var subject=fixture.GetProperty("subject").GetString()!;
 await Do(subject,hostId,"play-claim-final","pickup",fixture.GetProperty("dropId").GetGuid());await Equip(subject,fixture.GetProperty("hostId").GetGuid());
 await using(var c=await Open("ashenfall_app")){await using var db=Context(c,ordinaryId);await using var catalog=new CatalogDbContext(new DbContextOptionsBuilder<CatalogDbContext>().UseNpgsql(c).Options);var service=new CharacterService(db,catalog);foreach(var code in new[]{"training_battle_axe","test_shield"}){
  Guid definition;await using(var reading=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead)){var view=await ActiveCatalogReader.LoadAsync(db,default);definition=view.Active.Items.Single(i=>i.Code==code).Id;await reading.CommitAsync();}
  await service.GrantItemAsync(fixture.GetProperty("characterId").GetGuid(),definition,1,default);
 }}
 await Do(subject,ordinaryId,"play-ordinary-start","advance");Save("playable-preview.json",new{characterId=fixture.GetProperty("characterId").GetGuid(),subject,policyId=ordinaryId,release,version});Console.WriteLine(File.ReadAllText(Path.Combine(folder,"playable-preview.json")));return;
}
if(File.Exists(Path.Combine(folder,"installed-evidence.json")))throw new InvalidOperationException("Fixture evidence already exists; inspect instead of duplicate provisioning.");
var defeat=await Fixture("defeat",false);var pickup=await Fixture("pickup",true);
var evidence=Read<JsonElement>("authorized-migration-evidence.json");
await using(var c=await Open("postgres")){await using var db=Context(c,hostId);var p=await db.Set<AdvancedPolicyRow>().SingleAsync(p=>p.Id==hostId);
 Save("installed-evidence.json",new{schemaVersion=1,database="ashenfall_09b3_test",cluster="7708337984335018212",backupPath=evidence.GetProperty("backupPath").GetString(),backupHash=evidence.GetProperty("backupHash").GetString(),baselineHash=new string('0',64),policyId=hostId,policyHash=p.Hash,defeat,pickup});}
Console.WriteLine("Disposable service-generated fixtures provisioned; installed baseline must be captured before tests.");

async Task HttpAcceptance(bool inventoryOnly,bool uxOnly){
 var ledger=Read<JsonElement>(uxOnly?"ux-character.json":"installed-evidence.json");var subject=uxOnly?ledger.GetProperty("subject").GetString()!:ledger.GetProperty(inventoryOnly?"pickup":"defeat").GetProperty("subject").GetString()!;
 const int port=5099;var probe=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,port);probe.Start();probe.Stop();
 string token=Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
 System.Diagnostics.Process? process=null;Task<string>? stdout=null,stderr=null;DateTime started=default;
 using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false}){BaseAddress=new Uri($"http://127.0.0.1:{port}/api/v1/dev/character/"),Timeout=TimeSpan.FromSeconds(15)};http.DefaultRequestHeaders.Add("X-Ashenfall-Dev-Token",token);
 async Task Start(){
  await using(var dbcheck=await Open("ashenfall_app")){}
  var start=new System.Diagnostics.ProcessStartInfo(Path.Combine(repo,"backend/Ashenfall.Api/bin/Debug/net8.0/Ashenfall.Api.exe")){WorkingDirectory=repo,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  foreach(var key in start.Environment.Keys.Where(k=>k.StartsWith("ASHENFALL_",StringComparison.Ordinal)).ToArray())start.Environment.Remove(key);start.Environment.Remove("PGOPTIONS");
  foreach(var pair in new Dictionary<string,string>{{"ASPNETCORE_ENVIRONMENT","Development"},{"DOTNET_ENVIRONMENT","Development"},{"ASPNETCORE_URLS",$"http://127.0.0.1:{port}"},{"ASHENFALL_DB_CONNECTION","Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username=ashenfall_app;Pooling=false"},{"ASHENFALL_CHARACTERS_ENABLED","1"},{"ASHENFALL_DEV_IDENTITY_SUBJECT",subject},{"ASHENFALL_DEV_IDENTITY_TOKEN",token},{"ASHENFALL_ADVANCED_ITEMS_ENABLED","1"},{"ASHENFALL_REWARDS_ENABLED","1"},{"ASHENFALL_ADVANCED_POLICY_ID",uxOnly?"a4d43000-0000-0000-0000-000000000002":hostId.ToString()},{"ASHENFALL_READ_ONLY_ACCEPTANCE","0"},{"Logging__LogLevel__Default","Warning"}})start.Environment[pair.Key]=pair.Value;
  process=System.Diagnostics.Process.Start(start)!;started=process.StartTime;stdout=process.StandardOutput.ReadToEndAsync();stderr=process.StandardError.ReadToEndAsync();
  bool owned=false;for(int n=0;n<60;n++){
   if(process.HasExited)throw new InvalidOperationException("Owned API exited.");
   var ps=new System.Diagnostics.ProcessStartInfo("powershell.exe"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};ps.ArgumentList.Add("-NoProfile");ps.ArgumentList.Add("-Command");ps.ArgumentList.Add($"$p=@(Get-NetTCPConnection -LocalPort {port} -State Listen -ErrorAction SilentlyContinue); if($p.Count -gt 0 -and @($p|Where-Object OwningProcess -ne {process.Id}).Count -eq 0){{'owned'}}");
   using var check=System.Diagnostics.Process.Start(ps)!;var result=await check.StandardOutput.ReadToEndAsync();await check.WaitForExitAsync();if(result.Trim()=="owned"){owned=true;break;}await Task.Delay(100);
  }if(!owned)throw new InvalidOperationException("Listener ownership not verified; no credential sent.");
 }
 async Task Stop(){if(process is null)return;await Task.Delay(1000);if(!process.HasExited){if(process.StartTime!=started)throw new InvalidOperationException("Process identity changed.");process.Kill();await process.WaitForExitAsync();}if(stdout is not null)await stdout;if(stderr is not null)await stderr;process.Dispose();process=null;}
 async Task<AdvancedReadModel> Get(){using var response=await http.GetAsync("advanced/state");response.EnsureSuccessStatusCode();return JsonSerializer.Deserialize<AdvancedReadModel>(await response.Content.ReadAsStringAsync(),new JsonSerializerOptions(JsonSerializerDefaults.Web))!;}
 AdvancedCommand Make(AdvancedReadModel s,string kind,Guid item=default,Guid gem=default,int socket=0,string? name=null){var b=s.Bootstrap;return new(1,Guid.NewGuid(),kind,b.Character.Revision,b.Items.SingleOrDefault(i=>i.OwnedItemId==item)?.ItemRevision??0,b.Items.SingleOrDefault(i=>i.OwnedItemId==gem)?.ItemRevision??0,b.Catalog.Hash,s.Runs.Single(r=>r.Current).Id,"guardian",item,gem,socket,name,new(0,0,-5),b.Equipment);}
 async Task<AdvancedOutcome> Post(AdvancedCommand command){using var content=new StringContent(AdvancedCodec.Write(command),System.Text.Encoding.UTF8,"application/json");using var response=await http.PostAsync("advanced/commands",content);if(!response.IsSuccessStatusCode)throw new InvalidOperationException($"HTTP {(int)response.StatusCode}: "+await response.Content.ReadAsStringAsync());return AdvancedCodec.Read<AdvancedOutcome>(await response.Content.ReadAsStringAsync());}
 void Check(bool condition,string label){if(!condition)throw new InvalidOperationException(label);}
 try{
  await Start();var before=await Get();Check(before.Bootstrap.ContractVersion==2&&before.Bootstrap.RulesetVersion==2&&before.Bootstrap.Catalog.ReleaseId==release,"HTTP catalog contract");
  using(var anonymous=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false})){using var unauthorized=await anonymous.GetAsync(http.BaseAddress+"advanced/state");Check(unauthorized.StatusCode==System.Net.HttpStatusCode.Unauthorized,"Unauthorized request accepted");}
  if(uxOnly){
   GameSession.Validate(before.Bootstrap,before.CharacterId);AdvancedGameplay.ValidatePolicy(before.Policy!);Check(before.Policy!.Rewards.Single().DropBasisPoints==10000,"Acceptance loot not guaranteed");
   var sword=ledger.GetProperty("weapons")[3].GetGuid();var gem=ledger.GetProperty("strength").GetGuid();
   var originals=AdvancedCodec.Hash(before.Bootstrap.Advanced!.Instances.OrderBy(i=>i.OwnedItemId).Select(i=>i.Generated).ToArray());
   await Post(Make(before,"rename",sword,name:"UX roundtrip"));var state=await Get();await Post(Make(state,"rename",sword,name:null));state=await Get();
   await Post(Make(state,"insert",sword,gem));state=await Get();Check(state.Bootstrap.Advanced!.Sockets.Any(s=>s.EquipmentId==sword&&s.GemId==gem&&s.SocketIndex==0),"UX gem insert failed");
   using(var invalid=new StringContent(AdvancedCodec.Write(Make(state,"insert",sword,gem)),System.Text.Encoding.UTF8,"application/json"))using(var rejected=await http.PostAsync("advanced/commands",invalid)){Check(rejected.StatusCode==System.Net.HttpStatusCode.Conflict,"Occupied socket not rejected");using var error=JsonDocument.Parse(await rejected.Content.ReadAsStringAsync());Check(error.RootElement.GetProperty("code").GetString()=="incompatible_or_occupied_socket","Unexpected rejection reason");}
   Check((await Get()).Bootstrap.Character.Revision==state.Bootstrap.Character.Revision,"Rejected insertion mutated revision");await Post(Make(state,"extract",sword,gem));
   await Stop();await Start();state=await Get();Check(state.Bootstrap.Items.Any(i=>i.OwnedItemId==gem)&&!state.Bootstrap.Advanced!.Sockets.Any(s=>s.GemId==gem),"UX extraction did not restore original identity");Check(originals==AdvancedCodec.Hash(state.Bootstrap.Advanced!.Instances.OrderBy(i=>i.OwnedItemId).Select(i=>i.Generated).ToArray()),"Customization rewrote frozen item properties");
   var samples=state.Bootstrap.Advanced!.Instances.Where(i=>i.Generated?.DefinitionCode=="guardian_sword").Select(i=>new{rarity=i.Generated!.Rarity,level=EquipmentGeneration.Level(i),experience=i.Experience,min=i.Generated.BaseStats.Single(v=>v.Stat=="min_damage").Amount,max=i.Generated.BaseStats.Single(v=>v.Stat=="max_damage").Amount}).OrderBy(i=>Array.IndexOf(EquipmentGeneration.Rarities,i.rarity)).ToArray();Check(samples.Length==4&&samples.All(i=>i.level==1),"Comparable fixture levels changed");
   Save("ux-http-final-result.json",new{authenticated=true,unauthorized401=true,guaranteedLoot=true,nameReset=true,occupiedSocket409=true,rejectedRevisionUnchanged=true,gemIdentityPreserved=true,restart=true,frozenPropertiesUnchanged=true,samples});Console.WriteLine(JsonSerializer.Serialize(samples));return;
  }
  if(inventoryOnly){
   var fixture=ledger.GetProperty("pickup");var inventoryHost=fixture.GetProperty("hostId").GetGuid();
   async Task Equipment(IReadOnlyList<SessionEquipment> gear){var state=await Get();var b=state.Bootstrap;var request=new EquipmentSetRequest(2,2,Guid.NewGuid(),b.Character.Revision,b.Catalog.ReleaseId,b.Catalog.Hash,gear);using var content=new StringContent(JsonSerializer.Serialize(request,AdvancedCodec.Options),System.Text.Encoding.UTF8,"application/json");using var result=await http.PutAsync("equipment-set",content);result.EnsureSuccessStatusCode();}
   await Equipment([new("main_hand",inventoryHost)]);Check((await Get()).Bootstrap.Equipment.Single().OwnedItemId==inventoryHost,"HTTP equip not persisted");
   using(var response=await http.GetAsync("gameplay-snapshot-v3")){response.EnsureSuccessStatusCode();var snapshot=AdvancedCodec.Read<PhysicalGameplaySnapshot>(await response.Content.ReadAsStringAsync());snapshot.Validate(before.CharacterId);Check(snapshot.CatalogReleaseId==release&&snapshot.EffectiveStats.MaxHealth==(await Get()).Bootstrap.EffectiveStats.MaxHealth,"HTTP snapshot differs from effective state");}
   await Stop();await Start();Check((await Get()).Bootstrap.Equipment.Single().OwnedItemId==inventoryHost,"Equipment did not survive API restart");await Equipment([]);
   var state=await Get();var pending=state.Drops.Single(d=>d.Id==fixture.GetProperty("dropId").GetGuid()&&!d.Claimed);var claimCommand=Make(state,"pickup",pending.Id);var claimed=await Post(claimCommand);var replay=await Post(claimCommand);Check(AdvancedCodec.Hash(claimed)==AdvancedCodec.Hash(replay),"HTTP pickup replay differs");Check((await Get()).Bootstrap.Items.Count(i=>i.OwnedItemId==claimed.ItemId)==1,"HTTP pickup duplicated item");
   state=await Get();await Post(Make(state,"rename",inventoryHost,name:"Reset probe"));state=await Get();await Post(Make(state,"rename",inventoryHost,name:null));Check((await Get()).Bootstrap.Advanced!.Instances.Single(i=>i.OwnedItemId==inventoryHost).CustomName is null,"HTTP name reset failed");
   using(var inventory=await http.GetAsync("inventory-view"))inventory.EnsureSuccessStatusCode();
   Save("http-inventory-acceptance-result.json",new{authenticatedInventory=true,equipRestartUnequip=true,physicalSnapshotSchema=3,contract=2,ruleset=2,pickupReplayExactlyOneItem=true,nameReset=true});Console.WriteLine("Real HTTP inventory/equip/restart/unequip/snapshot/pickup replay/name reset: PASS.");return;
  }
  var command=Make(before,"defeat");var journal=new Ashenfall.Inventory.AdvancedJournal(Path.Combine(folder,"http-lost-ack.pending.json"),http.BaseAddress!,before.CharacterId);journal.Save(command);
  using(var request=new HttpRequestMessage(HttpMethod.Post,"advanced/commands"){Content=new StringContent(AdvancedCodec.Write(command),System.Text.Encoding.UTF8,"application/json")})using(var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead)){response.EnsureSuccessStatusCode();} // Deliberately discard the committed response body.
  var committed=await Get();Check(committed.Bootstrap.Character.Values.Experience==before.Bootstrap.Character.Values.Experience+25,"Character XP not committed");
  await Stop();await Start();var restored=journal.Load()!;var duplicates=await Task.WhenAll(Post(restored),Post(restored));Check(AdvancedCodec.Hash(duplicates[0])==AdvancedCodec.Hash(duplicates[1]),"Restart replay differs");journal.Acknowledge(command.OperationId);
  var after=await Get();Check(after.Bootstrap.Character.Revision==committed.Bootstrap.Character.Revision&&after.Bootstrap.Character.Values.Experience==committed.Bootstrap.Character.Values.Experience,"Replay changed XP/revision");
  Guid host=ledger.GetProperty("defeat").GetProperty("hostId").GetGuid();var rename=Make(after,"rename",host,name:"Acceptance Steel");var renamed=await Task.WhenAll(Post(rename),Post(rename));Check(AdvancedCodec.Hash(renamed[0])==AdvancedCodec.Hash(renamed[1]),"Concurrent mutation differs");
  await using(var c=await Open("ashenfall_app")){await using var db=Context(c,hostId);Check(await db.Set<AdvancedReceiptRow>().CountAsync(r=>r.CharacterId==before.CharacterId&&(r.OperationId==command.OperationId||r.OperationId==rename.OperationId))==2,"Duplicate receipts committed");}
  await Stop();subject=ledger.GetProperty("pickup").GetProperty("subject").GetString()!;await Start();var pickupState=await Get();var pickup=ledger.GetProperty("pickup");var pickupHost=pickup.GetProperty("hostId").GetGuid();var loose=pickup.GetProperty("looseGemId").GetGuid();
  await Post(Make(pickupState,"insert",pickupHost,loose));var socketed=await Get();Check(socketed.Bootstrap.Advanced!.Sockets.Any(s=>s.EquipmentId==pickupHost&&s.GemId==loose&&s.SocketIndex==0),"Insert failed");await Stop();await Start();socketed=await Get();await Post(Make(socketed,"extract",pickupHost,loose));var extracted=await Get();Check(!extracted.Bootstrap.Advanced!.Sockets.Any(s=>s.GemId==loose),"Extract failed");
  Save("http-acceptance-result.json",new{catalogRelease=release,authenticatedTcp=true,unauthorized401=true,responseBodyDiscarded=true,actualApiRestarts=3,journalReplay=true,concurrentDuplicateDefeatReplay=true,concurrentRenameOneReceipt=true,characterXpAwarded=25,itemXp=duplicates[0].ItemAwards,insertRestartExtract=true});Console.WriteLine("Real TCP, authentication, committed reward, journal/restart replay, concurrent rename and gem persistence: PASS.");
 }finally{await Stop();}
}
