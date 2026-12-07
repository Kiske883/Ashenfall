using System.Data;
using System.Text.Json;
using Ashenfall.Api.Advanced;
using Ashenfall.Api.Characters;
using Ashenfall.Api.Catalog.Persistence;
using Ashenfall.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

static class UxAcceptance
{
 static readonly Guid Ordinary=Guid.Parse("a4d43000-0000-0000-0000-000000000001"),Guaranteed=Guid.Parse("a4d43000-0000-0000-0000-000000000002");
 static string folder="";static int step;
 static Guid Id(int n)=>Guid.Parse("a4d43000-0000-0000-0000-"+n.ToString("D12"));
 static IConfiguration Config(Guid policy)=>new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ASHENFALL_ADVANCED_ITEMS_ENABLED","1"},{"ASHENFALL_REWARDS_ENABLED","1"},{"ASHENFALL_ADVANCED_POLICY_ID",policy.ToString()}}).Build();
 static async Task<NpgsqlConnection> Open(string role){
  if((await System.Net.Dns.GetHostAddressesAsync("localhost")).Any(a=>!System.Net.IPAddress.IsLoopback(a)))throw new InvalidOperationException("Non-loopback endpoint.");
  var c=new NpgsqlConnection($"Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username={role};Pooling=false");await c.OpenAsync();
  await using var q=new NpgsqlCommand("SELECT current_database()='ashenfall_09b3_test' AND current_user=@role AND session_user=@role AND inet_server_addr() IN ('127.0.0.1'::inet,'::1'::inet) AND inet_server_port()=5432 AND (SELECT system_identifier::text FROM pg_control_system())='7708337984335018212'",c);q.Parameters.AddWithValue("role",role);if(await q.ExecuteScalarAsync() is not true)throw new InvalidOperationException("Target mismatch.");return c;
 }
 static CharacterDbContext Db(NpgsqlConnection c,Guid policy)=>new(new DbContextOptionsBuilder<CharacterDbContext>().UseNpgsql(c).Options,Config(policy));
 static void Save(string name,string text){using var f=new FileStream(Path.Combine(folder,name),FileMode.CreateNew);using var w=new StreamWriter(f);w.Write(text);}
 public static async Task Run(string mode,string directory){folder=directory;
  if(mode=="ux-audit"){
   await using var c=await Open("postgres");await using var db=Db(c,Ordinary);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY");
   var policies=await db.Set<AdvancedPolicyRow>().AsNoTracking().Where(p=>p.Published).ToListAsync();foreach(var row in policies){var policy=AdvancedCodec.Read<AdvancedGameplayPolicy>(row.Snapshot);AdvancedGameplay.ValidatePolicy(policy);if(AdvancedCodec.Hash(policy)!=row.Hash)throw new InvalidOperationException("Published policy canonical hash differs.");}
   var items=await db.Set<AdvancedItemRow>().AsNoTracking().ToListAsync();foreach(var row in items){var item=AdvancedCodec.Read<ItemInstanceState>(row.Snapshot);if(item.Generated is {} generated){EquipmentGeneration.Validate(generated);if(AdvancedCodec.Hash(generated)!=row.GenerationHash)throw new InvalidOperationException("Frozen generation hash differs.");}}
   var view=await ActiveCatalogReader.LoadAsync(db,default);await tx.CommitAsync();Console.WriteLine(JsonSerializer.Serialize(new{readOnly=true,policiesVerified=policies.Count,instancesVerified=items.Count,activeCatalog=view.Active.Release.Id,hash=view.Hash}));return;
  }
  if(mode=="ux-reconcile"){
   var journals=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Godot/app_userdata/Ashenfall/advanced-pending");
   foreach(var file in Directory.GetFiles(journals,"*-custom.json")){
    var pending=AdvancedCodec.Read<Ashenfall.Inventory.AdvancedPending>(File.ReadAllText(file));if(pending.CharacterId!=Guid.Parse("6c6b978d-bde1-4a9a-8023-ffd6d9a37155"))continue;
    Save("ux-original-pending-"+pending.Command.OperationId+".json",File.ReadAllText(file));
    await using var c=await Open("ashenfall_app");await using var db=Db(c,Guid.Parse("a4d40000-0000-0000-0000-000000000002"));var service=new AdvancedGameplayService(db,Config(Guid.Parse("a4d40000-0000-0000-0000-000000000002")));
    try{await service.ExecuteAsync("local_development","acceptance-09d4-20261207-play",pending.Command,default);}
    catch(AdvancedConflictException e)when(e.Code=="incompatible_or_occupied_socket"){
     var state=await service.ReadAsync("local_development","acceptance-09d4-20261207-play",default);
     if(!state.Bootstrap.Advanced!.Sockets.Any(s=>s.EquipmentId==pending.Command.ItemId&&s.SocketIndex==pending.Command.SocketIndex))throw;
     if(await db.Set<AdvancedReceiptRow>().AnyAsync(r=>r.CharacterId==pending.CharacterId&&r.OperationId==pending.Command.OperationId))throw new InvalidOperationException("Receipt needs reconciliation.");
     // Exact command was rejected by the transactional service and fresh state confirms occupation.
     new Ashenfall.Inventory.AdvancedJournal(file,new Uri("http://127.0.0.1:5097/"),pending.CharacterId).Acknowledge(pending.Command.OperationId);
     Console.WriteLine("Exact pending insertion definitively rejected: occupied socket. Original archived privately, authoritative state reconciled; rejected journal acknowledged.");
    }
   }return;
  }
  if(mode=="ux-publish"){
   await using var c=await Open("postgres");await using var db=Db(c,Ordinary);
   var old=await db.Set<AdvancedPolicyRow>().AsNoTracking().SingleAsync(p=>p.Id==Guid.Parse("a4d40000-0000-0000-0000-000000000002"));var source=AdvancedCodec.Read<AdvancedGameplayPolicy>(old.Snapshot);
   if(AdvancedCodec.Hash(source)!=old.Hash)throw new InvalidOperationException("Historical policy canonical hash changed.");
   var effects=new[]{new EnchantmentPolicy("sturdy","numeric","armor","flat",new(1,3),1,"armor"),new("vital","numeric","max_health","flat",new(2,5),1,"health"),new("strong","numeric","strength","flat",new(1,3),1,"strength"),new("hardy","numeric","vitality","flat",new(1,3),1,"vitality"),new("precise","numeric","critical_chance","flat",new(1,2),1,"critical")};
   var tiers=new[]{new RarityPolicy("normal",60,new(0,0),new(0,1),new(5,5),[],new(100,115)),new("magic",25,new(1,2),new(0,2),new(5,5),effects.Select(e=>e.Id).ToArray(),new(120,140)),new("extraordinary",12,new(2,3),new(1,3),new(5,5),effects.Select(e=>e.Id).ToArray(),new(145,170)),new("legendary",3,new(3,4),new(2,4),new(5,5),effects.Select(e=>e.Id).ToArray(),new(180,220))};
   var generators=source.Generators.Select(g=>g.Kind=="gem"?g with{Version="ux-"+g.DefinitionCode,InitialLevel=new(1,1)}:g with{Version="ux-"+g.DefinitionCode,InitialLevel=new(1,1),Rarities=tiers,Enchantments=effects,BaseStats=g.Category=="weapon"?new[]{new StatRange("min_damage","flat",new(g.HandRequirement==2?40:20,g.HandRequirement==2?40:20)),new StatRange("max_damage","flat",new(g.HandRequirement==2?40:20,g.HandRequirement==2?40:20))}:new[]{new StatRange("armor","flat",new(20,20))}}).ToArray();
   var ordinary=source with{Version="09d4.3-ordinary-v1",Generators=generators,Rewards=source.Rewards.Select(r=>r with{Choices=generators.Select(g=>new WeightedItemPolicy(g.Version,1)).ToArray()}).ToArray()};
   var guaranteed=ordinary with{Version="09d4.3-guaranteed-v1",Rewards=ordinary.Rewards.Select(r=>r with{DropBasisPoints=10000}).ToArray()};
   var policies=new List<(Guid,AdvancedGameplayPolicy)>{(Ordinary,ordinary),(Guaranteed,guaranteed)};
   int index=10;foreach(var rarity in EquipmentGeneration.Rarities){var generator=generators.Single(g=>g.DefinitionCode=="guardian_sword") with{Version="ux-sword-"+rarity,Rarities=tiers.Where(t=>t.Id==rarity).ToArray()};policies.Add((Id(index++),guaranteed with{Version="09d4.3-sword-"+rarity,Generators=[generator],Rewards=guaranteed.Rewards.Select(r=>r with{EquipmentExperience=0,Choices=[new(generator.Version,1)]}).ToArray()}));}
   foreach(var code in new[]{"acceptance_gem_strength","acceptance_gem_critical","acceptance_gem_vitality","test_shield","acceptance_chest"}){var g=generators.Single(g=>g.DefinitionCode==code);if(g.Kind!="gem")g=g with{Rarities=tiers.Where(t=>t.Id=="legendary").ToArray()};policies.Add((Id(index++),guaranteed with{Version="09d4.3-fixture-"+code,Generators=[g],Rewards=guaranteed.Rewards.Select(r=>r with{EquipmentExperience=code=="acceptance_gem_strength"?9:0,Choices=[new(g.Version,1)]}).ToArray()}));}
   var results=new List<AdvancedPolicyPublication>();foreach(var pair in policies)results.Add(await AdvancedPolicyProvisioner.PublishAsync(db,pair.Item1,AdvancedCodec.Write(pair.Item2)));
   Save("ux-policies.json",JsonSerializer.Serialize(results));Console.WriteLine(JsonSerializer.Serialize(results));return;
  }
  if(mode is not ("ux-provision" or "ux-provision-ordinary"))throw new ArgumentException("Unknown UX mode.");
  var ordinaryPreview=mode=="ux-provision-ordinary";var fixtureFile=ordinaryPreview?"ux-character-ordinary.json":"ux-character.json";
  if(File.Exists(Path.Combine(folder,fixtureFile)))throw new InvalidOperationException("UX fixture already prepared; no duplicate provisioning.");
  string subject=ordinaryPreview?"acceptance-09d4-3-ordinary-v1":"acceptance-09d4-3-ux-v1";Guid character;
  await using(var c=await Open("ashenfall_app")){await using var db=Db(c,Guaranteed);await using var catalog=new CatalogDbContext(new DbContextOptionsBuilder<CatalogDbContext>().UseNpgsql(c).Options);var service=new CharacterService(db,catalog);var a=await service.GetOrCreateAccountAsync("local_development",subject,default);var existing=await service.GetActiveAsync(a.Id,default);if(existing is not null)throw new InvalidOperationException("Partial fixture exists; reconcile instead of duplicating.");
   Guid cls;await using(var t=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead)){var view=await ActiveCatalogReader.LoadAsync(db,default);cls=view.Active.Classes.Single(c=>c.Code=="dwarf_warrior").Id;await t.CommitAsync();}character=(await service.CreateAsync(a.Id,cls,"Ashen Warden",default)).Id;
  }
  async Task<AdvancedReadModel> State(Guid p){await using var c=await Open("ashenfall_app");await using var db=Db(c,p);return await new AdvancedGameplayService(db,Config(p)).ReadAsync("local_development",subject,default);}
  async Task<AdvancedOutcome> Do(Guid p,string kind,Guid item=default,Guid gem=default,int socket=0){var state=await State(p);var b=state.Bootstrap;var cmd=new AdvancedCommand(1,Guid.NewGuid(),kind,b.Character.Revision,b.Items.SingleOrDefault(i=>i.OwnedItemId==item)?.ItemRevision??0,b.Items.SingleOrDefault(i=>i.OwnedItemId==gem)?.ItemRevision??0,b.Catalog.Hash,state.Runs.SingleOrDefault(r=>r.Current)?.Id??Guid.Empty,"guardian",item,gem,socket,null,new(0,0,-5),b.Equipment);Save((ordinaryPreview?"ux-ordinary-command-":"ux-command-")+(step++)+".json",AdvancedCodec.Write(cmd));await using var c=await Open("ashenfall_app");await using var db=Db(c,p);return await new AdvancedGameplayService(db,Config(p)).ExecuteAsync("local_development",subject,cmd,default);}
  async Task<Guid> Harvest(Guid p){var s=await State(p);await Do(p,s.Runs.Any(r=>r.Current)?"advance":"begin");await Do(p,"defeat");s=await State(p);var d=s.Drops.Single(d=>!d.Claimed);return (await Do(p,"pickup",d.Id)).ItemId;}
  var weapons=new List<Guid>();for(int n=10;n<14;n++)weapons.Add(await Harvest(Id(n)));
  var shield=await Harvest(Id(17));var chest=await Harvest(Id(18));
  // Only a supported equipment command equips the near-threshold sword; later rewards award 9 XP.
  await using(var c=await Open("ashenfall_app")){await using var db=Db(c,Guaranteed);await using var cat=new CatalogDbContext(new DbContextOptionsBuilder<CatalogDbContext>().UseNpgsql(c).Options);var service=new CharacterService(db,cat);var a=(await service.FindAccountAsync("local_development",subject,default))!;var state=await State(Guaranteed);await service.EquipAsync(a.Id,weapons[0],"main_hand",state.Bootstrap.Character.Revision,default);}
  var strength=await Harvest(Id(14));var critical=await Harvest(Id(15));var vitality=await Harvest(Id(16));await Do(Guaranteed,"insert",weapons[3],critical,1);await Do(ordinaryPreview?Ordinary:Guaranteed,"advance");
  var final=await State(Guaranteed);Save(fixtureFile,JsonSerializer.Serialize(new{characterId=character,subject,ordinaryPolicy=Ordinary,guaranteedPolicy=Guaranteed,weapons,shield,chest,strength,critical,vitality,revision=final.Bootstrap.Character.Revision}));Console.WriteLine(JsonSerializer.Serialize(new{characterId=character,subject,revision=final.Bootstrap.Character.Revision,items=final.Bootstrap.Items.Count}));
 }
}
