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
    bool gemDragging;
    public Action<Guid,string?>? Command;
    public Action<Guid>? Selected;public Action<Guid>? GemContext;
    public Func<Guid,string?,bool>? CanCommand;
    public Func<Guid,bool>? CanExtractGem;public Action<Guid>? ExtractGem;
    public void SetItem(InventoryItem? item,string? target=null,bool locked=false)
    {
        Item=item;TargetSlot=target;LockedHand=locked;TooltipText=item is null?(locked?"Off hand reserved by a two-handed weapon":target is null?"Inventory — drop an equipped item here":InventoryPresentation.Title(target)):InventoryPresentation.Tooltip(item);
        MouseFilter=MouseFilterEnum.Stop;FocusMode=FocusModeEnum.All;QueueRedraw();
    }
    public static Color Rarity(string rarity)=>new(ItemVisualIdentity.Rarity(rarity));
    public static Color Border(InventoryItem item)=>item.IsGem?new(ItemVisualIdentity.GemColor(item.GemFamily)):Rarity(item.Rarity);
    public static Color Content(InventoryItem item)=>item.IsGem?new(ItemVisualIdentity.GemColor(item.GemFamily)):Rarity(item.Rarity);
    public override void _GuiInput(InputEvent input)
    {
        if(input is InputEventMouseButton left&&left.ButtonIndex==MouseButton.Left&&Item is {} selected){if(left.Pressed){gemDragging=false;if(!selected.IsGem)Selected?.Invoke(selected.OwnedItemId);}else if(selected.IsGem&&!gemDragging)Selected?.Invoke(selected.OwnedItemId);}
        if(input is InputEventMouseButton mouse && mouse.Pressed && mouse.ButtonIndex==MouseButton.Right && Item is { } item) {
            if(item.IsGem){GemContext?.Invoke(item.OwnedItemId);AcceptEvent();return;}
            var target=item.IsEquipped?null:item.EquipSlot;
            if((item.IsEquipped || target is not null) && CanCommand?.Invoke(item.OwnedItemId,target)==true) Command?.Invoke(item.OwnedItemId,target);
        }
        if(input is InputEventMouse) AcceptEvent();
    }
    public override Variant _GetDragData(Vector2 position)
    {
        if(Item is not { } item || !item.IsGem&&CanCommand?.Invoke(item.OwnedItemId,item.IsEquipped?null:item.EquipSlot)!=true) return default;
        gemDragging=item.IsGem;
        var preview=new Label { Text=item.DisplayName,Modulate=Rarity(item.Rarity) };SetDragPreview(preview);
        return new Godot.Collections.Dictionary { ["owned_id"]=item.OwnedItemId.ToString() };
    }
    public override bool _CanDropData(Vector2 position,Variant data)=>TryId(data,out var id) && (Extraction(data,id)||CanCommand?.Invoke(id,TargetSlot)==true);
    bool Extraction(Variant data,Guid id)=>TargetSlot is null&&data.AsGodotDictionary().ContainsKey("socket_host")&&CanExtractGem?.Invoke(id)==true;
    public override void _DropData(Vector2 position,Variant data) { if(TryId(data,out var id)){if(Extraction(data,id))ExtractGem?.Invoke(id);else if(CanCommand?.Invoke(id,TargetSlot)==true)Command?.Invoke(id,TargetSlot);} }
    static bool TryId(Variant data,out Guid id)
    { id=default;return data.VariantType==Variant.Type.Dictionary && data.AsGodotDictionary().TryGetValue("owned_id",out var value) && Guid.TryParse(value.AsString(),out id); }
    public override void _Draw()
    {
        var center=Size/2;var color=Item is null?new Color("535b59"):Border(Item);
        DrawRect(new Rect2(new Vector2(4,4),Size-new Vector2(8,8)),new Color("101719"));
        if(Item is null) {
            DrawLine(center-new Vector2(7,0),center+new Vector2(7,0),color,1,true);DrawLine(center-new Vector2(0,7),center+new Vector2(0,7),color,1,true);
            if(LockedHand) DrawString(ThemeDB.FallbackFont,center+new Vector2(-10,17),"2H",HorizontalAlignment.Left,-1,11,new Color("b39562"));
            return;
        }
        DrawRect(new Rect2(new Vector2(2,2),Size-new Vector2(4,4)),color,false,2);
        color=Content(Item);
        if(EquipmentIconLibrary.Texture(Item) is {} icon){DrawTextureRect(icon,new Rect2(new Vector2(8,8),Size-new Vector2(16,16)),false,Item.IsGem?Content(Item):Colors.White);if(Item.Quantity>1)DrawString(ThemeDB.FallbackFont,new Vector2(Size.X-22,Size.Y-5),Item.Quantity.ToString(),HorizontalAlignment.Left,-1,12,Colors.White);return;}
        var category=Item.Category;
        if(Item.IsGem){DrawColoredPolygon([center+new Vector2(0,-18),center+new Vector2(14,-4),center+new Vector2(8,13),center+new Vector2(0,19),center+new Vector2(-14,-4)],color);DrawLine(center-new Vector2(10,4),center+new Vector2(10,-4),new Color("e4e6d9"),2,true);}
        else if(category=="weapon") {
            DrawLine(center+new Vector2(-12,13),center+new Vector2(11,-15),color,5,true);
            DrawLine(center+new Vector2(-12,0),center+new Vector2(0,10),color,3,true);
            if(Item.VisualKey=="dwarf_battle_axe") DrawColoredPolygon([center+new Vector2(-2,-13),center+new Vector2(15,-16),center+new Vector2(17,-2),center+new Vector2(2,-5)],color);
        } else if(category=="armor"&&Item.EquipSlot!="off_hand") {
            DrawPolyline([center+new Vector2(-8,-16),center+new Vector2(-18,-10),center+new Vector2(-13,0),center+new Vector2(-9,-3),center+new Vector2(-9,16),center+new Vector2(9,16),center+new Vector2(9,-3),center+new Vector2(13,0),center+new Vector2(18,-10),center+new Vector2(8,-16)],color,3,true);
        } else if(category=="armor") {
            DrawPolyline([center+new Vector2(-14,-14),center+new Vector2(14,-14),center+new Vector2(12,6),center+new Vector2(0,17),center+new Vector2(-12,6),center+new Vector2(-14,-14)],color,3,true);
            DrawLine(center-new Vector2(0,12),center+new Vector2(0,9),color,2,true);
        } else if(category=="consumable") {
            DrawCircle(center+new Vector2(0,5),11,color,false,3,true);DrawRect(new Rect2(center-new Vector2(5,16),new Vector2(10,13)),color,false,2);DrawLine(center-new Vector2(7,17),center+new Vector2(7,-17),color,3,true);
        } else DrawPolyline([center+new Vector2(0,-16),center+new Vector2(14,0),center+new Vector2(0,16),center+new Vector2(-14,0),center+new Vector2(0,-16)],color,3,true);
        if(Item.Quantity>1) DrawString(ThemeDB.FallbackFont,new Vector2(Size.X-22,Size.Y-5),Item.Quantity.ToString(),HorizontalAlignment.Left,-1,12,Colors.White);
        if(Item.IsEquipped) DrawRect(new Rect2(6,Size.Y-5,Size.X-12,2),new Color("d0b27a"));
    }
    public override GodotObject _MakeCustomTooltip(string forText){var panel=new PanelContainer();var label=new Label{Text=forText+(Item?.IsGem==true?"\nGem attribute: "+InventoryPresentation.Title(Item.GemFamily??"unknown"):""),CustomMinimumSize=new(230,0),AutowrapMode=TextServer.AutowrapMode.WordSmart};label.AddThemeFontSizeOverride("font_size",14);label.AddThemeColorOverride("font_color",Item is null?Colors.White:Content(Item));var frame=new StyleBoxFlat{BgColor=new Color("101719"),BorderColor=Item is null?Colors.White:Border(Item),BorderWidthLeft=2,BorderWidthRight=2,BorderWidthTop=2,BorderWidthBottom=2,ContentMarginLeft=8,ContentMarginRight=8,ContentMarginTop=8,ContentMarginBottom=8};panel.AddThemeStyleboxOverride("panel",frame);panel.AddChild(label);panel.CustomMinimumSize=new(280,0);return panel;}
}
