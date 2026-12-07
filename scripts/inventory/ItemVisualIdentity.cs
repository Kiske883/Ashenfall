#nullable enable
using System.Linq;
using Ashenfall.Domain;
namespace Ashenfall.Inventory;

/// <summary>Presentation only. Neither rarity quality nor gem eligibility is determined by these colors.</summary>
public static class ItemVisualIdentity
{
    public static string Rarity(string rarity)=>rarity switch {
        "magic" or "rare"=>"3399FF", "extraordinary" or "epic"=>"C05CFF",
        "legendary"=>"FFBC38", _=>"E5E7EB" };
    public static string? GemFamily(GeneratedItem? item)
    {
        if(item is not {Kind:"gem"})return null;
        // Authored tags are authoritative; legacy gems can use an unambiguous supported primary modifier.
        if(item.GemTag is "strength" or "vitality" or "critical_chance")return item.GemTag;
        var stats=item.BaseStats.Where(v=>v.Amount!=0).Select(v=>v.Stat).Distinct().ToArray();
        return stats.Length==1&&stats[0] is "strength" or "vitality" or "critical_chance"?stats[0]:null;
    }
    public static string GemColor(string? family)=>family switch {
        "strength"=>"FF4141", "vitality"=>"398CFF", "critical_chance"=>"2CDB70",
        // Reserved presentation conventions; these do not introduce new supported families.
        "resistance"=>"FFFFFF", "intelligence"=>"B56CFF", "dexterity"=>"FFE14A", _=>"E5E7EB" };
}
