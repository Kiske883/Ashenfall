#nullable enable
using System;
using System.Linq;
using Ashenfall.Characters;
using Ashenfall.Domain;

namespace Ashenfall.Inventory;

/// <summary>Read-only presentation projection, never an independently mutable inventory authority.</summary>
public static class SessionInventoryProjection
{
    public static InventoryView Create(SessionBootstrap b)
    {
        var s=b.EffectiveStats;var f=b.Combat;var c=b.Character;var catalog=b.Catalog;
        var items=b.Items.Select(i=> {
            var d=b.Definitions.Single(x=>x.Id==i.EffectiveDefinitionId);var e=b.Equipment.SingleOrDefault(x=>x.OwnedItemId==i.OwnedItemId);
            var mods=Array.AsReadOnly(b.Modifiers.Where(x=>x.ItemDefinitionId==d.Id).Select(m=>new InventoryModifier(m.StatCode,m.ModifierKind,m.Amount,
                m.StatCode is "max_health" or "fixed_damage" or "min_damage" or "max_damage" or "critical_chance" or "critical_multiplier")).ToArray());
            return new InventoryItem(i.OwnedItemId,i.HistoricalDefinitionId,i.EffectiveDefinitionId,d.Code,d.DisplayName,d.Category,d.Rarity,
                d.Stackable,i.Quantity,d.MaximumStack,d.EquipSlot,d.HandRequirement,e is not null,e?.Slot,mods,d.VisualKey,i.ItemRevision);
        }).ToArray();
        var snapshot=new PersistedGameplaySnapshot(2,c.Id,c.Revision,c.HistoricalClassId,catalog.ReleaseId,catalog.Version,catalog.Hash,
            new(s.Level,s.MaxHealth,s.Damage,f.MinDamage,f.MaxDamage,(double)f.CriticalChancePercent,(double)f.CriticalDamageBonusPercent));
        return new(1,c.Id,c.Revision,c.HistoricalClassId,c.EffectiveClassId,catalog.ReleaseId,catalog.Version,catalog.Hash,
            Array.AsReadOnly(items),Array.AsReadOnly(b.Equipment.Select(e=>new EquippedSlot(e.Slot,e.OwnedItemId,b.Items.Single(i=>i.OwnedItemId==e.OwnedItemId).EffectiveDefinitionId)).ToArray()),
            new(s.Level,s.MaxHealth,s.Damage,s.Strength,s.Dexterity,s.Vitality,s.Armor),snapshot);
    }
}
