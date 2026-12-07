#nullable enable
using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ashenfall.Characters;
using Ashenfall.Domain;
using Ashenfall.Combat;
using Ashenfall.Enemies;
using Ashenfall.Inventory;
using Ashenfall.UI;
using Godot;

namespace Ashenfall.Validation;

/// <summary>Explicit test scene only. Synthetic loopback API; never connects to PostgreSQL.</summary>
public partial class InventoryUiValidation : Node
{
    readonly Guid actor=Guid.Parse("11111111-1111-4111-8111-111111111111"),cls=Guid.Parse("22222222-2222-4222-8222-222222222222"),release=Guid.Parse("33333333-3333-4333-8333-333333333333");
    readonly string token=Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
    readonly CancellationTokenSource lifetime=new();
    InventoryView state=null!;TcpListener server=null!;int writes,worldPresses,reads;bool future,empty,snapshotUnavailable;
    public override void _Ready()
    {
        if(!OS.IsDebugBuild()) { GD.PushError("Inventory validation scene is development-only.");GetTree().Quit(1);return; }
        foreach(var pair in new[]{("normal","E5E7EB"),("magic","3399FF"),("extraordinary","C05CFF"),("legendary","FFBC38")})
            if(InventoryItemSlot.Rarity(pair.Item1)!=new Color(pair.Item2))throw new InvalidOperationException("Rarity renderer differs from shared palette.");
        Run();
    }
    public override void _UnhandledInput(InputEvent input) { if(input is InputEventMouseButton m && m.Pressed) worldPresses++; }
    InventoryView Fixture()
    {
        var names=new[]{"Warden's iron","Ash-bound cuirass","Cinder draught","Pilgrim's seal","Keeper's helm","Tempered greaves","Traveler's gloves","Old watch sabre"};
        var items=Enumerable.Range(0,45).Select(i=>new InventoryItem(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),"fixture_"+i,names[i%names.Length],i%4==0?"weapon":i%4==1?"armor":i%4==2?"consumable":"quest",new[]{"rare","uncommon","common","common","epic","common","uncommon","legendary"}[i%8],i%4==2,i%4==2?3:1,i%4==2?10:1,i%4==0?"main_hand":i%4==1?"chest":null,i%4==0?(short)1:null,i==1,i==1?"chest":null,i==0?[new("max_health","flat",5,true),new("max_health","percent",10,true),new("fixed_damage","flat",3,true)]:[],i%4==0?"guardian_sword":null,1)).ToArray();
        return new(1,actor,1,cls,cls,release,"synthetic-ui-only",new string('a',64),items,[new("chest",items[1].OwnedItemId,items[1].EffectiveDefinitionId)],new(2,105,27,0,0,0,0),new(2,actor,1,cls,release,"synthetic-ui-only",new string('a',64),new(2,105,27,27,27,5,100)));
    }
    InventoryView Current()
    {
        var result=state;
        if(future) result=result with { EffectiveStats=result.EffectiveStats with { MaxHealth=200,Damage=40 },GameplaySnapshot=result.GameplaySnapshot! with { EffectiveStats=result.GameplaySnapshot.EffectiveStats with { MaxHealth=200,FixedDamage=40,MinDamage=40,MaxDamage=40 } } };
        if(empty) result=result with { Items=[],Equipment=[] };
        return result;
    }
    async Task Serve()
    {
        try {
            while(!lifetime.IsCancellationRequested) {
                using var socket=await server.AcceptTcpClientAsync(lifetime.Token);await using var stream=socket.GetStream();using var reader=new System.IO.StreamReader(stream,Encoding.UTF8,false,8192,true);
                var first=(await reader.ReadLineAsync(lifetime.Token))!.Split(' ');int size=0;string? header;bool authenticated=false;
                while(!string.IsNullOrEmpty(header=await reader.ReadLineAsync(lifetime.Token))) {
                    if(header.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase)) size=int.Parse(header.Split(':')[1]);
                    if(header.StartsWith("X-Ashenfall-Dev-Token:",StringComparison.OrdinalIgnoreCase)) authenticated=header[(header.IndexOf(':')+1)..].Trim()==token;
                }
                var body=new char[size];int offset=0;while(offset<size) offset+=await reader.ReadAsync(body.AsMemory(offset,size-offset),lifetime.Token);
                int code=authenticated?200:401;string response="";
                if(authenticated && first[0] is "PUT" or "DELETE") {
                    var request=JsonSerializer.Deserialize<EquipmentSetRequest>(new string(body),new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
                    var b=SessionFixture.FromInventory(Current(),future);GameSession.ValidateEquipment(b,request.Equipment);
                    var result=GameSession.Calculate(b,request.Equipment);
                    bool changed=!b.Equipment.OrderBy(x=>x.Slot).SequenceEqual(request.Equipment.OrderBy(x=>x.Slot));
                    state=state with { CharacterRevision=state.CharacterRevision+(changed?1:0),Items=state.Items.Select(x=>x with { IsEquipped=request.Equipment.Any(e=>e.OwnedItemId==x.OwnedItemId),EquippedSlot=request.Equipment.SingleOrDefault(e=>e.OwnedItemId==x.OwnedItemId)?.Slot }).ToArray(),
                        Equipment=request.Equipment.Select(e=>new EquippedSlot(e.Slot,e.OwnedItemId,state.Items.Single(i=>i.OwnedItemId==e.OwnedItemId).EffectiveDefinitionId)).ToArray() };
                    state=state with { EffectiveStats=state.EffectiveStats with { MaxHealth=result.Stats.MaxHealth,Damage=result.Stats.Damage },GameplaySnapshot=state.GameplaySnapshot! with { CharacterRevision=state.CharacterRevision,EffectiveStats=state.GameplaySnapshot.EffectiveStats with { MaxHealth=result.Stats.MaxHealth,FixedDamage=result.Stats.Damage,MinDamage=result.Combat.MinDamage,MaxDamage=result.Combat.MaxDamage } } };
                    response=JsonSerializer.Serialize(new EquipmentSetOutcome(1,actor,request.OperationId,EquipmentSetProtocol.Fingerprint(request),state.CharacterRevision,request.CatalogReleaseId,request.CatalogHash,changed,request.Equipment),new JsonSerializerOptions(JsonSerializerDefaults.Web));
                    Interlocked.Increment(ref writes);code=200;
                } else if(authenticated) {
                    Interlocked.Increment(ref reads);
                    if(snapshotUnavailable && first[1].Contains("session-bootstrap")) code=503;
                    else response=JsonSerializer.Serialize(first[1].Contains("session-bootstrap")?(object)SessionFixture.FromInventory(Current(),future):first[1].Contains("gameplay-snapshot")?Current().GameplaySnapshot!:Current(),new JsonSerializerOptions(JsonSerializerDefaults.Web));
                }
                var bytes=Encoding.UTF8.GetBytes(response);var head=Encoding.ASCII.GetBytes($"HTTP/1.1 {code} Test\r\nContent-Type: application/json\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n");await stream.WriteAsync(head,lifetime.Token);await stream.WriteAsync(bytes,lifetime.Token);
            }
        } catch(Exception e) when(e is OperationCanceledException or SocketException or System.IO.IOException) { }
    }
    async Task Frames(int count=3) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); }
    async Task Physics(int count=12) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    async Task Until(Func<bool> condition)
    { for(int i=0;i<600;i++) { if(condition()) return;await Frames(1);await ToSignal(GetTree().CreateTimer(0.01),SceneTreeTimer.SignalName.Timeout); }throw new InvalidOperationException("UI validation timed out"); }
    static void Check(bool value,string message) { if(!value) throw new InvalidOperationException(message); }
    void Send(InputEvent input)=>GetViewport().PushInput(input,true);
    async Task Idle(InventoryWindow window) { await Until(()=>!window.RequestPending);await Frames(3); }
    async Task Click(Control control,MouseButton button=MouseButton.Left)
    {
        var point=control.GetGlobalRect().GetCenter();Send(new InputEventMouseMotion { Position=point,GlobalPosition=point });
        Send(new InputEventMouseButton { Position=point,GlobalPosition=point,ButtonIndex=button,Pressed=true });await Frames(1);
        Send(new InputEventMouseButton { Position=point,GlobalPosition=point,ButtonIndex=button,Pressed=false });await Frames();
    }
    async Task Drag(Control source,Control target)
    {
        var from=source.GetGlobalRect().GetCenter();var to=target.GetGlobalRect().GetCenter();
        Send(new InputEventMouseMotion { Position=from,GlobalPosition=from });
        Send(new InputEventMouseButton { Position=from,GlobalPosition=from,ButtonIndex=MouseButton.Left,Pressed=true });await Frames();
        Send(new InputEventMouseMotion { Position=from+new Vector2(22,0),GlobalPosition=from+new Vector2(22,0),Relative=new Vector2(22,0),ButtonMask=MouseButtonMask.Left });await Frames();
        Send(new InputEventMouseMotion { Position=to,GlobalPosition=to,Relative=to-from,ButtonMask=MouseButtonMask.Left });await Frames();
        Send(new InputEventMouseButton { Position=to,GlobalPosition=to,ButtonIndex=MouseButton.Left,Pressed=false });await Frames();
    }
    async Task Capture(string file)
    {
        if(DisplayServer.GetName()=="headless" || !OS.GetCmdlineUserArgs().Contains("--capture")) return;
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://docs/architecture/images"));
        var image=GetViewport().GetTexture().GetImage();Check(image.SavePng("res://docs/architecture/images/09D3B3_SYNTHETIC_"+file)==Error.Ok,"Screenshot failed");
        GD.Print("Rendered screenshot saved: "+file);
    }
    async void Run()
    {
        Task? serving=null;
        try {
            state=Fixture();server=new TcpListener(IPAddress.Loopback,0);server.Start();serving=Serve();
            System.Environment.SetEnvironmentVariable("ASHENFALL_CHARACTER_API_URL",$"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/");System.Environment.SetEnvironmentVariable("ASHENFALL_CHARACTER_ID",actor.ToString());System.Environment.SetEnvironmentVariable("ASHENFALL_CHARACTER_DEV_TOKEN",token);
            var preview=GD.Load<PackedScene>("res://scenes/world/CharacterPersistencePreview.tscn").Instantiate<CharacterPersistencePreview>();AddChild(preview);
            var window=preview.GetNode<InventoryWindow>("InventoryWindow");
            await Until(()=>preview.GetNodeOrNull<Node>("AshenfallDwarfPlayableDemo") is not null);
            var camp=preview.GetNode<Node>("AshenfallDwarfPlayableDemo");
            var campPlayer=camp.GetNode<PlayerController>("World/FutureActors/Player");
            var campEnemy=camp.GetNode<EnemyController>("FallenGuardian");
            await Physics(45);await Frames(8);
            Check(!window.IsOpen && preview.PinnedSnapshot is null,"Startup must show playable camp with inventory closed, before encounter entry");
            int initialReads=reads;Check(initialReads==1,"Startup must fetch exactly one coherent bootstrap");
            Check(GetViewport().GetCamera3D() is { Current:true } && campPlayer.IsVisibleInTree() && camp.GetNode<DwarfPlayerPresentation>("DwarfPresentation").Presentation.IsVisibleInTree(),"Original camera and visible dwarf must exist");
            Check(campEnemy.ProcessMode==ProcessModeEnum.Disabled && !campEnemy.GetNode<MeleeTarget>("MeleeTarget").CanBeTargeted,"Camp must prevent combat and retain preparation boundary");
            var start=campPlayer.GlobalPosition;
            Input.ActionPress("move_right");await Physics(18);Input.ActionRelease("move_right");await Physics(3);
            Check(campPlayer.GlobalPosition.DistanceTo(start)>0.2f,"WASD must move the actual camp player");
            await Capture("09D3A_GAMEPLAY_BEFORE.png");
            Send(new InputEventKey { Keycode=Key.I,PhysicalKeycode=Key.I,Pressed=true });
            await Until(()=>window.DisplayedProfile is not null && !window.RequestPending && window.DisplayedCellCount==48);
            Check(window.IsOpen && camp.ProcessMode!=ProcessModeEnum.Disabled && !campPlayer.InputEnabled,"I opens without pausing the world and blocks player commands");
            var paused=campPlayer.GlobalPosition;Input.ActionPress("move_right");await Physics();Input.ActionRelease("move_right");
            Check(campPlayer.GlobalPosition.IsEqualApprox(paused),"Modal must block movement input");
            await Capture("09D3A_INVENTORY_OVER_WORLD.png");
            await Click((Control)window.FindChild("Close",true,false));
            Check(!window.IsOpen && camp.ProcessMode!=ProcessModeEnum.Disabled,"Close button must restore world processing");
            start=campPlayer.GlobalPosition;Input.ActionPress("move_left");await Physics(18);Input.ActionRelease("move_left");await Physics(3);
            Check(campPlayer.GlobalPosition.DistanceTo(start)>0.2f,"Player control must resume after closing");
            await Capture("09D3A_GAMEPLAY_AFTER.png");
            Send(new InputEventKey { Keycode=Key.I,PhysicalKeycode=Key.I,Pressed=true });await Idle(window);
            Check(reads==initialReads,"Open/close/inspection must not fetch HTTP after initialization");
            Send(new InputEventKey { Keycode=Key.I,PhysicalKeycode=Key.I,Pressed=true });await Frames();
            Check(!window.IsOpen && camp.ProcessMode!=ProcessModeEnum.Disabled,"I must also close and restore camp input");
            Send(new InputEventKey { Keycode=Key.I,PhysicalKeycode=Key.I,Pressed=true });await Idle(window);
            await Frames(8);
            InventoryItemSlot Item()=>window.FindChildren("*","",true,false).OfType<InventoryItemSlot>().First(x=>x.TargetSlot is null && x.Item?.OwnedItemId==state.Items[0].OwnedItemId);
            InventoryItemSlot Main()=>window.FindChildren("Equipment_main_hand","",true,false).OfType<InventoryItemSlot>().Single();
            await Click(Item(),MouseButton.Right);await Idle(window);Check(writes==0 && window.DisplayedProfile!.Items.Single(x=>x.OwnedItemId==state.Items[0].OwnedItemId).IsEquipped,"Right-click must equip through transport");
            await Click(Main(),MouseButton.Right);await Idle(window);Check(writes==0 && !window.DisplayedProfile!.Items.Single(x=>x.OwnedItemId==state.Items[0].OwnedItemId).IsEquipped,"Right-click must unequip");
            await Drag(Item(),Main());await Idle(window);Check(writes==0 && window.DisplayedProfile!.Items.Single(x=>x.OwnedItemId==state.Items[0].OwnedItemId).IsEquipped,"Native drag must equip");
            var emptySlot=window.FindChildren("*","",true,false).OfType<InventoryItemSlot>().First(x=>x.TargetSlot is null && x.Item is null);
            await Drag(Main(),emptySlot);await Idle(window);Check(writes==0 && !window.DisplayedProfile!.Items.Single(x=>x.OwnedItemId==state.Items[0].OwnedItemId).IsEquipped,"Native drag back must unequip");
            await Click(Item(),MouseButton.Right);await Idle(window);Check(writes==0,"Gestures must remain local until close/autosave");
            Check(worldPresses==0,"UI pointer events leaked to world handlers");await Capture("09D3_INVENTORY.png");
            int beforeHover=reads;var hover=Item().GetGlobalRect().GetCenter();Send(new InputEventMouseMotion { Position=hover,GlobalPosition=hover });await ToSignal(GetTree().CreateTimer(1.0),SceneTreeTimer.SignalName.Timeout);Check(reads==beforeHover,"Hovering must not fetch HTTP");await Capture("09D3_ITEM_TOOLTIP.png");
            window.SetOpen(false);await Until(()=>writes==1);await Frames(30);window.SetOpen(true);
            snapshotUnavailable=true;await Click((Control)window.FindChild("BeginEncounter",true,false));await Until(()=>window.Feedback.StartsWith("Encounter unavailable:"));Check(preview.PinnedSnapshot is null,"Invalid snapshot must block encounter start");snapshotUnavailable=false;
            await Click((Control)window.FindChild("BeginEncounter",true,false));await Until(()=>preview.PinnedSnapshot is not null);
            var adventure=preview.GetNode<Node>("AshenfallDwarfPlayableDemo");var health=adventure.GetNode<HealthComponent>("World/FutureActors/Player/Health");var damage=adventure.GetNode<MeleeDamageController>("MeleeDamage");
            Check(health.MaximumHealth==121 && health.CurrentHealth==121 && damage.Damage==30,"Fresh encounter must use accepted equipped snapshot");health.ApplyDamage(10);
            var enemy=adventure.GetNode<EnemyController>("FallenGuardian");
            Check(enemy.ProcessMode!=ProcessModeEnum.Disabled && enemy.GetNode<MeleeTarget>("MeleeTarget").CanBeTargeted && enemy.AttackWindupDuration==1.2f && enemy.AttackRecoveryDuration==1f,"Entry must restore original combat and timing");
            Send(new InputEventKey { Keycode=Key.I,PhysicalKeycode=Key.I,Pressed=true });await Frames();
            Check(window.IsOpen && adventure.ProcessMode!=ProcessModeEnum.Disabled,"Inventory must not pause simulation");
            var combatPlayer=adventure.GetNode<PlayerController>("World/FutureActors/Player");
            var combatBack=GetViewport().GetCamera3D().GlobalBasis.Z;combatBack.Y=0;combatBack=combatBack.Normalized()*1.1f;
            combatPlayer.GlobalPosition=enemy.GlobalPosition+combatBack;combatPlayer.Velocity=Vector3.Zero;
            int attacksBefore=enemy.AttackCount,hpBefore=health.CurrentHealth;
            await Until(()=>enemy.AttackCount>attacksBefore && health.CurrentHealth<hpBefore);
            Check(!combatPlayer.InputEnabled,"Incoming enemy damage must continue with inventory open and player input blocked");
            await Capture("COMBAT_PACK_OPEN.png");
            enemy.SetPhysicsProcess(false);adventure.GetNode("EnemyMeleeDamage").ProcessMode=ProcessModeEnum.Disabled;
            int expectedAfterSwaps=Math.Min(health.CurrentHealth,105);

            await Click(Main(),MouseButton.Right);Check(writes==1 && health.MaximumHealth==105 && health.CurrentHealth==expectedAfterSwaps && damage.Damage==27,"Encounter unequip must be local and clamp HP");
            await Click(Item(),MouseButton.Right);Check(health.MaximumHealth==121 && health.CurrentHealth==expectedAfterSwaps && damage.Damage==30,"Re-equipping must never heal");
            await Click((Control)window.FindChild("Refresh",true,false));await Idle(window);
            Check(health.MaximumHealth==121 && health.CurrentHealth==expectedAfterSwaps && damage.Damage==30,"Confirmed refresh must not heal or replace encounter stats");
            var nextRevision=state.CharacterRevision+1;
            state=state with { CharacterRevision=nextRevision,Items=state.Items.Concat(Enumerable.Range(0,40).Select(_=>state.Items[3] with { OwnedItemId=Guid.NewGuid() })).ToArray(),GameplaySnapshot=state.GameplaySnapshot! with { CharacterRevision=nextRevision } };
            await Click((Control)window.FindChild("Refresh",true,false));await Idle(window);Check(window.DisplayedCellCount==88 && window.DisplayedProfile!.Items.Count==85,"Large inventory must retain every owned item");
            var scroll=(ScrollContainer)window.FindChild("PackScroll",true,false);
            // The dummy display reports a much taller viewport than the actual 1280x800 window.
            // Give the headless fixture a bounded pack viewport so it exercises real scrolling too.
            if(DisplayServer.GetName()=="headless") { scroll.CustomMinimumSize=new(0,240);scroll.SizeFlagsVertical=Control.SizeFlags.ShrinkBegin;await Frames(5); }
            Check(scroll.GetVScrollBar().MaxValue>scroll.GetVScrollBar().Page,"Large pack must scroll");scroll.ScrollVertical=(int)scroll.GetVScrollBar().MaxValue;await Frames(5);
            var last=window.FindChildren("*","",true,false).OfType<InventoryItemSlot>().Single(x=>x.TargetSlot is null && x.Item?.OwnedItemId==window.DisplayedProfile!.Items[^1].OwnedItemId);Check(scroll.GetGlobalRect().Intersects(last.GetGlobalRect()),"Last owned item must be reachable by scrolling");await Capture("09D3_OVERFLOW.png");
            // Fresh empty inventory presentation remains covered without mutating the pinned encounter inputs.
            empty=true;using var emptyHttp=PersistedCharacterClient.CreateHttpClient();var emptySession=new InventorySession(new PersistedCharacterClient(emptyHttp),new Uri(System.Environment.GetEnvironmentVariable("ASHENFALL_CHARACTER_API_URL")!),token,actor,useBootstrap:false);
            await emptySession.RefreshAsync();var emptyWindow=GD.Load<PackedScene>("res://scenes/ui/InventoryWindow.tscn").Instantiate<InventoryWindow>();AddChild(emptyWindow);emptyWindow.Bind(emptySession);emptyWindow.SetOpen(true);await Frames();Check(emptyWindow.DisplayedCellCount==40 && emptyWindow.DisplayedProfile!.Items.Count==0,"Empty inventory must retain provisional cells");await Capture("09D3_EMPTY_INVENTORY.png");emptyWindow.QueueFree();empty=false;await Frames();
            future=true;await Click((Control)window.FindChild("Refresh",true,false));await Idle(window);
            Check(window.IsStale && window.DisplayedProfile!.EffectiveStats.MaxHealth==121 && health.CurrentHealth==expectedAfterSwaps && damage.Damage==30,"Changed catalog inputs must require explicit reinitialization and preserve pinned state");future=false;
            lifetime.Cancel();server.Stop();await Click((Control)window.FindChild("Refresh",true,false));await Idle(window);Check(window.IsStale && window.DisplayedProfile is not null,"Offline must preserve stale last-confirmed data");await Capture("09D3_BACKEND_UNAVAILABLE.png");
            var offlineReads=reads;Send(new InputEventKey { Keycode=Key.I,PhysicalKeycode=Key.I,Pressed=true });await Frames();Send(new InputEventKey { Keycode=Key.I,PhysicalKeycode=Key.I,Pressed=true });await Frames();Check(window.IsOpen && reads==offlineReads,"Offline open and close must use cached session only");
            Send(new InputEventKey { Keycode=Key.I,PhysicalKeycode=Key.I,Pressed=true });await Frames();Check(!window.IsOpen && adventure.ProcessMode!=ProcessModeEnum.Disabled,"I must close and restore encounter processing");
            // Exercise the actual encounter controller after modal/offline inspection, not a UI-only fixture.
            enemy.SetPhysicsProcess(false); // Keep its collider registered for the real line-of-sight check.
            var player=adventure.GetNode<PlayerController>("World/FutureActors/Player");
            var melee=adventure.GetNode<PlayerMeleeController>("PlayerMelee");
            var back=GetViewport().GetCamera3D().GlobalBasis.Z;back.Y=0;back=back.Normalized()*1.1f;
            player.GlobalPosition=enemy.GlobalPosition+back;player.Velocity=Vector3.Zero;player.ResetPhysicsInterpolation();await Physics(5);
            Check(melee.IssueAttack(enemy.GetNode<MeleeTarget>("MeleeTarget")),"Actual encounter must accept an attack after inventory closes");
            Input.ActionPress("move_down");await Physics(3);Input.ActionRelease("move_down");
            Check(melee.State!=PlayerMeleeController.MeleeState.Attack && damage.SuccessfulHits==0,"Movement must still interrupt a committed attack before impact");
            player.GlobalPosition=enemy.GlobalPosition+back;player.Velocity=Vector3.Zero;player.ResetPhysicsInterpolation();await Physics(5);
            var enemyHealth=enemy.GetNode<HealthComponent>("Health");var previousHealth=enemyHealth.CurrentHealth;
            Check(melee.IssueAttack(enemy.GetNode<MeleeTarget>("MeleeTarget")),"Counterattack must remain possible");
            await Until(()=>melee.State==PlayerMeleeController.MeleeState.Attack);
            var localSession=(InventorySession)typeof(CharacterPersistencePreview).GetField("_inventorySession",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(preview)!;
            window.SetOpen(true);Input.ActionPress("move_down");int attackSequence=melee.AttackSequence;
            var localClock=System.Diagnostics.Stopwatch.StartNew();
            Check(await localSession.ChangeAsync(state.Items[0].OwnedItemId,null) && damage.Damage==27,"Equipment must apply locally during a committed attack without HTTP");
            double localMs=localClock.Elapsed.TotalMilliseconds;await Frames(1);double frameMs=localClock.Elapsed.TotalMilliseconds;
            GD.Print($"Dynamic gameplay local update {localMs:F3}ms; next process frame {frameMs:F3}ms; frame delta {GetProcessDeltaTime()*1000:F3}ms; gestures issued 0 HTTP before close.");
            for(int tick=0;tick<240 && damage.SuccessfulHits==0;tick++) await Physics(1);
            Input.ActionRelease("move_down");
            Check(damage.SuccessfulHits==1,$"Actual counterattack did not connect: player={player.GlobalPosition}, enemy={enemy.GlobalPosition}, state={melee.State}, canHit={melee.CanHit(enemy.GetNode<MeleeTarget>("MeleeTarget"))}");
            Check(previousHealth-enemyHealth.CurrentHealth==(damage.LastImpactCritical?60:30) && health.CurrentHealth==expectedAfterSwaps,"Actual hit must use pinned authoritative damage without healing on API loss");
            Check(melee.State==PlayerMeleeController.MeleeState.Attack && melee.AttackSequence==attackSequence,"Swap must not skip recovery or restart sequence");
            await localSession.ChangeAsync(state.Items[0].OwnedItemId,"main_hand");await localSession.ChangeAsync(state.Items[0].OwnedItemId,null);
            await Until(()=>melee.State==PlayerMeleeController.MeleeState.Idle);Check(damage.SuccessfulHits==1,"Recovery changes must not add impacts");
            window.SetOpen(false);player.GlobalPosition=enemy.GlobalPosition+back;player.Velocity=Vector3.Zero;await Physics(3);
            previousHealth=enemyHealth.CurrentHealth;Check(melee.IssueAttack(enemy.GetNode<MeleeTarget>("MeleeTarget")),"Next attack rejected");await Until(()=>damage.SuccessfulHits==2);
            Check(previousHealth-enemyHealth.CurrentHealth==Math.Min(previousHealth,damage.LastImpactCritical?54:27),"Next attack must use latest local profile");
            health.ApplyDamage(int.MaxValue);await Frames();Check(!await localSession.ChangeAsync(state.Items[0].OwnedItemId,"main_hand") && health.CurrentHealth==0,"Defeat prevents equipment mutation and resurrection");
            preview.QueueFree();await Frames();GD.Print("Inventory GUI validation passed: visible 3D camp/player/camera, closed startup, WASD before/after modal, I/close input isolation, 45/85-item overflow and scroll reachability, empty state, native right-click/drag, camp scope, snapshot failure/retry, frozen combat profile and offline preservation. B.3: local gestures, no-pause input modal and no-free-healing.");GetTree().Quit(0);
        } catch(Exception e) { GD.PushError("Inventory UI validation: "+e.Message);GetTree().Quit(1); }
        finally { lifetime.Cancel();server?.Stop();if(serving is not null) await serving; }
    }
}
