namespace Ashenfall.Api.Safety;

/// <summary>Acceptance startup never loads ambient JSON/user-secret stores or copies the parent environment.</summary>
public static class AcceptanceApiBootstrap
{
    static readonly string[] Keys=["ASPNETCORE_ENVIRONMENT","DOTNET_ENVIRONMENT","ASPNETCORE_URLS",
        "ASHENFALL_DB_CONNECTION","ASHENFALL_CHARACTERS_ENABLED","ASHENFALL_DEV_IDENTITY_SUBJECT","ASHENFALL_DEV_IDENTITY_TOKEN",
        "ASHENFALL_READ_ONLY_ACCEPTANCE","ASHENFALL_READ_ONLY_ACCEPTANCE_RUN_ID","ASHENFALL_READ_ONLY_ACCEPTANCE_EVIDENCE"];
    public static WebApplicationBuilder Create(string[] args)
    {
        var mode=Environment.GetEnvironmentVariable("ASHENFALL_READ_ONLY_ACCEPTANCE");
        return mode is null or "0"?WebApplication.CreateBuilder(args):CreateIsolated(args,Environment.GetEnvironmentVariable);
    }
    public static WebApplicationBuilder CreateIsolated(string[] args,Func<string,string?> readProcessValue)
    {
        var values=Keys.ToDictionary(key=>key,readProcessValue,StringComparer.Ordinal);
        if(args.Length!=0 || values["ASPNETCORE_ENVIRONMENT"]!="Development" || values["DOTNET_ENVIRONMENT"]!="Development" ||
            values["ASHENFALL_READ_ONLY_ACCEPTANCE"]!="1")throw new InvalidOperationException(ReadOnlyAcceptance.Failure);
        var builder=WebApplication.CreateEmptyBuilder(new WebApplicationOptions {
            Args=[],ApplicationName=typeof(AcceptanceApiBootstrap).Assembly.GetName().Name,
            EnvironmentName=Environments.Development,ContentRootPath=AppContext.BaseDirectory
        });
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string,string?> {
            ["applicationName"]=typeof(AcceptanceApiBootstrap).Assembly.GetName().Name,
            ["environment"]=Environments.Development,["contentRoot"]=AppContext.BaseDirectory
        });
        builder.Configuration.AddInMemoryCollection(values);
        builder.Services.AddLogging(log=>log.AddConsole());builder.Services.AddRouting();builder.WebHost.UseKestrel();
        return builder;
    }
}
