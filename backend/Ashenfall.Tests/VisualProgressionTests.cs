using Ashenfall.Domain;
using Ashenfall.Inventory;
using Xunit;

namespace Ashenfall.Tests;
public sealed class VisualProgressionTests
{
    [Theory]
    [InlineData("normal","E5E7EB")][InlineData("magic","3399FF")]
    [InlineData("extraordinary","C05CFF")][InlineData("legendary","FFBC38")]
    public void Rarity_has_shared_high_contrast_identity(string rarity,string hex)=>Assert.Equal(hex,ItemVisualIdentity.Rarity(rarity));
    [Theory]
    [InlineData("strength","FF4141")][InlineData("vitality","398CFF")][InlineData("critical_chance","2CDB70")]
    public void Gem_attribute_color_is_independent_of_rarity(string family,string hex)=>Assert.Equal(hex,ItemVisualIdentity.GemColor(family));
    static SessionLevel[] Levels()=>Enumerable.Range(1,20).Select(l=>new SessionLevel(l,50L*l*(l-1),0,0,0,0,0,0,0)).ToArray();
    [Theory]
    [InlineData(0,1,0,100,100,false)] [InlineData(100,2,0,200,200,false)]
    [InlineData(275,2,175,200,25,false)] [InlineData(300,3,0,300,300,false)]
    [InlineData(19000,20,0,0,0,true)] [InlineData(20000,20,0,0,0,true)]
    public void Progress_uses_authoritative_thresholds(long xp,int level,long earned,long required,long remaining,bool max)
    {
        var p=CharacterExperienceProgress.Calculate(xp,Levels());
        Assert.Equal((level,xp,earned,required,remaining,max),(p.Level,p.Total,p.Earned,p.Required,p.Remaining,p.Maximum));
        Assert.InRange(p.Percent,0,100);
    }
    [Fact] public void Invalid_thresholds_are_rejected()=>Assert.Throws<ArgumentException>(()=>CharacterExperienceProgress.Calculate(100,[Levels()[0],Levels()[0]]));
    [Fact] public void Gem_family_comes_from_metadata_not_display_name()
    {
        var fixture=Ashenfall.Validation.AdvancedFixture.Create();
        var world=Ashenfall.Validation.AdvancedFixture.WithItems(fixture.World,fixture.Policy,fixture.Catalog);
        var gem=world.Session.Advanced!.Instances.Single(i=>i.OwnedItemId==Ashenfall.Validation.AdvancedFixture.StartingGem).Generated!;
        Assert.Null(ItemVisualIdentity.GemFamily(gem)); // legacy ruby modifies armor, not an invented strength gem
        Assert.Equal("vitality",ItemVisualIdentity.GemFamily(gem with{GemTag="vitality"}));
        Assert.Equal("strength",ItemVisualIdentity.GemFamily(gem with{BaseStats=[new("strength","flat",2)]}));
        Assert.Null(ItemVisualIdentity.GemFamily(gem with{Kind="equipment",GemTag="strength"}));
        Assert.Equal("critical_chance",ItemVisualIdentity.GemFamily(gem with{GemTag="critical",BaseStats=[new("critical_chance","flat",2)]}));
    }
    [Fact] public void Historical_policy_requires_verified_hash_and_explicit_compatible_mappings()
    {
        var f=Ashenfall.Validation.AdvancedFixture.Create();var old=f.Catalog.Definitions;
        var links=old.Select(d=>new DefinitionMapping(d.Id,Guid.NewGuid())).ToArray();
        var data=f.Catalog with{Definitions=old.Select(d=>d with{Id=links.Single(l=>l.HistoricalId==d.Id).EffectiveId}).ToArray(),Mappings=links};
        string active=new('b',64);string[] enemies=["fallen_guardian"];
        Assert.Throws<AdvancedConflictException>(()=>AdvancedGameplay.ValidateCatalog(f.Policy,active,data,enemies));
        data=data with{CompatiblePolicyHash=AdvancedCodec.Hash(f.Policy)};
        AdvancedGameplay.ValidateCatalog(f.Policy,active,data,enemies);
        Assert.Throws<AdvancedConflictException>(()=>AdvancedGameplay.ValidateCatalog(f.Policy,active,data with{Mappings=[]},enemies));
        Assert.Throws<InvalidOperationException>(()=>AdvancedGameplay.ValidateCatalog(f.Policy,active,data with{Mappings=links.Concat(links).ToArray()},enemies));
        Assert.Throws<AdvancedConflictException>(()=>AdvancedGameplay.ValidateCatalog(f.Policy,active,data with{Definitions=data.Definitions.Select(d=>d with{MaximumStack=2}).ToArray()},enemies));
    }
}
