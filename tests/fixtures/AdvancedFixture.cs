#nullable enable
using System;
using System.Linq;
using Ashenfall.Domain;
namespace Ashenfall.Validation;
// Offline fixture only. Never published, never a runtime fallback.
public static class AdvancedFixture
{
 public static readonly Guid Gem=Guid.Parse("ee000000-0000-0000-0000-000000000021");
 public static EquipmentGenerationPolicy Generator(Guid definition,string code,string category,string? slot,short? hand,string kind="equipment")=>new(1,"synthetic-"+code,definition,code,category,slot,hand,false,1,kind,kind=="gem"?"ruby":"",new[]{"ruby"},1,new(1,2),new("synthetic-curve-v1",new long[]{0,10,30,60,100},new[]{new NumericValue(kind=="gem"?"armor":"min_damage","flat",kind=="gem"?0:1),new NumericValue("max_damage","flat",kind=="gem"?0:1)}),
  kind=="gem"?new[]{new StatRange("armor","flat",new(2,4))}:category=="weapon"?new[]{new StatRange("min_damage","flat",new(8,10)),new StatRange("max_damage","flat",new(13,16))}:new[]{new StatRange("armor","flat",new(10,15))},
  kind=="gem"?new[]{new RarityPolicy("normal",1,new(0,0),new(0,0),new(2,5),Array.Empty<string>())}:new[]{
   new RarityPolicy("normal",60,new(0,0),new(0,1),new(2,5),Array.Empty<string>()),new RarityPolicy("magic",25,new(1,1),new(1,2),new(2,5),new[]{"sturdy","vital"}),new RarityPolicy("extraordinary",12,new(2,2),new(1,2),new(2,5),new[]{"sturdy","vital"}),new RarityPolicy("legendary",3,new(2,2),new(2,2),new(3,5),new[]{"sturdy","vital"})},
  kind=="gem"?Array.Empty<EnchantmentPolicy>():new[]{new EnchantmentPolicy("sturdy","numeric","armor","flat",new(1,3),1,"armor"),new EnchantmentPolicy("vital","numeric","max_health","flat",new(2,5),1,"health")},kind!="gem",category=="weapon"?new(1400,774):null);
 public static (AdvancedWorld World,AdvancedGameplayPolicy Policy,AdvancedCatalogData Catalog) Create()
 {
  var b=PhysicalSessionFixture.Create() with{Advanced=new(1,Array.Empty<ItemInstanceState>(),Array.Empty<GemOccupancy>())};
  var data=new AdvancedCatalogData(b.Definitions.Append(new SessionDefinition(Gem,"test_ruby","Synthetic ruby","consumable","common",false,1,null,null,null)).ToArray(),b.Modifiers,b.Physical!.Weapons);
  var policy=new AdvancedGameplayPolicy(1,"synthetic-rewards-v1",b.Catalog.Hash,"preview",1,new(new(-20,-2,-20),new(20,5,20)),2,.75m,new[]{new EncounterSpawnPolicy("guardian","fallen_guardian",new(0,0,-5))},new[]{new EnemyRewardPolicy("fallen_guardian",25,10,3000,new[]{new WeightedItemPolicy("synthetic-guardian_sword",1)})},new[]{Generator(PhysicalSessionFixture.Sword,"guardian_sword","weapon","main_hand",1),Generator(Gem,"test_ruby","consumable",null,null,"gem")});
  return(new(b,Array.Empty<EncounterRunState>(),Array.Empty<GroundLootState>(),Array.Empty<AdvancedOperationReceipt>()),policy,data);
 }
 public static readonly Guid StartingSword=Guid.Parse("ee000000-0000-0000-0000-000000001011"),StartingShield=Guid.Parse("ee000000-0000-0000-0000-000000001013"),StartingGem=Guid.Parse("ee000000-0000-0000-0000-000000001021"),SpareSword=Guid.Parse("ee000000-0000-0000-0000-000000001014");
 sealed class MaxRandom:Ashenfall.Combat.ICombatRandom{public int NextIntInclusive(int a,int b)=>b;public double NextUnit()=>.99;}
 public static AdvancedWorld WithItems(AdvancedWorld w,AdvancedGameplayPolicy p,AdvancedCatalogData data)
 {
  var sword=p.Generators[0] with{InitialLevel=new(1,1),Rarities=p.Generators[0].Rarities.Where(r=>r.Id=="legendary").ToArray()};
  var shield=Generator(PhysicalSessionFixture.Shield,"test_shield","armor","off_hand",null) with{InitialLevel=new(1,1)};
  var generated=new[]{EquipmentGeneration.Generate(sword,new MaxRandom(),StartingSword),EquipmentGeneration.Generate(shield,new MaxRandom(),StartingShield),EquipmentGeneration.Generate(p.Generators[1],new MaxRandom(),StartingGem),EquipmentGeneration.Generate(sword,new MaxRandom(),SpareSword)};
  var b=w.Session with{Items=w.Session.Items.Concat(generated.Select(g=>new SessionItem(g.GenerationId,g.DefinitionId,g.DefinitionId,1,1))).ToArray(),Definitions=data.Definitions,
   Advanced=new(1,generated.Select(g=>new ItemInstanceState(g.GenerationId,g,0,null,1)).ToArray(),[]),Equipment=[new("main_hand",StartingSword),new("off_hand",StartingShield)]};return w with{Session=AdvancedGameplay.Recalculate(b)};
 }
 public static AdvancedCommand Command(AdvancedWorld w,string kind,Guid item=default,Guid gem=default,int socket=0,string? name=null)=>new(1,Guid.NewGuid(),kind,w.Session.Character.Revision,w.Session.Items.SingleOrDefault(i=>i.OwnedItemId==item)?.ItemRevision??0,w.Session.Items.SingleOrDefault(i=>i.OwnedItemId==gem)?.ItemRevision??0,w.Session.Catalog.Hash,w.Runs.SingleOrDefault(r=>r.Current)?.Id??Guid.Empty,"guardian",item,gem,socket,name,new(0,0,-5),w.Session.Equipment);
}
