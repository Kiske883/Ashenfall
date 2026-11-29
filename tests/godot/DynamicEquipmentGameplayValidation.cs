#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Ashenfall.Characters;
using Ashenfall.Combat;
using Ashenfall.Domain;
using Ashenfall.Enemies;
using Ashenfall.Inventory;
using Ashenfall.UI;
using Godot;

namespace Ashenfall.Validation;

/// <summary>Explicit live acceptance scene; requires a guarded disposable fixture and private parent runner.
/// Never used by ordinary gameplay. Parent owns the verified API and optional delay proxy.</summary>
public partial class DynamicEquipmentGameplayValidation : Node
{
    string evidence="";
    readonly List<object> measurements=[];
    static void Check(bool value,string message) { if(!value) throw new InvalidOperationException(message); }
    async Task Frames(int count=3) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); }
    async Task Physics(int count=3) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    async Task Until(Func<bool> condition)
    {
        for(int i=0;i<2000;i++) { if(condition())return;await ToSignal(GetTree().CreateTimer(0.02),SceneTreeTimer.SignalName.Timeout); }
        throw new InvalidOperationException("Live dynamic equipment acceptance timed out");
    }
    async Task Control(string action)
    {
        var request=Guid.NewGuid().ToString("N");var path=Path.Combine(evidence,"godot-control.json");
        File.WriteAllText(path+".tmp",JsonSerializer.Serialize(new { action,request }));File.Move(path+".tmp",path,true);
        await Until(()=> { var ack=Path.Combine(evidence,"godot-control-ack.json");if(!File.Exists(ack))return false;using var doc=JsonDocument.Parse(File.ReadAllText(ack));return doc.RootElement.GetProperty("request").GetString()==request; });
    }
    async Task Capture(string name)
    {
        if(DisplayServer.GetName()=="headless")return;
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        Check(GetViewport().GetTexture().GetImage().SavePng("res://docs/architecture/images/09D3B3B_"+name+".png")==Error.Ok,"Screenshot failed");
    }

    bool collecting;
    readonly List<double> frameTimes=[];
    long previousFrame;
    public override void _Process(double delta)
    {
        long now=Stopwatch.GetTimestamp();
        if(collecting && previousFrame!=0)frameTimes.Add((now-previousFrame)*1000.0/Stopwatch.Frequency);
        previousFrame=now;
    }
    static object Distribution(List<double> samples)
    {
        var values=samples.OrderBy(x=>x).ToArray();double At(double p)=>values.Length==0?0:values[Math.Min(values.Length-1,(int)Math.Ceiling(values.Length*p)-1)];
        return new { count=values.Length,p50=At(.5),p95=At(.95),p99=At(.99),maximum=values.Length==0?0:values[^1] };
    }
    List<JsonElement> Metrics()
    {
        var path=Path.Combine(evidence,"proxy-metrics.jsonl");var result=new List<JsonElement>();if(!File.Exists(path))return result;
        using var stream=new FileStream(path,FileMode.Open,System.IO.FileAccess.Read,FileShare.ReadWrite);using var reader=new StreamReader(stream);
        while(reader.ReadLine() is { } line) { try { using var json=JsonDocument.Parse(line);result.Add(json.RootElement.Clone()); }catch(JsonException) { } }
        return result;
    }
    async Task NativeEquip(InventoryWindow window,Guid item)
    {
        var slot=window.FindChildren("*","",true,false).OfType<InventoryItemSlot>().First(x=>x.TargetSlot is null && x.Item?.OwnedItemId==item);
        var point=slot.GetGlobalRect().GetCenter();var clock=Stopwatch.StartNew();
        GetViewport().PushInput(new InputEventMouseMotion { Position=point,GlobalPosition=point },true);
        GetViewport().PushInput(new InputEventMouseButton { Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Right,Pressed=true },true);
        GetViewport().PushInput(new InputEventMouseButton { Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Right,Pressed=false },true);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        visibleMs=clock.Elapsed.TotalMilliseconds;
    }
    double visibleMs;
    public override void _Ready() { Run(); }
    async void Run()
    {
        CharacterPersistencePreview? preview=null;
        try
        {
            evidence=System.Environment.GetEnvironmentVariable("ASHENFALL_ACCEPTANCE_DIRECTORY")??throw new InvalidOperationException("Private acceptance runner required");
            var endpoint=new Uri(System.Environment.GetEnvironmentVariable("ASHENFALL_CHARACTER_API_URL")!);
            Check(OS.IsDebugBuild() && System.Environment.GetEnvironmentVariable("ASHENFALL_09D3B3B_LIVE")=="1" && endpoint.IsLoopback && endpoint.Port==5220,"Explicit guarded acceptance endpoint required");
            Check(DisplayServer.GetName()!="headless","This acceptance requires actual rendering");
            using var fixture=JsonDocument.Parse(File.ReadAllText(Path.Combine(evidence,"rendered-fixture.json")));
            Guid Id(string name)=>fixture.RootElement.GetProperty(name).GetGuid();
            var actor=Id("CharacterId");Check(actor!=Guid.Parse("d9a62a3c-4996-4276-8ab8-2c4d6f2ec988"),"Never mutate the manual character");
            var sword=Id("Sword");var shield=Id("Shield");var axe=Id("Axe");
            using var http=PersistedCharacterClient.CreateHttpClient();var client=new PersistedCharacterClient(http);
            var token=System.Environment.GetEnvironmentVariable("ASHENFALL_CHARACTER_DEV_TOKEN")!;
            foreach(int delay in new[]{0,250,2000,5000})
            {
                File.WriteAllText(Path.Combine(evidence,"delay-ms.txt"),"0");
                preview=GD.Load<PackedScene>("res://scenes/world/CharacterPersistencePreview.tscn").Instantiate<CharacterPersistencePreview>();AddChild(preview);
                InventorySession Session()=>(InventorySession)typeof(CharacterPersistencePreview).GetField("_inventorySession",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(preview)!;
                await Until(()=>preview.GetNodeOrNull<Node>("AshenfallDwarfPlayableDemo") is not null);
                var session=Session();Check(session.Game!.State.Character.Id==actor && session.Game.State.Items.Count==4,"Four-entry isolated fixture required");
                if(!session.Game.State.Equipment.Any(e=>e.OwnedItemId==axe))Check(await session.ChangeAsync(axe,"main_hand"),"Preparation axe transition failed");
                await session.SynchronizeAsync();Check(session.Synchronization!.Bankable,"Preparation must be saved");
                preview.GetNode<InventoryWindow>("InventoryWindow").BeginEncounter!();await Until(()=>preview.PinnedSnapshot is not null);session=Session();await Frames(4);
                var window=preview.GetNode<InventoryWindow>("InventoryWindow");var world=preview.GetNode<Node>("AshenfallDwarfPlayableDemo");
                var player=world.GetNode<PlayerController>("World/FutureActors/Player");var health=player.GetNode<HealthComponent>("Health");
                var damage=world.GetNode<MeleeDamageController>("MeleeDamage");var melee=world.GetNode<PlayerMeleeController>("PlayerMelee");
                var enemy=world.GetNode<EnemyController>("FallenGuardian");var target=enemy.GetNode<MeleeTarget>("MeleeTarget");
                var originalItems=session.Game!.State.Items.ToArray();var spawn=player.GlobalPosition;
                Check(health.MaximumHealth==105 && health.CurrentHealth==105 && damage.Damage==27,"Fresh axe encounter profile mismatch");
                await Frames(15);frameTimes.Clear();collecting=true;previousFrame=Stopwatch.GetTimestamp();
                File.WriteAllText(Path.Combine(evidence,"delay-ms.txt"),delay.ToString());await Frames(3);
                long startNumber=Metrics().LastOrDefault().ValueKind==JsonValueKind.Undefined?0:Metrics().Last().GetProperty("number").GetInt64();
                var publications=new List<double>();var calculations=new List<double>();var gestureTicks=new List<double>();
                async Task Intent(Guid owned,string? slot)
                {
                    var b=session.Game!.State;var calc=Stopwatch.StartNew();GameSession.Calculate(b,b.Equipment);calculations.Add(calc.Elapsed.TotalMilliseconds);
                    ulong tick=Engine.GetPhysicsFrames();var local=Stopwatch.StartNew();var change=session.ChangeAsync(owned,slot);Check(change.IsCompleted,"Local gesture waited for asynchronous transport");
                    Check(await change,"Local intent rejected");publications.Add(local.Elapsed.TotalMilliseconds);gestureTicks.Add(Engine.GetPhysicsFrames()-tick);window.Render();
                }
                var back=GetViewport().GetCamera3D().GlobalBasis.Z;back.Y=0;back=back.Normalized()*1.1f;
                player.GlobalPosition=enemy.GlobalPosition+back;player.Velocity=Vector3.Zero;await Physics(3);
                Check(melee.IssueAttack(target),"Attack start failed");await Until(()=>melee.State==PlayerMeleeController.MeleeState.Attack);
                int sequence=melee.AttackSequence,hits=damage.SuccessfulHits;var enemyHealth=enemy.GetNode<HealthComponent>("Health");int targetHp=enemyHealth.CurrentHealth;
                var opening=Stopwatch.StartNew();window.SetOpen(true);double openMs=opening.Elapsed.TotalMilliseconds;
                await NativeEquip(window,sword);double inputVisible=visibleMs;
                Check(damage.Damage==30 && health.MaximumHealth==121 && health.CurrentHealth==105,"Native right-click did not update local profile without healing");
                var labels=(Dictionary<string,Label>)typeof(InventoryWindow).GetField("_values",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(window)!;
                Check(labels["Damage"].Text=="30\u201330" && labels["Maximum health"].Text=="121","Visible stat labels do not show the local profile");
                await Intent(shield,"off_hand");var syncClock=Stopwatch.StartNew();var closing=Stopwatch.StartNew();window.SetOpen(false);double closeMs=closing.Elapsed.TotalMilliseconds;
                window.SetOpen(true);await Intent(shield,null); // Newer local sword-only set must survive the original sword/shield acknowledgement.
                int hpBefore=health.CurrentHealth,enemyAttacks=enemy.AttackCount;var position=player.GlobalPosition;
                Input.ActionPress("move_right");await Physics(8);Input.ActionRelease("move_right");
                Check(!player.InputEnabled && player.GlobalPosition.DistanceTo(position)<.08f && !melee.IssueAttack(target),"Inventory command suppression failed");
                var tooltipClock=Stopwatch.StartNew();_ = InventoryPresentation.Tooltip(window.DisplayedProfile!.Items[0]);double tooltipMs=tooltipClock.Elapsed.TotalMilliseconds;
                await Until(()=>damage.SuccessfulHits==hits+1);Check(melee.AttackSequence==sequence,"Equipment reset the attack sequence");
                Check(targetHp-enemyHealth.CurrentHealth==Math.Min(targetHp,damage.LastImpactCritical?54:27),"Committed axe profile was overwritten by sword stats");
                await Until(()=>enemy.AttackCount>enemyAttacks && health.CurrentHealth<hpBefore);
                Check(world.ProcessMode!=ProcessModeEnum.Disabled,"Enemy simulation paused with inventory");await Capture("LATENCY_"+delay+"_COMBAT_PACK");
                await Intent(shield,"off_hand");await Intent(axe,"main_hand");Check(session.Game.State.Equipment.Count==1 && health.CurrentHealth<=hpBefore,"Atomic axe displacement or HP clamp failed");
                await Until(()=>melee.State==PlayerMeleeController.MeleeState.Idle);Check(damage.SuccessfulHits==hits+1,"Duplicate impact or recovery bypass");
                // Reposition outside aggro for the long load sample. AI remains enabled; no health or balance override.
                player.GlobalPosition=spawn+new Vector3(0,0,3);player.Velocity=Vector3.Zero;player.ResetPhysicsInterpolation();window.SetOpen(false);
                var moveStart=player.GlobalPosition;var camera=GetViewport().GetCamera3D();var cameraStart=camera.GlobalPosition;
                Input.ActionPress("move_right");await Physics(18);
                Check(player.GlobalPosition.DistanceTo(moveStart)>.2f && camera.GlobalPosition.DistanceTo(cameraStart)>.01f,"Movement/camera stalled during sync");
                Check(world.GetNode<DwarfPlayerPresentation>("DwarfPresentation").Presentation.ActiveClip.ToString().Contains("Walk"),"Movement animation did not advance");Input.ActionRelease("move_right");window.SetOpen(true);
                var stress=Stopwatch.StartNew();int intents=0;Guid latest=axe;
                while(stress.Elapsed.TotalSeconds<30)
                {
                    int due=Math.Min(300,(int)(stress.Elapsed.TotalSeconds*10));
                    while(intents<due) { latest=intents%2==0?sword:axe;await Intent(latest,"main_hand");intents++; }
                    await Frames(1);
                    Check(session.Game.State.Equipment.Single(x=>x.Slot=="main_hand").OwnedItemId==latest,"An older acknowledgement overwrote newer local equipment");
                }
                while(intents<300) { await Intent(intents%2==0?sword:axe,"main_hand");intents++; }
                double stressSeconds=stress.Elapsed.TotalSeconds;
                // One hundred pure/local intents in one frame; the UI only dispatches when explicitly requested.
                var burst=Stopwatch.StartNew();for(int i=0;i<100;i++) { await Intent(i%2==0?sword:axe,"main_hand"); }double burstMs=burst.Elapsed.TotalMilliseconds;
                window.SetOpen(false);await Until(()=>session.Synchronization!.Bankable);double completion=syncClock.Elapsed.TotalMilliseconds;await Frames(3);
                var desired=session.Game.State.Equipment.OrderBy(x=>x.Slot).ToArray();
                var persisted=await client.LoadBootstrapAsync(endpoint,token,actor);await Frames(3);
                Check(persisted.Equipment.OrderBy(x=>x.Slot).SequenceEqual(desired) && persisted.Character.Revision==session.Game.ConfirmedDatabaseRevision,"Final persistence differs from local desired state");
                Check(persisted.Items.SequenceEqual(originalItems) && persisted.Character.Values.Experience==100,"Inventory identity/quantity or XP changed");
                Check(health.IsAlive && health.CurrentHealth<=hpBefore,"Long load healed or defeated the test actor");
                collecting=false;var network=Metrics().Where(x=>x.GetProperty("number").GetInt64()>startNumber).ToArray();var writes=network.Where(x=>x.GetProperty("method").GetString()=="PUT").ToArray();
                Check(writes.Length>0 && writes.All(x=>x.GetProperty("status").GetInt32()==200) && writes.Max(x=>x.GetProperty("simultaneousEquipmentRequests").GetInt32())==1,"HTTP concurrency or status failure");
                var operations=writes.Select(x=>x.GetProperty("operationId").GetGuid()).ToArray();Check(operations.Distinct().Count()==operations.Length,"Unexpected duplicate dispatch during healthy latency run");
                Check(writes.Length<intents+100,"Intermediate local states were not coalesced");
                measurements.Add(new { delayMs=delay,inventoryCount=4,localPublicationMs=Distribution(publications),pureCalculationMs=Distribution(calculations),physicsTicksUntilLocal=Distribution(gestureTicks),
                    nativeInputToVisibleMs=inputVisible,inventoryOpenMs=openMs,inventoryCloseMs=closeMs,tooltipConstructionMs=tooltipMs,
                    frameMs=Distribution(frameTimes),httpEquipmentMs=Distribution(writes.Select(x=>x.GetProperty("elapsedMs").GetDouble()).ToList()),
                    synchronizationWindowMs=completion,stressIntents=intents,stressSeconds,burstIntents=100,burstMs,requestCount=network.Length,equipmentRequestCount=writes.Length,maxUnresolved=1,
                    confirmedRevision=persisted.Character.Revision,finalEquipment=desired,operationIds=operations,playerCurrentHp=health.CurrentHealth });
                File.WriteAllText(Path.Combine(evidence,"godot-latency-results.json"),JsonSerializer.Serialize(measurements,new JsonSerializerOptions { WriteIndented=true }));
                File.WriteAllText(Path.Combine(evidence,"frames-"+delay+".json"),JsonSerializer.Serialize(frameTimes));
                GD.Print("LIVE rendered latency passed: "+delay+" ms; requests="+writes.Length+"; revision="+persisted.Character.Revision+"; domain="+JsonSerializer.Serialize(Distribution(calculations)));
                preview.QueueFree();preview=null;await Frames(5);
            }
            GD.Print("B.3B REAL rendered Godot/API/PostgreSQL latency acceptance passed for 0/250/2000/5000ms.");GetTree().Quit(0);
        }
        catch(Exception e) { collecting=false;GD.PushError("Dynamic equipment latency acceptance: "+e.Message);GetTree().Quit(1); }
        finally { Input.ActionRelease("move_right");Input.ActionRelease("move_down"); }
    }
}
