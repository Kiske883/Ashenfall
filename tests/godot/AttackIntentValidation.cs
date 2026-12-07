#nullable enable
using System;
using System.Threading.Tasks;
using Ashenfall.Characters;
using Ashenfall.Combat;
using Ashenfall.Domain;
using Ashenfall.Enemies;
using Godot;
namespace Ashenfall.Validation;

/// <summary>Offline real-navigation/input regression; never creates an HTTP client or persistence session.</summary>
public partial class AttackIntentValidation:Node
{
    Node world=null!;PlayerController player=null!;PlayerMeleeController melee=null!;EnemyController enemy=null!;
    MeleeTarget target=null!;Camera3D camera=null!;int fps=60,checks,impacts;
    OffensiveProfile Sword=>new(35,40,5,100,new(1400,774),2);
    OffensiveProfile Axe=>new(50,70,5,100,new(2000,1106),2);
    OffensiveProfile Unarmed=>new(27,27,5,100,new(1700,940),2);
    void Check(bool condition,string label){if(!condition)throw new InvalidOperationException(label);checks++;GD.Print("PASS intent: "+label);}
    async Task Ticks(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
    async Task Until(Func<bool> condition,double seconds=10){for(int i=0;i<fps*seconds;i++){if(condition())return;await Ticks(1);}throw new InvalidOperationException("Transition timeout: "+melee.State+" player="+player.GlobalPosition+" enemy="+enemy.GlobalPosition+" destination="+player.Destination+" has="+player.HasDestination+" forward="+player.VisualForward);}
    Vector3 Back(){var b=camera.GlobalBasis.Z;b.Y=0;return b.Normalized();}
    void Mouse(Vector3 point,bool down){var p=camera.UnprojectPosition(point);GetViewport().PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=down,Position=p,GlobalPosition=p},true);}
    async Task Fixture(OffensiveProfile profile,float distance=5)
    {
        if(world is not null){world.QueueFree();await Ticks(3);}
        world=GD.Load<PackedScene>("res://scenes/world/AshenfallDwarfPlayableDemo.tscn").Instantiate<Node>();AddChild(world);
        player=world.GetNode<PlayerController>("World/FutureActors/Player");melee=world.GetNode<PlayerMeleeController>("PlayerMelee");
        enemy=world.GetNode<EnemyController>("FallenGuardian");enemy.AttacksEnabled=false;enemy.SetPhysicsProcess(false);enemy.GetNode<HealthComponent>("Health").PhysicalDefense=new(0,new(2,100));
        target=enemy.GetNode<MeleeTarget>("MeleeTarget");camera=world.GetNode<Camera3D>("World/CameraRig/Camera3D");
        melee.ConfigureNextOffense(profile);impacts=0;melee.AttackImpact+=(_,_)=>impacts++;
        await Ticks(fps);player.GlobalPosition=enemy.GlobalPosition+Back()*distance;player.Velocity=Vector3.Zero;player.ResetPhysicsInterpolation();await Ticks(fps/2);
    }
    async Task ClickEnemy(bool release=true)
    {
        Mouse(enemy.GlobalPosition+Vector3.Up*.9f,true);await Ticks(2);
        if(release)Mouse(enemy.GlobalPosition+Vector3.Up*.9f,false);
    }
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs())if(a.StartsWith("--physics="))fps=int.Parse(a[10..]);Engine.PhysicsTicksPerSecond=fps;Run();}
    async void Run()
    {
      try {
        System.Environment.SetEnvironmentVariable("ASHENFALL_CATALOG_API_URL",null);
        foreach(var profile in new[]{Sword,Axe,Unarmed}){
            await Fixture(profile);var start=player.GlobalPosition;await ClickEnemy();
            await Until(()=>melee.AttackSequence==1);
            Check(player.GlobalPosition.DistanceTo(start)>2 && melee.CommittedOffense==profile,"single distant click/release approaches and commits "+profile.Timing.CycleMs);
            await Until(()=>impacts==1);await Ticks(fps*3);
            Check(melee.AttackSequence==1 && impacts==1,"one command/one impact without auto-repeat");
        }
        await Fixture(Sword);await ClickEnemy(false);await Until(()=>melee.AttackSequence==1);Mouse(enemy.GlobalPosition,false);await Until(()=>impacts==1);await Ticks(fps*2);
        Check(melee.AttackSequence==1 && impacts==1,"held enemy press preserves accepted one-command behavior");
        await Fixture(Sword);await ClickEnemy();await Ticks(fps/3);enemy.GlobalPosition+=new Vector3(.5f,0,0);await Until(()=>melee.AttackSequence==1);
        Check(melee.CanHit(target),"moving target repaths into valid range before automatic attack");
        await Fixture(Sword);await ClickEnemy();enemy.GetNode<HealthComponent>("Health").ApplyDamage(10000);await Ticks(3);
        Check(melee.State==PlayerMeleeController.MeleeState.Idle && melee.SelectedTarget is null && !player.HasDestination,"dead target cancels approach");
        await Fixture(Sword);await ClickEnemy();enemy.QueueFree();await Ticks(4);
        Check(melee.State==PlayerMeleeController.MeleeState.Idle && melee.SelectedTarget is null,"removed target cancels safely");
        await Fixture(Sword);await ClickEnemy();Mouse(player.GlobalPosition+Back()*2,true);await Ticks(2);Mouse(player.GlobalPosition+Back()*2,false);
        Check(melee.State==PlayerMeleeController.MeleeState.Idle && melee.SelectedTarget is null && player.HasDestination,"terrain click cancels automatic approach");
        await Fixture(Sword);await ClickEnemy();Input.ActionPress("move_right");await Ticks(3);Input.ActionRelease("move_right");
        Check(melee.State==PlayerMeleeController.MeleeState.Idle && melee.SelectedTarget is null,"WASD cancels approach");
        await Fixture(Sword);await ClickEnemy();player.CancelPointerOrders();player.InputEnabled=false;await Ticks(3);player.InputEnabled=true;
        Check(melee.State==PlayerMeleeController.MeleeState.Idle && melee.SelectedTarget is null,"inventory-style input suppression clears pending approach");
        await Fixture(Sword);melee.ApproachTimeout=.2f;await ClickEnemy();await Ticks(fps/2);
        Check(melee.State==PlayerMeleeController.MeleeState.Idle && melee.AttackSequence==0,"bounded pursuit timeout prevents stale intent");
        await Fixture(Sword);enemy.GlobalPosition=new(30,0,0);Check(melee.IssueAttack(target),"unreachable target command accepted for validation");await Ticks(fps/2);
        Check(melee.State==PlayerMeleeController.MeleeState.Idle && melee.AttackSequence==0,"unreachable target safely rejected by navigation");
        await Fixture(Sword);await ClickEnemy();melee.ConfigureNextOffense(Axe);await Until(()=>melee.AttackSequence==1);
        Check(melee.CommittedOffense==Axe,"equipment change during approach captures newest profile at attack start");melee.ConfigureNextOffense(Sword);
        Check(melee.CommittedOffense==Axe,"equipment change during commitment cannot replace captured offense");
        int sequence=melee.AttackSequence;var before=player.GlobalPosition;Input.ActionPress("move_down");await Ticks(3);Input.ActionRelease("move_down");
        Check(melee.State==PlayerMeleeController.MeleeState.Idle && player.GlobalPosition.DistanceTo(before)>.01 && impacts==0,"voluntary movement cancels pre-impact and displaces immediately");
        Check(melee.CadenceRemaining>0 && !melee.IssueAttack(null),"cancelled axe consumes full cadence even after sword switch");
        // Accept a target intent during recovery, reach range, wait for the same deadline, then attack once.
        player.GlobalPosition=enemy.GlobalPosition+Back()*1.1f;player.Velocity=Vector3.Zero;
        Check(melee.IssueAttack(target),"target intent queues while cadence unavailable");await Ticks(3);
        Check(melee.AttackSequence==sequence && melee.State==PlayerMeleeController.MeleeState.Approach,"in-range intent waits without extra committed attack");
        await Until(()=>melee.AttackSequence==sequence+1);Check(melee.CommittedOffense==Sword,"queued target starts automatically after original cadence");
        await Until(()=>impacts==1);before=player.GlobalPosition;Input.ActionPress("move_right");await Ticks(3);Input.ActionRelease("move_right");
        Check(player.GlobalPosition.DistanceTo(before)>.01 && melee.CadenceRemaining>0,"post-impact movement is immediate without erasing recovery");await Ticks(fps*2);
        Check(impacts==1 && melee.AttackSequence==sequence+1,"no duplicate impact after post-impact cancellation");
        await Fixture(Sword,1.1f);await ClickEnemy();await Until(()=>melee.AttackSequence==1);
        Check(melee.CommittedOffense==Sword,"already-in-range enemy click remains functional");
        GD.Print($"ATTACK INTENT PASSED: {checks} checks; physics {fps}");world.QueueFree();await Ticks(3);GetTree().Quit();
      }catch(Exception e){GD.PushError("ATTACK INTENT FAILED: "+e);GetTree().Quit(1);}
      finally{Input.ActionRelease("move_right");Input.ActionRelease("move_down");}
    }
}
