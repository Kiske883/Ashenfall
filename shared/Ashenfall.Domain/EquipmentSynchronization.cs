namespace Ashenfall.Domain;

public enum EquipmentSyncStatus { Saved,Pending,Saving,Offline,Conflict }
public sealed class EquipmentSyncException(string code,bool retryable,bool definitive=false) : InvalidOperationException(code)
{ public string Code { get; }=code; public bool Retryable { get; }=retryable; public bool Definitive { get; }=definitive; }

/// <summary>One immutable unresolved request, one worker, and a coalesced desired state in GameSession.
/// No durable local journal: unexpected process termination may lose unacknowledged choices.</summary>
public sealed class EquipmentSynchronization(GameSession game,Func<EquipmentSetRequest,CancellationToken,Task<EquipmentSetOutcome>> send)
{
    readonly object _gate=new();
    Task _worker=Task.CompletedTask;
    bool _running;
    long _generation;
    EquipmentSetRequest? _inFlight;
    EquipmentSyncStatus _status=EquipmentSyncStatus.Saved;
    string _diagnostic="Saved";
    bool _definitiveRejection;
    public bool CanDiscardRejected { get { lock(_gate) return _worker.IsCompleted && _definitiveRejection; } }
    public EquipmentSetRequest? InFlight { get { lock(_gate) return _inFlight; } }
    public EquipmentSyncStatus Status { get { lock(_gate) return _status==EquipmentSyncStatus.Saved && game.Dirty?EquipmentSyncStatus.Pending:_status; } }
    public string Diagnostic { get { lock(_gate) return Status==EquipmentSyncStatus.Pending?"Pending changes":_diagnostic; } }
    public bool Bankable=>!game.Dirty && InFlight is null && Status==EquipmentSyncStatus.Saved;
    public bool CanReinitialize=>Bankable;
    public void RequireReconciliation(string diagnostic)
    {
        lock(_gate) {
            if(_inFlight is not null) throw new InvalidOperationException("Resolve the original operation before catalog reconciliation.");
            _status=EquipmentSyncStatus.Conflict;_definitiveRejection=true;_diagnostic=diagnostic;
        }
    }
    public TimeSpan AutosaveInterval { get; set; }=TimeSpan.FromSeconds(15);
    double _elapsed;
    public void Advance(TimeSpan delta)
    {
        _elapsed+=Math.Max(0,delta.TotalSeconds);
        if(_elapsed>=Math.Max(1,AutosaveInterval.TotalSeconds)) { _elapsed=0;RequestSync(); }
    }
    public Task RequestSync(bool explicitRetry=false,CancellationToken ct=default)
    {
        lock(_gate)
        {
            if(_running) return _worker;
            if(_status==EquipmentSyncStatus.Conflict && (!explicitRetry || _definitiveRejection) || _status==EquipmentSyncStatus.Offline && !explicitRetry) return _worker;
            if(_inFlight is null && !game.Dirty) return _worker;
            // Yield before work so the assigned task always represents the entire worker lifetime.
            _running=true;_worker=Run(checked(++_generation),ct);return _worker;
        }
    }
    async Task Run(long generation,CancellationToken ct)
    {
        await Task.Yield();
        try
        {
            while(!ct.IsCancellationRequested)
            {
                EquipmentSetRequest request;
                lock(_gate)
                {
                    if(_inFlight is null)
                    {
                        // Release the worker slot under the same gate as RequestSync. A new close
                        // must not lose its wake-up while this async method is merely returning.
                        if(!game.Dirty) { _status=EquipmentSyncStatus.Saved;_diagnostic="Saved";_running=false;return; }
                        var b=game.Confirmed;
                        _inFlight=new(b.ContractVersion,b.RulesetVersion,Guid.NewGuid(),b.Character.Revision,b.Catalog.ReleaseId,b.Catalog.Hash,
                            Array.AsReadOnly(game.State.Equipment.ToArray()));
                    }
                    request=_inFlight;_status=EquipmentSyncStatus.Saving;_diagnostic="Saving";
                }
                EquipmentSetOutcome? outcome=null;
                for(int attempt=0;attempt<3;attempt++)
                {
                    try { outcome=await send(request,ct).ConfigureAwait(false);break; }
                    catch(EquipmentSyncException e) when(e.Retryable)
                    {
                        lock(_gate) { _status=EquipmentSyncStatus.Offline;_diagnostic="Offline / outcome unresolved; retry pending"; }
                        if(attempt==2) return;
                        await Task.Delay(TimeSpan.FromMilliseconds(250*(1<<attempt)),ct).ConfigureAwait(false);
                    }
                }
                lock(_gate)
                {
                    if(outcome is null) return;
                    game.Acknowledge(request,outcome);_inFlight=null;
                    _status=game.Dirty?EquipmentSyncStatus.Pending:EquipmentSyncStatus.Saved;
                    _diagnostic=game.Dirty?"Pending changes":"Saved";
                }
            }
        }
        catch(OperationCanceledException) { lock(_gate) { _status=EquipmentSyncStatus.Offline;_diagnostic="Unresolved operation retained; retry required"; } }
        catch(Exception e)
        {
            lock(_gate) { _status=EquipmentSyncStatus.Conflict;_definitiveRejection=e is EquipmentSyncException { Definitive:true };_diagnostic=e is EquipmentSyncException failure?failure.Code:"Invalid acknowledgement; resolve original operation"; }
        }
        finally { lock(_gate) { if(_generation==generation) _running=false; } }
    }
    public async Task<bool> ShutdownAsync(TimeSpan budget)
    {
        using var cancel=new CancellationTokenSource(budget);
        var work=RequestSync(explicitRetry:true,ct:cancel.Token);
        await Task.WhenAny(work,Task.Delay(budget)).ConfigureAwait(false);
        if(work.IsCompleted && !cancel.IsCancellationRequested && Status==EquipmentSyncStatus.Offline)
            await Task.WhenAny(RequestSync(explicitRetry:true,ct:cancel.Token),Task.Delay(budget,cancel.Token)).ConfigureAwait(false);
        return work.IsCompleted && Bankable;
    }
}
