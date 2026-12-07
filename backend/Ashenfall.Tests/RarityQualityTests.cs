using Ashenfall.Combat;
using Ashenfall.Domain;
using Ashenfall.Validation;
using Xunit;
namespace Ashenfall.Tests;
public sealed class RarityQualityTests
{
 sealed class Boundary(bool maximum):ICombatRandom{public int NextIntInclusive(int a,int b)=>maximum?b:a;public double NextUnit()=>.9;}
 sealed class Seeded:ICombatRandom{readonly Random random=new(42);public int NextIntInclusive(int a,int b)=>random.Next(a,b+1);public double NextUnit()=>random.NextDouble();}
 [Fact] public void LegacyPolicySerializationAndHashRemainStable(){var p=AdvancedFixture.Create().Policy;string encoded=AdvancedCodec.Write(p);Assert.DoesNotContain("baseQualityPercent",encoded);Assert.Equal(encoded,AdvancedCodec.Write(AdvancedCodec.Read<AdvancedGameplayPolicy>(encoded)));}
 [Theory][InlineData(20)][InlineData(40)]
 public void QualityBandsAreNonoverlappingAndPreserveRequirementsAndProgression(int anchor){
  var source=AdvancedFixture.Create().Policy.Generators[0];var bands=new[]{new IntRange(100,115),new(120,140),new(145,170),new(180,220)};decimal previous=-1;
  for(int n=0;n<4;n++){
   var tier=source.Rarities.Single(r=>r.Id==EquipmentGeneration.Rarities[n]) with{BaseQualityPercent=bands[n]};
   var p=source with{BaseStats=[new("min_damage","flat",new(anchor,anchor)),new("max_damage","flat",new(anchor,anchor))],Rarities=[tier]};
   var low=EquipmentGeneration.Generate(p,new Boundary(false),Guid.NewGuid());var high=EquipmentGeneration.Generate(p,new Boundary(true),Guid.NewGuid());
   EquipmentGeneration.ValidateProvenance(low,p);EquipmentGeneration.ValidateProvenance(high,p);
   decimal min=low.BaseStats.Min(s=>s.Amount),max=high.BaseStats.Max(s=>s.Amount);Assert.True(min>previous);Assert.True(max>min);previous=max;
   Assert.Equal(source.RequiredCharacterLevel,low.RequiredCharacterLevel);Assert.Equal(AdvancedCodec.Hash(source.Progression),AdvancedCodec.Hash(low.Progression));
  }
 }
 [Fact] public void QualityRoundsAwayFromZeroAndInvalidPolicyFails(){Assert.Equal(11,EquipmentGeneration.Quality(10,105));var p=AdvancedFixture.Create().Policy.Generators[0];Assert.Throws<ArgumentException>(()=>EquipmentGeneration.Validate(p with{Rarities=[p.Rarities[0] with{BaseQualityPercent=new(0,100)}]}));}
 [Fact] public void PlayerInspectionContainsNoHashesOrSocketIdentitiesAndLooseGemsHaveTheirOwnKind(){var store=new AdvancedSyntheticStore();var view=Ashenfall.Inventory.SessionInventoryProjection.Create(store.Snapshot.Session);Assert.Contains(view.Items,i=>i.IsGem);foreach(var item in view.Items){Assert.DoesNotContain("Generation policy",item.Inspection??"");Assert.DoesNotContain(item.OwnedItemId.ToString(),item.Inspection??"");}}
 [Theory][InlineData("normal",100,115)][InlineData("magic",120,140)][InlineData("extraordinary",145,170)][InlineData("legendary",180,220)]
 public void SeededQualitySamplingVariesWithinEveryRarityAndRetainsProvenance(string rarity,int lo,int hi){var source=AdvancedFixture.Create().Policy.Generators[0];var p=source with{BaseStats=[new("min_damage","flat",new(20,20)),new("max_damage","flat",new(20,20))],Rarities=[source.Rarities.Single(r=>r.Id==rarity) with{BaseQualityPercent=new(lo,hi)}]};var rng=new Seeded();var samples=Enumerable.Range(0,100).Select(_=>EquipmentGeneration.Generate(p,rng,Guid.NewGuid())).ToArray();Assert.True(samples.Select(g=>AdvancedCodec.Hash(g.BaseStats)).Distinct().Count()>1);foreach(var g in samples)EquipmentGeneration.ValidateProvenance(g,p);}
}
