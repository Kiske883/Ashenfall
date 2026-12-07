using System.Text.Json.Serialization;
using Ashenfall.Combat;
namespace Ashenfall.Domain;

public sealed record WorldPoint(decimal X,decimal Y,decimal Z)
{
    public bool In(WorldBounds b)=>X>=b.Minimum.X&&X<=b.Maximum.X&&Y>=b.Minimum.Y&&Y<=b.Maximum.Y&&Z>=b.Minimum.Z&&Z<=b.Maximum.Z;
    public bool Near(WorldPoint p,decimal radius,decimal vertical)=>Math.Abs(Y-p.Y)<=vertical&&(X-p.X)*(X-p.X)+(Z-p.Z)*(Z-p.Z)<=radius*radius;
}
public sealed record WorldBounds(WorldPoint Minimum,WorldPoint Maximum);
public sealed record EncounterSpawnPolicy(string Key,string EnemyCode,WorldPoint Anchor);
public sealed record WeightedItemPolicy(string GenerationVersion,int Weight);
public sealed record EquipmentXpRule(string Slot,long Experience);
public sealed record EnemyRewardPolicy(string EnemyCode,long CharacterExperience,long EquipmentExperience,int DropBasisPoints,IReadOnlyList<WeightedItemPolicy> Choices,IReadOnlyList<EquipmentXpRule>? EquipmentDistribution=null);
public sealed record AdvancedGameplayPolicy(int SchemaVersion,string Version,string CatalogHash,string MapKey,int MapRevision,WorldBounds Bounds,
    decimal PickupRadius,decimal VerticalTolerance,IReadOnlyList<EncounterSpawnPolicy> Spawns,IReadOnlyList<EnemyRewardPolicy> Rewards,
    IReadOnlyList<EquipmentGenerationPolicy> Generators);
public sealed record ItemExperienceAward(Guid ItemId,long Awarded,int PreviousLevel,int Level);
public sealed record EncounterSpawnState(string Key,string EnemyCode,WorldPoint Anchor,bool Defeated,IReadOnlyList<Guid> ExperienceRecipients,IReadOnlyList<ItemExperienceAward>? ItemAwards=null,string LootResult="pending",Guid? DropId=null,int? DropRoll=null);
public sealed record EncounterRunState(Guid Id,string PolicyHash,bool Current,IReadOnlyList<EncounterSpawnState> Spawns);
public sealed record GroundLootState(Guid Id,Guid RunId,string SpawnKey,WorldPoint Position,GeneratedItem Item,bool Claimed);
public sealed record AdvancedWorld(SessionBootstrap Session,IReadOnlyList<EncounterRunState> Runs,IReadOnlyList<GroundLootState> Drops,IReadOnlyList<AdvancedOperationReceipt> Receipts);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AdvancedCommand(int SchemaVersion,Guid OperationId,string Kind,long ExpectedRevision,long ExpectedItemRevision,long ExpectedGemRevision,
    string CatalogHash,Guid RunId,string SpawnKey,Guid ItemId,Guid GemId,int SocketIndex,string? CustomName,WorldPoint Position,
    IReadOnlyList<SessionEquipment> EquipmentAtDefeat);
public sealed record AdvancedOutcome(int SchemaVersion,Guid CharacterId,Guid OperationId,string RequestHash,string Kind,long Revision,
    Guid RunId,Guid ItemId,long CharacterExperienceAwarded,IReadOnlyList<Guid> EquipmentExperienceRecipients,string Message,IReadOnlyList<ItemExperienceAward>? ItemAwards=null);
public sealed record AdvancedOperationReceipt(Guid OperationId,string RequestHash,AdvancedOutcome Outcome);
public sealed record AdvancedCatalogData(IReadOnlyList<SessionDefinition> Definitions,IReadOnlyList<ItemModifier> Modifiers,IReadOnlyList<WeaponTiming> Weapons,IReadOnlyList<DefinitionMapping>? Mappings=null,string? CompatiblePolicyHash=null);
public sealed record AdvancedCapabilities(int SchemaVersion,bool Enabled,bool RewardsEnabled);
public sealed record AdvancedReadModel(int SchemaVersion,Guid CharacterId,SessionBootstrap Bootstrap,IReadOnlyList<EncounterRunState> Runs,IReadOnlyList<GroundLootState> Drops,AdvancedGameplayPolicy? Policy=null);
public sealed class AdvancedConflictException(string code):InvalidOperationException(code){public string Code {get;}=code;}

