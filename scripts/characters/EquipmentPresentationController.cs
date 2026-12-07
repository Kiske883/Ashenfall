#nullable enable
using System;
using System.Linq;
using Ashenfall.Combat;
using Ashenfall.Domain;
using Godot;
namespace Ashenfall.Characters;

/// <summary>Presentation adapter only. Consumes the accepted local session; never writes gear or combat profiles.</summary>
public partial class EquipmentPresentationController:Node
{
    DwarfBerserkerPresentation rig=null!;PlayerMeleeController melee=null!;
    Node3D? sword,shield;Label? hint;string pendingMain="",pendingOff="",appliedOff="";bool initialized;
    DwarfSwordPose swordPose,displayedSwordPose;float walking,gait,swordGait,releaseBlend=1;
    AnimationPlayer walkClock=null!;bool wasAttacking,hasSwordPose;
    DwarfSwordJointRig? swordJoints;Transform3D[]? entryJoints,releaseJoints;
    bool jointAttack;float jointElapsed,jointImpact,jointCycle;
    public string MainVisual {get;private set;}="";
    public DwarfSwordPose CurrentSwordPose=>displayedSwordPose;
    public bool SwordVisible=>sword?.Visible==true;
    public bool ShieldVisible=>shield?.Visible==true;
    public void Bind(DwarfBerserkerPresentation model,PlayerMeleeController combat){rig=model;walkClock=model.GetNode<AnimationPlayer>("AnimationPlayer");melee=combat;hint=GetParent().GetNodeOrNull<DwarfPlayerPresentation>("DwarfPresentation")?.FindChild("AttackHint",true,false) as Label;ProcessPhysicsPriority=combat.ProcessPhysicsPriority;}
    public void Select(SessionBootstrap b)
    {
        string Visual(string slot){var gear=b.Equipment.SingleOrDefault(e=>e.Slot==slot);if(gear is null)return "";var item=b.Items.Single(i=>i.OwnedItemId==gear.OwnedItemId);var d=b.Definitions.Single(d=>d.Id==item.EffectiveDefinitionId);return d.VisualKey??(d.Code=="test_shield"?"warden_shield":"");}
        pendingMain=Visual("main_hand");pendingOff=Visual("off_hand");
        if(melee.State!=PlayerMeleeController.MeleeState.Attack)Apply();
    }
    void Apply()
    {
        if(initialized&&MainVisual==pendingMain&&appliedOff==pendingOff)return;initialized=true;appliedOff=pendingOff;
        bool axe=pendingMain=="dwarf_battle_axe";MainVisual=pendingMain;if(hint is not null)hint.Text=pendingMain=="guardian_sword"?"SPACE  /  SWORD ATTACK":axe?"SPACE  /  AXE ATTACK":"SPACE  /  UNARMED ATTACK";
        rig.EquipmentUsesLocalPose=false;
        rig.EquipmentLocalPose=pendingMain=="guardian_sword"?ApplySwordJoints:null;
        rig.EquipmentArmPose=axe?null:ArmPose;
        rig.OriginalWeapon.Visible=axe;
        if(sword is null){sword=GD.Load<PackedScene>("res://scenes/equipment/GuardianSword.tscn").Instantiate<Node3D>();rig.HandAttachment(false).AddChild(sword);sword.Basis=DwarfSwordMotion.SwordMount;}
        if(shield is null){shield=GD.Load<PackedScene>("res://scenes/equipment/WardenShield.tscn").Instantiate<Node3D>();rig.HandAttachment(true).AddChild(shield);}
        sword.Visible=pendingMain=="guardian_sword";
        shield.Visible=!axe&&pendingOff=="warden_shield";
        if(MainVisual=="guardian_sword")swordJoints??=DwarfSwordJointRig.Calibrate(rig);
        rig.EquipmentTorsoPose=MainVisual=="guardian_sword"?()=>swordPose.Torso:null;
        rig.EquipmentBodyPose=MainVisual=="guardian_sword"?()=>rig.BodyOffset.Lerp(Vector3.Zero,jointAttack?1:1-releaseBlend):null;
        if(MainVisual=="guardian_sword"){var rest=DwarfSwordMotion.Sample(0,.5f,1,false,walking,gait,ShieldVisible,swordGait);if(hasSwordPose){releaseJoints=swordJoints!.Capture();releaseBlend=0;}else{swordPose=rest;releaseBlend=1;}hasSwordPose=true;}
        else{hasSwordPose=false;wasAttacking=false;jointAttack=false;entryJoints=null;releaseJoints=null;}

    }
    (Vector3,Basis,Vector3) ArmPose(int arm)
    {
        bool left=arm==0;
        if(MainVisual=="guardian_sword"){
            var gripBasis=left?new Basis(Vector3.Up,swordPose.ShieldYaw):DwarfSwordMotion.HandBasis(swordPose);
            var grip=left?swordPose.LeftGrip:swordPose.RightGrip;
            return(grip-gripBasis*new Vector3(0,0,-.075f),gripBasis,left?new Vector3(-.2f,-1,.15f):swordPose.RightPole);
        }
        float phase=melee.State==PlayerMeleeController.MeleeState.Attack?Mathf.Clamp(melee.CommittedElapsed/Mathf.Max(.001f,melee.CommittedDuration),0,1):0;
        float swing=phase==0?0:Mathf.Sin(Mathf.Pi*phase);
        // Absolute model-space wrist targets for this procedural rig; future rigs replace this adapter.
        var target=new Vector3(left?-.37f:.37f,left&&ShieldVisible?.93f:.82f,left&&ShieldVisible?-.26f:-.15f);
        var basis=Basis.Identity;
        if(!left){target+=new Vector3(-.12f*swing,.15f*Mathf.Sin(phase*Mathf.Tau),-.22f*swing);basis=new Basis(Vector3.Right,-.8f*swing);}
        return(target,basis,new Vector3(left?-.2f:.2f,-1,.2f));
    }
    public override void _PhysicsProcess(double delta)
    {
        if(rig is null)return;
        if(melee.Defeated){rig.EquipmentArmPose=null;rig.EquipmentTorsoPose=null;rig.EquipmentBodyPose=null;rig.EquipmentLocalPose=null;rig.EquipmentUsesLocalPose=false;return;}
        bool attack=melee.State==PlayerMeleeController.MeleeState.Attack;
        if(!attack)Apply();
        if(MainVisual!="guardian_sword")return;
        var velocity=melee.Actor.Velocity;float speed=new Vector2(velocity.X,velocity.Z).Length();
        walking=Mathf.MoveToward(walking,speed>.06f?1:0,(float)delta/.18f);gait+=(float)delta*speed*4.5f;
        // Observe the existing leg animation clock; never advance or replace it.
        if(!attack&&walkClock.CurrentAnimation=="Combat/CombatWalk")
            swordGait=Mathf.Tau*(float)(walkClock.CurrentAnimationPosition/walkClock.GetAnimation("Combat/CombatWalk").Length);
        if(!wasAttacking&&attack)entryJoints=swordJoints!.Capture();
        if(wasAttacking&&!attack){releaseJoints=swordJoints!.Capture();releaseBlend=0;}
        jointAttack=attack;rig.EquipmentUsesLocalPose=attack;
        jointCycle=melee.CommittedDuration;
        jointImpact=melee.CommittedOffense is {} offense?offense.Timing.ImpactMs/1000f:jointCycle*melee.ImpactFraction;
        jointElapsed=melee.CommittedElapsed;
        // Sample only the accepted resting/locomotion adapter. Attack articulation uses shared local joints.
        swordPose=DwarfSwordMotion.Sample(0,jointImpact,jointCycle,false,walking,gait,ShieldVisible,swordGait);
        releaseBlend=Mathf.Min(1,releaseBlend+(float)delta/.18f);
        wasAttacking=attack;
    }
    void ApplySwordJoints()
    {
        if(swordJoints is null)return;
        if(jointAttack){
            swordJoints.Apply(DwarfApprovedSwordAnimation.Sample(jointElapsed,jointImpact,jointCycle));
            if(entryJoints is not null){float entry=DwarfSwordMotion.Smooth(jointElapsed/Mathf.Min(.12f,jointImpact*.25f));swordJoints.BlendEntry(entryJoints,entry);}
        }
        else if(releaseJoints is not null&&releaseBlend<1)swordJoints.BlendRelease(releaseJoints,DwarfSwordMotion.Smooth(releaseBlend));
        // Diagnostics observe rendered geometry; they never drive hit application or animation targets.
        if(sword is not null){
            var model=rig.GetNode<Node3D>("Model");var basis=model.GlobalBasis.Inverse()*sword.GlobalBasis;
            displayedSwordPose=swordPose with{RightGrip=model.ToLocal(sword.GlobalPosition),Blade=basis*Vector3.Up,WeaponOrientation=basis.GetRotationQuaternion()};
        }
    }
    public override void _ExitTree(){if(GodotObject.IsInstanceValid(rig)){rig.EquipmentArmPose=null;rig.EquipmentTorsoPose=null;rig.EquipmentBodyPose=null;rig.EquipmentLocalPose=null;rig.EquipmentUsesLocalPose=false;}}
}
