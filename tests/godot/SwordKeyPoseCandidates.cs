using Godot;
using Ashenfall.Characters;
using System.Linq;
namespace Ashenfall.Validation;

// Development authoring data only. Degrees relative to the accepted guard joint frames.
// Negative elbow delta extends the sculpted/bent arm. Wrist changes are small joint-local deltas.
public sealed record SwordPoseSet(string Name,string Description,SwordJointKey[] Poses);
public static class SwordKeyPoseCandidates
{
    public static readonly string[] Names={"A - Guard","B - Wind-up","C - Impact","D - Follow-through","E - Recovery"};
    static SwordJointKey K(float pitch,float yaw,float opening,float elbow,float roll,float wrist,float lean,float turn)
        =>new(new(pitch,yaw,opening),elbow,roll,wrist,new(lean,turn,0));
    public static readonly SwordPoseSet[] Sets={
        new("1 - Compact","Moderate reach, compact preparation, restrained torso turn",new[]{
            K(0,0,0,0,0,0,0,0),K(28,0,2,4,0,0,1,-2),K(20,0,2,-55,0,-4,-3,0),K(22,0,2,-82,0,-3,-5,14),K(15,0,1,-25,0,-2,-1,4)}),
        new("2 - Forward reach","More shoulder reach and elbow extension; minimal forearm roll",new[]{
            K(0,0,0,0,0,0,0,0),K(40,0,4,-8,0,0,1,0),K(36,0,3,-70,0,-2,-4,0),K(35,0,3,-88,0,-10,-7,14),K(24,0,2,-35,0,-3,-2,4)}),
        new("3 - Open / steady wrist","Open shoulder, unchanged wrist; modest forearm pronation",DwarfApprovedSwordAnimation.ApprovedKeys.ToArray())
    };
}
