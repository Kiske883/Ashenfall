#nullable enable
using System;
using Godot;
using Ashenfall.Inventory;

namespace Ashenfall.UI;

/// <summary>Original vector item marks; unknown appearances fall back to their category, never an invented asset ID.</summary>
public partial class InventoryItemSlot : Button
{
    public InventoryItem? Item { get; private set; }
    public string? TargetSlot { get; private set; }
    public bool LockedHand { get; private set; }
    public Action<Guid,string?>? Command;
    public Func<Guid,string?,bool>? CanCommand;
    public void SetItem(InventoryItem? item,string? target=null,bool locked=false)
    {
        Item=item;TargetSlot=target;LockedHand=locked;TooltipText=item is null?(locked?"Off hand reserved by a two-handed weapon":target is null?"Inventory — drop an equipped item here":InventoryPresentation.Title(target)):InventoryPresentation.Tooltip(item);
        MouseFilter=MouseFilterEnum.Stop;FocusMode=FocusModeEnum.All;QueueRedraw();
    }
    public static Color Rarity(string rarity)=>rarity switch { "uncommon"=>new("91ae8b"),"rare"=>new("7fa9c5"),"epic"=>new("ae91bb"),"legendary"=>new("c99d5c"),_=>new("a8aaa3") };
    public override void _GuiInput(InputEvent input)
    {
        if(input is InputEventMouseButton mouse && mouse.Pressed && mouse.ButtonIndex==MouseButton.Right && Item is { } item) {
            var target=item.IsEquipped?null:item.EquipSlot;
            if((item.IsEquipped || target is not null) && CanCommand?.Invoke(item.OwnedItemId,target)==true) Command?.Invoke(item.OwnedItemId,target);
        }
        if(input is InputEventMouse) AcceptEvent();
    }
    public override Variant _GetDragData(Vector2 position)
    {
        if(Item is not { } item || CanCommand?.Invoke(item.OwnedItemId,item.IsEquipped?null:item.EquipSlot)!=true) return default;
        var preview=new Label { Text=item.DisplayName,Modulate=Rarity(item.Rarity) };SetDragPreview(preview);
        return new Godot.Collections.Dictionary { ["owned_id"]=item.OwnedItemId.ToString() };
    }
    public override bool _CanDropData(Vector2 position,Variant data)=>TryId(data,out var id) && CanCommand?.Invoke(id,TargetSlot)==true;
    public override void _DropData(Vector2 position,Variant data) { if(TryId(data,out var id) && CanCommand?.Invoke(id,TargetSlot)==true) Command?.Invoke(id,TargetSlot); }
    static bool TryId(Variant data,out Guid id)
    { id=default;return data.VariantType==Variant.Type.Dictionary && data.AsGodotDictionary().TryGetValue("owned_id",out var value) && Guid.TryParse(value.AsString(),out id); }
    public override void _Draw()
    {
        var center=Size/2;var color=Item is null?new Color("535b59"):Rarity(Item.Rarity);
        DrawRect(new Rect2(new Vector2(4,4),Size-new Vector2(8,8)),new Color("101719"));
        if(Item is null) {
            DrawLine(center-new Vector2(7,0),center+new Vector2(7,0),color,1,true);DrawLine(center-new Vector2(0,7),center+new Vector2(0,7),color,1,true);
            if(LockedHand) DrawString(ThemeDB.FallbackFont,center+new Vector2(-10,17),"2H",HorizontalAlignment.Left,-1,11,new Color("b39562"));
            return;
        }
        DrawRect(new Rect2(new Vector2(2,2),Size-new Vector2(4,4)),new Color(color,0.65f),false,1);
        var category=Item.Category;
        if(category=="weapon") {
            DrawLine(center+new Vector2(-12,13),center+new Vector2(11,-15),color,5,true);
            DrawLine(center+new Vector2(-12,0),center+new Vector2(0,10),color,3,true);
            if(Item.VisualKey=="dwarf_battle_axe") DrawColoredPolygon([center+new Vector2(-2,-13),center+new Vector2(15,-16),center+new Vector2(17,-2),center+new Vector2(2,-5)],color);
        } else if(category=="armor") {
            DrawPolyline([center+new Vector2(-14,-14),center+new Vector2(14,-14),center+new Vector2(12,6),center+new Vector2(0,17),center+new Vector2(-12,6),center+new Vector2(-14,-14)],color,3,true);
            DrawLine(center-new Vector2(0,12),center+new Vector2(0,9),color,2,true);
        } else if(category=="consumable") {
            DrawCircle(center+new Vector2(0,5),11,color,false,3,true);DrawRect(new Rect2(center-new Vector2(5,16),new Vector2(10,13)),color,false,2);DrawLine(center-new Vector2(7,17),center+new Vector2(7,-17),color,3,true);
        } else DrawPolyline([center+new Vector2(0,-16),center+new Vector2(14,0),center+new Vector2(0,16),center+new Vector2(-14,0),center+new Vector2(0,-16)],color,3,true);
        if(Item.Quantity>1) DrawString(ThemeDB.FallbackFont,new Vector2(Size.X-22,Size.Y-5),Item.Quantity.ToString(),HorizontalAlignment.Left,-1,12,Colors.White);
        if(Item.IsEquipped) DrawRect(new Rect2(6,Size.Y-5,Size.X-12,2),new Color("d0b27a"));
    }
}