/// <summary>Copy-on-write transaction body. The caller must commit its result atomically, never individual sub-operations.</summary>
public static class AdvancedGameplay
{
    static void Check(bool ok,string code){if(!ok)throw new AdvancedConflictException(code);}
    public static void ValidatePolicy(AdvancedGameplayPolicy p)
    {
        Check(p.SchemaVersion==1&&p.Version.Length is >=1 and <=64&&p.CatalogHash.Length==64,"invalid_policy");
        Check(p.MapKey.Length is >=1 and <=64&&p.MapRevision>0&&p.PickupRadius is >0 and <=5&&p.VerticalTolerance is >0 and <=2,"invalid_map_policy");
        Check(p.Bounds.Minimum.X<p.Bounds.Maximum.X&&p.Bounds.Minimum.Z<p.Bounds.Maximum.Z&&p.Bounds.Minimum.Y<p.Bounds.Maximum.Y&&new[]{p.Bounds.Minimum,p.Bounds.Maximum}.All(x=>Math.Abs(x.X)<=100000&&Math.Abs(x.Y)<=100000&&Math.Abs(x.Z)<=100000),"invalid_bounds");
        Check(p.Spawns.Count is >=1 and <=32&&p.Spawns.Select(x=>x.Key).Distinct().Count()==p.Spawns.Count&&p.Generators.Count is >=1 and <=64&&p.Generators.Select(g=>g.Version).Distinct().Count()==p.Generators.Count,"invalid_policy_entries");
        foreach(var g in p.Generators)EquipmentGeneration.Validate(g);
        Check(p.Rewards.Select(r=>r.EnemyCode).Distinct().Count()==p.Rewards.Count,"ambiguous_reward");
        foreach(var s in p.Spawns)Check(s.Key.Length is >=1 and <=64&&s.Anchor.In(p.Bounds)&&p.Rewards.Count(r=>r.EnemyCode==s.EnemyCode)==1,"invalid_spawn");
        foreach(var r in p.Rewards){if(r.EquipmentDistribution is {} distribution)Check(distribution.Count<=7&&distribution.Select(x=>x.Slot).Distinct().Count()==distribution.Count&&distribution.All(x=>GameSession.Slots.Contains(x.Slot)&&x.Experience is >=0 and <=1000000000),"invalid_equipment_xp_distribution");Check(r.CharacterExperience is >=0 and <=1000000000&&r.EquipmentExperience is >=0 and <=1000000000&&r.DropBasisPoints is >=0 and <=10000,"invalid_reward");Check(r.Choices.Count is >=1 and <=64&&r.Choices.All(c=>c.Weight is >0 and <=1000000&&p.Generators.Count(g=>g.Version==c.GenerationVersion)==1),"invalid_loot_choices");}
    }
    public static void ValidateCatalog(AdvancedGameplayPolicy p,SessionBootstrap b,AdvancedCatalogData data)
        =>ValidateCatalog(p,b.Catalog.Hash,data,b.Physical!.Enemies.Select(e=>e.Code));
    public static void ValidateCatalog(AdvancedGameplayPolicy p,string catalogHash,AdvancedCatalogData data,IEnumerable<string> enemyCodes)
    {
        ValidatePolicy(p);Check(p.CatalogHash==catalogHash||data.CompatiblePolicyHash==AdvancedCodec.Hash(p),"policy_catalog_conflict");
        foreach(var g in p.Generators){var target=data.Mappings?.SingleOrDefault(m=>m.HistoricalId==g.DefinitionId)?.EffectiveId??g.DefinitionId;var d=data.Definitions.SingleOrDefault(x=>x.Id==target);Check(d is not null&&d.Code==g.DefinitionCode&&d.Category==g.Category&&d.EquipSlot==g.EquipSlot&&d.HandRequirement==g.HandRequirement&&d.Stackable==g.Stackable&&d.MaximumStack==g.MaximumStack,"generation_definition_conflict");}
        Check(p.Spawns.All(s=>enemyCodes.Contains(s.EnemyCode)),"enemy_policy_conflict");
    }
    public static SessionBootstrap Recalculate(SessionBootstrap b)
    {var c=GameSession.Calculate(b,b.Equipment);var n=b with{EffectiveStats=c.Stats,Combat=c.Combat};GameSession.Validate(n,n.Character.Id);return n;}
    public static void ValidateRun(EncounterRunState run,AdvancedGameplayPolicy policy,IReadOnlyList<GroundLootState> drops)
    {
        ValidatePolicy(policy);Check(run.Id!=Guid.Empty&&run.PolicyHash==AdvancedCodec.Hash(policy)&&run.Spawns.Count==policy.Spawns.Count&&run.Spawns.Select(s=>s.Key).Distinct().Count()==run.Spawns.Count,"invalid_run_integrity");
        Check(drops.All(d=>d.RunId==run.Id)&&drops.Select(d=>d.Id).Distinct().Count()==drops.Count&&drops.Select(d=>d.Item.GenerationId).Distinct().Count()==drops.Count,"invalid_drop_identity");
        foreach(var spawn in run.Spawns){var authored=policy.Spawns.Single(s=>s.Key==spawn.Key);Check(spawn.EnemyCode==authored.EnemyCode&&spawn.Anchor==authored.Anchor,"invalid_spawn_provenance");var children=drops.Where(d=>d.SpawnKey==spawn.Key).ToArray();
            if(!spawn.Defeated){Check(spawn.LootResult=="pending"&&spawn.DropId is null&&spawn.DropRoll is null&&spawn.ExperienceRecipients.Count==0&&(spawn.ItemAwards?.Count??0)==0&&children.Length==0,"invalid_pending_spawn");continue;}
            var rule=policy.Rewards.Single(r=>r.EnemyCode==spawn.EnemyCode);Check(spawn.DropRoll is >=1 and <=10000&&spawn.ItemAwards is not null&&spawn.ExperienceRecipients.Distinct().Count()==spawn.ExperienceRecipients.Count,"invalid_defeat_outcome");
            Check(spawn.ItemAwards!.Select(a=>a.ItemId).Order().SequenceEqual(spawn.ExperienceRecipients.Order())&&spawn.ItemAwards!.All(a=>a.ItemId!=Guid.Empty&&a.Awarded>=0&&a.PreviousLevel>=1&&a.Level>=a.PreviousLevel&&a.Level<=100),"invalid_item_xp_outcome");
            bool generated=spawn.DropRoll<=rule.DropBasisPoints;Check(generated?spawn.LootResult=="drop"&&spawn.DropId is not null&&children.Length==1:spawn.LootResult=="no_drop"&&spawn.DropId is null&&children.Length==0,"invalid_loot_outcome");
            if(generated){var drop=children.Single();Check(drop.Id!=Guid.Empty&&drop.Id==spawn.DropId&&drop.Position.In(policy.Bounds),"invalid_drop_provenance");var generator=policy.Generators.Single(g=>AdvancedCodec.Hash(g)==drop.Item.GenerationPolicyHash);Check(rule.Choices.Any(c=>c.GenerationVersion==generator.Version),"invalid_drop_choice");EquipmentGeneration.ValidateProvenance(drop.Item,generator);}
        }
        Check(drops.All(d=>run.Spawns.Any(s=>s.Key==d.SpawnKey)),"unknown_drop_spawn");
    }
    public static (AdvancedWorld World,AdvancedOutcome Outcome) Apply(AdvancedWorld source,AdvancedCommand request,AdvancedGameplayPolicy policy,
        AdvancedCatalogData catalog,ICombatRandom random,bool rewardsEnabled,Func<Guid>? identifiers=null)
    {
        var r=AdvancedCodec.Copy(request);Check(r.SchemaVersion==1&&r.OperationId!=Guid.Empty&&r.ExpectedRevision>=1&&r.EquipmentAtDefeat.Count<=7,"invalid_command");
        bool reward=r.Kind is "begin" or "advance" or "defeat" or "pickup";
        Check(!reward||rewardsEnabled,"rewards_disabled");string hash=AdvancedCodec.Hash(r);
        var existing=source.Receipts.SingleOrDefault(x=>x.OperationId==r.OperationId);
        if(existing is not null){Check(existing.RequestHash==hash&&existing.Outcome.CharacterId==source.Session.Character.Id,"operation_payload_conflict");return(source,existing.Outcome);}
        var w=AdvancedCodec.Copy(source);var b=w.Session;Check(b.Advanced is not null&&b.ContractVersion==2,"advanced_capability_required");
        Check(b.Character.Revision==r.ExpectedRevision,"revision_conflict");Check(b.Catalog.Hash==r.CatalogHash,"catalog_conflict");
        var runs=w.Runs.ToList();var drops=w.Drops.ToList();var items=b.Items.ToList();var instances=b.Advanced!.Instances.ToList();var sockets=b.Advanced.Sockets.ToList();
        var gear=b.Equipment.ToArray();Guid runId=r.RunId,itemId=r.ItemId;long awarded=0;var recipients=new List<Guid>();var itemAwards=new List<ItemExperienceAward>();bool changed=false;
        Guid Next()=>identifiers?.Invoke()??Guid.NewGuid();
        ItemInstanceState Instance(Guid id)=>instances.SingleOrDefault(x=>x.OwnedItemId==id)??new(id,null,0,null,items.Single(i=>i.OwnedItemId==id).ItemRevision);
        void Update(ItemInstanceState s){instances.RemoveAll(x=>x.OwnedItemId==s.OwnedItemId);instances.Add(s);var i=items.Single(x=>x.OwnedItemId==s.OwnedItemId);items[items.IndexOf(i)]=i with{ItemRevision=s.Revision};changed=true;}
        void ItemRevision(Guid id,long expected){Check(items.Single(x=>x.OwnedItemId==id).ItemRevision==expected,"item_revision_conflict");}
        switch(r.Kind){
        case "begin":case "advance": {
            ValidateCatalog(policy,b,catalog);var current=runs.SingleOrDefault(x=>x.Current);
            if(r.Kind=="begin"&&current is not null){runId=current.Id;break;}
            if(r.Kind=="advance"){Check(current is not null&&current.Id==r.RunId&&current.Spawns.All(s=>s.Defeated)&&!drops.Any(d=>d.RunId==current.Id&&!d.Claimed),"encounter_not_complete");runs[runs.IndexOf(current!)]=current! with{Current=false};}
            else Check(current is null,"current_run_exists");
            runId=Next();runs.Add(new(runId,AdvancedCodec.Hash(policy),true,policy.Spawns.Select(s=>new EncounterSpawnState(s.Key,s.EnemyCode,s.Anchor,false,Array.Empty<Guid>())).ToArray()));changed=true;break;
        }
        case "defeat": {
            var run=runs.Single(x=>x.Id==r.RunId);Check(run.PolicyHash==AdvancedCodec.Hash(policy),"policy_conflict");var spawn=run.Spawns.Single(s=>s.Key==r.SpawnKey);
            if(spawn.Defeated){recipients.AddRange(spawn.ExperienceRecipients);itemAwards.AddRange(spawn.ItemAwards??[]);break;}Check(run.Current,"archived_encounter");ValidateCatalog(policy,b,catalog);
            // Death-observed snapshot is an explicit, owned equipment intent. Later local swaps cannot alter these recipients.
            GameSession.ValidateEquipment(b,r.EquipmentAtDefeat);gear=r.EquipmentAtDefeat.OrderBy(e=>e.Slot).ToArray();
            var rule=policy.Rewards.Single(x=>x.EnemyCode==spawn.EnemyCode);awarded=rule.CharacterExperience;
            b=b with{Character=b.Character with{Values=b.Character.Values with{Experience=checked(b.Character.Values.Experience+awarded)}}};
            foreach(var e in gear){var before=Instance(e.OwnedItemId);if(before.Generated is not {ReceivesExperience:true,Kind:"equipment"})continue;var after=EquipmentGeneration.Award(before,rule.EquipmentDistribution?.SingleOrDefault(x=>x.Slot==e.Slot)?.Experience??rule.EquipmentExperience);recipients.Add(e.OwnedItemId);itemAwards.Add(new(e.OwnedItemId,after.Experience-before.Experience,EquipmentGeneration.Level(before),EquipmentGeneration.Level(after)));if(after!=before)Update(after);}
            Guid? generatedDrop=null;int roll=random.NextIntInclusive(1,10000);Check(roll is >=1 and <=10000,"invalid_random");
            if(roll<=rule.DropBasisPoints){int total=rule.Choices.Sum(c=>c.Weight),pick=random.NextIntInclusive(1,total);Check(pick>=1&&pick<=total,"invalid_random");var choice=rule.Choices[0];foreach(var c in rule.Choices){choice=c;pick-=c.Weight;if(pick<=0)break;}
                var generated=EquipmentGeneration.Generate(policy.Generators.Single(g=>g.Version==choice.GenerationVersion),random,Next());
                // Client performs navigation projection; backend bounds-checks the report and has a manifest fallback.
                var position=r.Position.In(policy.Bounds)?r.Position:spawn.Anchor;generatedDrop=Next();drops.Add(new(generatedDrop.Value,run.Id,spawn.Key,position,generated,false));
            }
            var states=run.Spawns.Select(s=>s.Key==spawn.Key?s with{Defeated=true,ExperienceRecipients=recipients.ToArray(),ItemAwards=itemAwards.ToArray(),LootResult=generatedDrop is null?"no_drop":"drop",DropId=generatedDrop,DropRoll=roll}:s).ToArray();runs[runs.IndexOf(run)]=run with{Spawns=states};changed=true;break;
        }
        case "pickup": {
            var drop=drops.Single(d=>d.Id==r.ItemId);Check(drop.RunId==r.RunId,"drop_run_conflict");runId=drop.RunId;itemId=drop.Item.GenerationId;
            if(drop.Claimed)break;
            Check(r.Position.In(policy.Bounds)&&r.Position.Near(drop.Position,policy.PickupRadius,policy.VerticalTolerance),"pickup_out_of_range");
            var mapped=catalog.Mappings?.SingleOrDefault(m=>m.HistoricalId==drop.Item.DefinitionId)?.EffectiveId??drop.Item.DefinitionId;
            var d=catalog.Definitions.SingleOrDefault(d=>d.Id==mapped);Check(d is not null,"unmapped_generated_definition");
            Check(!items.Any(i=>i.OwnedItemId==itemId),"generated_identity_conflict");
            items.Add(new(itemId,d!.Id,d.Id,1,1));instances.Add(new(itemId,drop.Item,0,null,1));drops[drops.IndexOf(drop)]=drop with{Claimed=true};changed=true;break;
        }
        case "rename": {
            ItemRevision(itemId,r.ExpectedItemRevision);var definition=b.Definitions.Single(d=>d.Id==items.Single(i=>i.OwnedItemId==itemId).EffectiveDefinitionId);Check(definition.Category is "weapon" or "armor","name_not_supported");
            var state=Instance(itemId);var name=EquipmentGeneration.Name(r.CustomName);if(state.CustomName!=name)Update(state with{CustomName=name,Revision=checked(state.Revision+1)});break;
        }
        case "insert":case "extract": {
            ItemRevision(itemId,r.ExpectedItemRevision);var host=Instance(itemId);Check(host.Generated is {Kind:"equipment"}&&r.SocketIndex>=0&&r.SocketIndex<host.Generated.SocketCount,"invalid_socket");
            var occupied=sockets.SingleOrDefault(s=>s.EquipmentId==itemId&&s.SocketIndex==r.SocketIndex);
            if(r.Kind=="insert"){
                ItemRevision(r.GemId,r.ExpectedGemRevision);var gem=Instance(r.GemId);Check(gem.Generated is {Kind:"gem"}&&host.Generated!.AllowedGemTags.Contains(gem.Generated.GemTag)&&occupied is null&&!sockets.Any(s=>s.GemId==r.GemId)&&!gear.Any(e=>e.OwnedItemId==r.GemId),"incompatible_or_occupied_socket");
                sockets.Add(new(itemId,r.SocketIndex,r.GemId));Update(gem with{Revision=checked(gem.Revision+1)});
            }else {Check(occupied is not null,"empty_socket");ItemRevision(occupied!.GemId,r.ExpectedGemRevision);var gem=Instance(occupied.GemId);sockets.Remove(occupied);Update(gem with{Revision=checked(gem.Revision+1)});}
            Update(host with{Revision=checked(host.Revision+1)});break;
        }
        default:throw new AdvancedConflictException("unsupported_command");
        }
        var ids=items.Select(i=>i.EffectiveDefinitionId).Distinct().ToArray();
        b=b with{Items=items.OrderBy(i=>i.OwnedItemId).ToArray(),Equipment=gear,Definitions=catalog.Definitions.Where(d=>ids.Contains(d.Id)).OrderBy(d=>d.Id).ToArray(),Modifiers=catalog.Modifiers.Where(m=>ids.Contains(m.ItemDefinitionId)).ToArray(),
            Physical=b.Physical! with{Weapons=catalog.Weapons.Where(t=>ids.Contains(t.ItemDefinitionId)).ToArray()},Advanced=new(1,instances.OrderBy(i=>i.OwnedItemId).ToArray(),sockets.OrderBy(s=>s.EquipmentId).ThenBy(s=>s.SocketIndex).ToArray()),
            Character=b.Character with{Revision=changed?checked(b.Character.Revision+1):b.Character.Revision}};
        b=Recalculate(b);var outcome=new AdvancedOutcome(1,b.Character.Id,r.OperationId,hash,r.Kind,b.Character.Revision,runId,itemId,awarded,recipients.ToArray(),"committed",itemAwards.ToArray());
        var next=new AdvancedWorld(b,runs,drops,w.Receipts.Append(new(r.OperationId,hash,outcome)).ToArray());return(AdvancedCodec.Copy(next),outcome);
    }
}
