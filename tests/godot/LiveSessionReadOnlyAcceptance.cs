#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ashenfall.Characters;
using Ashenfall.Combat;
using Ashenfall.Domain;
using Ashenfall.Enemies;
using Ashenfall.Inventory;
using Ashenfall.UI;
using Godot;

namespace Ashenfall.Validation;

/// <summary>Explicit live acceptance scene. GET/UI inspection only; requires an independently guarded read-only API.</summary>
public partial class LiveSessionReadOnlyAcceptance : Node
{
    sealed class HttpObserver : IObserver<DiagnosticListener>,IObserver<KeyValuePair<string,object?>>,IDisposable
    {
        readonly List<IDisposable> subscriptions=[];
        readonly List<string> events=[];
        public int Calls { get { lock(events) return events.Count; } }
        public string[] Events { get { lock(events) return events.ToArray(); } }
        public void OnNext(DiagnosticListener listener) { if(listener.Name=="HttpHandlerDiagnosticListener") subscriptions.Add(listener.Subscribe(this)); }
        public void OnNext(KeyValuePair<string,object?> e)
        {
            if(e.Key!="System.Net.Http.HttpRequestOut.Start") return;
            var request=e.Value?.GetType().GetProperty("Request")?.GetValue(e.Value) as HttpRequestMessage;
            if(request?.RequestUri is { IsLoopback:true,Port:5108 } uri)
                lock(events) events.Add(request.Method.Method+" "+uri.AbsolutePath); // Never inspect/log headers or tokens.
        }
        public void OnError(Exception _) { }
        public void OnCompleted() { }
        public void Dispose() { foreach(var s in subscriptions) s.Dispose(); }
    }
    sealed class ControlledRandom(double unit) : ICombatRandom
    {
        public int NextIntInclusive(int minimum,int maximum)=>minimum;
        public double NextUnit()=>unit;
    }
    readonly JsonSerializerOptions json=new(JsonSerializerDefaults.Web) { WriteIndented=true };
    string evidence="";
    static void Check(bool value,string message) { if(!value) throw new InvalidOperationException(message); }
    async Task Frames(int n=3) { for(int i=0;i<n;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); }
    async Task Physics(int n=12) { for(int i=0;i<n;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    async Task Until(Func<bool> predicate)
    {
        for(int i=0;i<1200;i++) { if(predicate()) return;await Frames(1);await ToSignal(GetTree().CreateTimer(0.02),SceneTreeTimer.SignalName.Timeout); }
        throw new InvalidOperationException("Live acceptance timed out");
    }
    void Toggle()=>GetViewport().PushInput(new InputEventKey { Keycode=Key.I,PhysicalKeycode=Key.I,Pressed=true },true);
    async Task Click(Control control)
    {
        var p=control.GetGlobalRect().GetCenter();GetViewport().PushInput(new InputEventMouseMotion { Position=p,GlobalPosition=p },true);
        GetViewport().PushInput(new InputEventMouseButton { Position=p,GlobalPosition=p,ButtonIndex=MouseButton.Left,Pressed=true },true);await Frames(1);
        GetViewport().PushInput(new InputEventMouseButton { Position=p,GlobalPosition=p,ButtonIndex=MouseButton.Left,Pressed=false },true);await Frames();
    }
    async Task ControlApi(string action)
    {
        var request=Guid.NewGuid().ToString("N");var target=Path.Combine(evidence,"godot-control.json");
        File.WriteAllText(target+".tmp",JsonSerializer.Serialize(new { action,request }));File.Move(target+".tmp",target,true);
        await Until(()=> {
            var ack=Path.Combine(evidence,"godot-control-ack.json");if(!File.Exists(ack)) return false;
            using var d=JsonDocument.Parse(File.ReadAllText(ack));return d.RootElement.GetProperty("request").GetString()==request;
        });
    }
    async Task Capture(string name)
    {
        if(DisplayServer.GetName()=="headless") return;
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        Check(GetViewport().GetTexture().GetImage().SavePng("res://docs/architecture/images/09D3B2A_"+name+".png")==Error.Ok,"Live capture failed");
    }
    public override void _Ready() { Run(); }
    async void Run()
    {
        using var observer=new HttpObserver();using var subscription=DiagnosticListener.AllListeners.Subscribe(observer);
        try
        {
            Check(OS.IsDebugBuild(),"Acceptance scene requires debug build");
            evidence=System.Environment.GetEnvironmentVariable("ASHENFALL_ACCEPTANCE_DIRECTORY")??throw new InvalidOperationException("Private acceptance evidence required");
            Check(new Uri(System.Environment.GetEnvironmentVariable("ASHENFALL_CHARACTER_API_URL")!).Port==5108,"Explicit verified endpoint required");
            var actor=Guid.Parse("d9a62a3c-4996-4276-8ab8-2c4d6f2ec988");
            var expected=PersistedCharacterClient.DecodeBootstrap(File.ReadAllBytes(Path.Combine(evidence,"bootstrap.json")),actor);
            var preview=GD.Load<PackedScene>("res://scenes/world/CharacterPersistencePreview.tscn").Instantiate<CharacterPersistencePreview>();AddChild(preview);
            await Until(()=>preview.GetNodeOrNull<Node>("AshenfallDwarfPlayableDemo") is not null);
            var window=preview.GetNode<InventoryWindow>("InventoryWindow");
            var session=(InventorySession)typeof(CharacterPersistencePreview).GetField("_inventorySession",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(preview)!;
            var accepted=session.Game!.State;
            Check(JsonSerializer.Serialize(accepted,json)==JsonSerializer.Serialize(GameSession.Initialize(expected,actor).State,json),"Live Godot bootstrap differs from verified HTTP response");
            Check(observer.Calls==1 && !window.IsOpen,"One bootstrap and closed startup required");
            var camp=preview.GetNode<Node>("AshenfallDwarfPlayableDemo");var player=camp.GetNode<PlayerController>("World/FutureActors/Player");
            var health=player.GetNode<HealthComponent>("Health");var hud=camp.GetNode<PlayerHealthHud>("PlayerHealthHud");
            await Physics(35);
            Check(player.IsVisibleInTree() && GetViewport().GetCamera3D() is { Current:true } && camp.GetNode<DwarfPlayerPresentation>("DwarfPresentation").Presentation.IsVisibleInTree(),"Live world/dwarf/camera missing");
            Check(health.MaximumHealth==expected.EffectiveStats.MaxHealth && health.CurrentHealth==expected.EffectiveStats.MaxHealth && hud.Bar.MaxValue==expected.EffectiveStats.MaxHealth,"Live health/HUD mismatch");
            var start=player.GlobalPosition;var orientation=GetViewport().GetCamera3D().GlobalBasis;
            Input.ActionPress("move_right");await Physics(18);Input.ActionRelease("move_right");await Physics(3);
            Check(player.GlobalPosition.DistanceTo(start)>0.2f && GetViewport().GetCamera3D().GlobalBasis.IsEqualApprox(orientation),"Movement/camera changed");
            await Capture("CAMP");
            int before=observer.Calls;var openTimes=new List<double>();
            for(int i=0;i<5;i++)
            {
                var watch=Stopwatch.StartNew();Toggle();Check(window.IsOpen,"I did not open live inventory");await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);watch.Stop();openTimes.Add(watch.Elapsed.TotalMilliseconds);
                Check(window.DisplayedProfile!.Items.Count==expected.Items.Count && window.DisplayedProfile.Equipment.Count==expected.Equipment.Count,"Real inventory contents differ");
                if(i==0)
                {
                    var first=window.FindChildren("*","",true,false).OfType<InventoryItemSlot>().First(x=>x.TargetSlot is null && x.Item is not null);
                    var point=first.GetGlobalRect().GetCenter();GetViewport().PushInput(new InputEventMouseMotion { Position=point,GlobalPosition=point },true);
                    await ToSignal(GetTree().CreateTimer(0.8),SceneTreeTimer.SignalName.Timeout);Check(!string.IsNullOrWhiteSpace(first.TooltipText),"Live tooltip absent");
                    var scroll=(ScrollContainer)window.FindChild("PackScroll",true,false);scroll.ScrollVertical=100;await Frames();Check(window.DisplayedProfile.Items.Count==expected.Items.Count,"Scrolling lost real inventory entries");
                    await Capture("INVENTORY");await Click((Control)window.FindChild("Close",true,false));
                }
                else Toggle();
                await Frames();Check(!window.IsOpen && camp.ProcessMode!=ProcessModeEnum.Disabled,"Closing did not restore gameplay");
            }
            Check(observer.Calls==before,"Open/close/hover/scroll emitted HTTP");await Capture("CLOSED");
            await ControlApi("stop");var offlineCount=observer.Calls;
            Toggle();await Frames();Check(window.IsOpen && ReferenceEquals(accepted,session.Game.State) && observer.Calls==offlineCount,"Offline pack did not use cached state");
            await Click((Control)window.FindChild("Refresh",true,false));await Until(()=>!window.RequestPending);
            Check(window.IsStale && ReferenceEquals(accepted,session.Game.State) && observer.Calls==offlineCount+1,"Offline explicit refresh corrupted cached state or request count");
            await Capture("OFFLINE");
            await ControlApi("start");await Click((Control)window.FindChild("Refresh",true,false));await Until(()=>!window.RequestPending);
            Check(!window.IsStale && ReferenceEquals(accepted,session.Game.State),"Reconnect did not recover unchanged confirmed state");
            var entryCount=observer.Calls;await Click((Control)window.FindChild("BeginEncounter",true,false));await Until(()=>preview.PinnedSnapshot is not null);
            Check(observer.Calls==entryCount+1 && session.MutationsAllowed==false,"Encounter entry did not load fresh bootstrap or equipment restriction failed");
            var encounter=preview.GetNode<Node>("AshenfallDwarfPlayableDemo");player=encounter.GetNode<PlayerController>("World/FutureActors/Player");health=player.GetNode<HealthComponent>("Health");
            var enemy=encounter.GetNode<EnemyController>("FallenGuardian");var damage=encounter.GetNode<MeleeDamageController>("MeleeDamage");
            Check(health.MaximumHealth==expected.EffectiveStats.MaxHealth && health.CurrentHealth==health.MaximumHealth && damage.Damage==expected.EffectiveStats.Damage,"Actual encounter profile mismatch");
            var back=GetViewport().GetCamera3D().GlobalBasis.Z;back.Y=0;player.GlobalPosition=enemy.GlobalPosition+back.Normalized()*1.2f;player.Velocity=Vector3.Zero;player.ResetPhysicsInterpolation();
            await Until(()=>health.CurrentHealth<health.MaximumHealth);int hurt=health.CurrentHealth;
            Toggle();await Frames();int attacks=enemy.AttackCount;await Physics(20);Check(health.CurrentHealth==hurt && enemy.AttackCount==attacks && encounter.ProcessMode==ProcessModeEnum.Disabled,"Inventory no longer pauses B.2 simulation");
            var refreshCount=observer.Calls;await Click((Control)window.FindChild("Refresh",true,false));await Until(()=>!window.RequestPending);
            Check(health.CurrentHealth==hurt && health.MaximumHealth==expected.EffectiveStats.MaxHealth && damage.Damage==expected.EffectiveStats.Damage && observer.Calls==refreshCount+1,"Refresh healed or changed runtime profile");
            Toggle();await Frames();var enemyHealth=enemy.GetNode<HealthComponent>("Health");int beforeHit=enemyHealth.CurrentHealth;
            var melee=encounter.GetNode<PlayerMeleeController>("PlayerMelee");Check(melee.IssueAttack(enemy.GetNode<MeleeTarget>("MeleeTarget")),"Live attack command failed");await Until(()=>damage.SuccessfulHits>0);
            var f=expected.Combat;var normal=CombatDamageCalculator.CalculatePercent(f.MinDamage,f.MaxDamage,(double)f.CriticalChancePercent,(double)f.CriticalDamageBonusPercent,new ControlledRandom(0.99));
            var critical=CombatDamageCalculator.CalculatePercent(f.MinDamage,f.MaxDamage,(double)f.CriticalChancePercent,(double)f.CriticalDamageBonusPercent,new ControlledRandom(0));
            Check(!normal.Critical && critical.Critical && critical.FinalDamage==normal.FinalDamage*2,"Real published combat profile failed deterministic critical parity");
            Check(beforeHit-enemyHealth.CurrentHealth==(damage.LastImpactCritical?critical.FinalDamage:normal.FinalDamage),"Actual hit damage differs from live combat profile");
            Check(observer.Events.All(x=>x.StartsWith("GET ",StringComparison.Ordinal)),"Acceptance attempted a persistent mutation");
            File.WriteAllText(Path.Combine(evidence,"godot-results.json"),JsonSerializer.Serialize(new {
                Character=actor,Revision=session.Game!.ConfirmedDatabaseRevision,ExpectedHp=expected.EffectiveStats.MaxHealth,ExpectedDamage=expected.EffectiveStats.Damage,
                InitialBootstrapRequests=1,RepeatedOpenCloseInspectRequests=0,OfflineOpenRequests=0,OfflineExplicitRefreshRequests=1,
                Recovered=true,ActualRuntimeHpAfterDamage=hurt,RefreshDidNotHeal=true,EquipmentCommandsAttempted=0,
                GameplayHits=damage.SuccessfulHits,ActualDamageApplied=beforeHit-enemyHealth.CurrentHealth,NaturalCriticalObserved=damage.LastImpactCritical,
                DeterministicNormalFromLiveProfile=normal.FinalDamage,DeterministicCriticalFromLiveProfile=critical.FinalDamage,
                OpenToRenderedFrameMilliseconds=openTimes,HttpRequests=observer.Events,VisibleWorld=true,HudCorrect=true,InventoryPausedEncounter=true
            },json));
            preview.QueueFree();await Frames();GD.Print("Live read-only Godot acceptance passed: real bootstrap/parity, inventory/HUD/equipment, movement, cached zero-request inspection, owned API outage/recovery, fresh encounter, paused inventory, hit and no-heal refresh. No equipment endpoint invoked.");GetTree().Quit(0);
        }
        catch(Exception e)
        {
            if(evidence!="") File.WriteAllText(Path.Combine(evidence,"godot-failure.txt"),e.ToString());
            GD.PushError("Live read-only acceptance failed: "+e.Message);GetTree().Quit(1);
        }
    }
}
