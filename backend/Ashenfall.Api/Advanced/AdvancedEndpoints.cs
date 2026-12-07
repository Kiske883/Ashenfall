using Ashenfall.Api.Characters;
using Ashenfall.Domain;
using Npgsql;
namespace Ashenfall.Api.Advanced;
public static class AdvancedEndpoints
{
 public static void Map(RouteGroupBuilder group,IConfiguration config){
  group.MapGet("/advanced/capabilities",()=>Results.Ok(new AdvancedCapabilities(1,config["ASHENFALL_ADVANCED_ITEMS_ENABLED"]=="1",config["ASHENFALL_ADVANCED_ITEMS_ENABLED"]=="1"&&config["ASHENFALL_REWARDS_ENABLED"]=="1")));
  group.MapGet("/advanced/state",async(AdvancedGameplayService service,CancellationToken ct)=>await Safe(async()=>Results.Ok(await service.ReadAsync("local_development",config["ASHENFALL_DEV_IDENTITY_SUBJECT"]!,ct))));
  group.MapPost("/advanced/commands",async(AdvancedCommand command,AdvancedGameplayService service,CancellationToken ct)=>await Safe(async()=>Results.Ok(await service.ExecuteAsync("local_development",config["ASHENFALL_DEV_IDENTITY_SUBJECT"]!,command,ct)))).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(65536));
 }
 static async Task<IResult> Safe(Func<Task<IResult>> action){try{return await action();}
 catch(AdvancedConflictException e){return Results.Json(new{code=e.Code},statusCode:409);}
 catch(ArgumentException){return Results.Problem(statusCode:400,title:"Invalid advanced equipment request.");}
 catch(NpgsqlException){return Results.Problem(statusCode:503,title:"Advanced persistence unavailable.");}
 catch(InvalidOperationException){return Results.Problem(statusCode:409,title:"Advanced state unavailable or incompatible.");}
 catch(OperationCanceledException){return Results.Problem(statusCode:503,title:"Advanced request interrupted.");}
 // Development exception pages must never reflect authenticated headers or stored payloads.
 catch(Exception){return Results.Problem(statusCode:503,title:"Advanced state validation failed.");}
 }
}
