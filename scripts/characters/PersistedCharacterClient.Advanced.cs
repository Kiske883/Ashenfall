#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ashenfall.Domain;
namespace Ashenfall.Characters;
public sealed class AdvancedTransportException(string code,bool definitive):InvalidOperationException(code)
{public string Code{get;}=code;public bool Definitive{get;}=definitive;}
public sealed partial class PersistedCharacterClient
{
    public async Task<AdvancedReadModel> LoadAdvancedAsync(Uri url,string token,Guid character,CancellationToken cancel=default)
    {
        var bytes=await AdvancedRequest(url,token,character,"advanced/state",null,cancel);
        try {
        var model=AdvancedCodec.Read<AdvancedReadModel>(Encoding.UTF8.GetString(bytes));
        if(model.SchemaVersion!=1||model.CharacterId!=character)throw new InvalidOperationException("Invalid advanced state identity.");GameSession.Validate(model.Bootstrap,character);
        if(model.Policy is not null)AdvancedGameplay.ValidatePolicy(model.Policy);
        foreach(var run in model.Runs){if(model.Policy is null)throw new InvalidOperationException("Missing encounter policy.");AdvancedGameplay.ValidateRun(run,model.Policy,model.Drops.Where(d=>d.RunId==run.Id).ToArray());}
        if(model.Runs.Select(r=>r.Id).Distinct().Count()!=model.Runs.Count||model.Runs.Count(r=>r.Current)>1||model.Drops.Select(d=>d.Id).Distinct().Count()!=model.Drops.Count)throw new InvalidOperationException("Ambiguous advanced state.");
        foreach(var d in model.Drops){EquipmentGeneration.Validate(d.Item);var spawn=model.Runs.Single(r=>r.Id==d.RunId).Spawns.Single(s=>s.Key==d.SpawnKey);if(!spawn.Defeated||spawn.LootResult!="drop"||spawn.DropId!=d.Id)throw new InvalidOperationException("Unbound generated drop.");}
        return model;
        }catch(Exception e)when(e is System.Text.Json.JsonException or ArgumentException or FormatException or OverflowException or System.Collections.Generic.KeyNotFoundException or NullReferenceException){throw new InvalidOperationException("Invalid advanced state response.");}
    }
    public async Task<AdvancedOutcome> SendAdvancedAsync(Uri url,string token,Guid character,AdvancedCommand command,CancellationToken cancel=default)
    {
        var bytes=await AdvancedRequest(url,token,character,"advanced/commands",AdvancedCodec.Write(command),cancel);
        try {
        var result=AdvancedCodec.Read<AdvancedOutcome>(Encoding.UTF8.GetString(bytes));
        if(result.SchemaVersion!=1||result.CharacterId!=character||result.OperationId!=command.OperationId||result.RequestHash!=AdvancedCodec.Hash(command)||result.Kind!=command.Kind||result.Revision<command.ExpectedRevision)throw new InvalidOperationException("Invalid advanced acknowledgement.");return result;
        }catch(Exception e)when(e is System.Text.Json.JsonException or ArgumentException or FormatException or OverflowException or System.Collections.Generic.KeyNotFoundException or NullReferenceException){throw new InvalidOperationException("Invalid advanced acknowledgement.");}
    }
    async Task<byte[]> AdvancedRequest(Uri url,string token,Guid character,string route,string? body,CancellationToken cancel)
    {
        InventoryEndpoint(url,token,character);using var request=new HttpRequestMessage(body is null?HttpMethod.Get:HttpMethod.Post,new Uri(url,"api/v1/dev/character/"+route));request.Headers.Add("X-Ashenfall-Dev-Token",token);
        if(body is not null)request.Content=new StringContent(body,Encoding.UTF8,"application/json");using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try {
            using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false);RejectRedirect(response);
            const int limit=1048576;if(response.Content.Headers.ContentLength>limit)throw new InvalidOperationException("Advanced response too large.");await using var stream=await response.Content.ReadAsStreamAsync(timeout.Token);using var buffer=new MemoryStream();var chunk=new byte[8192];int count;
            while((count=await stream.ReadAsync(chunk,timeout.Token))>0){if(buffer.Length+count>limit)throw new InvalidOperationException("Advanced response too large.");buffer.Write(chunk,0,count);}
            if(response.StatusCode==HttpStatusCode.Conflict){string code="advanced_conflict";try{using var doc=System.Text.Json.JsonDocument.Parse(buffer.ToArray());var s=doc.RootElement.GetProperty("code").GetString();if(s is {Length:>0 and <=64}&&System.Linq.Enumerable.All(s,c=>char.IsAsciiLetterOrDigit(c)||c=='_'))code=s;}catch(System.Text.Json.JsonException){}catch(System.Collections.Generic.KeyNotFoundException){}throw new AdvancedTransportException(code,true);}
            if(response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound)throw new AdvancedTransportException("advanced_request_rejected",true);
            if(response.StatusCode!=HttpStatusCode.OK)throw new AdvancedTransportException("advanced_service_unavailable",false);return buffer.ToArray();
        }catch(OperationCanceledException)when(!cancel.IsCancellationRequested){throw new AdvancedTransportException("advanced_request_timed_out",false);}
        catch(HttpRequestException){throw new AdvancedTransportException("advanced_service_offline",false);}catch(IOException){throw new AdvancedTransportException("advanced_connection_interrupted",false);}
    }
}
