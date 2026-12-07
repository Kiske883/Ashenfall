#nullable enable
using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ashenfall.Domain;

namespace Ashenfall.Characters;

public sealed partial class PersistedCharacterClient
{
    public async Task<SessionBootstrap> LoadBootstrapAsync(Uri endpoint,string token,Guid expected,CancellationToken cancel=default)
    {
        InventoryEndpoint(endpoint,token,expected);
        var bytes=await InventoryRequest(endpoint,token,System.Net.Http.HttpMethod.Get,"session-bootstrap?contractVersion=2",null,cancel).ConfigureAwait(false);
        return DecodeBootstrap(bytes,expected);
    }
    public static SessionBootstrap DecodeBootstrap(byte[] bytes,Guid expected)
    {
        try
        {
            using var document=JsonDocument.Parse(bytes);
            // Every calculation input is required, including valid zero values. Reject duplicate keys.
            CheckFields(document.RootElement,typeof(SessionBootstrap));
            var b=JsonSerializer.Deserialize<SessionBootstrap>(bytes,new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            if(document.RootElement.TryGetProperty("advanced",out var advanced) && advanced.ValueKind!=JsonValueKind.Null)b=b with{Advanced=AdvancedCodec.Read<AdvancedEquipmentState>(advanced.GetRawText())};
            GameSession.Validate(b,expected);return b;
        }
        catch(Exception e) when(e is JsonException or ArgumentException or InvalidOperationException or NullReferenceException or OverflowException or System.Collections.Generic.KeyNotFoundException)
        { throw new InvalidOperationException("Character API returned an invalid or unsupported session bootstrap."); }
    }
    public async Task<PhysicalGameplaySnapshot> LoadPhysicalSnapshotAsync(Uri endpoint,string token,Guid expected,CancellationToken cancel=default)
    {
        InventoryEndpoint(endpoint,token,expected);
        var bytes=await InventoryRequest(endpoint,token,System.Net.Http.HttpMethod.Get,"gameplay-snapshot-v3",null,cancel).ConfigureAwait(false);
        try {
            using var document=JsonDocument.Parse(bytes);CheckFields(document.RootElement,typeof(PhysicalGameplaySnapshot));
            var snapshot=JsonSerializer.Deserialize<PhysicalGameplaySnapshot>(bytes,new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            snapshot.Validate(expected);return snapshot;
        } catch(Exception e) when(e is JsonException or ArgumentException or InvalidOperationException or NullReferenceException or OverflowException or System.Collections.Generic.KeyNotFoundException)
        { throw new InvalidOperationException("Invalid physical gameplay snapshot."); }
    }
    private static void CheckFields(JsonElement value,Type type)
    {
        if(value.ValueKind==JsonValueKind.Null) return; // Domain validation checks required non-null inputs.
        type=Nullable.GetUnderlyingType(type)??type;
        if(type.IsPrimitive || type==typeof(string) || type==typeof(decimal) || type==typeof(Guid)) return;
        if(type.IsGenericType && type.GetGenericTypeDefinition()==typeof(System.Collections.Generic.IReadOnlyList<>))
        {
            foreach(var item in value.EnumerateArray()) CheckFields(item,type.GetGenericArguments()[0]);
            return;
        }
        if(value.ValueKind!=JsonValueKind.Object || value.EnumerateObject().GroupBy(x=>x.Name).Any(x=>x.Count()!=1)) throw new InvalidOperationException();
        if(type==typeof(AttackTiming) && value.GetProperty("recoveryMs").GetInt32()!=value.GetProperty("cycleMs").GetInt32()-value.GetProperty("impactMs").GetInt32()) throw new InvalidOperationException("Inconsistent recovery.");
        foreach(var property in type.GetProperties())
        {
            if(type==typeof(SessionBootstrap) && property.Name=="Advanced" && !value.TryGetProperty("advanced",out _)) continue;
            if(type==typeof(SessionBootstrap) && property.Name=="Physical" && !value.TryGetProperty("physical",out _)) continue;
            CheckFields(value.GetProperty(JsonNamingPolicy.CamelCase.ConvertName(property.Name)),property.PropertyType);
        }
    }
}
