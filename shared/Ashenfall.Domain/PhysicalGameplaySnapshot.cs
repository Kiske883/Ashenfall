namespace Ashenfall.Domain;

public sealed record PhysicalGameplayStatistics(int Level,int MaxHealth,int FixedDamage,int MinDamage,int MaxDamage,
    decimal CriticalChancePercent,decimal CriticalDamageBonusPercent,int Armor);
public sealed record PhysicalGameplaySnapshot(int SchemaVersion,int RulesetVersion,Guid CharacterId,long CharacterRevision,
    Guid ClassDefinitionId,Guid CatalogReleaseId,string CatalogVersion,string CatalogHash,string CatalogHashFormat,
    PhysicalGameplayStatistics EffectiveStats,OffensiveProfile Offense,DefensiveProfile Defense)
{
    public static PhysicalGameplaySnapshot FromSession(SessionBootstrap b)
    {
        GameSession.Validate(b,b.Character.Id);
        var profile=SessionPhysicalCombat.Create(b);
        if(b.ContractVersion!=2 || profile.Offense is null || profile.Defense is null) throw new ArgumentException("Physical session required.");
        var s=b.EffectiveStats;var c=b.Combat;
        return new(3,2,b.Character.Id,b.Character.Revision,b.Character.HistoricalClassId,b.Catalog.ReleaseId,b.Catalog.Version,b.Catalog.Hash,b.Catalog.HashFormat,
            new(s.Level,s.MaxHealth,s.Damage,c.MinDamage,c.MaxDamage,c.CriticalChancePercent,c.CriticalDamageBonusPercent,s.Armor),profile.Offense,profile.Defense);
    }
    public void Validate(Guid expected)
    {
        if(SchemaVersion!=3 || RulesetVersion!=2 || CharacterId==Guid.Empty || CharacterId!=expected || CharacterRevision<1 ||
            ClassDefinitionId==Guid.Empty || CatalogReleaseId==Guid.Empty || string.IsNullOrWhiteSpace(CatalogVersion) || CatalogVersion.Length>64 ||
            CatalogVersion.Any(char.IsControl) || CatalogHashFormat!=SessionPhysicalCombat.HashFormat || CatalogHash is not {Length:64} ||
            !CatalogHash.All(c=>c is >= 'a' and <= 'f' or >= '0' and <= '9')) throw new ArgumentException("Invalid snapshot identity/version.");
        Offense.Validate();Defense.Validate();
        var s=EffectiveStats;
        if(s.Level is <1 or >1000 || s.MaxHealth is <1 or >10000 || s.FixedDamage is <0 or >1000 || s.Armor!=Defense.Armor ||
            s.MinDamage!=Offense.Minimum || s.MaxDamage!=Offense.Maximum || s.CriticalChancePercent!=Offense.CriticalChancePercent ||
            s.CriticalDamageBonusPercent!=Offense.CriticalDamageBonusPercent) throw new ArgumentException("Snapshot profile mismatch.");
    }
}
