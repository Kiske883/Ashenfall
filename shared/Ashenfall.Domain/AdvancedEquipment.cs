using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ashenfall.Combat;
namespace Ashenfall.Domain;

public sealed record IntRange(int Minimum,int Maximum)
{
    public void Validate(int low,int high){if(Minimum<low||Maximum<Minimum||Maximum>high)throw new ArgumentException("Invalid integer range.");}
    public int Roll(ICombatRandom rng){var n=rng.NextIntInclusive(Minimum,Maximum);if(n<Minimum||n>Maximum)throw new ArgumentException("Invalid random result.");return n;}
}
public sealed record NumericValue(string Stat,string Kind,decimal Amount);
public sealed record StatRange(string Stat,string Kind,IntRange Amount);
public sealed record EnchantmentPolicy(string Id,string EffectKind,string Stat,string Kind,IntRange Amount,int Weight,string ExclusionGroup);
public sealed record RarityPolicy(string Id,int Weight,IntRange Enchantments,IntRange Sockets,IntRange MaximumLevel,IReadOnlyList<string> AllowedEnchantments,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] IntRange? BaseQualityPercent=null);
public sealed record ItemProgressionPolicy(string Version,IReadOnlyList<long> Thresholds,IReadOnlyList<NumericValue> PerLevel);
public sealed record EquipmentGenerationPolicy(int SchemaVersion,string Version,Guid DefinitionId,string DefinitionCode,string Category,
    string? EquipSlot,short? HandRequirement,bool Stackable,int MaximumStack,string Kind,string GemTag,IReadOnlyList<string> AllowedGemTags,
    int RequiredCharacterLevel,IntRange InitialLevel,ItemProgressionPolicy Progression,IReadOnlyList<StatRange> BaseStats,
    IReadOnlyList<RarityPolicy> Rarities,IReadOnlyList<EnchantmentPolicy> Enchantments,bool ReceivesExperience,AttackTiming? WeaponTiming=null);
public sealed record GeneratedEnchantment(string Id,NumericValue Value);
public sealed record GeneratedItem(int SchemaVersion,Guid GenerationId,Guid DefinitionId,string DefinitionCode,string Category,
    string? EquipSlot,short? HandRequirement,string Kind,string GemTag,IReadOnlyList<string> AllowedGemTags,string Rarity,
    int InitialLevel,int MaximumLevel,int RequiredCharacterLevel,ItemProgressionPolicy Progression,
    IReadOnlyList<NumericValue> BaseStats,IReadOnlyList<GeneratedEnchantment> Enchantments,int SocketCount,bool ReceivesExperience,
    string GenerationPolicyHash,AttackTiming? WeaponTiming=null);
public sealed record ItemInstanceState(Guid OwnedItemId,GeneratedItem? Generated,long Experience,string? CustomName,long Revision,int SchemaVersion=1);
public sealed record GemOccupancy(Guid EquipmentId,int SocketIndex,Guid GemId);
public sealed record AdvancedEquipmentState(int SchemaVersion,IReadOnlyList<ItemInstanceState> Instances,IReadOnlyList<GemOccupancy> Sockets);
public sealed record EffectContract(string Id,string Kind,int Version,bool Supported); // Non-numeric kinds are reserved, never interpreted as stats.

