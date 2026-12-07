#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Ashenfall.Inventory;

namespace Ashenfall.UI;

public partial class InventoryWindow : CanvasLayer
{
    [Export] public Theme? InventoryTheme { get; set; }
    public bool IsOpen=>_overlay?.Visible==true;
    public int DisplayedCellCount=>_grid?.GetChildCount()??0;
    public InventoryView? DisplayedProfile=>_session?.Confirmed;
    public bool RequestPending=>_session?.Busy==true;
    public bool IsStale=>_session?.IsStale??true;
    public string Feedback=>_status?.Text??"";
    public Action<bool>? ModalChanged;
    public Action? BeginEncounter;
    public Func<string,Guid,Guid,int,string?,Task<bool>>? AdvancedCommand;
    public Func<bool>? HasPendingCustomization;
    AdvancedEquipmentPanel? _advancedPanel;
    public bool EncounterStarted { get; private set; }
    InventorySession? _session;
    Control? _overlay;
    GridContainer? _grid;
    OptionButton? _filter;
    ScrollContainer? _packScroll;
    Label? _status,_count,_empty,_profile,_statsNote;
    Button? _refresh,_begin;
    readonly Dictionary<string,InventoryItemSlot> _equipment=[];
    readonly Dictionary<string,Label> _values=[];
    bool _launching;
    string? _encounterError;
    readonly CancellationTokenSource _lifetime=new();
    PackedScene? _slotScene;
    public override void _Ready()
    {
        _slotScene=GD.Load<PackedScene>("res://scenes/ui/InventoryItemSlot.tscn");
        _overlay=new Control { Name="Modal",MouseFilter=Control.MouseFilterEnum.Stop,Theme=InventoryTheme,Visible=false };AddChild(_overlay);_overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _overlay.GuiInput+=e=> { if(e is InputEventMouse) _overlay.AcceptEvent(); };
        var shade=new ColorRect { Color=new Color(0.015f,0.025f,0.028f,0.45f),MouseFilter=Control.MouseFilterEnum.Ignore };_overlay.AddChild(shade);shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var margin=new MarginContainer { Name="Frame",MouseFilter=Control.MouseFilterEnum.Stop };_overlay.AddChild(margin);margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);margin.AddThemeConstantOverride("margin_left",16);margin.AddThemeConstantOverride("margin_right",16);margin.AddThemeConstantOverride("margin_top",16);margin.AddThemeConstantOverride("margin_bottom",16);
        var panel=new PanelContainer();margin.AddChild(panel);var content=new VBoxContainer();content.AddThemeConstantOverride("separation",8);panel.AddChild(content);
        var header=new HBoxContainer();content.AddChild(header);var brand=Text("ASHENFALL   /   CHARACTER",12,new Color("ae956d"));brand.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;header.AddChild(brand);
        header.AddChild(Text("[ I ]  CLOSE PACK",12,new Color("989e95")));var close=new Button { Name="Close",Text="×",TooltipText="Close inventory (I or Escape)" };close.Pressed+=()=>SetOpen(false);header.AddChild(close);
        var title=Text("Equipment & belongings",28,new Color("dbc69d"));title.AddThemeFontOverride("font",new SystemFont { FontNames=["Georgia","Times New Roman"] });content.AddChild(title);
        _profile=Text("Your stored profile. Equipment may be changed at camp, before entering an encounter.",14,new Color("9eaaa2"));content.AddChild(_profile);
        content.AddChild(new HSeparator());var columns=new HBoxContainer { SizeFlagsVertical=Control.SizeFlags.ExpandFill };columns.AddThemeConstantOverride("separation",16);content.AddChild(columns);
        var gearScroll=new ScrollContainer{CustomMinimumSize=new(295,0),HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};columns.AddChild(gearScroll);
        var gear=new VBoxContainer { CustomMinimumSize=new Vector2(282,0) };gearScroll.AddChild(gear);gear.AddChild(Heading("EQUIPMENT"));
        var doll=new Control { CustomMinimumSize=new Vector2(282,315) };gear.AddChild(doll);var silhouette=new InventorySilhouette { Position=new Vector2(60,35),Size=new Vector2(160,250),MouseFilter=Control.MouseFilterEnum.Ignore };doll.AddChild(silhouette);
        var coordinates=new Dictionary<string,Vector2> { ["head"]=new(113,0),["chest"]=new(113,78),["hands"]=new(14,78),["legs"]=new(113,158),["feet"]=new(113,234),["main_hand"]=new(14,190),["off_hand"]=new(212,190) };
        foreach(var pair in coordinates) {
            var slot=Slot();slot.Name="Equipment_"+pair.Key;slot.Position=pair.Value;slot.Size=new Vector2(56,56);slot.SetItem(null,pair.Key);doll.AddChild(slot);_equipment.Add(pair.Key,slot);
            var label=Text(InventoryPresentation.Title(pair.Key),11,new Color("a5ada1"));label.Position=pair.Value+new Vector2(-9,57);label.Size=new Vector2(76,18);label.HorizontalAlignment=HorizontalAlignment.Center;label.MouseFilter=Control.MouseFilterEnum.Ignore;doll.AddChild(label);
        }
        gear.AddChild(Text("Right-click to equip / unequip\nDrag between your pack and equipment.\nTwo-handed weapons reserve the off hand.",13,new Color("88988f")));
        var pack=new VBoxContainer { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,CustomMinimumSize=new Vector2(240,0) };columns.AddChild(pack);var packHeader=new HBoxContainer();pack.AddChild(packHeader);var packTitle=Heading("BELONGINGS");packTitle.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;packHeader.AddChild(packTitle);_count=Text("—",13,new Color("a5ada1"));packHeader.AddChild(_count);
        _filter=new OptionButton{Name="InventoryFilter"};foreach(var label in new[]{"All belongings","Equipment","Loose gems"})_filter.AddItem(label);_filter.ItemSelected+=_=>Render();pack.AddChild(_filter);
        var scroll=new ScrollContainer { Name="PackScroll",SizeFlagsVertical=Control.SizeFlags.ExpandFill,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled };_packScroll=scroll;pack.AddChild(scroll);_grid=new GridContainer { Name="Grid",Columns=5 };scroll.AddChild(_grid);
        _empty=Text("Your pack is empty. No persistent items have been invented.",14,new Color("9ca99d"));_empty.AutowrapMode=TextServer.AutowrapMode.WordSmart;pack.AddChild(_empty);
        pack.AddChild(Text("Your pack expands to show every item.",12,new Color("778a83")));
        var stats=new VBoxContainer();gear.AddChild(stats);stats.AddChild(Heading("CHARACTER"));
        var statRows=new GridContainer { Columns=2 };statRows.AddThemeConstantOverride("h_separation",14);statRows.AddThemeConstantOverride("v_separation",14);stats.AddChild(statRows);
        foreach(var field in new[]{"Level","Maximum health","Damage","Critical chance","Critical bonus","Strength","Dexterity","Vitality","Armor"}) {
            var label=Text(field,15,new Color("aeb9ad"));label.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;statRows.AddChild(label);
            var value=Text("—",17,new Color("d0d3c4"));value.HorizontalAlignment=HorizontalAlignment.Right;statRows.AddChild(value);_values.Add(field,value);
        }
        stats.AddChild(new HSeparator());_statsNote=Text("Armor and attributes:\nreference values only.",12,new Color("8b9a90"));stats.AddChild(_statsNote);
        content.AddChild(new HSeparator());_status=Text("",14,new Color("cbb58e"));_status.AutowrapMode=TextServer.AutowrapMode.WordSmart;content.AddChild(_status);
        var footer=new HBoxContainer();content.AddChild(footer);_refresh=new Button { Name="Refresh",Text="Refresh profile" };_refresh.Pressed+=()=>Run(()=>_session!.Synchronization is { CanDiscardRejected:true } && !EncounterStarted ? _session.DiscardRejectedAndReconcileAsync(_lifetime.Token) : RetryOrRefresh());footer.AddChild(_refresh);var spacer=new Control { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };footer.AddChild(spacer);_begin=new Button { Name="BeginEncounter",Text="Enter encounter  →" };_begin.Pressed+=()=> { if(_session?.Busy==false) BeginEncounter?.Invoke(); };footer.AddChild(_begin);
        _advancedPanel=new AdvancedEquipmentPanel();columns.AddChild(_advancedPanel);
        Render();
    }
    async Task<bool> RetryOrRefresh()
    {
        if(_session?.Synchronization is { } sync && (!sync.Bankable)) { await _session.SynchronizeAsync(retry:true,ct:_lifetime.Token);return sync.Bankable; }
        return _session is not null && await _session.RefreshAsync(_lifetime.Token);
    }
    public override void _Process(double delta)
    {
        if(_grid is not null&&_packScroll is not null)_grid.Columns=Math.Clamp((int)(_packScroll.Size.X/60),3,8);
        if(_status is not null && !_launching && _encounterError is null && _session is not null) _status.Text=_session.Status;
        if(_refresh is not null && _session?.Synchronization is { } sync)
            _refresh.Text=sync.CanDiscardRejected && !EncounterStarted ? "Discard rejected changes / reconcile" : sync.Bankable?"Refresh profile":"Retry original operation";
    }
    static Label Text(string text,int size,Color color) { var label=new Label { Text=text };label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",color);return label; }
    static Label Heading(string text)=>Text(text,13,new Color("bd9e68"));
    InventoryItemSlot Slot()
    {
        var slot=_slotScene!.Instantiate<InventoryItemSlot>();slot.CanCommand=(id,target)=>_session?.CanEquip(id,target)==true;
        slot.CanExtractGem=id=>_session?.Game?.State.Advanced?.Sockets.Any(s=>s.GemId==id)==true&&_session.MutationsAllowed&&!_session.AdvancedBusy&&AdvancedCommand is not null&&_advancedPanel?.CustomizationAvailable==true;
        slot.ExtractGem=id=>{var socket=_session!.Game!.State.Advanced!.Sockets.Single(s=>s.GemId==id);Run(()=>AdvancedCommand!("extract",socket.EquipmentId,id,socket.SocketIndex,null));};
        slot.GemContext=id=>_advancedPanel?.InsertFirstCompatible(id);
        slot.Selected=id=>_advancedPanel?.SelectItem(id);
        slot.Command=(id,target)=>Run(()=>_session!.ChangeAsync(id,target,_lifetime.Token));return slot;
    }
    public void Bind(InventorySession session) { _session=session;Render(); }
    public void SetEncounterStarted(bool started) { EncounterStarted=started;if(_session is not null) _session.MutationsAllowed=true;Render(); }
    public void SetLaunchPending(bool pending) { _launching=pending;if(pending) _encounterError=null;Render(); }
    public void ShowEncounterFailure(string message) { _encounterError="Encounter unavailable: "+message;Render(); }
    public void SetOpen(bool open)
    {
        if(_overlay is null || open==IsOpen) return;
        if(!open && GetViewport().GuiIsDragging()) return;
        _overlay.Visible=open;ModalChanged?.Invoke(open);GetViewport().GuiReleaseFocus();
        if(open) Render();
        else if(_session is not null) _=_session.SynchronizeAsync(ct:_lifetime.Token);
        GetViewport().SetInputAsHandled();
    }
    public override void _Input(InputEvent input)
    {
        if(IsOpen&&GetViewport().GuiGetFocusOwner() is LineEdit&&input is InputEventKey textKey&&textKey.Keycode!=Key.Escape)return;
        if(input is InputEventKey key && key.Pressed && !key.Echo && !key.CtrlPressed && !key.AltPressed && !key.MetaPressed && (key.PhysicalKeycode==Key.I || key.Keycode==Key.I || IsOpen && key.Keycode==Key.Escape)) { SetOpen(!IsOpen);GetViewport().SetInputAsHandled(); }
    }
    public override void _UnhandledInput(InputEvent input)
    {
        // Native drag handling can leave pointer events unaccepted by individual controls.
        // This modal boundary runs after GUI processing and before world unhandled handlers.
        if(IsOpen && input is InputEventMouse) GetViewport().SetInputAsHandled();
    }
    async void Run(Func<Task<bool>> action)
    {
        if(_session is null || _session.Busy) return;
        try { _encounterError=null;var work=action();Render();await work;if(GodotObject.IsInstanceValid(this) && IsInsideTree()) Render(); }
        catch(OperationCanceledException) { }
    }
    public void Render()
    {
        if(_grid is null || !GodotObject.IsInstanceValid(_grid)) return;
        foreach(Node node in _grid.GetChildren()) { _grid.RemoveChild(node);node.QueueFree(); }
        var data=_session?.Confirmed;var items=data?.Items??Array.Empty<InventoryItem>();
        if(_session is not null&&_advancedPanel is not null){_advancedPanel.Bind(_session,AdvancedCommand,HasPendingCustomization);_advancedPanel.Refresh();}
        if(_filter?.Selected==1)items=items.Where(i=>i.Category is "weapon" or "armor").ToArray();
        if(_filter?.Selected==2)items=items.Where(i=>i.IsGem).ToArray();
        for(int i=0;i<InventoryPresentation.CellCount(items.Count);i++) { var slot=Slot();slot.SetItem(i<items.Count?items[i]:null);_grid.AddChild(slot); }
        bool two=items.Any(x=>x.IsEquipped && x.EquippedSlot=="main_hand" && x.HandRequirement==2);
        foreach(var pair in _equipment) pair.Value.SetItem(items.SingleOrDefault(x=>x.IsEquipped && x.EquippedSlot==pair.Key),pair.Key,pair.Key=="off_hand" && two);
        _count!.Text=items.Count+" items";_empty!.Visible=items.Count==0;_empty.Text=data is null?"Your belongings are not available yet.":"Your pack is empty.";
        _status!.Text=_launching?"Preparing a new encounter…":_encounterError??((_session?.Busy==true?"Working… ":_session?.IsStale==true?"LAST CONFIRMED • ":"")+(_session?.Status??"Explicit persistence configuration is required."));
        // Entry always obtains a fresh validated bootstrap, so it also serves as explicit safe retry/reinitialization.
        _refresh!.Disabled=_session is null || _session.Busy || _launching;_begin!.Disabled=_session is null || _session.Busy || data is null || _launching;_begin.Visible=!EncounterStarted;
        _profile!.Text=EncounterStarted?"ENCOUNTER ACTIVE   |   Equipment applies immediately. The world continues while your pack is open.":"CAMP   |   Equipment applies locally; close your pack to save.";
        if(data is null) { foreach(var value in _values.Values) value.Text="—";return; }
        _statsNote!.Text=data.SchemaVersion==2?"Armor mitigates physical hits.\nAttributes: reference values only.":"Armor and attributes:\nreference values only.";
        var s=data.EffectiveStats;var fight=data.GameplaySnapshot?.EffectiveStats;
        _values["Level"].Text=s.Level.ToString();_values["Maximum health"].Text=s.MaxHealth.ToString();_values["Damage"].Text=fight is null?s.Damage.ToString():fight.MinDamage+"–"+fight.MaxDamage;
        _values["Critical chance"].Text=fight?.CriticalChancePercent is null?"—":fight.CriticalChancePercent+"%";_values["Critical bonus"].Text=fight?.CriticalDamageBonusPercent is null?"—":"+"+fight.CriticalDamageBonusPercent+"%";
        _values["Strength"].Text=s.Strength.ToString();_values["Dexterity"].Text=s.Dexterity.ToString();_values["Vitality"].Text=s.Vitality.ToString();_values["Armor"].Text=s.Armor.ToString();
    }
    public override void _ExitTree() { _lifetime.Cancel();_lifetime.Dispose(); }
}
