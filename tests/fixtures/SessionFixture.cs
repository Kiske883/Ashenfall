using System;
using System.Linq;
using Ashenfall.Domain;
using Ashenfall.Inventory;

namespace Ashenfall.Validation;

// Synthetic response builder, explicitly compiled into tests only; never used by runtime initialization.
public static class SessionFixture
{
    public static SessionBootstrap FromInventory(InventoryView v,bool futureCatalog=false)
    {
        var result=new SessionBootstrap(1,1,new(v.CharacterId,"Synthetic Dwarf",v.HistoricalClassId,v.EffectiveClassId,v.CharacterRevision,new(100,0,0,0)),
            new(v.CatalogReleaseId,v.CatalogVersion,v.CatalogHash,GameSession.HashFormat),
            new(v.EffectiveClassId,"dwarf_warrior","dwarf_berserker",futureCatalog?172:100,futureCatalog?35:25,0,0,0,0,futureCatalog?35:25,futureCatalog?35:25,5,100),
            new SessionLevel[]{new(1,0,0,0,0,0,0,0,0),new(2,100,5,2,0,0,0,0,0)},
            v.Items.DistinctBy(x=>x.EffectiveDefinitionId).Select(x=>new SessionDefinition(x.EffectiveDefinitionId,x.Code,x.DisplayName,x.Category,x.Rarity,x.Stackable,x.MaximumStack,x.EquipSlot,x.HandRequirement,x.VisualKey)).ToArray(),
            v.Items.SelectMany(i=>i.Modifiers.Select(m=>new ItemModifier(i.EffectiveDefinitionId,m.StatCode,m.ModifierKind,m.Amount))).Distinct().ToArray(),
            v.HistoricalClassId==v.EffectiveClassId?Array.Empty<DefinitionMapping>():new[]{new DefinitionMapping(v.HistoricalClassId,v.EffectiveClassId)},
            v.Items.Where(x=>x.HistoricalDefinitionId!=x.EffectiveDefinitionId).Select(x=>new DefinitionMapping(x.HistoricalDefinitionId,x.EffectiveDefinitionId)).Distinct().ToArray(),
            v.Items.Select(x=>new SessionItem(x.OwnedItemId,x.HistoricalDefinitionId,x.EffectiveDefinitionId,x.Quantity,x.ItemRevision)).ToArray(),
            v.Equipment.Select(x=>new SessionEquipment(x.Slot,x.OwnedItemId)).ToArray(),
            new(v.EffectiveStats.Level,v.EffectiveStats.MaxHealth,v.EffectiveStats.Damage,v.EffectiveStats.Strength,v.EffectiveStats.Dexterity,v.EffectiveStats.Vitality,v.EffectiveStats.Armor),
            new(v.GameplaySnapshot!.EffectiveStats.MinDamage!.Value,v.GameplaySnapshot.EffectiveStats.MaxDamage!.Value,5,100));
        return result;
    }
}
