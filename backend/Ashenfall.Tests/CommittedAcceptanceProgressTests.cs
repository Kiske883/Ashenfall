using Ashenfall.CatalogPublisher.Balance;
using Xunit;

namespace Ashenfall.Tests;

public sealed class CommittedAcceptanceProgressTests
{
    [Fact] public void FixtureAndPublicationCommitUncertaintyPreserveLedgerAndForbidAutomaticCleanup()
    {
        var events=new List<AcceptanceCommitPhase>();var p=new CommittedAcceptanceProgress(events.Add);
        Assert.False(p.MayCleanup);p.Advance(AcceptanceCommitPhase.FixtureCommitPending);
        Assert.True(p.NeedsReconciliation);Assert.False(p.MayCleanup);
        Assert.Throws<InvalidOperationException>(()=>p.Advance(AcceptanceCommitPhase.CleanupCommitPending));
        p.Advance(AcceptanceCommitPhase.FixtureCommitted);Assert.True(p.MayCleanup);
        p.Advance(AcceptanceCommitPhase.PublicationCommitPending);Assert.True(p.NeedsReconciliation);Assert.False(p.MayCleanup);
        Assert.Throws<InvalidOperationException>(()=>p.Advance(AcceptanceCommitPhase.PublicationCommitPending));
        Assert.Throws<InvalidOperationException>(()=>p.Advance(AcceptanceCommitPhase.CleanupCommitPending));
    }
    [Fact] public void SuccessfulPathPublishesOnceAndCleanupUncertaintyCannotTriggerAutomaticReplay()
    {
        var events=new List<AcceptanceCommitPhase>();var p=new CommittedAcceptanceProgress(events.Add);
        foreach(var phase in new[]{AcceptanceCommitPhase.FixtureCommitPending,AcceptanceCommitPhase.FixtureCommitted,
            AcceptanceCommitPhase.PublicationCommitPending,AcceptanceCommitPhase.PublicationCommitted,AcceptanceCommitPhase.ReplayVerified})p.Advance(phase);
        Assert.True(p.MayCleanup);p.Advance(AcceptanceCommitPhase.CleanupCommitPending);
        Assert.True(p.NeedsReconciliation);Assert.False(p.MayCleanup);
        p.Advance(AcceptanceCommitPhase.Complete);Assert.False(p.NeedsReconciliation);
        Assert.Single(events,x=>x==AcceptanceCommitPhase.PublicationCommitPending);
        Assert.Throws<InvalidOperationException>(()=>p.Advance(AcceptanceCommitPhase.PublicationCommitPending));
    }
    [Fact] public void ReplayFailureAfterAcknowledgedPublicationAllowsOnlyScopedCleanup()
    {
        var p=new CommittedAcceptanceProgress(_=>{});
        foreach(var phase in new[]{AcceptanceCommitPhase.FixtureCommitPending,AcceptanceCommitPhase.FixtureCommitted,
            AcceptanceCommitPhase.PublicationCommitPending,AcceptanceCommitPhase.PublicationCommitted})p.Advance(phase);
        Assert.True(p.MayCleanup);p.Advance(AcceptanceCommitPhase.CleanupCommitPending);p.Advance(AcceptanceCommitPhase.Complete);
    }
    [Fact] public void EvidenceFailureAfterCommitAcknowledgmentRemainsConservativelyPending()
    {
        var p=new CommittedAcceptanceProgress(phase=>{if(phase==AcceptanceCommitPhase.FixtureCommitted)throw new IOException("synthetic evidence failure");});
        p.Advance(AcceptanceCommitPhase.FixtureCommitPending);
        Assert.Throws<IOException>(()=>p.Advance(AcceptanceCommitPhase.FixtureCommitted));
        Assert.True(p.NeedsReconciliation);Assert.False(p.MayCleanup);
    }
}
