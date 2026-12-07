using System.Data;
using Ashenfall.Api.Characters;
using Ashenfall.Api.Catalog.Services;
using Ashenfall.Domain;
using Microsoft.EntityFrameworkCore;
using Ashenfall.Combat;
using Microsoft.EntityFrameworkCore.Storage;
namespace Ashenfall.Api.Advanced;

public sealed class AdvancedPolicyRow {public Guid Id{get;set;}public string Version{get;set;}="";public string Hash{get;set;}="";public string Snapshot{get;set;}="";public bool Published{get;set;}}
public sealed class AdvancedItemRow {public Guid ItemId{get;set;}public Guid CharacterId{get;set;}public string Snapshot{get;set;}="";public string? GenerationHash{get;set;}}
public sealed class AdvancedSocketRow {public Guid CharacterId{get;set;}public Guid ItemId{get;set;}public int SocketIndex{get;set;}public Guid GemId{get;set;}}
public sealed class AdvancedRunRow {public Guid Id{get;set;}public Guid CharacterId{get;set;}public Guid PolicyId{get;set;}public bool Current{get;set;}public string Snapshot{get;set;}="";}
public sealed class AdvancedDropRow {public Guid Id{get;set;}public Guid CharacterId{get;set;}public Guid RunId{get;set;}public string SpawnKey{get;set;}="";public bool Claimed{get;set;}public string GenerationHash{get;set;}="";public string Snapshot{get;set;}="";}
public sealed class AdvancedReceiptRow {public Guid CharacterId{get;set;}public Guid OperationId{get;set;}public string Hash{get;set;}="";public string Outcome{get;set;}="";}