/// <summary>Bounded, typed schema, fixed property order and invariant decimal representation. No arbitrary property bags.</summary>
public static class AdvancedCodec
{
    sealed class DecimalConverter:JsonConverter<decimal>
    {
        public override decimal Read(ref Utf8JsonReader r,Type t,JsonSerializerOptions o)=>r.GetDecimal();
        public override void Write(Utf8JsonWriter w,decimal v,JsonSerializerOptions o)=>w.WriteRawValue(v.ToString("0.############################",CultureInfo.InvariantCulture));
    }
    public static readonly JsonSerializerOptions Options=Create();
    static JsonSerializerOptions Create(){var o=new JsonSerializerOptions(JsonSerializerDefaults.Web){UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,MaxDepth=32};o.Converters.Add(new DecimalConverter());return o;}
    public static string Write<T>(T value){var s=JsonSerializer.Serialize(value,Options);if(Encoding.UTF8.GetByteCount(s)>524288)throw new ArgumentException("Advanced payload too large.");return s;}
    public static string Hash<T>(T value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Write(value)))).ToLowerInvariant();
    public static T Read<T>(string text)
    {
        if(Encoding.UTF8.GetByteCount(text)>524288)throw new ArgumentException("Advanced payload too large.");
        using var doc=JsonDocument.Parse(text,new JsonDocumentOptions{MaxDepth=32});Required(doc.RootElement,typeof(T));
        return JsonSerializer.Deserialize<T>(text,Options)??throw new ArgumentException("Empty advanced payload.");
    }
    static void Required(JsonElement e,Type t)
    {
        if(e.ValueKind==JsonValueKind.Null)return;t=Nullable.GetUnderlyingType(t)??t;
        if(t==typeof(string)||t==typeof(Guid)||t.IsPrimitive||t==typeof(decimal))return;
        if(t.IsGenericType&&t.GetGenericTypeDefinition()==typeof(IReadOnlyList<>)){foreach(var x in e.EnumerateArray())Required(x,t.GetGenericArguments()[0]);return;}
        if(e.ValueKind!=JsonValueKind.Object||e.EnumerateObject().GroupBy(p=>p.Name).Any(g=>g.Count()!=1))throw new ArgumentException("Invalid/duplicate advanced fields.");
        foreach(var p in t.GetProperties().Where(p=>p.GetCustomAttributes(typeof(JsonIgnoreAttribute),true).Length==0))Required(e.GetProperty(JsonNamingPolicy.CamelCase.ConvertName(p.Name)),p.PropertyType);
    }
    public static T Copy<T>(T value)=>Read<T>(Write(value));
}
public static class EquipmentGeneration
{
    public static decimal Quality(int amount,int percent)=>decimal.Round(checked((decimal)amount*percent/100m),0,MidpointRounding.AwayFromZero);
    public static readonly string[] Rarities=["normal","magic","extraordinary","legendary"];
    static void Need(bool b){if(!b)throw new ArgumentException("Invalid equipment policy or instance.");}
    static bool Key(string s,int max=64)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=max&&s.All(c=>char.IsAsciiLetterOrDigit(c)||c is '_' or '-' or '.');
    public static void ValidateValue(NumericValue v)
    {Need(GameSession.SupportedStats.Contains(v.Stat)&&v.Kind is "flat" or "percent"&&v.Amount is >=-100000 and <=100000&&decimal.Round(v.Amount,4)==v.Amount);if(v.Stat is "critical_chance" or "critical_multiplier")Need(v.Kind=="flat");}
    public static void ValidateProgression(ItemProgressionPolicy p)
    {
        Need(Key(p.Version)&&p.Thresholds.Count is >=1 and <=100&&p.Thresholds[0]==0&&p.Thresholds.Zip(p.Thresholds.Skip(1)).All(x=>x.First<x.Second)&&p.Thresholds.All(x=>x>=0));
        Need(p.PerLevel.Count<=10&&p.PerLevel.Select(x=>(x.Stat,x.Kind)).Distinct().Count()==p.PerLevel.Count);
        foreach(var v in p.PerLevel){ValidateValue(v);Need(v.Amount>=0);}
    }
    public static void Validate(EquipmentGenerationPolicy p)
    {
        Need(p.SchemaVersion==1&&Key(p.Version)&&p.DefinitionId!=Guid.Empty&&Key(p.DefinitionCode)&&p.Kind is "equipment" or "gem");
        Need(!p.Stackable&&p.MaximumStack==1&&p.RequiredCharacterLevel is >=1 and <=1000);
        if(p.Kind=="equipment")Need(p.Category is "weapon" or "armor"&&GameSession.Slots.Contains(p.EquipSlot));
        else Need(p.Category is "consumable" or "quest"&&p.EquipSlot is null&&!p.ReceivesExperience&&Key(p.GemTag));
        Need(p.Category=="weapon"?p.EquipSlot=="main_hand"&&p.HandRequirement is 1 or 2:p.HandRequirement is null);
        if(p.Category=="weapon"){Need(p.WeaponTiming is not null);p.WeaponTiming!.Validate();}
        ValidateProgression(p.Progression);p.InitialLevel.Validate(1,p.Progression.Thresholds.Count);
        Need(p.BaseStats.Count<=10&&p.BaseStats.Select(x=>(x.Stat,x.Kind)).Distinct().Count()==p.BaseStats.Count);
        foreach(var s in p.BaseStats){s.Amount.Validate(-10000,10000);ValidateValue(new(s.Stat,s.Kind,s.Amount.Minimum));}
        Need(p.Enchantments.Count<=64&&p.Enchantments.Select(x=>x.Id).Distinct().Count()==p.Enchantments.Count);
        foreach(var e in p.Enchantments){Need(Key(e.Id)&&e.EffectKind=="numeric"&&e.Weight is >0 and <=1000000);e.Amount.Validate(-10000,10000);ValidateValue(new(e.Stat,e.Kind,e.Amount.Minimum));}
        Need(p.Rarities.Count is >=1 and <=4&&p.Rarities.Select(x=>x.Id).Distinct().Count()==p.Rarities.Count);
        foreach(var r in p.Rarities){Need(Rarities.Contains(r.Id)&&r.Weight is >0 and <=1000000);r.Enchantments.Validate(0,8);r.Sockets.Validate(0,8);r.MaximumLevel.Validate(p.InitialLevel.Maximum,p.Progression.Thresholds.Count);
            if(r.BaseQualityPercent is {} quality){quality.Validate(1,1000);Need(p.BaseStats.All(s=>s.Amount.Minimum>=0));}
            Need(r.AllowedEnchantments.Distinct().Count()==r.AllowedEnchantments.Count&&r.AllowedEnchantments.All(x=>p.Enchantments.Any(e=>e.Id==x)));
            var eligible=p.Enchantments.Where(e=>r.AllowedEnchantments.Contains(e.Id)).ToArray();
            Need(r.Enchantments.Maximum<=eligible.GroupBy(e=>string.IsNullOrEmpty(e.ExclusionGroup)?e.Id:e.ExclusionGroup).Count());
            if(p.Kind=="gem")Need(r.Sockets.Maximum==0&&r.Enchantments.Maximum==0);
        }
        Need(p.AllowedGemTags.Count<=16&&p.AllowedGemTags.All(x=>Key(x))&&p.AllowedGemTags.Distinct().Count()==p.AllowedGemTags.Count);
        var min=p.BaseStats.SingleOrDefault(x=>x.Stat=="min_damage"&&x.Kind=="flat");var max=p.BaseStats.SingleOrDefault(x=>x.Stat=="max_damage"&&x.Kind=="flat");
        if(min is not null&&max is not null)Need(min.Amount.Maximum<=max.Amount.Minimum);
    }
    static T Weighted<T>(IReadOnlyList<T> values,Func<T,int> weight,ICombatRandom rng)
    {int total=checked(values.Sum(weight)),n=rng.NextIntInclusive(1,total);Need(n>=1&&n<=total);foreach(var x in values){n-=weight(x);if(n<=0)return x;}throw new ArgumentException("Empty weighted policy.");}
    public static GeneratedItem Generate(EquipmentGenerationPolicy policy,ICombatRandom rng,Guid generationId)
    {
        var p=AdvancedCodec.Copy(policy);Validate(p);Need(generationId!=Guid.Empty);
        var rarity=Weighted(p.Rarities,r=>r.Weight,rng);int level=p.InitialLevel.Roll(rng),max=rarity.MaximumLevel.Roll(rng);
        var bases=p.BaseStats.Select(s=>new NumericValue(s.Stat,s.Kind,Quality(s.Amount.Roll(rng),rarity.BaseQualityPercent?.Roll(rng)??100))).ToArray();
        var low=Array.FindIndex(bases,v=>v.Stat=="min_damage"&&v.Kind=="flat");var high=Array.FindIndex(bases,v=>v.Stat=="max_damage"&&v.Kind=="flat");
        if(low>=0&&high>=0&&bases[low].Amount>bases[high].Amount){var amount=bases[low].Amount;bases[low]=bases[low] with{Amount=bases[high].Amount};bases[high]=bases[high] with{Amount=amount};}
        int count=rarity.Enchantments.Roll(rng);var choices=p.Enchantments.Where(e=>rarity.AllowedEnchantments.Contains(e.Id)).ToList();var enchants=new List<GeneratedEnchantment>();
        for(int i=0;i<count;i++){var e=Weighted(choices,x=>x.Weight,rng);enchants.Add(new(e.Id,new(e.Stat,e.Kind,e.Amount.Roll(rng))));choices.RemoveAll(x=>x.Id==e.Id||!string.IsNullOrEmpty(e.ExclusionGroup)&&x.ExclusionGroup==e.ExclusionGroup);}
        var result=new GeneratedItem(1,generationId,p.DefinitionId,p.DefinitionCode,p.Category,p.EquipSlot,p.HandRequirement,p.Kind,p.GemTag,p.AllowedGemTags,rarity.Id,level,max,p.RequiredCharacterLevel,p.Progression,bases,enchants,rarity.Sockets.Roll(rng),p.ReceivesExperience,AdvancedCodec.Hash(p),p.WeaponTiming);
        Validate(result);return result;
    }
    public static void Validate(GeneratedItem g)
    {
        Need(g.SchemaVersion==1&&g.GenerationId!=Guid.Empty&&g.DefinitionId!=Guid.Empty&&Key(g.DefinitionCode)&&Rarities.Contains(g.Rarity)&&g.Kind is "equipment" or "gem");
        if(g.Category=="weapon"){Need(g.WeaponTiming is not null);g.WeaponTiming!.Validate();}
        ValidateProgression(g.Progression);Need(g.InitialLevel>=1&&g.MaximumLevel>=g.InitialLevel&&g.MaximumLevel<=g.Progression.Thresholds.Count&&g.RequiredCharacterLevel is >=1 and <=1000);
        Need(g.GenerationPolicyHash.Length==64&&g.GenerationPolicyHash.All(c=>char.IsAsciiHexDigit(c))&&g.SocketCount is >=0 and <=8);
        Need(g.BaseStats.Count<=10&&g.Enchantments.Count<=8&&g.Enchantments.Select(x=>x.Id).Distinct().Count()==g.Enchantments.Count);
        foreach(var v in g.BaseStats)ValidateValue(v);foreach(var e in g.Enchantments)ValidateValue(e.Value);
        if(g.Kind=="gem")Need(g.SocketCount==0&&!g.ReceivesExperience&&Key(g.GemTag));
        else Need(g.Category is "weapon" or "armor"&&GameSession.Slots.Contains(g.EquipSlot));
        Need(g.Kind!="gem"||g.Category is "consumable" or "quest"&&g.EquipSlot is null);
        Need(g.Category=="weapon"?g.EquipSlot=="main_hand"&&g.HandRequirement is 1 or 2:g.HandRequirement is null);
        Need(g.AllowedGemTags.Count<=16&&g.AllowedGemTags.All(x=>Key(x))&&g.AllowedGemTags.Distinct().Count()==g.AllowedGemTags.Count);
        var lo=g.BaseStats.Where(x=>x.Stat=="min_damage"&&x.Kind=="flat").Sum(x=>x.Amount);var hi=g.BaseStats.Where(x=>x.Stat=="max_damage"&&x.Kind=="flat").Sum(x=>x.Amount);
        if(g.BaseStats.Any(x=>x.Stat=="min_damage")&&g.BaseStats.Any(x=>x.Stat=="max_damage"))Need(lo<=hi);
        foreach(int delta in new[]{0,g.MaximumLevel-g.InitialLevel}){
            var values=g.BaseStats.Concat(g.Enchantments.Select(e=>e.Value)).Concat(g.Progression.PerLevel.Select(v=>v with{Amount=checked(v.Amount*delta)})).ToArray();
            Need(values.Where(v=>v.Stat=="min_damage"&&v.Kind=="flat").Sum(v=>v.Amount)<=values.Where(v=>v.Stat=="max_damage"&&v.Kind=="flat").Sum(v=>v.Amount));
            Need(values.Where(v=>v.Stat=="min_damage"&&v.Kind=="percent").Sum(v=>v.Amount)<=values.Where(v=>v.Stat=="max_damage"&&v.Kind=="percent").Sum(v=>v.Amount));
        }
    }
    public static int Level(ItemInstanceState item)
    {if(item.Generated is not {} g)return 0;Validate(g);Need(item.Experience>=0&&item.Experience<=ExperienceCap(g));long start=g.Progression.Thresholds[g.InitialLevel-1];int level=g.InitialLevel;for(int i=g.InitialLevel;i<g.MaximumLevel;i++)if(item.Experience>=g.Progression.Thresholds[i]-start)level=i+1;return level;}
    public static long ExperienceCap(GeneratedItem g)=>checked(g.Progression.Thresholds[g.MaximumLevel-1]-g.Progression.Thresholds[g.InitialLevel-1]);
    public static void ValidateProvenance(GeneratedItem g,EquipmentGenerationPolicy p)
    {
        Validate(g);Validate(p);
        Need(g.GenerationPolicyHash==AdvancedCodec.Hash(p)&&g.DefinitionId==p.DefinitionId&&g.DefinitionCode==p.DefinitionCode&&g.Category==p.Category&&g.EquipSlot==p.EquipSlot&&g.HandRequirement==p.HandRequirement&&g.Kind==p.Kind&&g.GemTag==p.GemTag&&g.AllowedGemTags.SequenceEqual(p.AllowedGemTags)&&g.RequiredCharacterLevel==p.RequiredCharacterLevel&&g.ReceivesExperience==p.ReceivesExperience&&g.WeaponTiming==p.WeaponTiming&&AdvancedCodec.Hash(g.Progression)==AdvancedCodec.Hash(p.Progression));
        Need(g.InitialLevel>=p.InitialLevel.Minimum&&g.InitialLevel<=p.InitialLevel.Maximum);
        var rarity=p.Rarities.Single(r=>r.Id==g.Rarity);
        Need(g.MaximumLevel>=rarity.MaximumLevel.Minimum&&g.MaximumLevel<=rarity.MaximumLevel.Maximum&&g.SocketCount>=rarity.Sockets.Minimum&&g.SocketCount<=rarity.Sockets.Maximum&&g.Enchantments.Count>=rarity.Enchantments.Minimum&&g.Enchantments.Count<=rarity.Enchantments.Maximum);
        Need(g.BaseStats.Count==p.BaseStats.Count&&g.BaseStats.Select(v=>(v.Stat,v.Kind)).Distinct().Count()==g.BaseStats.Count);
        foreach(var v in g.BaseStats){var range=p.BaseStats.Single(r=>r.Stat==v.Stat&&r.Kind==v.Kind);Need(v.Amount>=Quality(range.Amount.Minimum,rarity.BaseQualityPercent?.Minimum??100)&&v.Amount<=Quality(range.Amount.Maximum,rarity.BaseQualityPercent?.Maximum??100)&&decimal.Truncate(v.Amount)==v.Amount);}
        var selected=g.Enchantments.Select(e=>p.Enchantments.Single(r=>r.Id==e.Id)).ToArray();
        Need(selected.Where(e=>!string.IsNullOrEmpty(e.ExclusionGroup)).Select(e=>e.ExclusionGroup).Distinct().Count()==selected.Count(e=>!string.IsNullOrEmpty(e.ExclusionGroup)));
        foreach(var e in g.Enchantments){var rule=selected.Single(r=>r.Id==e.Id);Need(rarity.AllowedEnchantments.Contains(e.Id)&&e.Value.Stat==rule.Stat&&e.Value.Kind==rule.Kind&&e.Value.Amount>=rule.Amount.Minimum&&e.Value.Amount<=rule.Amount.Maximum&&decimal.Truncate(e.Value.Amount)==e.Value.Amount);}
    }
    public static ItemInstanceState Award(ItemInstanceState item,long amount)
    {Need(amount>=0);if(item.Generated is not {ReceivesExperience:true,Kind:"equipment"} g)return item;long delta=Math.Min(amount,ExperienceCap(g)-item.Experience);return delta==0?item:item with {Experience=checked(item.Experience+delta),Revision=checked(item.Revision+1)};}
    public static string? Name(string? value)
    {
        if(value is null||value.Trim().Length==0)return null;var s=value.Trim().Normalize(NormalizationForm.FormC);
        Need(s.Length<=48&&!s.Any(c=>char.IsControl(c)||char.GetUnicodeCategory(c)==UnicodeCategory.Format||c is '<' or '>' or '[' or ']'));return s;
    }
    public static IReadOnlyList<ItemModifier> Modifiers(SessionBootstrap b,Guid itemId)
    {
        var i=b.Items.Single(x=>x.OwnedItemId==itemId);var instance=b.Advanced?.Instances.SingleOrDefault(x=>x.OwnedItemId==itemId);
        if(instance?.Generated is not {} g)return b.Modifiers.Where(x=>x.ItemDefinitionId==i.EffectiveDefinitionId).ToArray();
        var values=g.BaseStats.Concat(g.Enchantments.Select(e=>e.Value)).Concat(g.Progression.PerLevel.Select(v=>v with {Amount=checked(v.Amount*(Level(instance)-g.InitialLevel))})).ToList();
        foreach(var socket in b.Advanced!.Sockets.Where(x=>x.EquipmentId==itemId)){
            var gem=b.Advanced.Instances.Single(x=>x.OwnedItemId==socket.GemId);values.AddRange(gem.Generated!.BaseStats);values.AddRange(gem.Generated.Enchantments.Select(e=>e.Value));
        }
        return values.Select(v=>new ItemModifier(i.EffectiveDefinitionId,v.Stat,v.Kind,v.Amount)).ToArray();
    }
    public static void ValidateState(SessionBootstrap b)
    {
        if(b.Advanced is not {} a)return;Need(a.SchemaVersion==1&&a.Instances.Select(x=>x.OwnedItemId).Distinct().Count()==a.Instances.Count);
        foreach(var s in a.Instances){Need(s.SchemaVersion==1&&b.Items.Any(i=>i.OwnedItemId==s.OwnedItemId&&i.ItemRevision==s.Revision)&&s.Revision>0&&Name(s.CustomName)==s.CustomName);if(s.Generated is {} g){Validate(g);Need(g.GenerationId==s.OwnedItemId);_ = Level(s);var i=b.Items.Single(i=>i.OwnedItemId==s.OwnedItemId);var d=b.Definitions.Single(d=>d.Id==i.EffectiveDefinitionId);Need(i.Quantity==1&&!d.Stackable&&d.Code==g.DefinitionCode&&d.Category==g.Category&&d.EquipSlot==g.EquipSlot&&d.HandRequirement==g.HandRequirement);}else Need(s.Experience==0);}
        Need(a.Sockets.Select(s=>(s.EquipmentId,s.SocketIndex)).Distinct().Count()==a.Sockets.Count&&a.Sockets.Select(s=>s.GemId).Distinct().Count()==a.Sockets.Count);
        foreach(var socket in a.Sockets){var host=a.Instances.Single(x=>x.OwnedItemId==socket.EquipmentId).Generated!;var gem=a.Instances.Single(x=>x.OwnedItemId==socket.GemId).Generated!;
            Need(host.Kind=="equipment"&&gem.Kind=="gem"&&socket.SocketIndex>=0&&socket.SocketIndex<host.SocketCount&&host.AllowedGemTags.Contains(gem.GemTag)&&!b.Equipment.Any(e=>e.OwnedItemId==socket.GemId));}
    }
    public static void ValidateEquip(SessionBootstrap b,Guid id)
    {if(b.Advanced?.Instances.SingleOrDefault(x=>x.OwnedItemId==id)?.Generated is {} g)Need(g.Kind=="equipment"&&b.EffectiveStats.Level>=g.RequiredCharacterLevel);Need(b.Advanced?.Sockets.Any(s=>s.GemId==id)!=true);}
}
