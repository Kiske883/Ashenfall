using Ashenfall.Combat;

namespace Ashenfall.Domain;

public sealed record AttackTiming(int CycleMs, int ImpactMs)
{
    public int RecoveryMs => CycleMs - ImpactMs;
    public void Validate()
    {
        // Approved 1.7s clip supports playback rates 0.1..10. Keep a real recovery phase.
        if (CycleMs is < 170 or > 17000 || ImpactMs is <94 or >9400 || RecoveryMs is <76 or >7600)
            throw new ArgumentException("Unsupported attack timing.");
    }
}
public sealed record PhysicalRules(int RulesetVersion, decimal MitigationK)
{
    public void Validate()
    {
        if (RulesetVersion != 2 || MitigationK is < 1 or > 1000000 || decimal.Round(MitigationK,4)!=MitigationK)
            throw new ArgumentException("Unsupported physical rules.");
    }
}
public sealed record WeaponTiming(Guid ItemDefinitionId, AttackTiming Timing);
public sealed record EnemyCombatDefinition(Guid DefinitionId,string Code,int Damage,int Armor);
public sealed record SessionPhysicalConfiguration(PhysicalRules Rules,AttackTiming UnarmedTiming,
    IReadOnlyList<WeaponTiming> Weapons,IReadOnlyList<EnemyCombatDefinition> Enemies);
public sealed record OffensiveProfile(int Minimum,int Maximum,decimal CriticalChancePercent,
    decimal CriticalDamageBonusPercent,AttackTiming Timing,int RulesetVersion)
{
    public void Validate()
    {
        Timing.Validate();
        if(RulesetVersion!=2 || Minimum<0 || Maximum<Minimum || Maximum==int.MaxValue ||
            CriticalChancePercent is <0 or >100 || CriticalDamageBonusPercent<0 ||
            Maximum*(1m+CriticalDamageBonusPercent/100m)>int.MaxValue)
            throw new ArgumentException("Invalid offensive profile.");
    }
}
public sealed record DefensiveProfile(int Armor,PhysicalRules Rules)
{
    public void Validate() { Rules.Validate();if(Armor<0) throw new ArgumentException("Invalid physical armor."); }
}
public readonly record struct PhysicalHit(int NormalDamage,bool Critical,int FinalDamage)
{
    public decimal BeforeMitigation { get; init; }
}
public static class PhysicalCombat
{
    public static PhysicalHit Resolve(OffensiveProfile offense,DefensiveProfile defense,ICombatRandom random)
    {
        offense.Validate();defense.Validate();ArgumentNullException.ThrowIfNull(random);
        if(offense.RulesetVersion!=defense.Rules.RulesetVersion) throw new ArgumentException("Combat ruleset mismatch.");
        int roll=random.NextIntInclusive(offense.Minimum,offense.Maximum);double unit=random.NextUnit();
        if(roll<offense.Minimum || roll>offense.Maximum || !double.IsFinite(unit) || unit<0 || unit>=1)
            throw new InvalidOperationException("Invalid combat random source.");
        bool critical=unit<(double)(offense.CriticalChancePercent/100m);
        decimal incoming=roll*(critical?1m+offense.CriticalDamageBonusPercent/100m:1m);
        decimal mitigated=incoming*defense.Rules.MitigationK/(defense.Rules.MitigationK+defense.Armor);
        int damage=checked((int)Math.Round(mitigated,0,MidpointRounding.AwayFromZero));
        return new(roll,critical,incoming>0?Math.Max(1,damage):0) { BeforeMitigation=incoming };
    }
}

/// <summary>Monotonic simulation time; cancellation releases movement, never the committed cadence.</summary>
public sealed class AttackCadence
{
    private double _time,_deadline;
    public double Remaining=>Math.Max(0,_deadline-_time);
    public bool Ready=>Remaining<=0.0000001;
    public void Advance(double delta)
    {
        if(!double.IsFinite(delta) || delta<0) throw new ArgumentOutOfRangeException(nameof(delta));
        if(!double.IsFinite(_time+delta)) throw new ArgumentOutOfRangeException(nameof(delta));
        _time+=delta;
    }
    public bool Commit(AttackTiming timing)
    {
        timing.Validate();if(!Ready) return false;_deadline=_time+timing.CycleMs/1000d;return true;
    }
}

public sealed record SessionCombatView(SessionBootstrap State,OffensiveProfile? Offense,DefensiveProfile? Defense);
public static class SessionPhysicalCombat
{
    public const string HashFormat="ASHENFALL-CATALOG-CONTENT-V3";
    public static void Validate(SessionBootstrap b)
    {
        var p=b.Physical??throw new ArgumentException("Physical inputs missing.");
        p.Rules.Validate();p.UnarmedTiming.Validate();
        if(p.Weapons.Select(x=>x.ItemDefinitionId).Distinct().Count()!=p.Weapons.Count ||
            p.Enemies.Count==0 || p.Enemies.Select(x=>x.DefinitionId).Distinct().Count()!=p.Enemies.Count ||
            p.Enemies.Select(x=>x.Code).Distinct().Count()!=p.Enemies.Count)
            throw new ArgumentException("Ambiguous combat definitions.");
        foreach(var w in p.Weapons) {
            w.Timing.Validate();
            if(!b.Definitions.Any(d=>d.Id==w.ItemDefinitionId && d.Category=="weapon")) throw new ArgumentException("Unknown weapon timing.");
        }
        if(b.Definitions.Where(d=>d.Category=="weapon").Any(d=>!p.Weapons.Any(w=>w.ItemDefinitionId==d.Id)))
            throw new ArgumentException("Missing weapon timing.");
        if(p.Enemies.Any(e=>e.DefinitionId==Guid.Empty || string.IsNullOrWhiteSpace(e.Code) || e.Damage<0 || e.Damage==int.MaxValue || e.Armor<0))
            throw new ArgumentException("Invalid enemy combat definition.");
    }
    public static SessionCombatView Create(SessionBootstrap b)
    {
        if(b.Physical is not {} p) return new(b,null,null);
        var main=b.Equipment.SingleOrDefault(e=>e.Slot=="main_hand");
        var definition=main is null?null:b.Definitions.Single(d=>d.Id==b.Items.Single(i=>i.OwnedItemId==main.OwnedItemId).EffectiveDefinitionId);
        var timing=definition?.Category=="weapon"?p.Weapons.Single(w=>w.ItemDefinitionId==definition.Id).Timing:p.UnarmedTiming;
        if(main is not null && b.Advanced?.Instances.SingleOrDefault(i=>i.OwnedItemId==main.OwnedItemId)?.Generated?.WeaponTiming is {} originalTiming)timing=originalTiming;
        var c=b.Combat;var offense=new OffensiveProfile(c.MinDamage,c.MaxDamage,c.CriticalChancePercent,c.CriticalDamageBonusPercent,timing,2);
        var defense=new DefensiveProfile(b.EffectiveStats.Armor,p.Rules);
        offense.Validate();defense.Validate();return new(b,offense,defense);
    }
}
