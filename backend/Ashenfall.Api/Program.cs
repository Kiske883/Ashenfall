using Ashenfall.Api.Catalog.Endpoints;
using Ashenfall.Api.Catalog.Persistence;
using Ashenfall.Api.Catalog.Services;
using Ashenfall.Api.Characters;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Ashenfall.Api.Safety;
using System.Net;

var builder = AcceptanceApiBootstrap.Create(args);
var connectionString = builder.Configuration["ASHENFALL_DB_CONNECTION"];
var acceptance = ReadOnlyAcceptance.Configure(builder.Configuration, builder.Environment.IsDevelopment());
if (acceptance is not null)
{
    AcceptanceProbeEvidence.Initialize(acceptance.EvidencePath);
    connectionString = acceptance.ConnectionString;
    builder.WebHost.ConfigureKestrel(server => server.Listen(IPAddress.Loopback, 5093));
    builder.Services.AddSingleton(acceptance);
    builder.Services.AddSingleton<AcceptanceConnectionGuard>();
    builder.Services.AddSingleton<AcceptanceTransactionGuard>();
}
if (string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddSingleton<ICatalogReader, UnconfiguredCatalogReader>();
}
else
{
    NpgsqlConnectionStringBuilder parsed;
    try { parsed = new NpgsqlConnectionStringBuilder(connectionString); }
    catch (ArgumentException) { throw new InvalidOperationException("Invalid catalog database configuration."); }
    if (!string.Equals(parsed.Username, "ashenfall_app", StringComparison.Ordinal))
        throw new InvalidOperationException("The catalog API requires the restricted application role.");
    void ConfigureDatabase(IServiceProvider services, DbContextOptionsBuilder options)
    {
        options.UseNpgsql(connectionString);
        if (acceptance is not null)
            options.EnableSensitiveDataLogging(false).EnableDetailedErrors(false).AddInterceptors(services.GetRequiredService<AcceptanceConnectionGuard>(),
                services.GetRequiredService<AcceptanceTransactionGuard>());
    }
    builder.Services.AddDbContext<CatalogDbContext>(ConfigureDatabase);
    builder.Services.AddDbContext<CharacterDbContext>(ConfigureDatabase);
    builder.Services.AddScoped<CharacterService>();
    builder.Services.AddScoped<Ashenfall.Api.Advanced.AdvancedGameplayService>();
    builder.Services.AddScoped<ICatalogReader, CatalogReader>();
}

var app = builder.Build();
if (acceptance is not null)
    app.Use((context, next) => ReadOnlyAcceptance.InvokeAsync(context,next));
if (string.IsNullOrWhiteSpace(connectionString))
    app.Logger.LogWarning("Catalog database configuration is missing; catalog endpoints will return 503. Set ASHENFALL_DB_CONNECTION through Development user secrets or the process environment.");
else if (app.Environment.IsDevelopment())
    app.Logger.LogInformation("Catalog database configuration is present for the restricted runtime role.");
app.MapCatalogEndpoints();
if (!string.IsNullOrWhiteSpace(connectionString))
    app.MapDevelopmentCharacterEndpoints(app.Environment, app.Configuration);
app.Run();

public partial class Program { }
