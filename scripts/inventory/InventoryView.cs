#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Ashenfall.Characters;

namespace Ashenfall.Inventory;

public sealed record InventoryModifier(string StatCode,string ModifierKind,decimal Amount,bool GameplaySupported);
public sealed record InventoryItem(Guid OwnedItemId,Guid HistoricalDefinitionId,Guid EffectiveDefinitionId,
    string Code,string DisplayName,string Category,string Rarity,bool Stackable,int Quantity,int MaximumStack,
    string? EquipSlot,short? HandRequirement,bool IsEquipped,string? EquippedSlot,
    IReadOnlyList<InventoryModifier> Modifiers,string? VisualKey,long ItemRevision,string? Inspection=null,bool IsGem=false,string? GemFamily=null);
public sealed record EquippedSlot(string Slot,Guid OwnedItemId,Guid EffectiveDefinitionId);
public sealed record InventoryStats(int Level,int MaxHealth,int Damage,int Strength,int Dexterity,int Vitality,int Armor);
public sealed record InventoryView(int SchemaVersion,Guid CharacterId,long CharacterRevision,Guid HistoricalClassId,
    Guid EffectiveClassId,Guid CatalogReleaseId,string CatalogVersion,string CatalogHash,
    IReadOnlyList<InventoryItem> Items,IReadOnlyList<EquippedSlot> Equipment,InventoryStats EffectiveStats,
    PersistedGameplaySnapshot? GameplaySnapshot)
{
    public static readonly string[] Slots=["head","chest","hands","legs","feet","main_hand","off_hand"];
    public static InventoryView Decode(byte[] bytes,Guid expected)
    {
        try {
            using var doc=JsonDocument.Parse(bytes);var root=doc.RootElement;
            Fields(root,"schemaVersion characterId characterRevision historicalClassId effectiveClassId catalogReleaseId catalogVersion catalogHash items equipment effectiveStats gameplaySnapshot");
            Fields(root.GetProperty("effectiveStats"),"level maxHealth damage strength dexterity vitality armor");
            foreach(var item in root.GetProperty("items").EnumerateArray()) {
                Fields(item,"ownedItemId historicalDefinitionId effectiveDefinitionId code displayName category rarity stackable quantity maximumStack equipSlot handRequirement isEquipped equippedSlot modifiers visualKey itemRevision");
                foreach(var modifier in item.GetProperty("modifiers").EnumerateArray()) Fields(modifier,"statCode modifierKind amount gameplaySupported");
            }
            foreach(var item in root.GetProperty("equipment").EnumerateArray()) Fields(item,"slot ownedItemId effectiveDefinitionId");
            var nested=root.GetProperty("gameplaySnapshot");
            if(nested.ValueKind!=JsonValueKind.Null) {
                Fields(nested,"schemaVersion characterId characterRevision classDefinitionId catalogReleaseId catalogVersion catalogHash effectiveStats");
                Fields(nested.GetProperty("effectiveStats"),"level maxHealth fixedDamage minDamage maxDamage criticalChancePercent criticalDamageBonusPercent");
            }
            var view=JsonSerializer.Deserialize<InventoryView>(bytes,new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            view.Validate(expected);return view;
        }
        catch(Exception e) when(e is JsonException or ArgumentException or InvalidOperationException or NullReferenceException or KeyNotFoundException or OverflowException or FormatException)
        { throw new InvalidOperationException("Inventory response failed validation."); }
    }
    static void Fields(JsonElement element,string required)
    {
        if(element.ValueKind!=JsonValueKind.Object || element.EnumerateObject().GroupBy(x=>x.Name).Any(x=>x.Count()!=1)) throw new InvalidOperationException();
        foreach(var name in required.Split(' ')) _=element.GetProperty(name);
    }
    public void Validate(Guid expected)
    {
        bool Text(string? s,int limit)=>!string.IsNullOrWhiteSpace(s) && s.Length<=limit && !s.Any(char.IsControl);
        if(SchemaVersion!=1 || expected==Guid.Empty || CharacterId!=expected || CharacterRevision<1 || HistoricalClassId==Guid.Empty || EffectiveClassId==Guid.Empty || CatalogReleaseId==Guid.Empty ||
            !Text(CatalogVersion,64) || CatalogHash is null || !System.Text.RegularExpressions.Regex.IsMatch(CatalogHash,"^[0-9a-f]{64}$") || Items is null || Equipment is null || EffectiveStats is null)
            throw new InvalidOperationException();
        var s=EffectiveStats;
        if(s.Level<1 || s.MaxHealth is <1 or >10000 || s.Damage is <0 or >1000 || s.Strength<0 || s.Dexterity<0 || s.Vitality<0 || s.Armor<0 || Items.Select(x=>x.OwnedItemId).Distinct().Count()!=Items.Count || Equipment.Select(x=>x.Slot).Distinct().Count()!=Equipment.Count || Equipment.Select(x=>x.OwnedItemId).Distinct().Count()!=Equipment.Count) throw new InvalidOperationException();
        foreach(var item in Items) {
            if(item.OwnedItemId==Guid.Empty || item.HistoricalDefinitionId==Guid.Empty || item.EffectiveDefinitionId==Guid.Empty || !Text(item.Code,64) || !Text(item.DisplayName,100) ||
                item.Category is not ("weapon" or "armor" or "consumable" or "quest") || item.Rarity is not ("common" or "uncommon" or "rare" or "epic" or "legendary" or "normal" or "magic" or "extraordinary") ||
                item.Quantity<1 || item.MaximumStack<1 || item.Quantity>item.MaximumStack || item.ItemRevision<1 || (!item.Stackable && (item.MaximumStack!=1 || item.Quantity!=1)) ||
                item.EquipSlot is not null && !Slots.Contains(item.EquipSlot) || item.IsEquipped!=(item.EquippedSlot is not null) || item.IsEquipped && item.EquippedSlot!=item.EquipSlot ||
                item.Category=="weapon" && (item.HandRequirement is not (1 or 2) || item.EquipSlot is not ("main_hand" or "off_hand")) ||
                item.HandRequirement==2 && item.EquipSlot!="main_hand" ||
                item.Category!="weapon" && item.HandRequirement is not null || item.Category is "consumable" or "quest" && item.EquipSlot is not null ||
                item.Category=="armor" && item.EquipSlot is null ||
                item.VisualKey is not null && !Text(item.VisualKey,100) || item.Modifiers is null)
                throw new InvalidOperationException();
            foreach(var m in item.Modifiers)
                if(m.StatCode is not ("max_health" or "fixed_damage" or "min_damage" or "max_damage" or "critical_chance" or "critical_multiplier" or "strength" or "dexterity" or "vitality" or "armor") || m.ModifierKind is not ("flat" or "percent") || m.Amount is <-100000 or >100000) throw new InvalidOperationException();
            var equip=Equipment.SingleOrDefault(x=>x.OwnedItemId==item.OwnedItemId);
            if(item.IsEquipped!=(equip is not null) || equip is not null && (equip.Slot!=item.EquippedSlot || equip.EffectiveDefinitionId!=item.EffectiveDefinitionId || item.Quantity!=1 || item.Stackable)) throw new InvalidOperationException();
        }
        if(Equipment.Any(x=>!Slots.Contains(x.Slot) || !Items.Any(i=>i.OwnedItemId==x.OwnedItemId))) throw new InvalidOperationException();
        if(Items.Any(x=>x.IsEquipped && x.EquippedSlot=="main_hand" && x.HandRequirement==2) && Equipment.Any(x=>x.Slot=="off_hand")) throw new InvalidOperationException();
        if(GameplaySnapshot is { } p) {
            var f=p.EffectiveStats;
            if(p.SchemaVersion!=2 || p.CharacterId!=CharacterId || p.CharacterRevision!=CharacterRevision || p.ClassDefinitionId!=HistoricalClassId || p.CatalogReleaseId!=CatalogReleaseId || p.CatalogVersion!=CatalogVersion || p.CatalogHash!=CatalogHash || f is null || f.Level!=s.Level || f.MaxHealth!=s.MaxHealth || f.FixedDamage!=s.Damage || f.MinDamage is null || f.MaxDamage is null || f.MinDamage<0 || f.MaxDamage<f.MinDamage || f.MaxDamage>=int.MaxValue || f.CriticalChancePercent is null || !double.IsFinite(f.CriticalChancePercent.Value) || f.CriticalChancePercent<0 || f.CriticalChancePercent>100 || f.CriticalDamageBonusPercent is null || !double.IsFinite(f.CriticalDamageBonusPercent.Value) || f.CriticalDamageBonusPercent<0 || f.MaxDamage*(1+f.CriticalDamageBonusPercent/100)>int.MaxValue) throw new InvalidOperationException();
        }
    }
}

public static class InventoryPresentation
{
    public static string ItemName(string code,string fallback)=>code switch{"acceptance_gem_strength"=>"Strength shard","acceptance_gem_critical"=>"Keen shard","acceptance_gem_vitality"=>"Vitality shard","acceptance_chest"=>"Ashen cuirass","test_shield"=>"Warden shield",_=>fallback};
    public static int CellCount(int owned)=>Math.Max(40,checked(((owned+7)/8)*8));
    public static string Title(string value)=>CultureInfo.InvariantCulture.TextInfo.ToTitleCase(value.Replace('_',' '));
    public static string Tooltip(InventoryItem item)=>item.DisplayName+"\n"+Title(item.Rarity)+" · "+(item.IsGem?"Gem":Title(item.Category))+
        (item.EquipSlot is null?"":"\nSlot: "+Title(item.EquipSlot))+(item.HandRequirement is null?"":" · "+item.HandRequirement+" hand"+(item.HandRequirement==2?"s":""))+
        (item.Stackable?"\nQuantity: "+item.Quantity+" / "+item.MaximumStack:"")+"\n"+(item.IsEquipped?"Equipped — contributes to stored character profile":"Not equipped — bonuses are inactive")+
        string.Concat(item.Modifiers.Where(m=>m.Amount!=0).Select(m=>"\n"+(m.Amount>=0?"+":"")+m.Amount.ToString("0.####",CultureInfo.InvariantCulture)+(m.ModifierKind=="percent"?"%":"")+" "+(m.StatCode=="critical_multiplier"?"Critical damage bonus":Title(m.StatCode))+(m.GameplaySupported?"":" (informational; no combat effect)")))+
        (System.Environment.GetEnvironmentVariable("ASHENFALL_PREVIEW_COMBAT_DIAGNOSTICS")=="1"&&item.Inspection is not null?"\n"+item.Inspection:"")+(item.IsGem?"\nDrag to a compatible empty socket, or select equipment and right-click this gem to insert.":item.EquipSlot is null || item.Stackable || item.Quantity!=1?"\nCannot be equipped":"\nRight-click to "+(item.IsEquipped?"unequip":"equip"));
}
