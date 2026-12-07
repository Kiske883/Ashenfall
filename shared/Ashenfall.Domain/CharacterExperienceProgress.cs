namespace Ashenfall.Domain;

/// <summary>Projects authoritative catalog thresholds without inventing XP costs in presentation code.</summary>
public sealed record CharacterExperienceProgress(int Level,long Total,long Earned,long Required,long Remaining,bool Maximum)
{
    public double Percent=>Maximum?100:100d*Earned/Required;
    public static CharacterExperienceProgress Calculate(long total,IReadOnlyList<SessionLevel> levels)
    {
        if(total<0||levels.Count==0)throw new ArgumentException("Invalid character progression.");
        var sorted=levels.OrderBy(x=>x.Level).ToArray();
        if(sorted[0].Level!=1||sorted[0].RequiredTotalXp!=0||sorted.Where((x,i)=>i>0&&(x.Level!=sorted[i-1].Level+1||x.RequiredTotalXp<=sorted[i-1].RequiredTotalXp)).Any())
            throw new ArgumentException("Invalid character thresholds.");
        var current=sorted.Last(x=>x.RequiredTotalXp<=total);var next=sorted.FirstOrDefault(x=>x.Level==current.Level+1);
        return next is null?new(current.Level,total,0,0,0,true):new(current.Level,total,total-current.RequiredTotalXp,next.RequiredTotalXp-current.RequiredTotalXp,next.RequiredTotalXp-total,false);
    }
}
