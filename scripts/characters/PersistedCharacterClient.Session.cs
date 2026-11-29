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
        var bytes=await InventoryRequest(endpoint,token,System.Net.Http.HttpMethod.Get,"session-bootstrap",null,cancel).ConfigureAwait(false);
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
            GameSession.Validate(b,expected);return b;
        }
        catch(Exception e) when(e is JsonException or ArgumentException or InvalidOperationException or NullReferenceException or OverflowException or System.Collections.Generic.KeyNotFoundException)
        { throw new InvalidOperationException("Character API returned an invalid or unsupported session bootstrap."); }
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
        foreach(var property in type.GetProperties())
            CheckFields(value.GetProperty(JsonNamingPolicy.CamelCase.ConvertName(property.Name)),property.PropertyType);
    }
}
