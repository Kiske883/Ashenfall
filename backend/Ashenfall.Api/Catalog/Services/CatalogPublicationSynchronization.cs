using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Ashenfall.Api.Catalog.Services;

/// <summary>Existing publisher lock identity. Shared command locks precede character locks; publishers take exclusive.</summary>
public static class CatalogPublicationSynchronization
{
    public const int Namespace = 0x41534846;
    public const int Resource = 0x43415431;
    public static async Task<IDbContextTransaction> BeginCommandAsync(DbContext db,CancellationToken ct)
    {
        var tx=await db.Database.BeginTransactionAsync(ct);
        try
        {
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='8s'",ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock_shared({Namespace},{Resource})",ct);
            return tx;
        }
        catch { await tx.DisposeAsync();throw; }
    }
}
