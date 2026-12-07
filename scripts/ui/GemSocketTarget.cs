#nullable enable
using System;
using Godot;
namespace Ashenfall.UI;
public partial class GemSocketTarget:Button
{
 public Func<Guid,bool>? Compatible;
 public Action<Guid>? Insert;
 public Action? Rejected;
 public Action? Extract;
 Button? extraction;bool extractionRequested,cancelExtraction;Vector2 extractionPress;
 public Guid SocketGem,SocketHost;
 public Color AttributeColor=Colors.White;
 bool dragging,valid;
 public bool DropHighlighted=>dragging&&valid;
 public override void _Ready(){CustomMinimumSize=new(0,48);MouseFilter=MouseFilterEnum.Stop;if(SocketGem!=Guid.Empty){AddThemeColorOverride("font_color",AttributeColor);Icon=GD.Load<Texture2D>("res://assets/icons/equipment/gem.svg");ExpandIcon=true;AddThemeConstantOverride("icon_max_width",24);foreach(var key in new[]{"icon_normal_color","icon_hover_color","icon_pressed_color","icon_hover_pressed_color","icon_focus_color","icon_disabled_color","font_hover_color","font_pressed_color"})AddThemeColorOverride(key,AttributeColor);BuildExtraction();}}
 void BuildExtraction(){
  extraction=new Button{Name="SocketExtract",Text="\u00d7",TooltipText="Extract this gem and return it to your inventory",CustomMinimumSize=new(24,24),MouseFilter=MouseFilterEnum.Stop,Disabled=Disabled};
  AddChild(extraction);extraction.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);extraction.OffsetLeft=-27;extraction.OffsetRight=-3;extraction.OffsetTop=3;extraction.OffsetBottom=27;extraction.AddThemeFontSizeOverride("font_size",16);
  extraction.Flat=true;extraction.AddThemeStyleboxOverride("normal",new StyleBoxEmpty());extraction.AddThemeStyleboxOverride("disabled",new StyleBoxEmpty());
  foreach(var state in new[]{"hover","pressed"})extraction.AddThemeStyleboxOverride(state,new StyleBoxFlat{BgColor=new Color(1,1,1,.10f)});
  foreach(var state in new[]{"normal","hover","pressed","disabled"}){var style=(StyleBox)GetThemeStylebox(state).Duplicate();style.ContentMarginRight=34;AddThemeStyleboxOverride(state,style);}
  Alignment=HorizontalAlignment.Left;ClipText=true;
  extraction.GuiInput+=e=>{if(e is InputEventMouseButton m&&m.ButtonIndex==MouseButton.Left&&m.Pressed){cancelExtraction=false;extractionPress=m.Position;}else if(e is InputEventMouseMotion motion&&(motion.ButtonMask&MouseButtonMask.Left)!=0&&motion.Position.DistanceTo(extractionPress)>6)cancelExtraction=true;else if(e is InputEventKey k&&k.Pressed)cancelExtraction=false;};
  extraction.Pressed+=()=>{if(extractionRequested||cancelExtraction||Disabled||GetViewport().GuiIsDragging())return;extractionRequested=true;extraction.Disabled=true;Extract?.Invoke();};
 }
 public override void _Notification(int what){if(what==NotificationDragBegin){dragging=true;var data=GetViewport().GuiGetDragData();valid=SocketGem==Guid.Empty&&Id(data,out var id)&&Compatible?.Invoke(id)==true;QueueRedraw();}else if(what==NotificationDragEnd){dragging=false;valid=false;QueueRedraw();}}
 public override void _Draw(){DrawRect(new Rect2(new Vector2(2,2),Size-new Vector2(4,4)),dragging?(valid?new Color("2CDB70"):new Color("6D7278")):SocketGem!=Guid.Empty?AttributeColor:new Color("85939B"),false,valid?3:2);}
 public override Variant _GetDragData(Vector2 position){if(Disabled||SocketGem==Guid.Empty||extraction?.GetRect().HasPoint(position)==true)return default;SetDragPreview(new Label{Text=Text,Modulate=AttributeColor});return new Godot.Collections.Dictionary{{"owned_id",SocketGem.ToString()},{"socket_host",SocketHost.ToString()}};}
 bool Id(Variant data,out Guid id){id=default;return !Disabled&&data.VariantType==Variant.Type.Dictionary&&data.AsGodotDictionary().TryGetValue("owned_id",out var v)&&Guid.TryParse(v.AsString(),out id);}
 public override bool _CanDropData(Vector2 position,Variant data){if(SocketGem!=Guid.Empty||!Id(data,out var id))return false;bool ok=Compatible?.Invoke(id)==true;if(!ok)Rejected?.Invoke();return ok;}
 public override void _DropData(Vector2 position,Variant data){if(_CanDropData(position,data)&&Id(data,out var id))Insert?.Invoke(id);else Rejected?.Invoke();}
}
