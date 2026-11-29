#nullable enable
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ashenfall.Domain;

namespace Ashenfall.Characters;

public sealed partial class PersistedCharacterClient
{
    public async Task<EquipmentSetOutcome> SetEquipmentAsync(Uri endpoint,string token,Guid character,EquipmentSetRequest payload,CancellationToken ct=default)
    {
        InventoryEndpoint(endpoint,token,character);EquipmentSetProtocol.Validate(payload);
        using var request=new HttpRequestMessage(HttpMethod.Put,new Uri(endpoint,"api/v1/dev/character/equipment-set"));
        request.Headers.Add("X-Ashenfall-Dev-Token",token);
        request.Content=new StringContent(JsonSerializer.Serialize(payload,new JsonSerializerOptions(JsonSerializerDefaults.Web)),Encoding.UTF8,"application/json");
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false);
            RejectRedirect(response);
            if(response.StatusCode==HttpStatusCode.Conflict)
            {
                // Do not put server bodies (or potentially echoed inputs) into diagnostics.
                var data=await ReadEquipmentBody(response,timeout.Token).ConfigureAwait(false);
                string code="equipment_conflict";
                try { using var json=JsonDocument.Parse(data);var title=json.RootElement.GetProperty("title").GetString();
                    if(title is "revision_conflict" or "catalog_conflict" or "operation_payload_conflict") code=title; }
                catch(Exception e) when(e is JsonException or InvalidOperationException or System.Collections.Generic.KeyNotFoundException) { }
                throw new EquipmentSyncException(code,false,true);
            }
            if((int)response.StatusCode>=500 || response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests)
                throw new EquipmentSyncException("Service unavailable; commit outcome unresolved",true);
            if(response.StatusCode!=HttpStatusCode.OK) throw new EquipmentSyncException("Equipment request rejected; reconciliation required",false,true);
            var bytes=await ReadEquipmentBody(response,timeout.Token).ConfigureAwait(false);
            using var doc=JsonDocument.Parse(bytes);CheckFields(doc.RootElement,typeof(EquipmentSetOutcome));
            var result=JsonSerializer.Deserialize<EquipmentSetOutcome>(bytes,new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            EquipmentSetProtocol.ValidateOutcome(payload,result,character);return result;
        }
        catch(OperationCanceledException) when(!ct.IsCancellationRequested) { throw new EquipmentSyncException("Timeout; commit outcome unresolved",true); }
        catch(Exception e) when(e is HttpRequestException or IOException) { throw new EquipmentSyncException("Offline; commit outcome unresolved",true); }
        catch(Exception e) when(e is JsonException or System.Collections.Generic.KeyNotFoundException or NullReferenceException)
        { throw new EquipmentSyncException("Malformed acknowledgement; resolve original operation",false); }
    }
    static async Task<byte[]> ReadEquipmentBody(HttpResponseMessage response,CancellationToken ct)
    {
        const int limit=16384;
        if(response.Content.Headers.ContentLength>limit) throw new EquipmentSyncException("Invalid acknowledgement size",false);
        await using var stream=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var output=new MemoryStream();var buffer=new byte[1024];int read;
        while((read=await stream.ReadAsync(buffer,ct).ConfigureAwait(false))>0) { if(output.Length+read>limit) throw new EquipmentSyncException("Invalid acknowledgement size",false);output.Write(buffer,0,read); }
        return output.ToArray();
    }
}
