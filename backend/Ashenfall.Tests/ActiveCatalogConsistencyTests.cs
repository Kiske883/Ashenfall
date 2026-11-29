using System.Text.Json;
using Ashenfall.Api.Characters;
using Ashenfall.Api.Catalog.Domain;
using Ashenfall.Api.Catalog.Services;
using Ashenfall.CatalogPublisher;
using Ashenfall.CatalogPublisher.Balance;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ashenfall.Tests;

public sealed class ActiveCatalogConsistencyTests
{
    private static (EffectiveCharacterCatalog View,BalanceState State) Fixture()
    {
        var state=BalanceManagementTests.Fixture(true);
        var plan=BalancePlanner.Plan(state,Guid.NewGuid(),"active-consistency",[new BalanceEdit("modifier/guardian_sword/fixed_damage/flat/amount",8)]);
        var active=BalancePlanner.Materialize(state,plan);
        BalanceManagementTests.ActivateInMemory(state,active);
        var cls=active.Catalog.Classes.Single();
        active.Levels[1]=active.Levels[1] with { AttributePoints=2 };
        active.Hash=active.ComputeHash();
        return (new EffectiveCharacterCatalog(active.Catalog,state.Catalogs.SelectMany(x=>x.Catalog.Classes).ToArray(),
            state.Catalogs.SelectMany(x=>x.Catalog.Items).ToArray(),state.Catalogs.Select(x=>x.Catalog.Release).ToArray(),
            active.Combat,active.Levels,active.Modifiers,active.ClassLinks.Select(x=>(x.SourceId,x.TargetId)).ToArray(),
            active.ItemLinks.Select(x=>(x.SourceId,x.TargetId)).ToArray(),active.Hash),state);
    }
    [Fact] public void InventoryAndSnapshotUseActiveModifiersInsteadOfHistoricalModifiers()
    {
        var (view,state)=Fixture();var character=state.Characters.Single();var item=state.OwnedItems.Single();
        string persistence=JsonSerializer.Serialize(new { state.Characters,state.OwnedItems,state.Equipment });
        var aggregate=CharacterInventoryViewFactory.Create(view,character,state.OwnedItems,state.Equipment);
        var visible=Assert.Single(aggregate.Items);
        Assert.Equal(8,Assert.Single(visible.Modifiers,x=>x.StatCode=="fixed_damage").Amount);
        Assert.Equal(35,aggregate.EffectiveStats.Damage);Assert.Equal(35,aggregate.GameplaySnapshot!.EffectiveStats.FixedDamage);
        Assert.Equal(35,aggregate.GameplaySnapshot.EffectiveStats.MinDamage);Assert.Equal(121,aggregate.EffectiveStats.MaxHealth);
        Assert.Equal(item.ItemDefinitionId,visible.HistoricalDefinitionId);Assert.NotEqual(visible.HistoricalDefinitionId,visible.EffectiveDefinitionId);
        Assert.Equal(character.ClassDefinitionId,aggregate.HistoricalClassId);Assert.NotEqual(aggregate.HistoricalClassId,aggregate.EffectiveClassId);
        Assert.Equal(view.Hash,aggregate.CatalogHash);Assert.Equal(character.RowRevision,aggregate.CharacterRevision);
        Assert.Equal(item.RowRevision,visible.ItemRevision);Assert.True(visible.IsEquipped);
        Assert.Equal(visible.EffectiveDefinitionId,Assert.Single(aggregate.Equipment).EffectiveDefinitionId);
        var fromFactory=GameplaySnapshotV2Factory.Create(character,view.Classes.Single(x=>x.Id==character.ClassDefinitionId),
            view.Releases.Single(x=>x.Id==view.Classes.Single(c=>c.Id==character.ClassDefinitionId).CatalogReleaseId),view.Active,
            view.Combat,view.Progression,view.Modifiers,view.ClassLinks,[item.ItemDefinitionId],view.Hash,view.ItemLinks,view.Items,view.Releases);
        Assert.Equal(aggregate.GameplaySnapshot,fromFactory);
        Assert.Equal(persistence,JsonSerializer.Serialize(new { state.Characters,state.OwnedItems,state.Equipment }));
    }
    [Fact] public void AllocationUsesEffectiveProgressionAndDoesNotRewriteClassIdentity()
    {
        var (view,state)=Fixture();var character=state.Characters.Single();var historical=character.ClassDefinitionId;
        CharacterRules.ValidateAllocation(100,2,0,0,view.Rules(view.ResolveClass(historical).Id));
        Assert.Throws<ArgumentException>(()=>CharacterRules.ValidateAllocation(100,3,0,0,view.Rules(view.ResolveClass(historical).Id)));
        character.AllocatedStrength=2;
        Assert.Equal(2,view.Calculate(character,[state.OwnedItems.Single().ItemDefinitionId]).Stats.Strength);
        Assert.Equal(historical,character.ClassDefinitionId);
    }
    [Fact] public void MissingIncompatibleOrAmbiguousItemMappingsNeverFallBack()
    {
        var (view,state)=Fixture();var id=state.OwnedItems.Single().ItemDefinitionId;
        Assert.Throws<InvalidGameplaySnapshotException>(()=>(view with { ItemLinks=[] }).ResolveItem(id));
        var duplicate=view.ItemLinks.Append(view.ItemLinks.Single(x=>x.SourceId==id)).ToArray();
        Assert.Throws<InvalidGameplaySnapshotException>(()=>(view with { ItemLinks=duplicate }).ResolveItem(id));
        view.Active.Items.Single(x=>x.Id==view.ResolveItem(id).Id).MaxStack=2;
        Assert.Throws<InvalidGameplaySnapshotException>(()=>view.ResolveItem(id));
    }
    [Fact] public void MissingClassMappingAndTamperedHashFailClosed()
    {
        var (view,state)=Fixture();var c=state.Characters.Single();
        Assert.ThrowsAny<InvalidOperationException>(()=>(view with { ClassLinks=[] }).ResolveClass(c.ClassDefinitionId));
        Assert.Throws<InvalidGameplaySnapshotException>(()=>(view with { V2Hash=new string('0',64) }).Calculate(c,[]));
    }
    [Fact] public void QuantityValidationUsesMappedDefinitionAndItemRevision()
    {
        var (view,state)=Fixture();var item=state.OwnedItems.Single();
        CharacterCatalogCommands.Quantity(view,item,item.RowRevision,1,false);
        Assert.Throws<DbUpdateConcurrencyException>(()=>CharacterCatalogCommands.Quantity(view,item,item.RowRevision+1,1,false));
        Assert.Throws<ArgumentException>(()=>CharacterCatalogCommands.Quantity(view,item,item.RowRevision,2,false));
        Assert.Throws<ArgumentException>(()=>CharacterCatalogCommands.Quantity(view,item,item.RowRevision,1,true));
        Assert.Throws<InvalidGameplaySnapshotException>(()=>CharacterCatalogCommands.Quantity(view with { ItemLinks=[] },item,item.RowRevision,1,false));
    }
    [Fact] public void EquipmentRejectsWrongOwnerSlotStaleRevisionAndOpposingHand()
    {
        var (view,state)=Fixture();var c=state.Characters.Single();var item=state.OwnedItems.Single();
        CharacterCatalogCommands.Equip(view,c,item,"main_hand",1,state.OwnedItems,[]);
        Assert.Throws<DbUpdateConcurrencyException>(()=>CharacterCatalogCommands.Equip(view,c,item,"main_hand",2,state.OwnedItems,[]));
        Assert.Throws<ArgumentException>(()=>CharacterCatalogCommands.Equip(view,c,item,"head",1,state.OwnedItems,[]));
        var foreign=new OwnedItemRow { Id=Guid.NewGuid(),CharacterId=Guid.NewGuid(),ItemDefinitionId=item.ItemDefinitionId,Quantity=1 };
        Assert.Throws<ArgumentException>(()=>CharacterCatalogCommands.Equip(view,c,foreign,"main_hand",1,[foreign],[]));
        var old=state.Catalogs.First().Catalog;
        var axe=new OwnedItemRow { Id=Guid.NewGuid(),CharacterId=c.Id,ItemDefinitionId=old.Items.Single(x=>x.Code=="training_battle_axe").Id,Quantity=1 };
        var shield=new OwnedItemRow { Id=Guid.NewGuid(),CharacterId=c.Id,ItemDefinitionId=old.Items.Single(x=>x.Code=="test_shield").Id,Quantity=1 };
        var gear=new[] { new EquipmentRow { CharacterId=c.Id,OwnedItemId=axe.Id,SlotCode="main_hand" } };
        Assert.Throws<ArgumentException>(()=>CharacterCatalogCommands.Equip(view,c,shield,"off_hand",1,[axe,shield],gear));
    }
    [Fact] public void AggregateRejectsForeignItemsAndPreservesCurrentDtoShape()
    {
        var (view,state)=Fixture();var c=state.Characters.Single();
        var response=CharacterInventoryViewFactory.Create(view,c,state.OwnedItems,state.Equipment);
        using var json=JsonDocument.Parse(JsonSerializer.Serialize(response,new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var root=json.RootElement;Assert.Equal(1,root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(2,root.GetProperty("gameplaySnapshot").GetProperty("schemaVersion").GetInt32());
        Assert.True(root.GetProperty("items")[0].TryGetProperty("historicalDefinitionId",out _));
        Assert.True(root.GetProperty("items")[0].TryGetProperty("maximumStack",out _));
        Assert.False(root.GetProperty("items")[0].TryGetProperty("inventoryPosition",out _));
        state.OwnedItems[0].CharacterId=Guid.NewGuid();
        Assert.Throws<InvalidOperationException>(()=>CharacterInventoryViewFactory.Create(view,c,state.OwnedItems,[]));
    }
    [Fact] public async Task CatalogLoaderRequiresAnOperationTransactionWithoutOpeningDatabase()
    {
        await using var db=new CharacterDbContext(new DbContextOptionsBuilder<CharacterDbContext>().UseNpgsql("Host=invalid.local;Database=not_used").Options);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>ActiveCatalogReader.LoadAsync(db,default));
        Assert.Equal(CatalogPublication.LockNamespace,CatalogPublicationSynchronization.Namespace);
        Assert.Equal(CatalogPublication.LockResource,CatalogPublicationSynchronization.Resource);
    }
    [Fact] public void ReadContractDistinguishesCalculatedArmorFromImplementedGameplayEffects()
    {
        var (view,state)=Fixture();var item=view.ResolveItem(state.OwnedItems.Single().ItemDefinitionId);
        var modifiers=view.Modifiers.Concat([new CatalogModifierV2(item.Id,"armor","flat",7),new CatalogModifierV2(item.Id,"attack_speed","flat",5)]).ToArray();
        string hash=CombatCatalogHashV2.Compute(view.Active,view.Combat,view.Progression,modifiers,view.ClassLinks,view.ItemLinks);
        var enriched=view with { Modifiers=modifiers,V2Hash=hash };
        var dto=CharacterInventoryViewFactory.Create(enriched,state.Characters.Single(),state.OwnedItems,state.Equipment);
        var visible=Assert.Single(dto.Items);
        Assert.False(Assert.Single(visible.Modifiers,x=>x.StatCode=="armor").GameplaySupported);
        Assert.DoesNotContain(visible.Modifiers,x=>x.StatCode=="attack_speed");
        Assert.Equal(7,dto.EffectiveStats.Armor);Assert.Equal(35,dto.GameplaySnapshot!.EffectiveStats.MinDamage);
    }
    [Fact] public void LegacyV1ViewDoesNotInventV2CombatStatistics()
    {
        var state=BalanceManagementTests.Fixture(true);var source=state.Active;
        var view=new EffectiveCharacterCatalog(source.Catalog,source.Catalog.Classes,source.Catalog.Items,[source.Catalog.Release],[],
            source.Levels,source.Modifiers,[],[],null);
        var dto=CharacterInventoryViewFactory.Create(view,state.Characters.Single(),state.OwnedItems,state.Equipment);
        Assert.Equal(121,dto.EffectiveStats.MaxHealth);Assert.Equal(30,dto.EffectiveStats.Damage);
        Assert.Null(dto.GameplaySnapshot);Assert.Equal(source.Catalog.Release.ContentSha256,dto.CatalogHash);
    }
    [Fact] public void UnequippedUnmappedItemRejectsAggregateButDoesNotAffectEffectiveStatsOrSnapshot()
    {
        var (view,state)=Fixture();var character=state.Characters.Single();
        var equipped=state.Equipment.Select(e=>state.OwnedItems.Single(i=>i.Id==e.OwnedItemId).ItemDefinitionId).ToArray();
        var before=view.Calculate(character,equipped).Stats;
        var historical=state.Catalogs.First().Catalog.Items.Single(x=>x.Code=="test_shield").Id;
        var missing=view with { ItemLinks=view.ItemLinks.Where(x=>x.SourceId!=historical).ToArray() };
        missing=missing with { V2Hash=CombatCatalogHashV2.Compute(missing.Active,missing.Combat,missing.Progression,
            missing.Modifiers,missing.ClassLinks,missing.ItemLinks) };
        var unrelated=new OwnedItemRow { Id=Guid.NewGuid(),CharacterId=character.Id,ItemDefinitionId=historical,Quantity=1 };
        Assert.Equal(before,missing.Calculate(character,equipped).Stats);
        Assert.Equal(before.Damage,missing.Snapshot(character,equipped).EffectiveStats.FixedDamage);
        Assert.Throws<ArgumentException>(()=>CharacterInventoryViewFactory.Create(missing,character,
            state.OwnedItems.Append(unrelated).ToArray(),state.Equipment));
        Assert.Throws<InvalidGameplaySnapshotException>(()=>missing.Calculate(character,equipped.Append(historical).ToArray()));
    }
}
