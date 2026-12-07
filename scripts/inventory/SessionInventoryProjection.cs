#nullable enable
using System;
using System.Linq;
using Ashenfall.Characters;
using Ashenfall.Domain;

namespace Ashenfall.Inventory;

/// <summary>Read-only presentation projection, never an independently mutable inventory authority.</summary>
public static class SessionInventoryProjection
{
    static string Inspect(SessionBootstrap b,ItemInstanceState s)
    {
        if(s.Generated is not {} g)return "Custom name: "+(s.CustomName??"original");
        string next=EquipmentGeneration.Level(s)>=g.MaximumLevel?"MAX":g.Progression.Thresholds[EquipmentGeneration.Level(s)]-g.Progression.Thresholds[g.InitialLevel-1]+" XP";
        return $"{g.Kind} | item level {EquipmentGeneration.Level(s)}/{g.MaximumLevel}\nXP {s.Experience}; next {next}; required character level {g.RequiredCharacterLevel}\nOriginal base: "+string.Join(", ",g.BaseStats.Select(v=>$"{InventoryPresentation.Title(v.Stat)} {v.Amount}"))+"\nEnchantments: "+string.Join(", ",g.Enchantments.Select(e=>$"{InventoryPresentation.Title(e.Value.Stat)} +{e.Value.Amount}"))+"\nSockets: "+string.Join(", ",Enumerable.Range(0,g.SocketCount).Select(n=>$"{n+1}: "+(b.Advanced!.Sockets.Any(x=>x.EquipmentId==s.OwnedItemId&&x.SocketIndex==n)?"occupied":"empty")))+(System.Environment.GetEnvironmentVariable("ASHENFALL_PREVIEW_COMBAT_DIAGNOSTICS")=="1"?"\nDiagnostics: "+s.OwnedItemId+" | revision "+s.Revision+" | policy "+g.GenerationPolicyHash:"");
    }
    public static InventoryView Create(SessionBootstrap b)
    {
        var s=b.EffectiveStats;var f=b.Combat;var c=b.Character;var catalog=b.Catalog;
        var items=b.Items.Where(i=>b.Advanced?.Sockets.Any(s=>s.GemId==i.OwnedItemId)!=true).Select(i=> {
            var d=b.Definitions.Single(x=>x.Id==i.EffectiveDefinitionId);var e=b.Equipment.SingleOrDefault(x=>x.OwnedItemId==i.OwnedItemId);
            var state=b.Advanced?.Instances.SingleOrDefault(x=>x.OwnedItemId==i.OwnedItemId);
            var mods=Array.AsReadOnly(EquipmentGeneration.Modifiers(b,i.OwnedItemId).Select(m=>new InventoryModifier(m.StatCode,m.ModifierKind,m.Amount,
                b.ContractVersion==2 && m.StatCode=="armor" || m.StatCode is "max_health" or "fixed_damage" or "min_damage" or "max_damage" or "critical_chance" or "critical_multiplier")).ToArray());
            return new InventoryItem(i.OwnedItemId,i.HistoricalDefinitionId,i.EffectiveDefinitionId,d.Code,state?.CustomName??InventoryPresentation.ItemName(d.Code,d.DisplayName),d.Category,state?.Generated?.Rarity??d.Rarity,
                d.Stackable,i.Quantity,d.MaximumStack,d.EquipSlot,d.HandRequirement,e is not null,e?.Slot,mods,d.VisualKey,i.ItemRevision,state is null?null:Inspect(b,state),state?.Generated?.Kind=="gem",ItemVisualIdentity.GemFamily(state?.Generated));
        }).ToArray();
        var snapshot=new PersistedGameplaySnapshot(b.ContractVersion==2?3:2,c.Id,c.Revision,c.HistoricalClassId,catalog.ReleaseId,catalog.Version,catalog.Hash,
            new(s.Level,s.MaxHealth,s.Damage,f.MinDamage,f.MaxDamage,(double)f.CriticalChancePercent,(double)f.CriticalDamageBonusPercent));
        return new(b.ContractVersion==2?2:1,c.Id,c.Revision,c.HistoricalClassId,c.EffectiveClassId,catalog.ReleaseId,catalog.Version,catalog.Hash,
            Array.AsReadOnly(items),Array.AsReadOnly(b.Equipment.Select(e=>new EquippedSlot(e.Slot,e.OwnedItemId,b.Items.Single(i=>i.OwnedItemId==e.OwnedItemId).EffectiveDefinitionId)).ToArray()),
            new(s.Level,s.MaxHealth,s.Damage,s.Strength,s.Dexterity,s.Vitality,s.Armor),snapshot);
    }
}