public static class AdvancedMappings
{
 public static void Configure(ModelBuilder m){
  m.Entity<AdvancedPolicyRow>(e=>{e.ToTable("advanced_gameplay_policies");e.HasKey(x=>x.Id);e.Property(x=>x.Id).HasColumnName("id");e.Property(x=>x.Version).HasColumnName("version_key");e.Property(x=>x.Hash).HasColumnName("content_sha256");e.Property(x=>x.Snapshot).HasColumnName("snapshot_json").HasColumnType("jsonb");e.Property(x=>x.Published).HasColumnName("published");});
  m.Entity<AdvancedItemRow>(e=>{e.ToTable("advanced_item_instances");e.HasKey(x=>x.ItemId);e.Property(x=>x.ItemId).HasColumnName("item_id");e.Property(x=>x.CharacterId).HasColumnName("character_id");e.Property(x=>x.Snapshot).HasColumnName("snapshot_json").HasColumnType("jsonb");e.Property(x=>x.GenerationHash).HasColumnName("generation_sha256");});
  m.Entity<AdvancedSocketRow>(e=>{e.ToTable("advanced_item_sockets");e.HasKey(x=>new{x.ItemId,x.SocketIndex});e.Property(x=>x.ItemId).HasColumnName("item_id");e.Property(x=>x.CharacterId).HasColumnName("character_id");e.Property(x=>x.GemId).HasColumnName("gem_id");e.Property(x=>x.SocketIndex).HasColumnName("socket_index");});
  m.Entity<AdvancedRunRow>(e=>{e.ToTable("advanced_encounter_runs");e.HasKey(x=>x.Id);e.Property(x=>x.Id).HasColumnName("id");e.Property(x=>x.CharacterId).HasColumnName("character_id");e.Property(x=>x.PolicyId).HasColumnName("policy_id");e.Property(x=>x.Current).HasColumnName("is_current");e.Property(x=>x.Snapshot).HasColumnName("snapshot_json").HasColumnType("jsonb");});
  m.Entity<AdvancedDropRow>(e=>{e.ToTable("advanced_ground_drops");e.HasKey(x=>x.Id);e.Property(x=>x.Id).HasColumnName("id");e.Property(x=>x.CharacterId).HasColumnName("character_id");e.Property(x=>x.RunId).HasColumnName("run_id");e.Property(x=>x.SpawnKey).HasColumnName("spawn_key");e.Property(x=>x.Claimed).HasColumnName("claimed");e.Property(x=>x.GenerationHash).HasColumnName("generation_sha256");e.Property(x=>x.Snapshot).HasColumnName("snapshot_json").HasColumnType("jsonb");});
  m.Entity<AdvancedReceiptRow>(e=>{e.ToTable("advanced_operation_receipts");e.HasKey(x=>new{x.CharacterId,x.OperationId});e.Property(x=>x.CharacterId).HasColumnName("character_id");e.Property(x=>x.OperationId).HasColumnName("operation_id");e.Property(x=>x.Hash).HasColumnName("request_sha256");e.Property(x=>x.Outcome).HasColumnName("outcome_json").HasColumnType("jsonb");});
 }
}
public static class AdvancedPersistence
{
 public static async Task RequireCompatibleModeAsync(CharacterDbContext db,Guid character,CancellationToken ct){
  if(db.AdvancedEnabled)return;
  bool installed=await db.Database.SqlQueryRaw<bool>("SELECT to_regclass('public.advanced_item_instances') IS NOT NULL AS \"Value\"").SingleAsync(ct);
  if(installed&&await db.Set<AdvancedItemRow>().AnyAsync(r=>r.CharacterId==character,ct))throw new InvalidOperationException("Advanced instance support must be enabled for this character.");
 }
 public static async Task<AdvancedEquipmentState?> ItemsAsync(CharacterDbContext db,Guid character,CancellationToken ct)
 {
  if(!db.AdvancedEnabled){
   // A legacy database needs no new tables. An upgraded character must never silently lose instance stats.
   await RequireCompatibleModeAsync(db,character,ct);
   return null;
  }
  var rows=await db.Set<AdvancedItemRow>().AsNoTracking().Where(x=>x.CharacterId==character).ToListAsync(ct);
  ItemInstanceState[] instances;
  try{instances=rows.Select(r=>{var i=AdvancedCodec.Read<ItemInstanceState>(r.Snapshot);if(i.SchemaVersion!=1||i.OwnedItemId!=r.ItemId||r.GenerationHash!=(i.Generated is null?null:AdvancedCodec.Hash(i.Generated)))throw new InvalidOperationException("Invalid instance integrity.");return i;}).ToArray();}
  catch(Exception e)when(e is System.Text.Json.JsonException or ArgumentException or KeyNotFoundException or FormatException or OverflowException or NullReferenceException){throw new InvalidOperationException("Invalid advanced instance schema.");}
  var sockets=await db.Set<AdvancedSocketRow>().AsNoTracking().Where(x=>x.CharacterId==character).ToListAsync(ct);
  return new(1,instances,sockets.Select(s=>new GemOccupancy(s.ItemId,s.SocketIndex,s.GemId)).ToArray());
 }
 public static AdvancedCatalogData Catalog(EffectiveCharacterCatalog v)=>new(v.Active.Items.Select(d=>new SessionDefinition(d.Id,d.Code,d.DisplayName,d.Category,d.Rarity,d.Stackable,d.MaxStack,d.EquipSlot,d.HandRequirement,d.VisualKey)).ToArray(),v.Active.Items.SelectMany(d=>v.ItemModifiers(d.Id)).Where(m=>GameSession.SupportedStats.Contains(m.StatCode)).Select(Ashenfall.Api.Characters.CharacterRules.Input).ToArray(),v.Physical!.Weapons,v.ItemLinks.Select(x=>new DefinitionMapping(x.SourceId,x.TargetId)).ToArray());
}
/// <summary>One actual PostgreSQL transaction, catalog lock then character row; no secondary connection or independent sub-commit.</summary>
public sealed class AdvancedGameplayService(CharacterDbContext db,IConfiguration config)
{
 bool Rewards=>config["ASHENFALL_REWARDS_ENABLED"]=="1";
 void Require(bool reward){if(!db.AdvancedEnabled||reward&&!Rewards)throw new AdvancedConflictException("advanced_or_rewards_disabled");}
 async Task<CharacterRow> Character(string provider,string subject,bool locked,CancellationToken ct){var a=await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a=>a.IdentityProvider==provider&&a.ProviderSubject==subject,ct)??throw new AdvancedConflictException("character_not_found");return locked?await db.Characters.FromSqlInterpolated($"SELECT * FROM public.player_characters WHERE account_id={a.Id} AND deleted_at IS NULL FOR UPDATE").SingleAsync(ct):await db.Characters.AsNoTracking().SingleAsync(c=>c.AccountId==a.Id&&c.DeletedAt==null,ct);}
 public async Task<AdvancedReadModel> ReadAsync(string provider,string subject,CancellationToken ct){Require(false);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY",ct);await VerifyTarget(ct);var c=await Character(provider,subject,false,ct);var w=await Load(c,null,ct);if(!Guid.TryParse(config["ASHENFALL_ADVANCED_POLICY_ID"],out var policyId))throw new AdvancedConflictException("policy_not_configured");
 var current=await db.Set<AdvancedRunRow>().AsNoTracking().SingleOrDefaultAsync(r=>r.CharacterId==c.Id&&r.Current,ct);if(current is not null)policyId=current.PolicyId;
 var row=await db.Set<AdvancedPolicyRow>().AsNoTracking().SingleAsync(p=>p.Id==policyId&&p.Published,ct);var policy=Policy(row);
 await tx.CommitAsync(ct);return new(1,c.Id,w.Session,w.Runs,w.Drops,policy);}
 static AdvancedGameplayPolicy Policy(AdvancedPolicyRow row){var p=AdvancedCodec.Read<AdvancedGameplayPolicy>(row.Snapshot);AdvancedGameplay.ValidatePolicy(p);if(p.Version!=row.Version||AdvancedCodec.Hash(p)!=row.Hash)throw new InvalidOperationException("Invalid policy integrity.");return p;}
 async Task VerifyTarget(CancellationToken ct){
  await using var q=db.Database.GetDbConnection().CreateCommand();q.Transaction=db.Database.CurrentTransaction!.GetDbTransaction();q.CommandTimeout=5;
  q.CommandText="SELECT current_database(),current_user,session_user,host(inet_server_addr()),inet_server_port(),current_setting('server_version_num')::integer,(SELECT system_identifier::text FROM pg_control_system())";
  await using var r=await q.ExecuteReaderAsync(ct);
  if(!await r.ReadAsync(ct)||Enumerable.Range(0,7).Any(r.IsDBNull)||r.GetString(0)!="ashenfall_09b3_test"||r.GetString(1)!="ashenfall_app"||r.GetString(2)!="ashenfall_app"||!System.Net.IPAddress.TryParse(r.GetString(3),out var address)||!System.Net.IPAddress.IsLoopback(address)||r.GetInt32(4)!=5432||r.GetInt32(5) is <180000 or >=190000||r.GetString(6)!="7708337984335018212")throw new InvalidOperationException("Advanced persistence target verification failed.");
 }
 async Task<AdvancedWorld> Load(CharacterRow c,Guid? operation,CancellationToken ct,Guid? targetRun=null){
  var v=await ActiveCatalogReader.LoadAsync(db,ct);var owned=await db.OwnedItems.AsNoTracking().Where(i=>i.CharacterId==c.Id).ToListAsync(ct);var gear=await db.Equipment.AsNoTracking().Where(e=>e.CharacterId==c.Id).ToListAsync(ct);
  var b=SessionBootstrapFactory.Create(v,c,owned,gear,await AdvancedPersistence.ItemsAsync(db,c.Id,ct));
  var runs=await db.Set<AdvancedRunRow>().AsNoTracking().Where(r=>r.CharacterId==c.Id&&(r.Current||r.Id==targetRun)).ToListAsync(ct);var runIds=runs.Select(r=>r.Id).ToArray();var drops=await db.Set<AdvancedDropRow>().AsNoTracking().Where(d=>d.CharacterId==c.Id&&runIds.Contains(d.RunId)).ToListAsync(ct);
  var receipts=operation is null?[]:await db.Set<AdvancedReceiptRow>().AsNoTracking().Where(r=>r.CharacterId==c.Id&&r.OperationId==operation).ToListAsync(ct);
  var policyIds=runs.Select(r=>r.PolicyId).Distinct().ToArray();
  var policies=await db.Set<AdvancedPolicyRow>().AsNoTracking().Where(p=>policyIds.Contains(p.Id)&&p.Published).ToListAsync(ct);
  var loaded=new AdvancedWorld(b,runs.Select(r=>{var x=AdvancedCodec.Read<EncounterRunState>(r.Snapshot);var policyRow=policies.Single(p=>p.Id==r.PolicyId);if(x.Id!=r.Id||x.Current!=r.Current||x.PolicyHash!=AdvancedCodec.Hash(Policy(policyRow)))throw new InvalidOperationException("Invalid run.");return x;}).ToArray(),drops.Select(r=>{var x=AdvancedCodec.Read<GroundLootState>(r.Snapshot);if(x.Id!=r.Id||x.RunId!=r.RunId||x.SpawnKey!=r.SpawnKey||x.Claimed!=r.Claimed||AdvancedCodec.Hash(x.Item)!=r.GenerationHash)throw new InvalidOperationException("Invalid drop.");return x;}).ToArray(),receipts.Select(r=>new AdvancedOperationReceipt(r.OperationId,r.Hash,AdvancedCodec.Read<AdvancedOutcome>(r.Outcome))).ToArray());
  foreach(var run in loaded.Runs)AdvancedGameplay.ValidateRun(run,Policy(policies.Single(p=>p.Id==runs.Single(r=>r.Id==run.Id).PolicyId)),loaded.Drops.Where(d=>d.RunId==run.Id).ToArray());
  return loaded;
 }
 public async Task<AdvancedOutcome> ExecuteAsync(string provider,string subject,AdvancedCommand request,CancellationToken ct){
  Require(request.Kind is "begin" or "advance" or "defeat" or "pickup");
  await using var tx=await CatalogPublicationSynchronization.BeginCommandAsync(db,ct);
  var outcome=await ExecuteInTransactionAsync(provider,subject,request,ct);
  await tx.CommitAsync(ct);return outcome;
 }
 /// <summary>Caller owns READ COMMITTED transaction, rollback and lifetime. Same path; no independent commit.
 /// Enables separately authorized rollback-only PostgreSQL acceptance like EquipmentSetService.</summary>
 public async Task<AdvancedOutcome> ExecuteInTransactionAsync(string provider,string subject,AdvancedCommand request,CancellationToken ct=default){
  Require(request.Kind is "begin" or "advance" or "defeat" or "pickup");
  if(db.Database.CurrentTransaction?.GetDbTransaction().IsolationLevel!=IsolationLevel.ReadCommitted)throw new InvalidOperationException("Advanced command requires caller-owned READ COMMITTED transaction.");
  await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='8s'",ct);
  await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock_shared({CatalogPublicationSynchronization.Namespace},{CatalogPublicationSynchronization.Resource})",ct);
  await VerifyTarget(ct);var c=await Character(provider,subject,true,ct);
  // Replay precedes current catalog/policy reads, preserving old outcomes across forward publications.
  var receipt=await db.Set<AdvancedReceiptRow>().AsNoTracking().SingleOrDefaultAsync(r=>r.CharacterId==c.Id&&r.OperationId==request.OperationId,ct);
  if(receipt is not null){if(receipt.Hash!=AdvancedCodec.Hash(request))throw new AdvancedConflictException("operation_payload_conflict");var old=AdvancedCodec.Read<AdvancedOutcome>(receipt.Outcome);if(old.CharacterId!=c.Id)throw new InvalidOperationException("Invalid receipt owner.");return old;}
  if(!Guid.TryParse(config["ASHENFALL_ADVANCED_POLICY_ID"],out var policyId))throw new AdvancedConflictException("policy_not_configured");
  if(request.Kind=="defeat") policyId=await db.Set<AdvancedRunRow>().Where(r=>r.CharacterId==c.Id&&r.Id==request.RunId).Select(r=>r.PolicyId).SingleAsync(ct);
  if(request.Kind=="pickup") policyId=await (from d in db.Set<AdvancedDropRow>() join r in db.Set<AdvancedRunRow>() on d.RunId equals r.Id where d.CharacterId==c.Id&&r.CharacterId==c.Id&&d.Id==request.ItemId select r.PolicyId).SingleAsync(ct);
  var row=await db.Set<AdvancedPolicyRow>().AsNoTracking().SingleAsync(p=>p.Id==policyId&&p.Published,ct);var policy=Policy(row);
  var before=await Load(c,request.OperationId,ct,request.RunId);var view=await ActiveCatalogReader.LoadAsync(db,ct);var catalog=AdvancedPersistence.Catalog(view);
  if(policy.CatalogHash!=view.Hash){
   // Authorize only this immutable policy against its independently rehashed historical catalog.
   await using var find=db.Database.GetDbConnection().CreateCommand();find.Transaction=db.Database.CurrentTransaction!.GetDbTransaction();
   find.CommandText="SELECT release_id FROM catalog_v2_manifest WHERE content_sha256=@hash";
   var parameter=find.CreateParameter();parameter.ParameterName="hash";parameter.Value=policy.CatalogHash;find.Parameters.Add(parameter);
   var historicalId=await find.ExecuteScalarAsync(ct);
   if(historicalId is not Guid id)throw new AdvancedConflictException("policy_catalog_conflict");
   var historical=await ActiveCatalogReader.LoadHistoricalAsync(db,id,ct);
   if(historical.Hash!=policy.CatalogHash)throw new AdvancedConflictException("policy_catalog_conflict");
   AdvancedGameplay.ValidateCatalog(policy,historical.Hash,AdvancedPersistence.Catalog(historical),historical.Active.Enemies.Select(e=>e.Code));
   foreach(var generator in policy.Generators)view.ResolveItem(generator.DefinitionId);
   catalog=catalog with{CompatiblePolicyHash=AdvancedCodec.Hash(policy)};
  }
  // Explicit successor resolution is required for every frozen unclaimed definition.
  foreach(var d in before.Drops.Where(d=>!d.Claimed))view.ResolveItem(d.Item.DefinitionId);
  var result=AdvancedGameplay.Apply(before,request,policy,catalog,new SystemCombatRandom(),Rewards);
  await Persist(c,before,result.World,policyId,ct);db.Set<AdvancedReceiptRow>().Add(new(){CharacterId=c.Id,OperationId=request.OperationId,Hash=result.Outcome.RequestHash,Outcome=AdvancedCodec.Write(result.Outcome)});
  await db.SaveChangesAsync(ct);return result.Outcome;
 }
 async Task Persist(CharacterRow c,AdvancedWorld old,AdvancedWorld next,Guid policy,CancellationToken ct){
  var b=next.Session;if(c.RowRevision!=b.Character.Revision){c.Experience=b.Character.Values.Experience;c.RowRevision=b.Character.Revision;c.UpdatedAt=DateTimeOffset.UtcNow;}
  foreach(var i in b.Items){var row=await db.OwnedItems.SingleOrDefaultAsync(x=>x.Id==i.OwnedItemId&&x.CharacterId==c.Id,ct);if(row is null)db.OwnedItems.Add(new(){Id=i.OwnedItemId,CharacterId=c.Id,ItemDefinitionId=i.HistoricalDefinitionId,Quantity=i.Quantity,RowRevision=i.ItemRevision,CreatedAt=DateTimeOffset.UtcNow});else if(row.RowRevision!=i.ItemRevision){row.RowRevision=i.ItemRevision;row.Quantity=i.Quantity;}}
  await db.SaveChangesAsync(ct);
  // Only death-observed equipment intents may change this set; normal customizations preserve it.
  if(!old.Session.Equipment.OrderBy(e=>e.Slot).SequenceEqual(b.Equipment.OrderBy(e=>e.Slot))){var existing=await db.Equipment.Where(e=>e.CharacterId==c.Id).ToListAsync(ct);db.Equipment.RemoveRange(existing);await db.SaveChangesAsync(ct);db.Equipment.AddRange(b.Equipment.Select(e=>new EquipmentRow{CharacterId=c.Id,SlotCode=e.Slot,OwnedItemId=e.OwnedItemId,EquippedAt=DateTimeOffset.UtcNow}));}
  foreach(var i in b.Advanced!.Instances){var row=await db.Set<AdvancedItemRow>().SingleOrDefaultAsync(r=>r.ItemId==i.OwnedItemId,ct);if(row is null){row=new(){ItemId=i.OwnedItemId,CharacterId=c.Id};db.Add(row);}row.Snapshot=AdvancedCodec.Write(i);row.GenerationHash=i.Generated is null?null:AdvancedCodec.Hash(i.Generated);}
  var previousSockets=await db.Set<AdvancedSocketRow>().Where(s=>s.CharacterId==c.Id).ToListAsync(ct);
  db.RemoveRange(previousSockets.Where(s=>!b.Advanced.Sockets.Any(n=>n.EquipmentId==s.ItemId&&n.SocketIndex==s.SocketIndex&&n.GemId==s.GemId)));await db.SaveChangesAsync(ct);
  foreach(var s in b.Advanced.Sockets.Where(s=>!previousSockets.Any(p=>p.ItemId==s.EquipmentId&&p.SocketIndex==s.SocketIndex&&p.GemId==s.GemId)))db.Add(new AdvancedSocketRow{CharacterId=c.Id,ItemId=s.EquipmentId,SocketIndex=s.SocketIndex,GemId=s.GemId});
  foreach(var archived in next.Runs.Where(r=>!r.Current)){
    var oldRun=await db.Set<AdvancedRunRow>().SingleOrDefaultAsync(r=>r.Id==archived.Id,ct);if(oldRun is not null){oldRun.Current=false;oldRun.Snapshot=AdvancedCodec.Write(archived);}
  }
  await db.SaveChangesAsync(ct);
  foreach(var run in next.Runs){var row=await db.Set<AdvancedRunRow>().SingleOrDefaultAsync(r=>r.Id==run.Id,ct);if(row is null){row=new(){Id=run.Id,CharacterId=c.Id,PolicyId=policy};db.Add(row);}row.Current=run.Current;row.Snapshot=AdvancedCodec.Write(run);}
  // Database FKs remain immediate. Materialize parent rows before dependents in this same transaction.
  await db.SaveChangesAsync(ct);
  foreach(var drop in next.Drops){var row=await db.Set<AdvancedDropRow>().SingleOrDefaultAsync(r=>r.Id==drop.Id,ct);if(row is null){row=new(){Id=drop.Id,CharacterId=c.Id,RunId=drop.RunId,SpawnKey=drop.SpawnKey,GenerationHash=AdvancedCodec.Hash(drop.Item)};db.Add(row);}row.Claimed=drop.Claimed;row.Snapshot=AdvancedCodec.Write(drop);}
 }
}
