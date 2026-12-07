namespace Ashenfall.Api.Characters;

public sealed record ItemModifierView(string StatCode,string ModifierKind,decimal Amount,bool GameplaySupported);
public sealed record InventoryItemView(Guid OwnedItemId,Guid HistoricalDefinitionId,Guid EffectiveDefinitionId,
    string Code,string DisplayName,string Category,string Rarity,bool Stackable,int Quantity,int MaximumStack,
    string? EquipSlot,short? HandRequirement,bool IsEquipped,string? EquippedSlot,
    IReadOnlyList<ItemModifierView> Modifiers,string? VisualKey,long ItemRevision);
public sealed record EquipmentSlotView(string Slot,Guid OwnedItemId,Guid EffectiveDefinitionId);
public sealed record CharacterInventoryView(int SchemaVersion,Guid CharacterId,long CharacterRevision,
    Guid HistoricalClassId,Guid EffectiveClassId,Guid CatalogReleaseId,string CatalogVersion,string CatalogHash,
    IReadOnlyList<InventoryItemView> Items,IReadOnlyList<EquipmentSlotView> Equipment,
    EffectiveCharacterStats EffectiveStats,CharacterGameplaySnapshotV2? GameplaySnapshot);

public static class CharacterInventoryViewFactory
{
    private static readonly HashSet<string> Calculated = ["max_health","fixed_damage","min_damage","max_damage",
        "critical_chance","critical_multiplier","strength","dexterity","vitality","armor"];
    public static CharacterInventoryView Create(EffectiveCharacterCatalog view,CharacterRow character,
        IReadOnlyList<OwnedItemRow> owned,IReadOnlyList<EquipmentRow> equipment)
    {
        // Filtering is a server boundary responsibility; reject foreign rows rather than leaking them.
        if(owned.Any(x=>x.CharacterId!=character.Id) || equipment.Any(x=>x.CharacterId!=character.Id))
            throw new InvalidOperationException("Inventory ownership mismatch.");
        CatalogInventoryCompatibility.Validate(view.Active,[character],owned.ToArray(),equipment.ToArray(),view.Items,
            view.ItemLinks);
        var equipped=equipment.Select(x=>owned.Single(i=>i.Id==x.OwnedItemId).ItemDefinitionId).ToArray();
        var stats=view.Calculate(character,equipped).Stats;
        var items=owned.OrderBy(x=>x.Id).Select(x=>
        {
            var item=view.ResolveItem(x.ItemDefinitionId);
            var slot=equipment.SingleOrDefault(e=>e.OwnedItemId==x.Id)?.SlotCode;
            var mods=view.ItemModifiers(item.Id).Where(m=>Calculated.Contains(m.StatCode)).OrderBy(m=>m.StatCode).ThenBy(m=>m.ModifierKind)
                .Select(m=>new ItemModifierView(m.StatCode,m.ModifierKind,m.Amount,view.IsV3 && m.StatCode=="armor" || m.StatCode is "max_health" or "fixed_damage" ||
                    view.IsV2 && m.StatCode is "min_damage" or "max_damage" or "critical_chance" or "critical_multiplier")).ToArray();
            return new InventoryItemView(x.Id,x.ItemDefinitionId,item.Id,item.Code,item.DisplayName,item.Category,item.Rarity,
                item.Stackable,x.Quantity,item.MaxStack,item.EquipSlot,item.HandRequirement,slot is not null,slot,mods,item.VisualKey,x.RowRevision);
        }).ToArray();
        return new(view.IsV3?2:1,character.Id,character.RowRevision,character.ClassDefinitionId,view.ResolveClass(character.ClassDefinitionId).Id,
            view.Active.Release.Id,view.Active.Release.VersionKey,view.Hash,items,
            equipment.OrderBy(x=>x.SlotCode).Select(x=>new EquipmentSlotView(x.SlotCode,x.OwnedItemId,items.Single(i=>i.OwnedItemId==x.OwnedItemId).EffectiveDefinitionId)).ToArray(),
            stats,view.IsV2 && !view.IsV3?view.Snapshot(character,equipped):null);
    }
}
