#nullable enable
using System;
using HttpClient = System.Net.Http.HttpClient;
using System.Threading;
using Godot;
using Ashenfall.Combat;
using Ashenfall.Inventory;
using Ashenfall.UI;

namespace Ashenfall.Characters;

/// <summary>Starts a fresh encounter only after accepting a character snapshot.</summary>
public partial class CharacterPersistencePreview : Node
{
    [Export] public PackedScene? AdventureScene { get; set; }
    [Export(PropertyHint.Range,"1,300,1")] public float EquipmentAutosaveSeconds { get; set; }=15;
    public PersistedGameplaySnapshot? PinnedSnapshot { get; private set; }
    private readonly HttpClient _http = PersistedCharacterClient.CreateHttpClient();
    private readonly CancellationTokenSource _lifetime = new();
    private Label? _status;
    private Button? _retry;
    private bool _loading;
    private InventoryWindow? _inventory;
    private InventorySession? _inventorySession;
    private Node? _adventure;
    private long _appliedVersion;
    private Ashenfall.Domain.GameSession? _appliedGame;
    private bool _previousInput;
    private Window? _window;
    private bool _previousAutoAcceptQuit,_closing;

    public override void _Ready()
    {
        _previousAutoAcceptQuit=GetTree().AutoAcceptQuit;GetTree().AutoAcceptQuit=false;
        _window=GetWindow();_window.CloseRequested+=OnCloseRequested;
        var layer = new CanvasLayer();
        AddChild(layer);
        _status = new Label { Text = "Loading authoritative character snapshot...", Position = new Vector2(20, 140), MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(_status);
        _retry = new Button { Text = "Retry", Position = new Vector2(20, 220), Visible = false };
        _retry.Pressed += () => { if (!_loading && PinnedSnapshot is null) _ = LoadAsync(_adventure is not null); };
        layer.AddChild(_retry);
        _inventory=GD.Load<PackedScene>("res://scenes/ui/InventoryWindow.tscn").Instantiate<InventoryWindow>();
        AddChild(_inventory);_inventory.ModalChanged=OnInventoryModal;
        _inventory.BeginEncounter=()=> { if(!_loading && PinnedSnapshot is null) _=LoadAsync(true); };
        _retry.Text="Enter encounter / retry";
        // Loading the playable world must not depend on opening the pack or pressing its entry button.
        _ = LoadAsync(false);
    }

    private static (Uri Url,string Token,Guid Character) Configuration()
    {
        if(!OS.IsDebugBuild()) throw new InvalidOperationException("Character preview is available in development builds only.");
        var url=System.Environment.GetEnvironmentVariable("ASHENFALL_CHARACTER_API_URL");
        var token=System.Environment.GetEnvironmentVariable("ASHENFALL_CHARACTER_DEV_TOKEN");
        var id=System.Environment.GetEnvironmentVariable("ASHENFALL_CHARACTER_ID");
        if(!Uri.TryCreate(url,UriKind.Absolute,out var endpoint) || !Guid.TryParse(id,out var character) || string.IsNullOrWhiteSpace(token)) throw new InvalidOperationException("Set the local character API URL, character ID and development token.");
        return(endpoint,token,character);
    }

    private void OnInventoryModal(bool open)
    {
        if(_adventure is null || !GodotObject.IsInstanceValid(_adventure)) return;
        var actor=_adventure.GetNode<PlayerController>("World/FutureActors/Player");
        if(open) { _previousInput=actor.InputEnabled;actor.CancelPointerOrders();actor.InputEnabled=false; }
        else { actor.CancelPointerOrders();actor.InputEnabled=_previousInput && _adventure.GetNode<HealthComponent>("World/FutureActors/Player/Health").IsAlive && !_adventure.GetNode<PlayerMeleeController>("PlayerMelee").Defeated;_=_inventorySession?.SynchronizeAsync(ct:_lifetime.Token); }
    }
    public override void _Process(double delta)
    {
        if(_inventorySession is null || _adventure is null) return;
        var health=_adventure.GetNode<HealthComponent>("World/FutureActors/Player/Health");
        _inventorySession.MutationsAllowed=health.IsAlive && !_loading && !_closing;
        _inventorySession.Advance(TimeSpan.FromSeconds(delta));
        ApplyCurrentProfile();
    }
    private void ApplyCurrentProfile()
    {
        if(_adventure is null || _inventorySession is null) return;
        var health=_adventure.GetNode<HealthComponent>("World/FutureActors/Player/Health");
        var game=_inventorySession.Game;
        if(game is not null && (game!=_appliedGame || game.StateVersion!=_appliedVersion))
        {
            var state=game.State;health.MaximumHealth=state.EffectiveStats.MaxHealth;
            var damage=_adventure.GetNode<MeleeDamageController>("MeleeDamage");damage.Damage=state.EffectiveStats.Damage;
            damage.UpdateAuthoritativeDamage(state.Combat.MinDamage,state.Combat.MaxDamage,(double)state.Combat.CriticalChancePercent,(double)state.Combat.CriticalDamageBonusPercent);
            _appliedGame=game;_appliedVersion=game.StateVersion;
        }
    }

    private async System.Threading.Tasks.Task LoadAsync(bool startEncounter)
    {
        _loading = true;
        if(_inventorySession?.Busy==true) { _loading=false;return; }
        if(startEncounter && _inventorySession?.Synchronization is { CanReinitialize:false })
        { _=_inventorySession.SynchronizeAsync(ct:_lifetime.Token);_status!.Text="Save or reconcile pending equipment before entering.";_loading=false;return; }
        if(_inventorySession is not null) _inventorySession.MutationsAllowed=false;
        _inventory?.SetLaunchPending(true);
        if (_retry is not null) _retry.Visible = false;
        if (_status is not null) _status.Text = "Loading authoritative character snapshot...";
        try
        {
            var configuration=Configuration();
            if (_inventorySession is null)
            {
                _inventorySession = new InventorySession(new PersistedCharacterClient(_http), configuration.Url, configuration.Token, configuration.Character);
                _inventorySession.LocalChanged+=ApplyCurrentProfile;
                _inventory!.Bind(_inventorySession);
            }
            if(!await _inventorySession.InitializeAsync(reinitialize:startEncounter,ct:_lifetime.Token))
                throw new InvalidOperationException(_inventorySession.Status);
            if(_inventorySession.Synchronization is { } sync)
                sync.AutosaveInterval=TimeSpan.FromSeconds(EquipmentAutosaveSeconds is >=1 and <=300?EquipmentAutosaveSeconds:15);
            var snapshot = _inventorySession.Confirmed?.GameplaySnapshot ?? throw new InvalidOperationException("A V2 game session is required.");
            if (!GodotObject.IsInstanceValid(this) || !IsInsideTree()) return;
            if (AdventureScene is null) throw new InvalidOperationException("Encounter scene is missing.");
            var adventure = AdventureScene.Instantiate<Node>();
            try
            {
                var health = adventure.GetNodeOrNull<HealthComponent>("World/FutureActors/Player/Health") ?? throw new InvalidOperationException("Player health is missing.");
                var damage = adventure.GetNodeOrNull<MeleeDamageController>("MeleeDamage") ?? throw new InvalidOperationException("Player damage is missing.");
                health.MaximumHealth = snapshot.EffectiveStats.MaxHealth;
                damage.Damage = snapshot.EffectiveStats.FixedDamage;
                damage.UseFixedDamageOnly = true;
                if (snapshot.SchemaVersion == 2)
                    damage.ConfigureAuthoritativeDamage(snapshot.EffectiveStats.MinDamage!.Value, snapshot.EffectiveStats.MaxDamage!.Value,
                        snapshot.EffectiveStats.CriticalChancePercent!.Value, snapshot.EffectiveStats.CriticalDamageBonusPercent!.Value);
                if (!startEncounter)
                {
                    // Reuse the existing world for preparation, without allowing combat before entry.
                    adventure.GetNode("FallenGuardian").ProcessMode = ProcessModeEnum.Disabled;
                    adventure.GetNode<MeleeTarget>("FallenGuardian/MeleeTarget").Targetable = false;
                    adventure.GetNode("EnemyMeleeDamage").ProcessMode = ProcessModeEnum.Disabled;
                }
            }
            catch { adventure.Free(); throw; }
            // Close against the old world first, restoring its modal process state before replacement.
            _inventory!.SetOpen(false);
            if (_adventure is not null) { RemoveChild(_adventure); _adventure.QueueFree(); }
            PinnedSnapshot = startEncounter ? snapshot : null;
            _adventure=adventure;
            AddChild(adventure);
            adventure.GetNode<HealthComponent>("World/FutureActors/Player/Health").Died+=()=> { if(_inventorySession is not null) _inventorySession.MutationsAllowed=false; };
            _inventory.SetEncounterStarted(startEncounter);
            if (_retry is not null) _retry.Visible = !startEncounter;
            if (_status is not null) _status.Text = $"Character: {snapshot.CharacterId}  |  Revision: {snapshot.CharacterRevision}\nLevel: {snapshot.EffectiveStats.Level}  |  Max HP: {snapshot.EffectiveStats.MaxHealth}  |  Fixed damage: {snapshot.EffectiveStats.FixedDamage}\n" +
                (startEncounter ? "Catalog pinned | I - Inventory | Local equipment active" : "Camp | I - Inventory | Enter encounter when ready");
        }
        catch (OperationCanceledException) { }
        catch (InvalidOperationException e)
        {
            if (GodotObject.IsInstanceValid(this) && IsInsideTree() && _status is not null) { _status.Text = "Encounter unavailable: " + e.Message; if (_retry is not null) _retry.Visible = true;if(GodotObject.IsInstanceValid(_inventory)) _inventory!.ShowEncounterFailure(e.Message); }
        }
        finally { _loading = false;if(PinnedSnapshot is null && _inventorySession is not null) _inventorySession.MutationsAllowed=true;if(GodotObject.IsInstanceValid(_inventory) && _inventory!.IsInsideTree()) _inventory.SetLaunchPending(false); }
    }

    private async void OnCloseRequested()
    {
        if(_closing) return;_closing=true;
        if(_inventorySession is not null) { _inventorySession.MutationsAllowed=false;await _inventorySession.ShutdownAsync(TimeSpan.FromSeconds(2)); }
        if(GodotObject.IsInstanceValid(this) && IsInsideTree()) GetTree().Quit();
    }
    public override void _ExitTree()
    {
        if(GodotObject.IsInstanceValid(_window)) _window!.CloseRequested-=OnCloseRequested;
        GetTree().AutoAcceptQuit=_previousAutoAcceptQuit;
        _lifetime.Cancel();
        if(_closing) { _http.Dispose();_lifetime.Dispose(); } else _=FinishShutdown();
    }
    private async System.Threading.Tasks.Task FinishShutdown()
    { try { if(_inventorySession is not null) await _inventorySession.ShutdownAsync(TimeSpan.FromSeconds(2)); } finally { _http.Dispose();_lifetime.Dispose(); } }
}
