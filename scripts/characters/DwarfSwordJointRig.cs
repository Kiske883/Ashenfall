using System;
using System.Linq;
using Godot;
namespace Ashenfall.Characters;

/// <summary>Procedural-model binding for approved local joint controls. No attack IK or weapon targets.</summary>
public sealed class DwarfSwordJointRig
{
    readonly Node3D[] nodes;
    readonly Transform3D[] guard;
    readonly Vector3 hinge,wristAxis;
    public DwarfSwordJointRig(DwarfBerserkerPresentation rig)
    {
        var model=rig.GetNode<Node3D>("Model");
        Node3D Find(string name)=>(Node3D)model.FindChild(name,true,false);
        nodes=new[]{Find("TorsoPivot"),Find("RightShoulderPivot"),Find("RightElbowPivot"),Find("RightWristPivot"),Find("LeftShoulderPivot"),Find("LeftElbowPivot"),Find("LeftWristPivot")};
        guard=Capture();
        var upper=(nodes[1].Basis*nodes[2].Position).Normalized();
        var lower=(nodes[1].Basis*nodes[2].Basis*nodes[3].Position).Normalized();
        hinge=nodes[1].Basis.Inverse()*upper.Cross(lower).Normalized();
        wristAxis=nodes[2].Basis.Inverse()*hinge;
    }
    // Capture the same accepted resting bind as the preview, without changing animation clocks or caller state.
    public static DwarfSwordJointRig Calibrate(DwarfBerserkerPresentation rig)
    {
        var model=rig.GetNode<Node3D>("Model");
        var saved=model.FindChildren("*","Node3D",true,false).Cast<Node3D>().Select(n=>(Node:n,Transform:n.Transform)).ToArray();
        var arm=rig.EquipmentArmPose;var torso=rig.EquipmentTorsoPose;var body=rig.EquipmentBodyPose;
        var local=rig.EquipmentLocalPose;bool usesLocal=rig.EquipmentUsesLocalPose;
        try {
            var accepted=DwarfSwordMotion.Sample(0,.774f,1.4f,false,0,0,true);
            rig.EquipmentLocalPose=null;rig.EquipmentUsesLocalPose=false;
            rig.EquipmentArmPose=index=>{bool left=index==0;var basis=left?new Basis(Vector3.Up,accepted.ShieldYaw):DwarfSwordMotion.HandBasis(accepted);return((left?accepted.LeftGrip:accepted.RightGrip)-basis*new Vector3(0,0,-.075f),basis,left?new Vector3(-.2f,-1,.15f):accepted.RightPole);};
            rig.EquipmentTorsoPose=()=>accepted.Torso;rig.EquipmentBodyPose=()=>accepted.BodyShift;
            rig.ApplyPose();return new DwarfSwordJointRig(rig);
        }
        finally {
            rig.EquipmentArmPose=arm;rig.EquipmentTorsoPose=torso;rig.EquipmentBodyPose=body;
            rig.EquipmentLocalPose=local;rig.EquipmentUsesLocalPose=usesLocal;
            foreach(var p in saved)p.Node.Transform=p.Transform;
        }
    }
    public Transform3D[] Capture()=>nodes.Select(n=>n.Transform).ToArray();
    public void Apply(SwordJointKey key)
    {
        for(int i=0;i<nodes.Length;i++)nodes[i].Transform=guard[i];
        nodes[0].Basis=guard[0].Basis*Basis.FromEuler(key.Torso*Mathf.Pi/180);
        nodes[1].Basis=Basis.FromEuler(key.Shoulder*Mathf.Pi/180)*guard[1].Basis;
        nodes[2].Basis=new Basis(hinge,Mathf.DegToRad(key.Elbow))*guard[2].Basis*new Basis(nodes[3].Position.Normalized(),Mathf.DegToRad(key.ForearmRoll));
        nodes[3].Basis=new Basis(wristAxis,Mathf.DegToRad(key.Wrist))*guard[3].Basis;
    }
    // Fade only the difference between locomotion and the accepted guard; the approved attack curve is unchanged.
    public void BlendEntry(Transform3D[] entry,float weight)
    {
        if(weight>=1)return;
        for(int i=0;i<nodes.Length;i++){
            var delta=entry[i].Basis*guard[i].Basis.Inverse();
            var q=delta.GetRotationQuaternion().Slerp(Quaternion.Identity,weight);
            nodes[i].Basis=new Basis(q)*nodes[i].Basis;
            nodes[i].Position+=(entry[i].Origin-guard[i].Origin)*(1-weight);
        }
    }
    public void BlendRelease(Transform3D[] release,float weight)
    {
        for(int i=0;i<nodes.Length;i++)nodes[i].Transform=release[i].InterpolateWith(nodes[i].Transform,weight);
    }
}
