#nullable enable
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ashenfall.Characters;
using Ashenfall.Domain;

namespace Ashenfall.Inventory;

/// <summary>Local GameSession projection and one asynchronous persistence coordinator. Legacy mode stays confirmed-only.</summary>
public sealed class InventorySession(PersistedCharacterClient client,Uri endpoint,string token,Guid character,bool useBootstrap=true)
{
    int _operation;
    GameSession? _game;
    EquipmentSynchronization? _sync;
    public event Action? LocalChanged;
    int _advancedBusy;
    public bool AdvancedBusy=>Volatile.Read(ref _advancedBusy)!=0;
    public AdvancedReadModel? AdvancedState {get;private set;}
    public AdvancedOutcome? LastAdvancedOutcome {get;private set;}
    public Guid? AdvancedRejectedOperation {get;private set;}
    bool _advancedMessage;
    public async Task<bool> ReadAdvancedAsync(CancellationToken ct=default)
    {
        try {AdvancedState=await client.LoadAdvancedAsync(endpoint,token,character,ct);return true;}
        catch(InvalidOperationException e){Status=e.Message;return false;}
    }
    public async Task<bool> AdvancedAsync(AdvancedJournal journal,AdvancedCommand command,bool training,CancellationToken ct=default)
    {
        if(Game is null || Interlocked.CompareExchange(ref _advancedBusy,1,0)!=0)return false;
        _advancedMessage=true;
        try {
            var pending=journal.Load();
            if(pending is not null && pending.OperationId!=command.OperationId){Status="A previous change is awaiting confirmation. Choose Retry save before another change.";return false;}
            AdvancedRejectedOperation=null;
            if(training && command.Kind is "begin" or "advance" or "defeat" or "pickup"){Status="Training cannot issue rewards.";return false;}
            if(pending is null)journal.Save(command);
            // The gear worker must finish before an external revision is banked; later gestures remain local.
            if(Synchronization is {} sync){await sync.RequestSync(ct:ct);if(!sync.Bankable){Status="Equipment is still saving. Your change is kept; reconnect and choose Retry save.";return false;}}
            Status="Saving change...";
            for(int attempt=0;attempt<2;attempt++) {
                try {
                    LastAdvancedOutcome=await client.SendAdvancedAsync(endpoint,token,character,command,ct);AdvancedRejectedOperation=null;
                    var next=await client.LoadAdvancedAsync(endpoint,token,character,ct);Game.AcceptExternal(next.Bootstrap);AdvancedState=next;
                    Volatile.Write(ref _sync,new EquipmentSynchronization(Game,(r,c)=>client.SetEquipmentAsync(endpoint,token,character,r,c)));
                    journal.Acknowledge(command.OperationId);LocalChanged?.Invoke();Status="Change saved.";return true;
                }catch(AdvancedTransportException e)when(e.Definitive&&e.Code=="revision_conflict"&&attempt==0){
                    var next=await client.LoadAdvancedAsync(endpoint,token,character,ct);Game.AcceptExternal(next.Bootstrap);AdvancedState=next;
                    command=command with{OperationId=Guid.NewGuid(),ExpectedRevision=next.Bootstrap.Character.Revision};journal.Save(command);
                }
            }
            return false;
        }catch(AdvancedTransportException e){
            if(e.Definitive&&e.Code!="operation_payload_conflict"){
                // The server explicitly rejected this exact command. First reconcile authoritative state;
                // only then remove the rejected journal. Unknown outcomes always retain the original ID/payload.
                AdvancedReadModel next;
                try{next=await client.LoadAdvancedAsync(endpoint,token,character,ct);Game.AcceptExternal(next.Bootstrap);}
                catch(InvalidOperationException){Status="The change was rejected, but your pack could not be refreshed. Reconnect and choose Retry save; the original request is kept.";return false;}
                AdvancedState=next;
                Volatile.Write(ref _sync,new EquipmentSynchronization(Game,(r,c)=>client.SetEquipmentAsync(endpoint,token,character,r,c)));
                journal.Acknowledge(command.OperationId);AdvancedRejectedOperation=null;
                Status=e.Code switch{"incompatible_or_occupied_socket"=>"That socket is occupied or the gem does not fit. Your pack is up to date; choose an empty compatible socket.","invalid_socket"=>"Choose an available socket on generated equipment.","item_revision_conflict" or "revision_conflict"=>"Your equipment changed while saving. Your pack is up to date; choose the action again.",_=>"That change could not be applied. Your pack is up to date; check the selected item and try again."};LocalChanged?.Invoke();return false;
            }
            AdvancedRejectedOperation=null;Status="Save could not be confirmed. Your original change is safely kept. Reconnect and choose Retry save.";return false;
        }
        catch(Exception e)when(e is InvalidOperationException or System.IO.IOException){Status="The save could not be confirmed. Your change is kept; reconnect and choose Retry save.";return false;}
        finally{Interlocked.Exchange(ref _advancedBusy,0);}
    }

