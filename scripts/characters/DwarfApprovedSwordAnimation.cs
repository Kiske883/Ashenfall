using System;
using System.Linq;
using Godot;
using System.Collections.Generic;
namespace Ashenfall.Characters;

/// <summary>Owner-approved 09D.4.12 joint curve shared by runtime and offline authoring.
/// No hand, weapon or tip targets and no combat events.</summary>
public readonly record struct SwordJointKey(Vector3 Shoulder,float Elbow,float ForearmRoll,float Wrist,Vector3 Torso);
public static class DwarfApprovedSwordAnimation
{
    // Approved 09D.4.12 presentation reference. Runtime timing always comes from the captured attack.
    public const float Duration=1.4f, Impact=.774f;
    public static readonly float[] Times={0,Impact*.70f,Impact,Impact+(Duration-Impact)*.32f,Impact+(Duration-Impact)*.73f,Duration};
    public static readonly IReadOnlyList<SwordJointKey> ApprovedKeys=Array.AsReadOnly(new[]{
        new SwordJointKey(new(0,0,0),0,0,0,new(0,0,0)),
        new SwordJointKey(new(58,-4,6),12,6,0,new(3,-6,0)),
        new SwordJointKey(new(24,-4,8),-60,8,0,new(-4,2,0)),
        new SwordJointKey(new(22,-4,6),-84,8,0,new(-8,18,0)),
        new SwordJointKey(new(16,-2,3),-28,2,0,new(-2,4,0))});
    static readonly SwordJointKey[] Keys=ApprovedKeys.Append(ApprovedKeys[0]).ToArray();
    static float[] Channels(SwordJointKey k)=>new[]{k.Shoulder.X,k.Shoulder.Y,k.Shoulder.Z,k.Elbow,k.ForearmRoll,k.Wrist,k.Torso.X,k.Torso.Y,k.Torso.Z};
    static readonly float[][] Values=Keys.Select(Channels).ToArray();
    static float Slope(int i,int channel)
    {
        // All joints settle together at the raised preparation key before the accelerating cut.
        if(i==0||i==1||i==Times.Length-1)return 0;
        float left=Times[i]-Times[i-1],right=Times[i+1]-Times[i];
        float a=(Values[i][channel]-Values[i-1][channel])/left,b=(Values[i+1][channel]-Values[i][channel])/right;
        if(a*b<=0)return 0;
        float w1=2*right+left,w2=right+2*left;return (w1+w2)/(w1/a+w2/b);
    }
    public static float ReferenceSeconds(float elapsed,float impact,float cycle)
    {
        if(!float.IsFinite(impact)||!float.IsFinite(cycle)||impact<=0||cycle<=impact)
            throw new ArgumentOutOfRangeException(nameof(impact),"Invalid captured sword timing.");
        elapsed=Mathf.Clamp(elapsed,0,cycle);
        if(impact==Impact&&cycle==Duration)return elapsed;
        return elapsed<=impact?Impact*(elapsed/impact):Impact+(Duration-Impact)*((elapsed-impact)/(cycle-impact));
    }
    public static SwordJointKey Sample(float elapsed,float impact,float cycle)=>Sample(ReferenceSeconds(elapsed,impact,cycle));
    public static SwordJointKey Sample(float seconds)
    {
        seconds=Mathf.Clamp(seconds,0,Duration);int segment=0;while(segment<Times.Length-2&&seconds>Times[segment+1])segment++;
        float length=Times[segment+1]-Times[segment],t=(seconds-Times[segment])/length,t2=t*t,t3=t2*t;
        var values=new float[9];for(int c=0;c<values.Length;c++)values[c]=(2*t3-3*t2+1)*Values[segment][c]+(t3-2*t2+t)*length*Slope(segment,c)+(-2*t3+3*t2)*Values[segment+1][c]+(t3-t2)*length*Slope(segment+1,c);
        return new(new(values[0],values[1],values[2]),values[3],values[4],0,new(values[6],values[7],values[8]));
    }
}
