#nullable enable
using System;
using System.Linq;
using System.Threading.Tasks;
using Ashenfall.Domain;
using Ashenfall.Inventory;
using Godot;
namespace Ashenfall.UI;
/// <summary>Selected-item inspector embedded beside the pack. Never obscures inventory or owns game rules.</summary>
public partial class AdvancedEquipmentPanel:PanelContainer
{
 InventorySession? session;Func<string,Guid,Guid,int,string?,Task<bool>>? command;
 VBoxContainer box=null!,sockets=null!;Label title=null!,summary=null!,experience=null!,feedback=null!;RichTextLabel comparison=null!;ProgressBar progress=null!;
 LineEdit name=null!;Button equip=null!,rename=null!,reset=null!;Guid selected;bool busy,pendingSave;Func<bool>? pending;
 public bool CustomizationAvailable=>!busy&&!pendingSave&&session?.AdvancedBusy!=true&&session?.MutationsAllowed==true;
 public void Bind(InventorySession value,Func<string,Guid,Guid,int,string?,Task<bool>>? send,Func<bool>? awaiting=null){session=value;command=send;pending=awaiting;}
 public override void _Ready(){
  Name="ItemInspector";CustomMinimumSize=new(285,0);SizeFlagsHorizontal=SizeFlags.ExpandFill;
  var scroll=new ScrollContainer{Name="InspectorScroll",HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,SizeFlagsVertical=SizeFlags.ExpandFill};AddChild(scroll);
  box=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};box.AddThemeConstantOverride("separation",10);scroll.AddChild(box);
  Label Text(string text,int size=14){var l=new Label{Text=text,AutowrapMode=TextServer.AutowrapMode.WordSmart};l.AddThemeFontSizeOverride("font_size",size);box.AddChild(l);return l;}
  Text("ITEM INSPECTION",13);title=Text("Select an item",21);summary=Text("Choose an item in your pack or equipment slots.");
  experience=Text("");progress=new ProgressBar{ShowPercentage=false,CustomMinimumSize=new(0,10)};box.AddChild(progress);
  comparison=new RichTextLabel{BbcodeEnabled=true,FitContent=true,ScrollActive=false,CustomMinimumSize=new(0,0)};comparison.AddThemeFontSizeOverride("normal_font_size",14);box.AddChild(comparison);
  equip=new Button{Text="Equip selected item"};equip.Pressed+=async()=>{if(session is null||selected==Guid.Empty)return;var item=session.Confirmed!.Items.Single(i=>i.OwnedItemId==selected);await session.ChangeAsync(selected,item.IsEquipped?null:item.EquipSlot);Refresh();};box.AddChild(equip);
  box.AddChild(new HSeparator());name=new LineEdit{Name="CustomItemName",PlaceholderText="Custom equipment name",MaxLength=48};box.AddChild(name);
  var names=new HBoxContainer();box.AddChild(names);rename=new Button{Text="Rename"};reset=new Button{Text="Reset name"};rename.Pressed+=()=>Send("rename");reset.Pressed+=()=>Send("rename",resetName:true);names.AddChild(rename);names.AddChild(reset);
  Text("GEMS & SOCKETS",13);sockets=new VBoxContainer();box.AddChild(sockets);
  feedback=Text("");var retry=new Button{Text="Retry save / refresh pack"};retry.Pressed+=()=>Send("retry");box.AddChild(retry);box.MoveChild(equip,2);box.MoveChild(name,3);box.MoveChild(names,4);box.MoveChild(experience,2);box.MoveChild(progress,3);Refresh();
 }
 public void Open(){Refresh();GrabFocus();}
 public void SelectItem(Guid id){selected=id;Refresh();}
 public void Refresh(){
  if(title is null||session?.Game is not {} game)return;try{pendingSave=pending?.Invoke()==true;}catch(Exception e)when(e is System.IO.IOException or InvalidOperationException){pendingSave=true;}
  bool blocked=busy||pendingSave||session.AdvancedBusy||!session.MutationsAllowed;var b=game.State;var view=session.Confirmed!;var item=view.Items.SingleOrDefault(i=>i.OwnedItemId==selected);
  if(item is null){title.Text="Select an item";summary.Text="Click a weapon, armor piece or gem to see its details.";equip.Visible=false;name.Visible=false;rename.Visible=reset.Visible=false;progress.Visible=false;experience.Text="";comparison.Text="";foreach(var n in sockets.GetChildren()){sockets.RemoveChild(n);n.QueueFree();}return;}
  title.Text=item.DisplayName;title.AddThemeColorOverride("font_color",InventoryItemSlot.Content(item));
  summary.AddThemeColorOverride("font_color",InventoryItemSlot.Content(item));
  var instance=b.Advanced?.Instances.SingleOrDefault(i=>i.OwnedItemId==selected);var g=instance?.Generated;
  summary.Text=InventoryPresentation.Title(item.Rarity)+"  |  "+(item.IsGem?"Gem":InventoryPresentation.Title(item.EquipSlot??item.Category))+"\n"+
   string.Join("\n",item.Modifiers.Where(m=>m.Amount!=0).GroupBy(m=>(m.StatCode,m.ModifierKind)).Select(g=>g.First() with{Amount=g.Sum(m=>m.Amount)}).Select(m=>(m.Amount>=0?"+":"")+m.Amount+(m.ModifierKind=="percent"?"%":"")+" "+InventoryPresentation.Title(m.StatCode)))+
   (g is null?"":$"\nRequires character level {g.RequiredCharacterLevel}\nBase: "+string.Join(", ",g.BaseStats.Select(v=>InventoryPresentation.Title(v.Stat)+" "+v.Amount))+"\nEnchantments: "+(g.Enchantments.Count==0?"None":string.Join(", ",g.Enchantments.Select(e=>InventoryPresentation.Title(e.Value.Stat)+" +"+e.Value.Amount))));
  if(g?.Kind=="equipment")summary.Text+="\nCompatible gems: "+string.Join(", ",g.AllowedGemTags.Select(InventoryPresentation.Title));
  var timing=g?.WeaponTiming??b.Physical?.Weapons.FirstOrDefault(w=>w.ItemDefinitionId==item.EffectiveDefinitionId)?.Timing;
  if(timing is not null)summary.Text+=$"\nAttack cycle: {timing.CycleMs/1000m:0.##} s";
  experience.Text=g is null?"Legacy item - no equipment progression":$"Item level {EquipmentGeneration.Level(instance!)}/{g.MaximumLevel}  |  {instance!.Experience} item XP";
  progress.Visible=g is not null;
  if(g is not null){int level=EquipmentGeneration.Level(instance!);long start=g.Progression.Thresholds[g.InitialLevel-1];long from=g.Progression.Thresholds[level-1]-start;bool max=level>=g.MaximumLevel;long next=max?from:g.Progression.Thresholds[level]-start;progress.Value=max?100:100d*(instance!.Experience-from)/Math.Max(1,next-from);experience.Text+=max?"\nMaximum potential reached":$"\n{next-instance!.Experience} XP to level {level+1}";}
  if(g?.Kind=="gem"){experience.Text="Gem - no equipment XP. Bonuses apply while socketed.";progress.Visible=false;}
  equip.Visible=item.Category is "weapon" or "armor";equip.Text=item.IsEquipped?"Unequip":"Equip";equip.Disabled=!session.CanEquip(item.OwnedItemId,item.IsEquipped?null:item.EquipSlot)||busy;
  name.Visible=rename.Visible=reset.Visible=command is not null&&item.Category is "weapon" or "armor";if(!name.HasFocus())name.Text=instance?.CustomName??"";rename.Disabled=reset.Disabled=blocked;
  comparison.Text="";
  if(item.EquipSlot is {} slot&&!item.IsEquipped){try{
   var assignment=b.Equipment.Where(e=>e.Slot!=slot&&e.OwnedItemId!=item.OwnedItemId).Append(new SessionEquipment(slot,item.OwnedItemId)).ToArray();
   var result=GameSession.Calculate(b,assignment);string Delta(string label,decimal change)=>change==0?"":$"[color={(change>0?"#9fca89":"#e88d80")}]{label} {(change>0?"+":"")}{change}[/color]\n";
   comparison.Text="Compared with equipped\n"+Delta("Minimum damage",result.Combat.MinDamage-b.Combat.MinDamage)+Delta("Maximum damage",result.Combat.MaxDamage-b.Combat.MaxDamage)+Delta("Armor",result.Stats.Armor-b.EffectiveStats.Armor)+Delta("Health",result.Stats.MaxHealth-b.EffectiveStats.MaxHealth)+Delta("Critical chance",result.Combat.CriticalChancePercent-b.Combat.CriticalChancePercent)+Delta("Critical bonus",result.Combat.CriticalDamageBonusPercent-b.Combat.CriticalDamageBonusPercent)+Delta("Strength",result.Stats.Strength-b.EffectiveStats.Strength)+Delta("Vitality",result.Stats.Vitality-b.EffectiveStats.Vitality);
  }catch(ArgumentException){comparison.Text="Unequip conflicting equipment before using this item.";}}
  foreach(var n in sockets.GetChildren()){sockets.RemoveChild(n);n.QueueFree();}
  if(item.IsGem){var l=new Label{Text="Drag this gem onto an empty compatible socket.\n"+(g is null?"":InventoryPresentation.Title(g.GemTag)),AutowrapMode=TextServer.AutowrapMode.WordSmart};sockets.AddChild(l);}
  else if(g is {Kind:"equipment"}){
   for(int i=0;i<g.SocketCount;i++){
    int index=i;var occupied=b.Advanced!.Sockets.SingleOrDefault(s=>s.EquipmentId==selected&&s.SocketIndex==index);var row=new VBoxContainer();sockets.AddChild(row);
    string GemName(Guid id){var state=b.Advanced!.Instances.Single(x=>x.OwnedItemId==id);return view.Items.SingleOrDefault(x=>x.OwnedItemId==id)?.DisplayName??state.CustomName??InventoryPresentation.ItemName(state.Generated!.DefinitionCode,InventoryPresentation.Title(state.Generated.DefinitionCode));}
    if(occupied is not null){var gem=b.Advanced!.Instances.Single(x=>x.OwnedItemId==occupied.GemId).Generated!;var target=new GemSocketTarget{Text=$"Socket {i+1}: {GemName(occupied.GemId)}",TooltipText=InventoryPresentation.Title(gem.Rarity)+" gem | "+InventoryPresentation.Title(ItemVisualIdentity.GemFamily(gem)??gem.GemTag)+"\nDrag back to any pack cell to extract, or click its X.",Disabled=blocked,SocketGem=occupied.GemId,SocketHost=selected,AttributeColor=new Color(ItemVisualIdentity.GemColor(ItemVisualIdentity.GemFamily(gem)))};target.Extract=()=>Send("extract",occupied.GemId,index);row.AddChild(target);}
    else{var target=new GemSocketTarget{Text=$"Socket {i+1}: Empty - drag compatible gem here",TooltipText="Accepts loose "+string.Join(", ",g.AllowedGemTags)+" gems.",Disabled=blocked};target.Compatible=id=>Compatible(b,g,id);target.Insert=id=>Send("insert",id,index);target.Rejected=()=>feedback.Text="This gem is not compatible or the socket is occupied.";row.AddChild(target);}

   }
   if(g.SocketCount==0)sockets.AddChild(new Label{Text="This item has no sockets."});
  }
  feedback.Text=session.Status;
 }
 public void InsertFirstCompatible(Guid gem){if(session?.Game is not {} game||busy)return;var b=game.State;var host=b.Advanced?.Instances.SingleOrDefault(i=>i.OwnedItemId==selected)?.Generated;if(host is null||!Compatible(b,host,gem)){feedback.Text="Select compatible equipment, then right-click a loose gem, or drag it to an empty socket.";return;}var index=Enumerable.Range(0,host.SocketCount).FirstOrDefault(n=>!b.Advanced!.Sockets.Any(s=>s.EquipmentId==selected&&s.SocketIndex==n),-1);if(index<0){feedback.Text="All sockets are occupied. Extract a gem first.";return;}Send("insert",gem,index);}
 static bool Compatible(SessionBootstrap b,GeneratedItem host,Guid id)=>b.Advanced!.Instances.Any(i=>i.OwnedItemId==id&&i.Generated is {Kind:"gem"} gem&&host.AllowedGemTags.Contains(gem.GemTag))&&!b.Advanced.Sockets.Any(s=>s.GemId==id)&&!b.Equipment.Any(e=>e.OwnedItemId==id);
 async void Send(string kind,Guid gem=default,int index=0,bool resetName=false){if(command is null||busy||session?.AdvancedBusy==true||kind!="retry"&&(pendingSave||session?.MutationsAllowed!=true))return;var requestedName=resetName?null:name.Text;busy=true;Refresh();try{await command(kind,selected,gem,index,requestedName);}finally{busy=false;Refresh();}}
}