    public EquipmentSynchronization? Synchronization=>Volatile.Read(ref _sync);
    InventoryView? _legacyConfirmed;
    public GameSession? Game=>Volatile.Read(ref _game);
    public InventoryView? Confirmed=>Game is { } game?SessionInventoryProjection.Create(game.State):_legacyConfirmed;
    public bool RequiresReinitialization { get; private set; }
    public bool Busy=>Volatile.Read(ref _operation)!=0;
    public bool IsStale { get; private set; }
    public bool MutationsAllowed { get; set; }
    string _status="Open your pack to see your belongings.";
    public string Status { get=>Game is null?_status:AdvancedBusy || _advancedMessage?_status:Busy || IsStale?_status:Synchronization is {Bankable:false}?"Equipment is waiting to save. Choose Retry save when connected.":"Equipment saved."; private set=>_status=value; }
    async Task Fetch(CancellationToken ct,long? afterMutation=null)
    {
        if(useBootstrap)
        {
            var next=await client.LoadBootstrapAsync(endpoint,token,character,ct).ConfigureAwait(false);
            if(afterMutation is not null && next.Character.Revision<=afterMutation) throw new InvalidOperationException("Equipment confirmation is not current. Refresh before another change.");
            if(RequiresReinitialization) throw new SessionCatalogChangedException();
            try
            {
                if(Game is { } game) game.AcceptConfirmed(next);
                else Volatile.Write(ref _game,GameSession.Initialize(next,character));
            }
            catch(SessionCatalogChangedException) { RequiresReinitialization=true;Synchronization?.RequireReconciliation("catalog_conflict");throw; }
            catch(Exception e) when(e is ArgumentException or OverflowException) { throw new InvalidOperationException("Confirmed session state is invalid."); }
            IsStale=false;return;
        }
        // Temporary legacy composition for old inventory-view consumers; no separate rule implementation.
        var legacyNext=await client.LoadInventoryAsync(endpoint,token,character,ct).ConfigureAwait(false);
        if(Confirmed is not null && legacyNext.CharacterRevision<Confirmed.CharacterRevision) throw new InvalidOperationException("Inventory revision is older than the last confirmed state.");
        if(afterMutation is not null && legacyNext.CharacterRevision<=afterMutation) throw new InvalidOperationException("Equipment confirmation is not current. Refresh before another change.");
        _legacyConfirmed=legacyNext;IsStale=false;
    }
    public async Task<bool> InitializeAsync(bool reinitialize=false,CancellationToken ct=default)
    {
        if(!reinitialize && Game is not null) return true;
        if(reinitialize && Synchronization is { CanReinitialize:false }) { _status="Resolve or explicitly reconcile pending equipment first.";return false; }
        if(!useBootstrap) return await RefreshAsync(ct).ConfigureAwait(false);
        if(Interlocked.CompareExchange(ref _operation,1,0)!=0) return false;
        try
        {
            var next=await client.LoadBootstrapAsync(endpoint,token,character,ct).ConfigureAwait(false);
            var candidate=GameSession.Initialize(next,character);
            Volatile.Write(ref _game,candidate);RequiresReinitialization=false;IsStale=false;
            Volatile.Write(ref _sync,new EquipmentSynchronization(candidate,(request,cancel)=>client.SetEquipmentAsync(endpoint,token,character,request,cancel)));
            Status="Session initialized. Inventory is available locally.";return true;
        }
        catch(Exception e) when(e is InvalidOperationException or ArgumentException or OverflowException)
        { IsStale=true;Status="Session unavailable: "+e.Message;return false; }
        finally { Interlocked.Exchange(ref _operation,0); }
    }
    public async Task<bool> RefreshAsync(CancellationToken ct=default)
    {
        if(AdvancedBusy)return false;
        if(Synchronization is { CanReinitialize:false }) { _status="Resolve pending changes before refresh.";return false; }
        if(Interlocked.CompareExchange(ref _operation,1,0)!=0) return false;
        Status="Loading your belongings…";
        try { await Fetch(ct).ConfigureAwait(false);Status="Your equipment is up to date.";return true; }
        catch(InvalidOperationException e) { IsStale=true;Status=e.Message;return false; }
        finally { Interlocked.Exchange(ref _operation,0); }
    }
    public bool CanEquip(Guid owned,string? target)
    {
        if(Game is { } local) return MutationsAllowed && local.CanEquip(new(owned,target));
        if(Busy || IsStale || RequiresReinitialization || !MutationsAllowed || Confirmed is null) return false;
        if(Game is { } game) return game.CanEquip(new(owned,target));
        var item=Confirmed.Items.SingleOrDefault(x=>x.OwnedItemId==owned);if(item is null) return false;
        if(target is null) return item.IsEquipped;
        if(item.IsEquipped || item.Stackable || item.Quantity!=1 || item.EquipSlot!=target || item.Category is not ("weapon" or "armor")) return false;
        if(target=="off_hand" && Confirmed.Items.Any(x=>x.IsEquipped && x.EquippedSlot=="main_hand" && x.HandRequirement==2)) return false;
        if(target=="main_hand" && item.HandRequirement==2 && Confirmed.Equipment.Any(x=>x.Slot=="off_hand")) return false;
        return true;
    }
    public async Task<bool> ChangeAsync(Guid owned,string? target,CancellationToken ct=default)
    {
        if(Game is { } local) {
            _advancedMessage=false;
            if(!CanEquip(owned,target)) return false;
            local.ApplyLocal(new(owned,target));LocalChanged?.Invoke();return true;
        }
        if(!CanEquip(owned,target) || Interlocked.CompareExchange(ref _operation,1,0)!=0) return false;
        var current=Confirmed!;var item=current.Items.Single(x=>x.OwnedItemId==owned);Status="Confirming equipment change…";
        try {
            if(target is null) await client.UnequipAsync(endpoint,token,character,item.EquippedSlot!,current.CharacterRevision,ct).ConfigureAwait(false);
            else await client.EquipAsync(endpoint,token,character,owned,target,current.CharacterRevision,ct).ConfigureAwait(false);
            IsStale=true;await Fetch(ct,current.CharacterRevision).ConfigureAwait(false);Status="Equipment updated. Ready for your next encounter.";return true;
        }
        catch(InventoryRevisionConflictException) {
            IsStale=true;
            try { await Fetch(ct).ConfigureAwait(false);Status="Equipment changed elsewhere. Refreshed — choose again."; }
            catch(InvalidOperationException e) { Status="Revision conflict. "+e.Message; }
            return false;
        }
        catch(InvalidOperationException e) { IsStale=true;Status=e.Message;return false; }
        finally { Interlocked.Exchange(ref _operation,0); }
    }
    public Task SynchronizeAsync(bool retry=false,CancellationToken ct=default)=>AdvancedBusy?Task.CompletedTask:Synchronization?.RequestSync(retry,ct)??Task.CompletedTask;
    public void Advance(TimeSpan elapsed){if(!AdvancedBusy)Synchronization?.Advance(elapsed);}
    public Task<bool> ShutdownAsync(TimeSpan budget)=>Synchronization?.ShutdownAsync(budget)??Task.FromResult(true);
    public async Task<bool> DiscardRejectedAndReconcileAsync(CancellationToken ct=default)
    {
        // This explicit UI action is available only after a definitive non-commit response.
        // Unknown outcomes retain their original request and cannot be discarded here.
        if(Synchronization is not { CanDiscardRejected:true } || Busy) return false;
        if(Interlocked.CompareExchange(ref _operation,1,0)!=0) return false;
        try {
            var b=await client.LoadBootstrapAsync(endpoint,token,character,ct).ConfigureAwait(false);
            var next=GameSession.Initialize(b,character);
            Volatile.Write(ref _game,next);
            Volatile.Write(ref _sync,new EquipmentSynchronization(next,(r,c)=>client.SetEquipmentAsync(endpoint,token,character,r,c)));
            RequiresReinitialization=false;IsStale=false;return true;
        }
        catch(InvalidOperationException) { return false; }
        finally { Interlocked.Exchange(ref _operation,0); }
    }
}
