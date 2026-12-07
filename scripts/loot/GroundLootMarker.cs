#nullable enable
using Ashenfall.Domain;
using Ashenfall.UI;
using Godot;
namespace Ashenfall.Loot;
public partial class GroundLootMarker:Area3D
{
    public GroundLootState State {get;set;}=null!;
    public override void _Ready(){CollisionLayer=2;CollisionMask=0;InputRayPickable=true;AddChild(new CollisionShape3D{Shape=new CapsuleShape3D{Radius=.4f,Height=1.5f},Position=Vector3.Up*.65f});
        var rarity=InventoryItemSlot.Rarity(State.Item.Rarity);var color=State.Item.Kind=="gem"?new Color(Ashenfall.Inventory.ItemVisualIdentity.GemColor(Ashenfall.Inventory.ItemVisualIdentity.GemFamily(State.Item))):rarity;var visual=new Node3D{Name="Presentation"};AddChild(visual);visual.AddChild(new MeshInstance3D{Mesh=new CylinderMesh{TopRadius=.08f,BottomRadius=.22f,Height=.9f},Position=Vector3.Up*.5f,MaterialOverride=new StandardMaterial3D{AlbedoColor=new Color(color,.8f),EmissionEnabled=true,Emission=color,EmissionEnergyMultiplier=2,Transparency=BaseMaterial3D.TransparencyEnum.Alpha}});
        visual.AddChild(new Label3D{Text=Ashenfall.Inventory.InventoryPresentation.ItemName(State.Item.DefinitionCode,Ashenfall.Inventory.InventoryPresentation.Title(State.Item.DefinitionCode))+"\n"+State.Item.Rarity.ToUpperInvariant()+" - click to collect",Modulate=color,OutlineSize=8,NoDepthTest=true,Position=Vector3.Up*1.1f,Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,FontSize=30,PixelSize=.008f});}
}
