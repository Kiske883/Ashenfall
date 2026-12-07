#nullable enable
using System.Collections.Generic;
using Ashenfall.Inventory;
using Godot;
namespace Ashenfall.UI;

/// <summary>Replaceable presentation resources; no item identity or eligibility is derived from these keys.</summary>
public static class EquipmentIconLibrary
{
    static readonly Dictionary<string,Texture2D> loaded=[];
    public static string Key(InventoryItem item)=>item.IsGem?"gem":item.Category=="weapon"?
        (item.VisualKey=="dwarf_battle_axe"?"axe":"sword"):item.EquipSlot switch{"off_hand"=>"shield","head"=>"head","chest"=>"chest","hands"=>"hands","legs"=>"legs","feet"=>"feet",_=>"unknown"};
    public static Texture2D? Texture(InventoryItem item)
    {
        var key=Key(item);var path="res://assets/icons/equipment/"+key+".svg";
        if(!ResourceLoader.Exists(path))return null;
        if(!loaded.TryGetValue(key,out var texture))loaded[key]=texture=GD.Load<Texture2D>(path);
        return texture;
    }
}
