#nullable enable
using System;
using System.Linq;
using System.Threading.Tasks;
using Ashenfall.Characters;
using Ashenfall.Combat;
using Ashenfall.Domain;
using Ashenfall.Enemies;
using Godot;
namespace Ashenfall.Validation;

public partial class AdvancedGameplayValidation
{
    async Task RunApprovedSwordValidation(bool render)
    {
        await Load(true);await Enter();
        var enemy=world.GetNode<EnemyController>("FallenGuardian");enemy.AttacksEnabled=false;
        var health=enemy.GetNode<HealthComponent>("Health");Check(health.MaximumHealth==100000&&health.CurrentHealth==100000,"existing training override supplies a durable synthetic target");
        var actor=world.GetNode<PlayerController>("World/FutureActors/Player");
        var melee=world.GetNode<PlayerMeleeController>("PlayerMelee");
        var visual=world.GetNode<EquipmentPresentationController>("EquipmentPresentation");
        var rig=world.GetNode<DwarfPlayerPresentation>("DwarfPresentation").Presentation;
        var model=rig.GetNode<Node3D>("Model");
        var jointNames=new[]{"TorsoPivot","RightShoulderPivot","RightElbowPivot","RightWristPivot"};
        var joints=jointNames.Select(n=>(Node3D)model.FindChild(n,true,false)).ToArray();
        async Task Gear(Guid item,string? slot){Check(await session.ChangeAsync(item,slot),"synthetic gear command accepted");await session.SynchronizeAsync();await Ticks(16);}
        await Gear(AdvancedFixture.StartingShield,null);Check(visual.SwordVisible,"existing synthetic sword is already equipped");
        // Independent reference binding: retain the original approved preview's FK arithmetic.
        var reference=GD.Load<PackedScene>("res://scenes/characters/DwarfCombatGuardImpactC.tscn").Instantiate<DwarfBerserkerPresentation>();AddChild(reference);reference.Visible=false;reference.SetProcess(false);
        var rest=DwarfSwordMotion.Sample(0,.774f,1.4f,false,0,0,true);
        reference.EquipmentArmPose=index=>{bool left=index==0;var basis=left?new Basis(Vector3.Up,rest.ShieldYaw):DwarfSwordMotion.HandBasis(rest);return((left?rest.LeftGrip:rest.RightGrip)-basis*new Vector3(0,0,-.075f),basis,left?new Vector3(-.2f,-1,.15f):rest.RightPole);};
        reference.EquipmentTorsoPose=()=>rest.Torso;reference.EquipmentBodyPose=()=>rest.BodyShift;reference.SamplePose("Idle",0);
        var refModel=reference.GetNode<Node3D>("Model");var refJoints=jointNames.Select(n=>(Node3D)refModel.FindChild(n,true,false)).ToArray();
        var guard=refJoints.Select(n=>n.Transform).ToArray();
        var upper=(guard[1].Basis*refJoints[2].Position).Normalized();var lower=(guard[1].Basis*guard[2].Basis*refJoints[3].Position).Normalized();
        var hinge=guard[1].Basis.Inverse()*upper.Cross(lower).Normalized();
        void Expected(float elapsed,float impact,float cycle){
            var k=DwarfApprovedSwordAnimation.Sample(elapsed,impact,cycle);
            for(int i=0;i<4;i++)refJoints[i].Transform=guard[i];
            refJoints[0].Basis=guard[0].Basis*Basis.FromEuler(k.Torso*Mathf.Pi/180);
            refJoints[1].Basis=Basis.FromEuler(k.Shoulder*Mathf.Pi/180)*guard[1].Basis;
            refJoints[2].Basis=new Basis(hinge,Mathf.DegToRad(k.Elbow))*guard[2].Basis*new Basis(refJoints[3].Position.Normalized(),Mathf.DegToRad(k.ForearmRoll));
        }
        var sword=rig.HandAttachment(false).GetNode<Node3D>("GuardianSword");var mount=sword.Transform;
        var output=ProjectSettings.GlobalizePath("res://docs/architecture/images/09D4_13");
        if(render)System.IO.Directory.CreateDirectory(output);
        async Task Shot(string name){
            if(!render)return;var camera=GetViewport().GetCamera3D();float size=camera.Size;bool paused=GetTree().Paused;
            try {
                // Freeze the actual rendered attack while the render thread catches up with diagnostic zoom.
                GetTree().Paused=true;camera.Size=3.4f;
                for(int frame=0;frame<2;frame++){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
                if(GetViewport().GetTexture().GetImage().SavePng(output+"/"+name+".png")!=Error.Ok)throw new InvalidOperationException("Runtime capture failed.");
            }finally{camera.Size=size;GetTree().Paused=paused;}
        }
        int samples=0;float maxError=0;int impacts=0;
        foreach(bool shield in new[]{false,true}){
            if(shield)await Gear(AdvancedFixture.StartingShield,"off_hand");
            for(int repeat=0;repeat<2;repeat++){
                actor.GlobalPosition=enemy.GlobalPosition+Vector3.Back*1.1f;actor.Velocity=Vector3.Zero;await Ticks(20);
                int oldSequence=melee.ImpactSequence;bool shotWind=false,shotImpact=false,shotFollow=false;
                Check(melee.IssueAttack(enemy.GetNode<MeleeTarget>("MeleeTarget")),"runtime sword attack starts");await Until(()=>melee.State==PlayerMeleeController.MeleeState.Attack);
                float cycle=melee.CommittedDuration,impact=melee.CommittedOffense.Timing.ImpactMs/1000f;
                Check(Mathf.Abs(cycle-1.4f)<.0001f&&Mathf.Abs(impact-.774f)<.0001f,"captured authoritative sword timing unchanged");
                while(melee.State==PlayerMeleeController.MeleeState.Attack){
                    visual._PhysicsProcess(0);rig.ApplyPose();float t=melee.CommittedElapsed;
                    if(t>=.13f){Expected(t,impact,cycle);for(int i=0;i<4;i++){
                        float error=joints[i].Basis.X.DistanceTo(refJoints[i].Basis.X)+joints[i].Basis.Y.DistanceTo(refJoints[i].Basis.Y)+joints[i].Basis.Z.DistanceTo(refJoints[i].Basis.Z);
                        maxError=Mathf.Max(maxError,error);if(error>.0001f)throw new InvalidOperationException($"Preview/runtime mismatch at {t}: {jointNames[i]} error={error}");
                    }samples++;}
                    if(sword.Transform!=mount)throw new InvalidOperationException("Sword attachment changed.");
                    if(melee.ImpactSequence!=oldSequence&&t+1f/60<impact)throw new InvalidOperationException("Impact fired before captured timing.");
                    if(repeat==0){string prefix=shield?"shield":"sword";
                        if(!shotWind&&t>=impact*.70f){shotWind=true;await Shot(prefix+"_windup");}
                        if(!shotImpact&&t>=impact){shotImpact=true;await Shot(prefix+"_impact");}
                        if(!shotFollow&&t>=impact+(cycle-impact)*.32f){shotFollow=true;await Shot(prefix+"_follow");}
                    }
                    await Ticks(1);
                }
                Check(melee.ImpactSequence==melee.AttackSequence&&melee.ImpactSequence!=oldSequence,"repeated attack emits its one captured impact");impacts++;
                await Ticks(20);
            }
        }
        Check(health.CurrentHealth<100000,"real combat impacts reduce synthetic defender health");
        Check(samples>200&&maxError<.0001f,"runtime local joints match approved preview throughout four attacks");
        Input.ActionPress(actor.MoveRightAction);await Ticks(20);Input.ActionRelease(actor.MoveRightAction);await Ticks(1);
        var before=sword.GlobalPosition;Check(melee.IssueAttack(null!),"movement-to-attack accepted");float maxStep=0;
        for(int i=0;i<12;i++){await Ticks(1);visual._PhysicsProcess(0);rig.ApplyPose();maxStep=Mathf.Max(maxStep,sword.GlobalPosition.DistanceTo(before));before=sword.GlobalPosition;}
        Check(maxStep<.15f,"movement entry has no large grip snap");int cancelledImpact=melee.ImpactSequence;
        Input.ActionPress(actor.MoveRightAction);await Ticks(3);Check(melee.State!=PlayerMeleeController.MeleeState.Attack&&melee.ImpactSequence==cancelledImpact,"movement cancellation preserves impact suppression");
        Input.ActionRelease(actor.MoveRightAction);await Ticks(30);await Until(()=>melee.CadenceRemaining<=0);
        Check(melee.IssueAttack(null!),"equipment transition attack starts");await Until(()=>melee.State==PlayerMeleeController.MeleeState.Attack);float captured=melee.CommittedDuration;
        Check(await session.ChangeAsync(AdvancedFixture.StartingShield,null),"pending shield change accepted");Check(await session.ChangeAsync(PhysicalSessionFixture.Axe,"main_hand"),"pending axe change accepted");
        await Ticks(2);Check(visual.SwordVisible&&visual.ShieldVisible&&melee.CommittedDuration==captured,"active attack retains captured sword, shield and timing");
        await session.SynchronizeAsync();await Until(()=>melee.State!=PlayerMeleeController.MeleeState.Attack);await Ticks(10);
        Check(visual.MainVisual=="dwarf_battle_axe"&&!rig.EquipmentUsesLocalPose&&rig.EquipmentLocalPose is null&&rig.EquipmentArmPose is null,"axe returns to untouched approved presentation path");
        Check(melee.IssueAttack(null!),"axe attack still starts");await Until(()=>melee.State==PlayerMeleeController.MeleeState.Attack);Check(!rig.EquipmentUsesLocalPose&&Mathf.Abs(melee.CommittedDuration-PhysicalSessionFixture.Create().Physical!.Weapons.Single(w=>w.ItemDefinitionId==PhysicalSessionFixture.Axe).Timing.CycleMs/1000f)<.0001f,"axe cadence and presentation are independent");
        GD.Print($"APPROVED SWORD RUNTIME PASSED: {checks} checks; {samples} joint-equivalence samples, max basis error {maxError}; {impacts} completed sword impacts; max movement-entry grip step {maxStep}; synthetic server only, no database.");GetTree().Quit();
    }
}
