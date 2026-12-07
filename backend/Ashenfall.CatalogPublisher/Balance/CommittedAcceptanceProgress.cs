namespace Ashenfall.CatalogPublisher.Balance;

public enum AcceptanceCommitPhase
{
    Prepared, FixtureCommitPending, FixtureCommitted, PublicationCommitPending,
    PublicationCommitted, ReplayVerified, CleanupCommitPending, Complete
}

/// <summary>Conservative orchestration state, not a publisher. Pending acknowledgments require independent reconciliation.</summary>
public sealed class CommittedAcceptanceProgress
{
    readonly Action<AcceptanceCommitPhase> persist;
    public AcceptanceCommitPhase Phase { get; private set; } = AcceptanceCommitPhase.Prepared;
    public bool MayCleanup => Phase is AcceptanceCommitPhase.FixtureCommitted or AcceptanceCommitPhase.PublicationCommitted or AcceptanceCommitPhase.ReplayVerified;
    public bool NeedsReconciliation => Phase is AcceptanceCommitPhase.FixtureCommitPending or AcceptanceCommitPhase.PublicationCommitPending or AcceptanceCommitPhase.CleanupCommitPending;
    public CommittedAcceptanceProgress(Action<AcceptanceCommitPhase> persist)
    { this.persist=persist; persist(Phase); }
    public void Advance(AcceptanceCommitPhase next)
    {
        bool allowed=(Phase,next) switch {
            (AcceptanceCommitPhase.Prepared,AcceptanceCommitPhase.FixtureCommitPending)=>true,
            (AcceptanceCommitPhase.FixtureCommitPending,AcceptanceCommitPhase.FixtureCommitted)=>true,
            (AcceptanceCommitPhase.FixtureCommitted,AcceptanceCommitPhase.PublicationCommitPending)=>true,
            (AcceptanceCommitPhase.PublicationCommitPending,AcceptanceCommitPhase.PublicationCommitted)=>true,
            (AcceptanceCommitPhase.PublicationCommitted,AcceptanceCommitPhase.ReplayVerified)=>true,
            (AcceptanceCommitPhase.FixtureCommitted or AcceptanceCommitPhase.PublicationCommitted or AcceptanceCommitPhase.ReplayVerified,AcceptanceCommitPhase.CleanupCommitPending)=>true,
            (AcceptanceCommitPhase.CleanupCommitPending,AcceptanceCommitPhase.Complete)=>true,
            _=>false
        };
        if(!allowed)throw new InvalidOperationException("Invalid committed acceptance phase; reconcile instead of retrying.");
        persist(next);Phase=next; // Durable evidence must succeed before the next mutation/acknowledgment.
    }
}
