using Godot;
using Ashenfall.Domain;

namespace Ashenfall.Combat;

/// <summary>Validates and resolves one impact per logical player attack sequence.</summary>
public partial class MeleeDamageController : Node
{
    [Signal] public delegate void DamageAppliedEventHandler(Node3D target, int amount, int sequence);
    [Export] public PlayerMeleeController Melee { get; set; }
    [Export(PropertyHint.Range, "0,1000,1")] public int Damage { get; set; } = 25;
    // Explicit local experiment only. Published catalog fixed damage remains authoritative by default.
    [Export] public bool DevelopmentVariableDamage { get; set; }
    public bool UseFixedDamageOnly { get; set; }
    private CombatDamageProfile? _authoritativeProfile;
    private CombatDamageProfile? _attackProfile;
    private int _attackDamage,_capturedSequence;
    private readonly ICombatRandom _authoritativeRandom = new SystemCombatRandom();

    public void ConfigureAuthoritativeDamage(int minimum, int maximum, double chancePercent, double bonusPercent)
    {
        if(IsInsideTree()) throw new System.InvalidOperationException("Initial combat configuration must precede encounter initialization.");
        UpdateAuthoritativeDamage(minimum,maximum,chancePercent,bonusPercent);
    }
    public void UpdateAuthoritativeDamage(int minimum,int maximum,double chancePercent,double bonusPercent)
    {
        if (minimum < 0 || maximum < minimum || maximum == int.MaxValue || !double.IsFinite(chancePercent) ||
            chancePercent < 0 || chancePercent > 100 || !double.IsFinite(bonusPercent) || bonusPercent < 0 ||
            maximum * (1 + bonusPercent / 100) > int.MaxValue)
            throw new System.InvalidOperationException("Invalid or late authoritative combat configuration.");
        _authoritativeProfile = new CombatDamageProfile(minimum, maximum, chancePercent / 100, 1 + bonusPercent / 100);
    }
    [Export] public int DevelopmentMinimumDamage { get; set; } = 20;
    [Export] public int DevelopmentMaximumDamage { get; set; } = 30;
    [Export] public float DevelopmentCriticalChance { get; set; } = 0.10f;
    [Export] public float DevelopmentCriticalMultiplier { get; set; } = 1.5f;
    public bool DiagnosticsEnabled { get; set; }
    public string DiagnosticWeapon { get; set; } = "unarmed";
    private string _attackWeapon = "unarmed";
    public sealed record ImpactDiagnostic(int Sequence, string Weapon, int Minimum, int Maximum,
        int Roll, bool Critical, decimal BeforeMitigation, int Armor, int CalculatedDamage,
        int HpLost, int? FloatingValue);
    public ImpactDiagnostic LastDiagnostic { get; private set; }
    public void RecordFloatingValue(int sequence, int value)
    {
        if (!DiagnosticsEnabled || LastDiagnostic is not { } d || d.Sequence != sequence) return;
        LastDiagnostic = d with { FloatingValue = value };
        GD.Print("COMBAT_DIAGNOSTIC " + System.Text.Json.JsonSerializer.Serialize(LastDiagnostic));
    }
    public bool LastImpactCritical { get; private set; }
    public int LastResolvedSequence { get; private set; }
    public int SuccessfulHits { get; private set; }

    public override void _Ready()
    {
        if (Melee == null)
        {
            GD.PushError("Melee damage requires a logical melee controller.");
            return;
        }
        Melee.AttackImpact += OnAttackImpact;
        Melee.AttackStarted += CaptureAttack;
    }

    public override void _ExitTree()
    {
        if (GodotObject.IsInstanceValid(Melee)) { Melee.AttackImpact -= OnAttackImpact;Melee.AttackStarted -= CaptureAttack; }
    }
    private void CaptureAttack(Node3D target,int sequence)
    {
        _capturedSequence=sequence;_attackDamage=Damage;_attackProfile=_authoritativeProfile;_attackWeapon=DiagnosticWeapon;
        if(_attackProfile is null && !UseFixedDamageOnly && OS.IsDebugBuild() && (DevelopmentVariableDamage ||
            System.Environment.GetEnvironmentVariable("ASHENFALL_DEV_VARIABLE_DAMAGE")=="1"))
            _attackProfile=new CombatDamageProfile(DevelopmentMinimumDamage,DevelopmentMaximumDamage,DevelopmentCriticalChance,DevelopmentCriticalMultiplier);
    }

    private void OnAttackImpact(MeleeTarget target, int sequence) => TryApplyImpact(target, sequence);

    /// <summary>A future authority can call this only for the controller's current impact sequence.</summary>
    public bool TryApplyImpact(MeleeTarget target, int sequence)
    {
        if (Melee == null || sequence <= 0 || sequence != Melee.ImpactSequence ||
            sequence == LastResolvedSequence || sequence!=_capturedSequence || Melee.State != PlayerMeleeController.MeleeState.Attack ||
            target != Melee.CommittedTarget) return false;

        // Consume the sequence before validation: a missed/invalid strike cannot hit later.
        LastResolvedSequence = sequence;
        LastImpactCritical = false;
        if (!Melee.CanHit(target) || target.Health == null) return false;
        int amount = _attackDamage;
        int roll=amount, armor=0;decimal incoming=amount;
        if(Melee.CommittedOffense is {} physical)
        {
            var defense=target.Health.PhysicalDefense??throw new System.InvalidOperationException("Physical target defense missing.");
            var hit=PhysicalCombat.Resolve(physical,defense,_authoritativeRandom);amount=hit.FinalDamage;LastImpactCritical=hit.Critical;
            roll=hit.NormalDamage;incoming=hit.BeforeMitigation;armor=defense.Armor;
        }
        else if (_attackProfile is { } authoritative)
        {
            var result = CombatDamageCalculator.Calculate(authoritative, _authoritativeRandom);
            amount = result.FinalDamage;roll=result.RolledDamage;incoming=amount;
            LastImpactCritical = result.Critical;
        }
        int before = target.Health.CurrentHealth;
        if (amount <= 0 || !target.Health.ApplyDamage(amount)) return false;
        int applied = before - target.Health.CurrentHealth;
        SuccessfulHits++;
        if (DiagnosticsEnabled)
            LastDiagnostic=new(sequence,_attackWeapon,Melee.CommittedOffense?.Minimum ?? _attackProfile?.Minimum ?? _attackDamage,
                Melee.CommittedOffense?.Maximum ?? _attackProfile?.Maximum ?? _attackDamage,
                roll,LastImpactCritical,incoming,armor,amount,applied,null);
        EmitSignal(SignalName.DamageApplied, target.Actor, applied, sequence);
        return true;
    }
}
