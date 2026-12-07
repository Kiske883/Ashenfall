using System.Linq;
using Ashenfall.Characters;
using Ashenfall.Domain;
namespace Ashenfall.Validation;

/// <summary>Development-only timing fixture and facade for the shared approved animation.</summary>
public static class SwordJointPreviewAnimation
{
    public static readonly AttackTiming Timing=PhysicalSessionFixture.Create().Physical!.Weapons.Single(w=>w.ItemDefinitionId==PhysicalSessionFixture.Sword).Timing;
    public static float Duration=>DwarfApprovedSwordAnimation.Duration;
    public static float Impact=>DwarfApprovedSwordAnimation.Impact;
    public static float[] Times=>DwarfApprovedSwordAnimation.Times;
    public static SwordJointKey Sample(float seconds)=>DwarfApprovedSwordAnimation.Sample(seconds);
}
