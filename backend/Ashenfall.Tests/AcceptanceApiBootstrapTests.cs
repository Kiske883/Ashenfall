using Ashenfall.Api.Safety;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Ashenfall.Tests;
public sealed class AcceptanceApiBootstrapTests
{
    [Fact] public async Task IsolatedBootstrapUsesOnlyExplicitProcessValuesAndNeverLoadsAmbientStores()
    {
        var read=new List<string>();var values=new Dictionary<string,string?> {
            ["ASPNETCORE_ENVIRONMENT"]="Development",["DOTNET_ENVIRONMENT"]="Development",["ASHENFALL_READ_ONLY_ACCEPTANCE"]="1",
            ["ASHENFALL_DEV_IDENTITY_TOKEN"]="synthetic-only-not-a-real-secret"
        };
        var builder=AcceptanceApiBootstrap.CreateIsolated([],key=>{read.Add(key);return values.GetValueOrDefault(key);});
        Assert.All(builder.Configuration.Sources,source=>Assert.Contains("Memory",source.GetType().Name));
        Assert.DoesNotContain("PATH",read);Assert.Equal(values["ASHENFALL_DEV_IDENTITY_TOKEN"],builder.Configuration["ASHENFALL_DEV_IDENTITY_TOKEN"]);
        await using var app=builder.Build(); // No server start, endpoints, database or real secret provider.
    }
    [Fact] public void IsolatedBootstrapRejectsArgumentsAndUnexpectedEnvironment()
    {
        Assert.Throws<InvalidOperationException>(()=>AcceptanceApiBootstrap.CreateIsolated(["unexpected"],_=>null));
        Assert.Throws<InvalidOperationException>(()=>AcceptanceApiBootstrap.CreateIsolated([],_=>"Production"));
    }
}
