#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ashenfall.Inventory;

namespace Ashenfall.Characters;

public sealed class InventoryRevisionConflictException : InvalidOperationException
{ public InventoryRevisionConflictException():base("Equipment changed elsewhere. Refresh and choose again.") { } }

public sealed partial class PersistedCharacterClient
{
    static void InventoryEndpoint(Uri endpoint,string token,Guid expected)
    {
        if(!endpoint.IsAbsoluteUri || endpoint.Scheme!=Uri.UriSchemeHttp || !endpoint.IsLoopback || endpoint.UserInfo.Length!=0 || endpoint.Query.Length!=0 || endpoint.Fragment.Length!=0 || endpoint.AbsolutePath!="/" || expected==Guid.Empty || string.IsNullOrWhiteSpace(token) || token.Length>4096 || token.Any(char.IsControl))
            throw new InvalidOperationException("Configure a local character API, character ID and private development token.");
    }
    public async Task<InventoryView> LoadInventoryAsync(Uri endpoint,string token,Guid expected,CancellationToken cancel=default)
    {
        InventoryEndpoint(endpoint,token,expected);
        var bytes=await InventoryRequest(endpoint,token,HttpMethod.Get,"inventory-view",null,cancel).ConfigureAwait(false);
        return InventoryView.Decode(bytes,expected);
    }
    public Task EquipAsync(Uri endpoint,string token,Guid expected,Guid item,string slot,long revision,CancellationToken cancel=default)
    {
        InventoryEndpoint(endpoint,token,expected);
        if(item==Guid.Empty || !InventoryView.Slots.Contains(slot) || revision<1) throw new InvalidOperationException("Invalid equipment command.");
        var body=JsonSerializer.Serialize(new { ownedItemId=item,slot,expectedRevision=revision });
        return InventoryRequest(endpoint,token,HttpMethod.Put,"equipment",body,cancel);
    }
    public Task UnequipAsync(Uri endpoint,string token,Guid expected,string slot,long revision,CancellationToken cancel=default)
    {
        InventoryEndpoint(endpoint,token,expected);
        if(!InventoryView.Slots.Contains(slot) || revision<1) throw new InvalidOperationException("Invalid equipment command.");
        return InventoryRequest(endpoint,token,HttpMethod.Delete,"equipment/"+Uri.EscapeDataString(slot)+"?expectedRevision="+revision.ToString(CultureInfo.InvariantCulture),null,cancel);
    }
    async Task<byte[]> InventoryRequest(Uri endpoint,string token,HttpMethod method,string route,string? body,CancellationToken cancel)
    {
        using var request=new HttpRequestMessage(method,new Uri(endpoint,"api/v1/dev/character/"+route));
        request.Headers.Add("X-Ashenfall-Dev-Token",token);
        if(body is not null) request.Content=new StringContent(body,Encoding.UTF8,"application/json");
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try {
            using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false);RejectRedirect(response);
            if(response.StatusCode==HttpStatusCode.Conflict && route=="session-bootstrap") throw new InvalidOperationException("Session bootstrap requires supported V2 catalog data.");
            if(response.StatusCode==HttpStatusCode.Conflict) throw new InventoryRevisionConflictException();
            if(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) throw new InvalidOperationException("Inventory authentication failed.");
            if(response.StatusCode==HttpStatusCode.NotFound) throw new InvalidOperationException("Character inventory is unavailable or access is disabled.");
            if(response.StatusCode==HttpStatusCode.BadRequest) throw new InvalidOperationException("That equipment change was rejected. Check the slot and free the other hand.");
            if((int)response.StatusCode>=500) throw new InvalidOperationException("Inventory service is unavailable. Last confirmed equipment has been retained.");
            if(!response.IsSuccessStatusCode || method==HttpMethod.Get && response.StatusCode!=HttpStatusCode.OK || method!=HttpMethod.Get && response.StatusCode!=HttpStatusCode.NoContent) throw new InvalidOperationException("Unexpected inventory response.");
            if(method!=HttpMethod.Get) return [];
            const int limit=1048576;
            if(response.Content.Headers.ContentLength>limit) throw new InvalidOperationException("Inventory response exceeds the safe display limit.");
            await using var stream=await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);using var buffer=new MemoryStream();var chunk=new byte[8192];int count;
            while((count=await stream.ReadAsync(chunk,timeout.Token).ConfigureAwait(false))>0) { if(buffer.Length+count>limit) throw new InvalidOperationException("Inventory response exceeds the safe display limit.");buffer.Write(chunk,0,count); }
            return buffer.ToArray();
        }
        catch(OperationCanceledException) when(!cancel.IsCancellationRequested) { throw new InvalidOperationException("Inventory request timed out. Refresh before trying another change."); }
        catch(HttpRequestException) { throw new InvalidOperationException("Inventory API is unavailable. Check the local service and refresh."); }
        catch(IOException) { throw new InvalidOperationException("Inventory connection was interrupted. Refresh before trying another change."); }
    }
}
