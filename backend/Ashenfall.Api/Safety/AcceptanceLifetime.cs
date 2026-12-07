using System.Net;

namespace Ashenfall.Api.Safety;

/// <summary>Owned child contract; native Windows behavior is tested using a disposable synthetic child, never the real API.</summary>
public interface IAcceptanceChild : IAsyncDisposable
{
    int Id { get; }
    long StartIdentity { get; }
    bool HasExited { get; }
    Task StopAsync(CancellationToken cancellation);
}
public sealed record AcceptanceListener(IPAddress Address, int Port, int OwnerId);
public static class AcceptanceLifetime
{
    public static void VerifyOwner(int ownedId, long ownedStart, IAcceptanceChild observed, AcceptanceListener listener)
    {
        if (ownedId <= 0 || ownedStart <= 0 || observed.Id != ownedId || observed.StartIdentity != ownedStart ||
            observed.HasExited || !listener.Address.Equals(IPAddress.Loopback) || listener.Port != 5093 || listener.OwnerId != ownedId)
            throw new InvalidOperationException("Acceptance process/listener ownership could not be verified.");
    }

    public static async Task RunAsync(Func<IAcceptanceChild> start, Func<IAcceptanceChild, CancellationToken, Task<AcceptanceListener>> listener,
        Func<CancellationToken, Task> verify, TimeSpan startup, TimeSpan shutdown, CancellationToken cancel)
    {
        if (startup <= TimeSpan.Zero || startup > TimeSpan.FromSeconds(30) || shutdown <= TimeSpan.Zero || shutdown > TimeSpan.FromSeconds(10))
            throw new ArgumentException("Bounded acceptance lifetimes are required.");
        await using var child = start();
        int id = child.Id; long identity = child.StartIdentity;
        try
        {
            using var bound = CancellationTokenSource.CreateLinkedTokenSource(cancel); bound.CancelAfter(startup);
            var observed = await listener(child, bound.Token).WaitAsync(bound.Token);
            VerifyOwner(id, identity, child, observed);
            await verify(cancel);
        }
        finally
        {
            // A retained adapter must identify the same child; never stop an unrelated/reused PID.
            if (id <= 0 || identity <= 0 || child.Id != id || child.StartIdentity != identity)
                throw new InvalidOperationException("Acceptance child identity changed; unrelated process was not stopped.");
            if (!child.HasExited)
            {
                using var bound = new CancellationTokenSource(shutdown);
                await child.StopAsync(bound.Token).WaitAsync(bound.Token);
            }
        }
    }
}
