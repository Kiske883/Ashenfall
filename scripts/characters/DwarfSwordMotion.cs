using Godot;
namespace Ashenfall.Characters;

/// <summary>Raised sword guard, accepted locomotion, and a simple sagittal descending cut.
/// Coordinates fit the dwarf rig. The caller supplies authoritative timing; this code never emits hits.</summary>
public readonly record struct DwarfSwordPose(Vector3 RightGrip,Vector3 Blade,Vector3 LeftGrip,float ShieldYaw,Vector3 Torso)
{
    public Quaternion WeaponOrientation {get;init;} = Quaternion.Identity;
    public Vector3 RightPole {get;init;} = new(.25f,-1,.15f);
    public Vector3 BodyShift {get;init;}
    public static DwarfSwordPose Blend(DwarfSwordPose a,DwarfSwordPose b,float weight)=>new(
        a.RightGrip.Lerp(b.RightGrip,weight),a.WeaponOrientation.Slerp(b.WeaponOrientation,weight)*Vector3.Up,
        a.LeftGrip.Lerp(b.LeftGrip,weight),Mathf.Lerp(a.ShieldYaw,b.ShieldYaw,weight),a.Torso.Lerp(b.Torso,weight)) { WeaponOrientation=a.WeaponOrientation.Slerp(b.WeaponOrientation,weight), RightPole=a.RightPole.Lerp(b.RightPole,weight).Normalized(), BodyShift=a.BodyShift.Lerp(b.BodyShift,weight) };
}
public static class DwarfSwordMotion
{
    static readonly DwarfSwordPose Guard=new(new(.37f,.87f,-.27f),new Vector3(.08f,-.78f,-.62f).Normalized(),new(-.40f,.91f,-.23f),.15f,Vector3.Zero);
    static readonly DwarfSwordPose Coil=new(new(.43f,1.10f,-.04f),new Vector3(.14f,.95f,.27f).Normalized(),new(-.42f,.92f,-.18f),.32f,new(-.035f,-.16f,0));
    static readonly DwarfSwordPose Strike=new(new(.22f,.98f,-.48f),new Vector3(-.12f,-.16f,-.98f).Normalized(),new(-.44f,.90f,-.14f),.4f,new(.07f,.07f,-.025f));
    static readonly DwarfSwordPose Follow=new(new(.02f,.80f,-.43f),new Vector3(-.5f,-.75f,-.43f).Normalized(),new(-.44f,.88f,-.15f),.35f,new(.087f,.14f,-.02f));
    public static float Smooth(float value){value=Mathf.Clamp(value,0,1);return value*value*(3-2*value);}
    static DwarfSwordPose ShieldMotion(float elapsed,float impact,float cycle,bool attacking,float walking,float gait,bool shield)
    {
        float step=Mathf.Sin(gait);var walk=Guard with{RightGrip=new(.39f,.82f,-.23f+.025f*step),
            LeftGrip=new(-.44f,.80f,.02f-.055f*step),ShieldYaw=Mathf.Pi/2,Torso=new(0,.025f*step,0)};
        var rest=DwarfSwordPose.Blend(Guard,walk,Smooth(walking));
        if(!shield)rest=rest with{LeftGrip=new(-.38f,.76f,.015f-.05f*step*walking),ShieldYaw=0};
        if(!attacking)return rest;
        impact=Mathf.Clamp(impact,.001f,cycle-.001f);float preparation=impact*.76f;
        if(elapsed<preparation)return DwarfSwordPose.Blend(rest,Coil,Smooth(elapsed/preparation));
        if(elapsed<impact){float t=(elapsed-preparation)/(impact-preparation);return DwarfSwordPose.Blend(Coil,Strike,t*t);}
        float followEnd=impact+(cycle-impact)*.24f;
        if(elapsed<followEnd)return DwarfSwordPose.Blend(Strike,Follow,Smooth((elapsed-impact)/(followEnd-impact)));
        return DwarfSwordPose.Blend(Follow,rest,Smooth((elapsed-followEnd)/(cycle-followEnd)));
    }
    // Retain only the accepted resting grip and walking bind; the rejected attack is not sampled.
    static readonly AnimationLibrary Retarget=GD.Load<AnimationLibrary>("res://resources/animations/DwarfGuardianSwordRetarget.tres");
    static readonly Basis FingerMount=new(new Quaternion(Vector3.Up,new Vector3(.92f,1.05f,0).Normalized()));
    // Index the cylindrical sword handle relative to the accepted natural fist, not the old axe blade plane.
    // Only longitudinal mounting changes: handle axis, center and finger contact are preserved.
    public static readonly Basis SwordMount=CalibratedMount();
    static Basis CalibratedMount(){var q=Retarget.GetAnimation("Guard").ValueTrackInterpolate(1,0).AsQuaternion().Normalized();return FingerMount*new Basis(q.Inverse()*EdgeForward(q*Vector3.Up));}
    public static float ReferenceTime(float elapsed,float impact,float cycle) {
        impact=Mathf.Clamp(impact,.001f,Mathf.Max(.002f,cycle)-.001f);
        elapsed=Mathf.Clamp(elapsed,0,cycle);
        return elapsed<=impact?.72f*elapsed/impact:.72f+.88f*(elapsed-impact)/(cycle-impact);
    }
    public static DwarfSwordPose Sample(float elapsed,float impact,float cycle,bool attacking,float walking,float gait,bool shield,float? swordGait=null)
    {
        // Accepted left-arm and shield choreography remains byte-for-byte in ShieldMotion.
        var left=ShieldMotion(elapsed,impact,cycle,attacking,walking,gait,shield);
        var clip=Retarget.GetAnimation("Guard");
        var original=clip.ValueTrackInterpolate(1,0).AsQuaternion().Normalized();
        var blade=original*Vector3.Up;
        var rotation=EdgeForward(blade);
        var pose=left with {RightGrip=clip.ValueTrackInterpolate(0,0).AsVector3(),
            Blade=blade,WeaponOrientation=rotation,RightPole=clip.ValueTrackInterpolate(2,0).AsVector3().Normalized(),
            Torso=Vector3.Zero,BodyShift=Vector3.Zero};
        if(attacking)return VerticalCut(pose,elapsed,impact,cycle);
        if(!attacking){
            // Actual walk-clip phase drives the sword arm; the frozen shield retains its previous phase/targets.
            float phase=swordGait??gait,step=Mathf.Sin(phase),rise=Mathf.Sin(2*phase),weight=Smooth(walking);
            var sway=Basis.FromEuler(new Vector3(.055f*step,.035f*rise,.04f*step)*weight).GetRotationQuaternion();
            // Preserve the accepted blade oscillation exactly; correct roll in every resting/walking pose.
            blade=(original*sway)*Vector3.Up;rotation=EdgeForward(blade);
            pose=pose with {RightGrip=pose.RightGrip+new Vector3(.012f*step,-.025f+.012f*rise,.035f*step)*weight,
                WeaponOrientation=rotation,Blade=rotation*Vector3.Up,
                RightPole=new Quaternion(Vector3.Forward,.05f*step*weight)*pose.RightPole,
                Torso=new(0,.025f*Mathf.Sin(gait)*weight,0)};
        }
        return pose;
    }
    // Blade lies in the forward/up plane, broad faces outward. This rotates the entire hand/grip,
    // not the sword child alone. The X edge follows the continuous descending tangent beyond horizontal.
    public static Quaternion EdgeForward(Vector3 blade)
    {
        blade=blade.Normalized();var edge=blade.Cross(Vector3.Right).Normalized();
        return new Basis(edge,blade,edge.Cross(blade).Normalized()).GetRotationQuaternion().Normalized();
    }
    static float Hermite(float a,float b,float startVelocity,float endVelocity,float seconds,float duration)
    {
        float t=Mathf.Clamp(seconds/duration,0,1),t2=t*t,t3=t2*t;
        return (2*t3-3*t2+1)*a+(t3-2*t2+t)*duration*startVelocity+(-2*t3+3*t2)*b+(t3-t2)*duration*endVelocity;
    }
    static DwarfSwordPose VerticalCut(DwarfSwordPose guard,float elapsed,float impact,float cycle)
    {
        impact=Mathf.Clamp(impact,.001f,cycle-.001f);elapsed=Mathf.Clamp(elapsed,0,cycle);
        float windup=.70f*impact,cut=impact-windup,follow=.28f*(cycle-impact);
        var raised=guard with {RightGrip=new(guard.RightGrip.X,1.20f,-.32f),RightPole=new Vector3(.70f,.12f,.45f).Normalized(),Torso=new(.025f,0,0)};
        var hit=guard with {RightGrip=new(guard.RightGrip.X,1.00f,-.32f),RightPole=new Vector3(.65f,-.45f,.25f).Normalized(),Torso=new(-.075f,0,0),BodyShift=new(0,-.015f,0)};
        var end=hit with {RightGrip=new(guard.RightGrip.X,.88f,-.20f),RightPole=new Vector3(.45f,-.75f,.25f).Normalized(),Torso=new(-.10f,0,0)};
        DwarfSwordPose Oriented(DwarfSwordPose p,float degrees){var b=new Vector3(0,Mathf.Cos(Mathf.DegToRad(degrees)),-Mathf.Sin(Mathf.DegToRad(degrees)));return p with {Blade=b,WeaponOrientation=EdgeForward(b)};}
        raised=Oriented(raised,10);hit=Oriented(hit,100);end=Oriented(end,140);
        // One continuous physical-time velocity through the actual impact. No animation event applies damage.
        float angular=Mathf.Min(1.4f*90/cut,2.4f*40/follow);
        float vy=-Mathf.Min(1.4f*.20f/cut,2.4f*.12f/follow),vz=0;
        DwarfSwordPose result;
        if(elapsed<windup)result=DwarfSwordPose.Blend(guard,raised,Smooth(elapsed/windup));
        else if(elapsed<impact){float t=elapsed-windup;result=DwarfSwordPose.Blend(raised,hit,Smooth(t/cut));
            result=result with {RightGrip=new(guard.RightGrip.X,Hermite(1.20f,1,0,vy,t,cut),Hermite(-.32f,-.32f,0,vz,t,cut))};result=Oriented(result,Hermite(10,100,0,angular,t,cut));}
        else if(elapsed<impact+follow){float t=elapsed-impact;result=DwarfSwordPose.Blend(hit,end,Smooth(t/follow));
            result=result with {RightGrip=new(guard.RightGrip.X,Hermite(1,.88f,vy,0,t,follow),Hermite(-.32f,-.20f,vz,0,t,follow))};result=Oriented(result,Hermite(100,140,angular,0,t,follow));}
        else result=DwarfSwordPose.Blend(end,guard,Smooth((elapsed-impact-follow)/(cycle-impact-follow)));
        // Choose the elbow plane that best follows the palm, rather than folding the wrist to hold a roll.
        var hand=HandBasis(result);var wrist=result.RightGrip-hand*new Vector3(0,0,-.075f);
        var shoulder=new Vector3(0,.83f,0)+result.BodyShift+Basis.FromEuler(result.Torso)*new Vector3(.32f,.245f,.015f);
        var delta=wrist-shoulder;var axis=delta.Normalized();var palm=hand*Vector3.Forward;
        var transverse=palm-axis*axis.Dot(palm);var originalPole=(guard.RightPole-axis*axis.Dot(guard.RightPole)).Normalized();
        var pole=originalPole;
        if(transverse.LengthSquared()>.00001f){
            // Of the valid two-bone elbow positions, stay nearest the accepted elbow plane while
            // keeping palm/forearm bend within 60 degrees (or use the best reachable position).
            var best=-transverse.Normalized();float distance=Mathf.Min(delta.Length(),.59998f);
            float radius=Mathf.Sqrt(Mathf.Max(.000001f,.09f-distance*distance/4));
            float limit=(Mathf.Cos(Mathf.DegToRad(60))-distance/.6f*axis.Dot(palm))/(radius/.3f*transverse.Length());
            float allowed=Mathf.Acos(Mathf.Clamp(limit,-1,1)),angle=originalPole.AngleTo(best);
            if(angle>allowed&&angle>.0001f)pole=originalPole.Slerp(best,1-allowed/angle).Normalized();
        }
        // The accepted shield choreography is independently owned and remains unchanged.
        return result with {RightPole=pole,LeftGrip=guard.LeftGrip,ShieldYaw=guard.ShieldYaw};
    }
    public static Basis HandBasis(DwarfSwordPose pose)=>new Basis(pose.WeaponOrientation)*SwordMount.Inverse();
    public static Basis GripBasis(Vector3 blade)=>new(new Quaternion(new Vector3(.92f,1.05f,0).Normalized(),blade.Normalized()));
}
