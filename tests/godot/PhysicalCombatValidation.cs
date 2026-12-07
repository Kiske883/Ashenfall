#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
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

/// <summary>Explicit synthetic scene. Own loopback server, no PostgreSQL or real credentials.</summary>
public partial class PhysicalCombatValidation:Node
{
    readonly CancellationTokenSource lifetime=new();
    readonly string token=Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
    readonly Dictionary<Guid,EquipmentSetOutcome> receipts=[];
    SessionBootstrap persisted=PhysicalSessionFixture.Create();TcpListener server=null!;int checks,requests;
    CharacterPersistencePreview preview=null!;InventorySession session=null!;Node world=null!;
    PlayerController player=null!;PlayerMeleeController melee=null!;EnemyController enemy=null!;HealthComponent health=null!;
    int fps=60;bool trainingSample;
    void Check(bool ok,string text) { if(!ok) throw new InvalidOperationException(text);checks++;GD.Print("PASS physical: "+text); }
    async Task Ticks(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    async Task Until(Func<bool> condition,int limit=1200) { for(int i=0;i<limit;i++) { if(condition())return;if(trainingSample && preview.PinnedSnapshot is null)await Task.Delay(5);await Ticks(1); }throw new InvalidOperationException("Synthetic condition timed out"); }
    async Task Serve()
    {
        try {
            while(!lifetime.IsCancellationRequested) {
                using var client=await server.AcceptTcpClientAsync(lifetime.Token);await using var stream=client.GetStream();
                using var reader=new System.IO.StreamReader(stream,Encoding.UTF8,false,8192,true);
                var first=(await reader.ReadLineAsync(lifetime.Token))!.Split(' ');int length=0;bool authenticated=false;string? header;
                while(!string.IsNullOrEmpty(header=await reader.ReadLineAsync(lifetime.Token))) {
                    if(header.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))length=int.Parse(header[(header.IndexOf(':')+1)..]);
                    if(header.StartsWith("X-Ashenfall-Dev-Token:",StringComparison.OrdinalIgnoreCase))authenticated=header[(header.IndexOf(':')+1)..].Trim()==token;
                }
                var body=new char[length];int read=0;while(read<length)read+=await reader.ReadAsync(body.AsMemory(read,length-read),lifetime.Token);
                requests++;int code=authenticated?200:401;object response=persisted;
                if(authenticated && first[0]=="PUT") {
                    var r=JsonSerializer.Deserialize<EquipmentSetRequest>(new string(body),new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
                    EquipmentSetProtocol.Validate(r);
                    if(!receipts.TryGetValue(r.OperationId,out var outcome)) {
                        if(r.ExpectedRevision!=persisted.Character.Revision || r.CatalogHash!=persisted.Catalog.Hash)throw new InvalidOperationException("Synthetic stale request");
                        GameSession.ValidateEquipment(persisted,r.Equipment);var calculated=GameSession.Calculate(persisted,r.Equipment);
                        persisted=persisted with { Character=persisted.Character with { Revision=persisted.Character.Revision+1 },Equipment=r.Equipment,EffectiveStats=calculated.Stats,Combat=calculated.Combat };
                        outcome=new(r.ContractVersion,persisted.Character.Id,r.OperationId,EquipmentSetProtocol.Fingerprint(r),persisted.Character.Revision,r.CatalogReleaseId,r.CatalogHash,true,r.Equipment);receipts.Add(r.OperationId,outcome);
                    }
                    response=outcome;
                }
                byte[] json=JsonSerializer.SerializeToUtf8Bytes(response,new JsonSerializerOptions(JsonSerializerDefaults.Web));
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {code} OK\r\nContent-Type: application/json\r\nContent-Length: {json.Length}\r\nConnection: close\r\n\r\n"),lifetime.Token);
                await stream.WriteAsync(json,lifetime.Token);
            }
        } catch(OperationCanceledException) { } catch(ObjectDisposedException) { } catch(SocketException) { }
    }
    void Bind()
    {
        session=(InventorySession)typeof(CharacterPersistencePreview).GetField("_inventorySession",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(preview)!;
        world=preview.GetNode<Node>("AshenfallDwarfPlayableDemo");player=world.GetNode<PlayerController>("World/FutureActors/Player");
        health=player.GetNode<HealthComponent>("Health");melee=world.GetNode<PlayerMeleeController>("PlayerMelee");enemy=world.GetNode<EnemyController>("FallenGuardian");
    }
    async Task Equip(Guid id,string? slot) { Check(await session.ChangeAsync(id,slot),"local equipment transition accepted");await Ticks(1);preview.GetNode<InventoryWindow>("InventoryWindow").Render(); }
    async Task Capture(string name)
    {
        if(DisplayServer.GetName()=="headless")return;
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        Check(GetViewport().GetTexture().GetImage().SavePng("user://09D3C2_"+name+".png")==Error.Ok,"rendered "+name);
    }
    public override void _Ready()
    {
        foreach(var arg in OS.GetCmdlineUserArgs()) if(arg.StartsWith("--physics="))fps=int.Parse(arg[10..]);
        trainingSample=OS.GetCmdlineUserArgs().Contains("--training-sample");
        if(trainingSample)Engine.MaxFps=120;
        Engine.PhysicsTicksPerSecond=fps;Run();
    }
    sealed class ControlledRandom(int roll,double unit):ICombatRandom
    {
        public int NextIntInclusive(int minimum,int maximum)=>roll;
        public double NextUnit()=>unit;
    }
    async Task SampleTraining()
    {
        var window=preview.GetNode<InventoryWindow>("InventoryWindow");
        Check(enemy.GetNode<HealthComponent>("Health").MaximumHealth==100000 && enemy.GetNode<HealthComponent>("Health").CurrentHealth==100000,"training camp Guardian initializes 100000/100000");
        window.BeginEncounter!();await Until(()=>preview.PinnedSnapshot is not null);Bind();await Ticks(fps);
        var enemyHealth=enemy.GetNode<HealthComponent>("Health");
        Check(enemyHealth.MaximumHealth==100000 && enemyHealth.CurrentHealth==100000 && enemyHealth.PhysicalDefense!.Armor==0 && enemy.NextOffense!.Minimum==10 && Math.Abs(enemy.AttackWindupDuration-1.2)<.001 && Math.Abs(enemy.AttackRecoveryDuration-1)<.001,"training encounter changes HP only: defense/damage/timing/AI retained");
        Engine.MaxFps=0;
        // Disable AI only inside this measurement harness so repeated samples do not kill the player.
        enemy.AttacksEnabled=false;enemy.SetPhysicsProcess(false);
        var damage=world.GetNode<MeleeDamageController>("MeleeDamage");
        Check(damage.DiagnosticsEnabled,"preview opts into diagnostics");
        var randomField=typeof(MeleeDamageController).GetField("_authoritativeRandom",BindingFlags.NonPublic|BindingFlags.Instance)!;
        object productionRandom=randomField.GetValue(damage)!;
        foreach(var weapon in new[]{PhysicalSessionFixture.Sword,PhysicalSessionFixture.Axe}) {
            await Equip(weapon,"main_hand");
            var observations=new List<MeleeDamageController.ImpactDiagnostic>();
            async Task<MeleeDamageController.ImpactDiagnostic> Hit()
            {
                await Until(()=>melee.CadenceRemaining<=.00001);
                var back=GetViewport().GetCamera3D().GlobalBasis.Z;back.Y=0;
                player.CancelDestination();player.GlobalPosition=enemy.GlobalPosition+back.Normalized()*1.1f;player.Velocity=Vector3.Zero;
                int prior=damage.SuccessfulHits;
                Check(melee.IssueAttack(enemy.GetNode<MeleeTarget>("MeleeTarget")),"measurement attack intent accepted");
                await Until(()=>damage.SuccessfulHits==prior+1);
                var d=damage.LastDiagnostic!;
                Check(d.FloatingValue==d.HpLost && d.HpLost==d.CalculatedDamage && d.Armor==enemyHealth.PhysicalDefense!.Armor,"real label equals calculated damage and actual HP lost");
                Check(d.Minimum==(weapon==PhysicalSessionFixture.Sword?35:50) && d.Maximum==(weapon==PhysicalSessionFixture.Sword?40:70),"captured endpoints match equipment");
                Check(d.BeforeMitigation==d.Roll*(d.Critical?2:1),"actual configured critical bonus applied exactly once before mitigation");
                var label=world.GetNode("CombatFeedback").GetChildren().OfType<Label3D>().Last(n=>n.Name.ToString().StartsWith("DamageNumber"));
                Check(label.Text==d.HpLost.ToString(),"actual Label3D text matches diagnostic floating value");
                var feedback=world.GetNode<Ashenfall.World.AdventureCombatFeedback>("CombatFeedback");
                Check(label.Modulate.R== (d.Critical?feedback.CriticalColor:feedback.DealtColor).R && label.Modulate.G== (d.Critical?feedback.CriticalColor:feedback.DealtColor).G && label.Modulate.B== (d.Critical?feedback.CriticalColor:feedback.DealtColor).B,"critical flag reaches actual yellow label; normal color retained");
                return d;
            }
            for(int i=0;i<120;i++)observations.Add(await Hit());
            var normal=observations.Where(d=>!d.Critical).GroupBy(d=>d.Roll).OrderBy(g=>g.Key).ToDictionary(g=>g.Key,g=>g.Count());
            var critical=observations.Where(d=>d.Critical).GroupBy(d=>d.Roll).OrderBy(g=>g.Key).ToDictionary(g=>g.Key,g=>g.Count());
            Check(normal.Count>1,"production random sampling is not constant");
            GD.Print("TRAINING_DISTRIBUTION "+JsonSerializer.Serialize(new { Weapon=observations[0].Weapon,Count=observations.Count,Normal=normal,Critical=critical,CriticalCount=observations.Count(d=>d.Critical) }));
            try {
                foreach(int roll in new[]{observations[0].Minimum,observations[0].Maximum})
                foreach(double unit in new[]{0d,.049999,.05,.999999}) {
                    randomField.SetValue(damage,new ControlledRandom(roll,unit));var d=await Hit();
                    Check(d.Roll==roll && d.Critical==(unit<.05),"controlled 5-percent critical threshold and inclusive damage boundary");
                }
                enemyHealth.PhysicalDefense=new(100,new(2,100));
                foreach(double unit in new[]{0d,.999999}) {
                    int roll=observations[0].Minimum;randomField.SetValue(damage,new ControlledRandom(roll,unit));var d=await Hit();
                    int expected=(int)Math.Round(roll*(unit==0?2m:1m)/2m,MidpointRounding.AwayFromZero);
                    Check(d.Armor==100 && d.CalculatedDamage==expected,"diagnostics record current armor and real mitigated damage");
                }
            } finally {randomField.SetValue(damage,productionRandom);enemyHealth.PhysicalDefense=new(0,new(2,100));}
        }
        await Until(()=>melee.CadenceRemaining<=.00001);enemyHealth.ApplyDamage(enemyHealth.CurrentHealth-3);
        int beforeLethal=damage.SuccessfulHits;Check(melee.IssueAttack(enemy.GetNode<MeleeTarget>("MeleeTarget")),"lethal diagnostic sample begins");await Until(()=>damage.SuccessfulHits==beforeLethal+1);
        Check(damage.LastDiagnostic!.HpLost==3 && damage.LastDiagnostic.FloatingValue==3 && damage.LastDiagnostic.CalculatedDamage>=50,"lethal diagnostic distinguishes calculated damage from actual HP/number clamping");
        var standalone=GD.Load<PackedScene>("res://scenes/world/AshenfallDwarfPlayableDemo.tscn").Instantiate<Node>();AddChild(standalone);await Ticks(2);
        Check(standalone.GetNode<HealthComponent>("FallenGuardian/Health").MaximumHealth==100 && !standalone.GetNode<MeleeDamageController>("MeleeDamage").DiagnosticsEnabled,"training/diagnostics environment never overrides standalone demo");standalone.QueueFree();
        GD.Print($"TRAINING VALIDATION PASSED: {checks} checks; physics {fps}; Guardian remaining HP {enemyHealth.CurrentHealth}");
    }
    async void Run()
    {
        try {
            if(!trainingSample) persisted=persisted with { Physical=persisted.Physical! with { Enemies=persisted.Physical.Enemies.Select(e=>e with { Armor=100 }).ToArray() } };
            server=new TcpListener(IPAddress.Loopback,0);server.Start();_ = Serve();
            System.Environment.SetEnvironmentVariable("ASHENFALL_CATALOG_API_URL",null);
            System.Environment.SetEnvironmentVariable("ASHENFALL_CHARACTER_API_URL",$"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/");
            System.Environment.SetEnvironmentVariable("ASHENFALL_CHARACTER_DEV_TOKEN",token);
            System.Environment.SetEnvironmentVariable("ASHENFALL_CHARACTER_ID",persisted.Character.Id.ToString());
            System.Environment.SetEnvironmentVariable("ASHENFALL_PREVIEW_TRAINING",trainingSample?"1":null);
            System.Environment.SetEnvironmentVariable("ASHENFALL_PREVIEW_COMBAT_DIAGNOSTICS",trainingSample?"1":null);
            preview=GD.Load<PackedScene>("res://scenes/world/CharacterPersistencePreview.tscn").Instantiate<CharacterPersistencePreview>();AddChild(preview);
            await Until(()=>preview.GetNodeOrNull<Node>("AshenfallDwarfPlayableDemo") is not null);Bind();await Ticks(fps);
            Check(health.MaximumHealth==105 && health.CurrentHealth==105 && melee.UsesPhysicalRules,"actual preview initializes physical player 105/105");
            if(trainingSample) { await SampleTraining();preview.QueueFree();await Ticks(4);GetTree().Quit();return; }
            Check(enemy.GetNode<HealthComponent>("Health").MaximumHealth==100,"training disabled by default retains Guardian HP100");
            var window=preview.GetNode<InventoryWindow>("InventoryWindow");
            await Equip(PhysicalSessionFixture.Sword,"main_hand");await Equip(PhysicalSessionFixture.Shield,"off_hand");
            await session.SynchronizeAsync();window.BeginEncounter!();await Until(()=>preview.PinnedSnapshot is not null);Bind();await Ticks(fps);
            Check(melee.UsesPhysicalRules && health.PhysicalDefense!.Armor==20,"restarted encounter pins rules and current shield defense");
            Check(Math.Abs(enemy.AttackWindupDuration-1.2)<.001 && Math.Abs(enemy.AttackRecoveryDuration-1)<.001,"Guardian cadence preserved");
            await Capture("world");
            enemy.AttacksEnabled=false;
            Check(melee.IssueAttack(null),"committed sword attack starts");int sequence=melee.AttackSequence;
            await Ticks(2);window.SetOpen(true);await Equip(PhysicalSessionFixture.Axe,"main_hand");
            Check(!player.InputEnabled && melee.CommittedOffense.Minimum==35 && melee.CommittedOffense.Timing.CycleMs==1400,"inventory suppresses input without replacing committed offense");
            await Capture("inventory");window.SetOpen(false);
            var position=player.GlobalPosition;Input.ActionPress("move_down");await Ticks(fps/4);Input.ActionRelease("move_down");
            Check(player.GlobalPosition.DistanceTo(position)>.15 && melee.State==PlayerMeleeController.MeleeState.Idle && !player.MovementLocked,"pre-impact WASD cancels and actually displaces");
            Check(melee.ImpactSequence!=sequence && !melee.IssueAttack(null),"cancelled impact cannot fire and cadence cannot reset");
            await Until(()=>melee.CadenceRemaining<=.00001);Check(melee.IssueAttack(null),"next attack allowed after original deadline");
            Check(melee.CommittedOffense.Minimum==50 && melee.CommittedOffense.Timing.ImpactMs==1106,"next attack uses axe timing/damage");
            int next=melee.AttackSequence;await Until(()=>melee.ImpactSequence==next);
            Check(melee.CommittedElapsed>=1.106f && melee.CommittedElapsed<1.106+1d/fps+.0001,"axe impact occurs within one physics tick of captured 1106ms");
            var animation=world.GetNode<DwarfPlayerPresentation>("DwarfPresentation").Presentation.GetNode<AnimationPlayer>("AnimationPlayer");
            Check(Math.Abs(animation.CurrentAnimationPosition-.94)<.1,"captured impact maps to authored visual strike anchor");
            position=player.GlobalPosition;Input.ActionPress("move_right");await Ticks(3);Input.ActionRelease("move_right");
            Check(player.GlobalPosition.DistanceTo(position)>.01 && !melee.IssueAttack(null),"post-impact movement is immediate while recovery cadence remains");
            await Equip(PhysicalSessionFixture.Sword,"main_hand");
            Check(melee.CadenceRemaining>0,"slow-to-fast switch does not erase recovery");
            await Until(()=>melee.CadenceRemaining<=.00001);
            var back=GetViewport().GetCamera3D().GlobalBasis.Z;back.Y=0;back=back.Normalized();
            player.GlobalPosition=enemy.GlobalPosition+back*1.1f;player.Velocity=Vector3.Zero;enemy.AttacksEnabled=true;
            await Until(()=>enemy.State==EnemyController.EnemyState.AttackWindup);
            int hits=world.GetNode<EnemyMeleeDamageController>("EnemyMeleeDamage").SuccessfulHits;
            Check(melee.IssueAttack(null),"dodge test commits player preparation");
            position=player.GlobalPosition;Input.ActionPress("move_down");await Ticks(fps*2);Input.ActionRelease("move_down");
            Check(player.GlobalPosition.DistanceTo(position)>1 && health.CurrentHealth==105 && world.GetNode<EnemyMeleeDamageController>("EnemyMeleeDamage").SuccessfulHits==hits && enemy.AttackCount>0,"real WASD displacement avoids committed Guardian impact");
            // A real camera-picked click cancels the player's pending attack before the later melee tick.
            enemy.AttacksEnabled=false;await Until(()=>melee.CadenceRemaining<=.00001);
            Check(melee.IssueAttack(null),"same-tick boundary attack starts");sequence=melee.AttackSequence;
            await Until(()=>melee.CommittedElapsed+1d/fps>=.774);
            position=player.GlobalPosition;Input.ActionPress("move_right");await Ticks(2);Input.ActionRelease("move_right");
            Check(melee.ImpactSequence!=sequence && player.GlobalPosition.DistanceTo(position)>.01,"movement wins the tick crossing the pending impact threshold");
            await Until(()=>melee.CadenceRemaining<=.00001);
            player.GlobalPosition=enemy.GlobalPosition+back*1.1f;player.Velocity=Vector3.Zero;enemy.AttacksEnabled=true;
            await Until(()=>enemy.State==EnemyController.EnemyState.AttackWindup);
            Check(melee.IssueAttack(null),"click cancellation preparation starts");
            sequence=melee.AttackSequence;position=player.GlobalPosition;
            var point=GetViewport().GetCamera3D().UnprojectPosition(position+back*5);
            GetViewport().PushInput(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Pressed=true,Position=point,GlobalPosition=point },true);
            GetViewport().PushInput(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Pressed=false,Position=point,GlobalPosition=point },true);
            await Ticks(fps*2);
            Check(player.GlobalPosition.DistanceTo(position)>.2 && melee.ImpactSequence!=sequence && !player.MovementLocked && health.CurrentHealth==105,"click-to-move displaces, cancels pending impact and avoids incoming hit");
            // Real incoming hit reads the shield currently equipped, without changing offense.
            player.CancelDestination();await Equip(PhysicalSessionFixture.Shield,"off_hand");
            player.GlobalPosition=enemy.GlobalPosition+back*1.1f;player.Velocity=Vector3.Zero;enemy.AttacksEnabled=true;
            await Until(()=>health.CurrentHealth<105);
            Check(health.CurrentHealth==97 && health.MaximumHealth==105,"Guardian 10 physical damage becomes 8 with current armor20");
            enemy.AttacksEnabled=false;player.CancelDestination();
            await Until(()=>melee.CadenceRemaining<=.00001);
            var target=enemy.GetNode<MeleeTarget>("MeleeTarget");var targetHealth=enemy.GetNode<HealthComponent>("Health");
            int targetHp=targetHealth.CurrentHealth;
            Check(melee.IssueAttack(target),"real outgoing physical attack starts");
            await Until(()=>targetHealth.CurrentHealth<targetHp);
            int applied=targetHp-targetHealth.CurrentHealth;bool critical=world.GetNode<MeleeDamageController>("MeleeDamage").LastImpactCritical;
            Check(critical?applied is >=35 and <=40:applied is >=18 and <=20,"actual outgoing hit uses current enemy armor100 exactly once");
            await Until(()=>melee.CadenceRemaining<=.00001);
            targetHealth.ApplyDamage(targetHealth.CurrentHealth-3);int displayed=0;
            world.GetNode<MeleeDamageController>("MeleeDamage").DamageApplied+=(_,amount,_)=>displayed=amount;
            Check(melee.IssueAttack(target),"lethal physical attack starts");await Until(()=>!targetHealth.IsAlive);
            Check(displayed==3 && targetHealth.CurrentHealth==0,"lethal feedback reports actual HP removed rather than uncapped damage");
            await Capture("after");
            int hp=health.CurrentHealth;server.Stop();await Ticks(fps/2);
            Check(health.CurrentHealth==hp && health.MaximumHealth==105 && melee.UsesPhysicalRules,"API loss does not heal or replace active combat profile");
            health.MaximumHealth=110;Check(health.CurrentHealth==hp,"maximum health increase does not heal");
            health.MaximumHealth=90;Check(health.CurrentHealth==90,"maximum health decrease clamps");
            health.MaximumHealth=105;await Until(()=>melee.CadenceRemaining<=.00001);
            Check(melee.IssueAttack(null),"defeat test begins committed attack");int defeatedSequence=melee.AttackSequence;
            health.ApplyDamage(health.CurrentHealth);health.MaximumHealth=200;await Ticks(fps);
            Check(health.CurrentHealth==0 && melee.Defeated && !melee.IssueAttack(null) && melee.ImpactSequence!=defeatedSequence,"defeat cancels impact and equipment-like maximum increase cannot revive");
            var standalone=GD.Load<PackedScene>("res://scenes/world/AshenfallDwarfPlayableDemo.tscn").Instantiate<Node>();AddChild(standalone);await Ticks(2);
            Check(standalone.GetNode<HealthComponent>("World/FutureActors/Player/Health").CurrentHealth==100 && standalone.GetNode<MeleeDamageController>("MeleeDamage").Damage==25 && !standalone.GetNode<PlayerMeleeController>("PlayerMelee").UsesPhysicalRules,"standalone remains local 100 HP / 25 fixed damage");
            GD.Print($"PHYSICAL VALIDATION PASSED: {checks} checks; physics {fps}; synthetic HTTP requests {requests}");
            standalone.QueueFree();preview.QueueFree();await Ticks(4);GetTree().Quit();
        } catch(Exception e) { GD.PushError("PHYSICAL VALIDATION FAILED: "+e);GetTree().Quit(1); }
        finally { lifetime.Cancel();server?.Stop(); }
    }
}
