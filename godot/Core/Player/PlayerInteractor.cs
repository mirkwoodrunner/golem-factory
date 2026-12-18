using GolemFactory.Settings;
using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Belts;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Events;
using GolemFactory.Golems;
using GolemFactory.PunchCards;
using GolemFactory.Steam;
using GolemFactory.Supply;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Player
{
    /// <summary>What an interaction popup is saying, which decides its colour in the scene.</summary>
    public enum InteractionPopupKind
    {
        /// <summary>Something good happened: a harvest, an order, a craft, a placement.</summary>
        Gain,

        /// <summary>Nothing happened, said quietly: depleted, can't pay, no Coke.</summary>
        Refused,
    }

    /// <summary>A caption rising from a point in the world.</summary>
    public readonly struct InteractionPopup
    {
        public readonly Vector3 Position;
        public readonly string Text;
        public readonly InteractionPopupKind Kind;

        /// <summary>How high above <see cref="Position"/> it starts, in world units.</summary>
        public readonly float Height;

        public InteractionPopup(Vector3 position, string text, InteractionPopupKind kind, float height)
        {
            Position = position;
            Text = text;
            Kind = kind;
            Height = height;
        }
    }

    /// <summary>
    /// Finds the nearest interactable -- a node to harvest, a station to build at, a golem to
    /// program, a boiler to fuel, a crate to collect from -- and acts on it with [E]. Also owns [G]
    /// (carry a golem), the context-shared [R], and the Hand-Crank Bench's held [E].
    ///
    /// <para>
    /// PORTED FROM Unity's MonoBehaviour of the same name (milestone G2c). The selection itself
    /// was already pure (<see cref="InteractionTargeting.SelectNearest"/>); every other rule is
    /// the Unity one, with its reasoning kept. The engine glue became:
    /// </para>
    /// <list type="bullet">
    ///   <item>transform.position -> <see cref="Position"/>, in world units (one per cell at the
    ///   default cell size). A golem stands at its cell's centre, a building at its cell's, a
    ///   node marker at its own <see cref="ResourceNodeMarker.Position"/>.</item>
    ///   <item>FindObjectsByType -> providers the scene hands over
    ///   (<see cref="ConfigureWorld"/>). Stations, benches, boilers and depots are reached as
    ///   parts of the buildings provided.</item>
    ///   <item>OnEnable/OnDisable -> <see cref="Attach"/>/<see cref="Detach"/>.</item>
    ///   <item>Input -> verbs (<see cref="Interact"/>, <see cref="RotateKey"/>,
    ///   <see cref="ToggleCarryGolem"/>, <see cref="SetInteractHeld"/>), Update ->
    ///   <see cref="Poll"/>.</item>
    ///   <item>The prompt view -> <see cref="CurrentPrompt"/>/<see cref="CurrentAffordance"/>/
    ///   <see cref="PromptPosition"/>; FloatingPopup -> <see cref="PopupRaised"/>; the panels ->
    ///   <see cref="IConstructionScreen"/>, <see cref="IWorkbenchScreen"/>, <see cref="IScreen"/>.</item>
    /// </list>
    /// </summary>
    public sealed class PlayerInteractor
    {
        // How high above a target a popup starts. The default clears the interaction caption,
        // which anchors to the same point. The second height exists for the one case that
        // spawns two captions at once (a recipe with a byproduct): at one height they rise as a
        // single smudge, a line apart they read as two goods.
        public const float PopupHeight = 1.5f;
        public const float SecondaryPopupHeight = 0.95f;

        // A carried golem rides slightly above the player so it is obvious it is in hand and
        // not working -- and is selected from there, as Unity's transform was.
        private static readonly Vector3 CarryOffset = new Vector3(0f, 0.55f, 0f);

        private static readonly Vector3 Parked =
            new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);

        private float _interactRange = 1.5f;
        private StorageBufferRegistry _stockpile;
        private string _stockpileBufferId = "FactoryStockpile";
        private IConstructionScreen _constructionScreen;
        private IWorkbenchScreen _workbench;
        private IScreen _managementScreen;
        private ScreenCoordinator _screens;
        private IPackScreen _packScreen;
        private ICrateScreen _crateScreen;

        /// <summary>The key that opens the inventory, as a prompt names it.</summary>
        public static string InventoryKeyLabel => KeyNames.Inventory;

        // Rotating an already-placed golem. "Golems cannot pivot" is a rule about *runtime
        // execution* -- nothing in a program may turn the golem mid-cycle -- not about the
        // player repositioning one between runs, which is the core spatial puzzle.
        private BuildModeController _buildMode;

        // Moving a placed golem: the player walks to the tile they want and carries the golem
        // there. GridMap is the simulation truth for occupancy.
        private GridMap _gridMap;
        private GridCoordinateConverter _converter = new GridCoordinateConverter(new Vector2(1f, 1f));

        // Where things stand on screen, when the scene knows better than the grid. Unity read
        // every interactable's transform.position, which is NOT always its cell -- a carried
        // golem rides with the player -- so the scene can answer for any object; null means
        // "use its cell".
        private Func<object, Vector3?> _positionOf;

        // What the scene says exists. Unity found these with FindObjectsByType.
        private Func<IEnumerable<ResourceNodeMarker>> _markerSource;
        private Func<IEnumerable<PlaceableBuilding>> _buildingSource;
        private Func<IEnumerable<GolemEntity>> _golemSource;

        // The snapshot RefreshInteractables takes, and the per-kind positions refilled from it.
        private ResourceNodeMarker[] _nodeMarkers = new ResourceNodeMarker[0];
        private GolemConstructionStation[] _stations = new GolemConstructionStation[0];
        private GolemEntity[] _golems = new GolemEntity[0];
        // Every Coke holder the hands reach: boilers, Slag Heaps, Scrap Recyclers (ICokeHolder).
        private ICokeHolder[] _boilers = new ICokeHolder[0];
        private ICrate[] _depots = new ICrate[0];

        // The supply street (docs/supply-design.md): its empty spots are interactables of their
        // own; a bought cart is a marker like a stall. Optional: with no street, nothing here.
        private Func<SupplyStreet> _supply;
        private ISupplyScreen _supplyScreen;
        private CartSpot[] _spots = new CartSpot[0];
        private Vector3[] _spotPositions = new Vector3[0];

        // The City Office (docs/contracts-design.md §1): one interactable, reached from whichever
        // footprint cell is nearest the player. Optional: with no board, nothing here.
        private Contracts.ContractBoard _contracts;
        private Contracts.CityOfficeCrate _officeCrate;
        private Vector2Int[] _officeCells = new Vector2Int[0];
        private IContractScreen _contractScreen;
        private Vector3[] _officePositions = new Vector3[0];
        private HandCrankBench[] _benches = new HandCrankBench[0];
        private Vector2Int[] _boilerCells = new Vector2Int[0];
        private Vector2Int[] _depotCells = new Vector2Int[0];
        private Vector2Int[] _benchCells = new Vector2Int[0];
        private Vector3[] _nodePositions = new Vector3[0];
        private Vector3[] _stationPositions = new Vector3[0];
        private Vector3[] _golemPositions = new Vector3[0];
        private Vector3[] _boilerPositions = new Vector3[0];
        private Vector3[] _depotPositions = new Vector3[0];

        // The bench whose completed-craft tally is mirrored in _watchedCraftCount, held
        // alongside it so walking from one bench to another cannot make the second bench's
        // standing total look like a craft that just finished under the player's hand.
        private HandCrankBench _watchedBench;
        private int _watchedCraftCount;
        private bool _interactHeld;
        private bool _attached;

        /// <summary>Where the player stands, in world units. Unity's transform.position.</summary>
        public Vector3 Position { get; set; }

        /// <summary>
        /// Moves the player, and asks whatever draws them to follow (G10: the playtest kit walks
        /// the player out to the town square). Setting <see cref="Position"/> alone is overwritten
        /// by the Godot player node on its next frame, which feeds its own walker's position in;
        /// the node consumes this request first, with <see cref="TryTakeTeleport"/>.
        /// </summary>
        public void Teleport(Vector3 at)
        {
            Position = at;
            _pendingTeleport = at;
        }

        public bool TryTakeTeleport(out Vector3 at)
        {
            at = _pendingTeleport ?? default;
            bool pending = _pendingTeleport != null;
            _pendingTeleport = null;
            return pending;
        }

        private Vector3? _pendingTeleport;

        /// <summary>Raised for every popup Unity spawned.</summary>
        public event Action<InteractionPopup> PopupRaised;

        /// <summary>E took goods from a crate into the pack: the collect sound.</summary>
        public event Action Collected;

        // Set by Interact()/the Try* methods on failure, for the prompt or a test to surface.
        public string LastStatusMessage { get; private set; } = "";

        /// <summary>The pick the affordance is currently advertising.</summary>
        public InteractionPick CurrentPick { get; private set; } = InteractionPick.None;

        public InteractionAffordance CurrentAffordance { get; private set; } = InteractionAffordance.Hidden;

        /// <summary>The prompt text currently shown (empty when nothing is advertised).</summary>
        public string CurrentPrompt { get; private set; } = "";

        /// <summary>Where the prompt is anchored -- the advertised target -- when one is shown.</summary>
        public Vector3 PromptPosition { get; private set; }

        /// <summary>The golem currently in the player's hands, or null.</summary>
        public GolemEntity CarriedGolem { get; private set; }

        /// <summary>
        /// The bench the player is standing at, or null. Exposed so the HUD readout renders
        /// exactly the bench the crank would turn, rather than searching for one itself.
        /// </summary>
        public HandCrankBench NearestBench { get; private set; }

        /// <summary>
        /// What a stopped golem's problem is, as one line, or null for one that hasn't stopped.
        /// Wired by <c>SandboxWorld</c> to the hover card's state line; null leaves the prompt as it was.
        /// </summary>
        public Func<GolemEntity, string> GolemProblem { get; set; }

        // --- Wiring ----------------------------------------------------------------------------

        public void Configure(
            float interactRange, StorageBufferRegistry stockpile, string stockpileBufferId,
            IConstructionScreen constructionScreen, IWorkbenchScreen workbench)
        {
            _interactRange = interactRange;
            _stockpile = stockpile;
            _stockpileBufferId = stockpileBufferId;
            _constructionScreen = constructionScreen;
            _workbench = workbench;
        }

        /// <summary>
        /// The Pneumatic Post's store (crates-design §10): what the wallet spends after the pack,
        /// for building, ordering and loading by hand. Null (unwired) is the pack alone.
        /// </summary>
        public void ConfigurePost(string postBufferId) => _postBufferId = postBufferId;

        private string _postBufferId;

        /// <summary>
        /// Wires the affordance separately from Configure, so a scene that wants no prompt
        /// simply never calls it.
        /// </summary>
        public void ConfigureAffordance(IScreen managementScreen)
        {
            _managementScreen = managementScreen;
        }

        /// <summary>
        /// The full screens' coordinator: while any screen it knows is open, the world prompt
        /// hides, so a new screen gets that by registering (crates-design §6.7).
        /// </summary>
        public void ConfigureScreenCoordinator(ScreenCoordinator screens) => _screens = screens;

        /// <summary>
        /// The workshop's wall (docs/photo-milestones-design.md §3): its frames, where each hangs, and what E at one
        /// does. Optional: with none, the wall has nothing to point at.
        /// </summary>
        public void ConfigureWall(Func<IReadOnlyList<Album.WallFrame>> frames, Func<Album.WallFrame, Vector3> position,
            Func<Album.WallFrame, bool> open)
        {
            _frames = frames;
            _framePosition = position;
            _openFrame = open;
        }

        private Func<IReadOnlyList<Album.WallFrame>> _frames;
        private Func<Album.WallFrame, Vector3> _framePosition;
        private Func<Album.WallFrame, bool> _openFrame;
        private IReadOnlyList<Album.WallFrame> FramesNow => _frames?.Invoke();

        /// <summary>The screens [I] opens: the crate's at a crate, else the pack's. Null for one not built.</summary>
        public void ConfigureInventory(IPackScreen packScreen, ICrateScreen crateScreen)
        {
            _packScreen = packScreen ?? _packScreen;
            _crateScreen = crateScreen ?? _crateScreen;
        }

        /// <summary>The supply street, whose empty spots [E] opens and whose carts [I] opens.</summary>
        public void ConfigureSupply(Func<SupplyStreet> supply) => _supply = supply;

        /// <summary>The cart panel. Null keeps one already handed over.</summary>
        public void ConfigureSupplyScreen(ISupplyScreen screen) => _supplyScreen = screen ?? _supplyScreen;

        /// <summary>The City Office: its board, its crate, and its footprint. A disabled board (Creative) is no office.</summary>
        public void ConfigureOffice(Contracts.ContractBoard board, Contracts.CityOfficeCrate crate, IEnumerable<Vector2Int> cells)
        {
            bool live = board != null && board.Enabled;
            _contracts = live ? board : null;
            _officeCrate = live ? crate : null;
            _officeCells = live && cells != null ? new List<Vector2Int>(cells).ToArray() : new Vector2Int[0];
            _officePositions = new Vector3[_officeCells.Length > 0 ? 1 : 0];
        }

        /// <summary>
        /// Creative's office (docs/city-dressing-design.md §9): with no contracts to post, E there
        /// opens the "Dress the city" panel. Null, in a campaign game, leaves the office the board's.
        /// </summary>
        public void ConfigureDressing(Civic.CityDressing dressing, IEnumerable<Vector2Int> cells)
        {
            _dressing = _contracts == null ? dressing : null;
            if (_dressing != null && cells != null)
            {
                _officeCells = new List<Vector2Int>(cells).ToArray();
                _officePositions = new Vector3[_officeCells.Length > 0 ? 1 : 0];
            }
        }

        private Civic.CityDressing _dressing;
        private IDressingScreen _dressingScreen;

        /// <summary>The "Dress the city" panel. Null keeps one already handed over.</summary>
        public void ConfigureDressingScreen(IDressingScreen screen) => _dressingScreen = screen ?? _dressingScreen;

        /// <summary>
        /// The office's golem orders and the world's sale (docs/golem-sales-design.md §2.1): E at
        /// the office while carrying a golem the order wants sells it.
        /// </summary>
        public void ConfigureGolemOrders(Contracts.GolemOrderBoard orders, Func<GolemEntity, Contracts.GolemSaleResult> sell)
        {
            _golemOrders = orders != null && orders.Enabled ? orders : null;
            _sellGolem = sell;
        }

        private Contracts.GolemOrderBoard _golemOrders;
        private Func<GolemEntity, Contracts.GolemSaleResult> _sellGolem;

        /// <summary>Whether E at the office would sell the golem in the player's hands.</summary>
        public bool OfficeWouldSell =>
            CarriedGolem != null && _sellGolem != null && _golemOrders != null && _contracts != null && _contracts.IsOpen
            && _golemOrders.Wants(CarriedGolem.Program?.chassis?.name);

        /// <summary>The office's notice. Null keeps one already handed over.</summary>
        public void ConfigureContractScreen(IContractScreen screen) => _contractScreen = screen ?? _contractScreen;

        /// <summary>What exists to interact with. Unity found all of this with FindObjectsByType.</summary>
        public void ConfigureWorld(
            Func<IEnumerable<ResourceNodeMarker>> markers,
            Func<IEnumerable<PlaceableBuilding>> buildings,
            Func<IEnumerable<GolemEntity>> golems)
        {
            _markerSource = markers;
            _buildingSource = buildings;
            _golemSource = golems;
        }

        /// <summary>
        /// Where an interactable stands on screen, when that differs from its cell's centre --
        /// what Unity read from each transform. Return null to use the cell. Optional: without
        /// it a golem stands at its cell (or, carried, just above the player) and a building at
        /// its cell.
        /// </summary>
        public void ConfigurePositions(Func<object, Vector3?> positionOf) => _positionOf = positionOf;

        /// <summary>
        /// The build mode this interactor defers the shared R key to. Optional: with none
        /// wired, R always reaches a bench or a golem.
        /// </summary>
        public void ConfigureBuildMode(BuildModeController buildMode) => _buildMode = buildMode;

        /// <summary>Wires golem repositioning. Optional, like every other Configure* here.</summary>
        public void ConfigureGolemPlacement(GridMap gridMap, Vector2 cellSize)
        {
            _gridMap = gridMap;
            _converter = new GridCoordinateConverter(cellSize);
        }

        /// <summary>
        /// Takes the snapshot and starts listening for the world changing -- Unity's OnEnable.
        /// </summary>
        public void Attach()
        {
            RefreshInteractables();
            if (!_attached)
            {
                // The snapshot is of a world that keeps changing. Without this subscription it
                // was never taken again, so nothing the player built was ever interactable.
                EventBus.WorldInteractablesChanged += OnWorldInteractablesChanged;
                _attached = true;
            }
        }

        /// <summary>Stops listening -- Unity's OnDisable.</summary>
        public void Detach()
        {
            if (_attached)
            {
                EventBus.WorldInteractablesChanged -= OnWorldInteractablesChanged;
                _attached = false;
            }
            CurrentPrompt = "";
            CurrentAffordance = InteractionAffordance.Hidden;
        }

        // Re-scan wholesale rather than apply a delta: the lists are small, this fires only
        // when something is built or demolished, and a delta protocol would be a second source
        // of truth about what exists.
        private void OnWorldInteractablesChanged(WorldInteractablesChangedEvent e) => RefreshInteractables();

        /// <summary>True while a layout is being built piece by piece: one more event follows the last piece.</summary>
        public Func<bool> HoldRefresh { get; set; }

        /// <summary>Re-reads what exists from the providers.</summary>
        public void RefreshInteractables()
        {
            if (HoldRefresh?.Invoke() == true)
            {
                return;
            }
            _nodeMarkers = Snapshot(_markerSource);
            _golems = Snapshot(_golemSource);
            // A spot that can't take a cart yet (the Docks' quay while shut) is no target.
            SupplyStreet street = _supply?.Invoke();
            _spots = street?.Spots.Where(s => s.IsEmpty && street.IsOpen(s)).ToArray() ?? new CartSpot[0];
            _spotPositions = Resize(_spotPositions, _spots.Length);

            var stations = new List<GolemConstructionStation>();
            var boilers = new List<ICokeHolder>();
            var boilerCells = new List<Vector2Int>();
            var depots = new List<ICrate>();
            var depotCells = new List<Vector2Int>();
            var benches = new List<HandCrankBench>();
            var benchCells = new List<Vector2Int>();
            foreach (PlaceableBuilding building in Snapshot(_buildingSource))
            {
                if (building == null || building.IsRemoved)
                {
                    continue;
                }

                GolemConstructionStation station = building.GetPart<GolemConstructionStation>();
                if (station != null)
                {
                    stations.Add(station);
                }

                ICokeHolder boiler = building.GetPart<ICokeHolder>();
                if (boiler != null)
                {
                    boilers.Add(boiler);
                    boilerCells.Add(building.Cell);
                }

                // Depots and masts alike: every crate is collected the same way (crates-design §4.2).
                ICrate depot = building.GetPart<ICrate>();
                if (depot != null)
                {
                    depots.Add(depot);
                    depotCells.Add(building.Cell);
                }

                HandCrankBench bench = building.GetPart<HandCrankBench>();
                if (bench != null)
                {
                    benches.Add(bench);
                    benchCells.Add(building.Cell);
                }
            }

            _stations = stations.ToArray();
            _boilers = boilers.ToArray();
            _boilerCells = boilerCells.ToArray();
            _depots = depots.ToArray();
            _depotCells = depotCells.ToArray();
            _benches = benches.ToArray();
            _benchCells = benchCells.ToArray();

            _nodePositions = Resize(_nodePositions, _nodeMarkers.Length);
            _stationPositions = Resize(_stationPositions, _stations.Length);
            _golemPositions = Resize(_golemPositions, _golems.Length);
            _boilerPositions = Resize(_boilerPositions, _boilers.Length);
            _depotPositions = Resize(_depotPositions, _depots.Length);
        }

        private static T[] Snapshot<T>(Func<IEnumerable<T>> source) =>
            source == null ? new T[0] : new List<T>(source()).ToArray();

        private static Vector3[] Resize(Vector3[] array, int length) =>
            array.Length == length ? array : new Vector3[length];

        // --- Positions ---------------------------------------------------------------------------

        private Vector3 CellCentre(Vector2Int cell) => _converter.CellToWorldCenter(cell);

        // The scene's answer first, then the grid's.
        private Vector3 Resolve(object thing, Vector2Int cell) =>
            _positionOf?.Invoke(thing) ?? CellCentre(cell);

        /// <summary>Where a golem is, as the player sees it: its cell, or riding above the player.</summary>
        public Vector3 PositionOf(GolemEntity golem) =>
            _positionOf?.Invoke(golem)
            ?? (golem == CarriedGolem ? Position + CarryOffset : CellCentre(golem.Cell));

        // Removed things are parked at +infinity, so a stale snapshot is never *wrong* -- it just
        // keeps an entry one refresh longer than it should.
        private void FillPositions()
        {
            for (int i = 0; i < _nodeMarkers.Length; i++)
            {
                _nodePositions[i] = _nodeMarkers[i] != null ? _nodeMarkers[i].Position : Parked;
            }
            for (int i = 0; i < _stations.Length; i++)
            {
                _stationPositions[i] = _stations[i] != null ? Resolve(_stations[i], _stations[i].Cell) : Parked;
            }
            FillGolemPositions();
            for (int i = 0; i < _boilers.Length; i++)
            {
                _boilerPositions[i] = _boilers[i] != null ? Resolve(_boilers[i], _boilerCells[i]) : Parked;
            }
            for (int i = 0; i < _depots.Length; i++)
            {
                _depotPositions[i] = _depots[i] != null ? Resolve(_depots[i], _depotCells[i]) : Parked;
            }
            // A spot stands where its cart would: a cart's marker sits on the cell's own point.
            for (int i = 0; i < _spots.Length; i++)
            {
                _spotPositions[i] = _spots[i] != null && _spots[i].IsEmpty ? SpotPosition(_spots[i]) : Parked;
            }
            if (_officePositions.Length > 0)
            {
                _officePositions[0] = OfficePosition();
            }
        }

        // The footprint cell nearest the player, so E reaches the office from any side.
        private Vector3 OfficePosition()
        {
            Vector3 best = Parked;
            float bestSqr = float.PositiveInfinity;
            foreach (Vector2Int cell in _officeCells)
            {
                Vector3 at = CellCentre(cell);
                float sqr = (at - Position).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = at;
                }
            }
            return best;
        }

        private static Vector3 SpotPosition(CartSpot spot) => new Vector3(spot.Cell.x, spot.Cell.y, 0f);

        private void FillGolemPositions()
        {
            for (int i = 0; i < _golems.Length; i++)
            {
                GolemEntity golem = _golems[i];
                _golemPositions[i] = golem != null && !golem.IsRemoved ? PositionOf(golem) : Parked;
            }
        }

        // --- R and G -------------------------------------------------------------------------------

        /// <summary>
        /// The R key, shared three ways and decided by context rather than by a mode: with a
        /// placeable or a layout in hand it turns the ghost (build mode takes it), standing at a bench it
        /// changes what the bench makes, and otherwise it turns the golem you are next to.
        ///
        /// <para>
        /// A bench wins over a golem because you can only be at one of them, and if you are
        /// standing at a bench you are cranking, not rotating something behind you.
        /// </para>
        /// </summary>
        public bool RotateKey()
        {
            if (_buildMode != null && _buildMode.TakesRotateKey)
            {
                return false;
            }

            // A golem in your hands is the one R means, ahead of a bench or a nearer golem: you
            // are turning it to see where it will face before you set it down.
            if (CarriedGolem != null)
            {
                return RotateCarriedGolem();
            }

            HandCrankBench bench = SelectNearestBench(_interactRange);
            if (bench != null)
            {
                bench.CycleRecipe();
                LastStatusMessage = bench.SelectedRecipe != null
                    ? $"Bench set to {bench.SelectedRecipe.name}."
                    : "This bench has nothing it can make.";
                return true;
            }

            return RotateNearestGolem();
        }

        /// <summary>
        /// The [G] key: pick up the golem you are standing next to, or -- if already carrying
        /// one -- put it down on the tile you are standing on.
        /// </summary>
        /// <remarks>
        /// Carry/drop rather than a single "summon the nearest golem here" action, which is what
        /// this originally was and which turned out to be genuinely ambiguous: with two golems in
        /// play, the golem already placed nearby was usually nearer than the new one at the
        /// station, so the wrong golem moved. Picking up explicitly removes the guess.
        /// </remarks>
        public bool ToggleCarryGolem() => CarriedGolem != null ? TryDropCarriedGolem() : TryPickUpNearestGolem();

        public bool TryPickUpNearestGolem()
        {
            // Arm's reach, like every other interaction -- you pick up the golem you are
            // standing next to, which is the disambiguation.
            GolemEntity golem = SelectNearestGolem(_interactRange);
            if (golem == null)
            {
                LastStatusMessage = "No golem in range to pick up.";
                return false;
            }

            Vector3 at = PositionOf(golem);
            CarriedGolem = golem;
            golem.SetHeld(true);
            LastStatusMessage = $"Carrying {UI.GolemNames.Short(golem)}. [{KeyNames.Carry}] to set it down.";
            Popup(at, "Carrying " + UI.GolemNames.Short(golem), InteractionPopupKind.Gain);
            return true;
        }

        /// <summary>
        /// The tile [G] would set the carried golem down on -- the one under the player's feet --
        /// or null when not carrying. The landing preview draws this, and the drop uses it, so
        /// the outline can never promise a tile the golem does not land on. (The carried sprite
        /// rides half a tile above the player, so it is NOT a guide to where it lands.)
        /// </summary>
        public Vector2Int? CarryDropCell => CarriedGolem != null ? PlayerCell : (Vector2Int?)null;

        /// <summary>The tile under the player's feet, by the same converter everything else uses.</summary>
        public Vector2Int PlayerCell => _converter.WorldToCell(Position);

        /// <summary>Whether [G] would refuse to set the carried golem down where it stands.</summary>
        public bool CarryDropBlocked => CarryDropCell is Vector2Int cell && IsDropBlocked(cell);

        // GridMap is the simulation truth for occupancy. Dropping a golem inside a depot would
        // give it that depot's tile as its own, so its source/target would read the depot's
        // neighbours instead of the ones the player was aiming at.
        private bool IsDropBlocked(Vector2Int cell) =>
            (_gridMap != null && _gridMap.IsOccupied(cell)) || OtherGolemOn(cell) != null;

        // Golems are NOT GridMap occupants (root CLAUDE.md), so "is a golem standing here" is a
        // scan. Two golems on one tile share a source and a target, and the landing preview
        // showed that tile as fine (from review).
        private GolemEntity OtherGolemOn(Vector2Int cell)
        {
            foreach (GolemEntity golem in _golemSource?.Invoke() ?? _golems)
            {
                if (golem != null && golem != CarriedGolem && !golem.IsRemoved && !golem.IsHeld && golem.Cell == cell)
                {
                    return golem;
                }
            }
            return null;
        }

        public bool TryDropCarriedGolem()
        {
            GolemEntity golem = CarriedGolem;
            if (golem == null)
            {
                return false;
            }

            Vector2Int cell = CarryDropCell.Value;
            GolemEntity standing = OtherGolemOn(cell);
            if (standing != null)
            {
                LastStatusMessage = $"{UI.GolemNames.Short(standing)} is already standing on this tile.";
                Popup(Position, "Tile occupied", InteractionPopupKind.Refused);
                return false;
            }
            if (IsDropBlocked(cell))
            {
                LastStatusMessage = "Something is already built on this tile.";
                Popup(Position, "Tile occupied", InteractionPopupKind.Refused);
                return false;
            }

            golem.SetPlacement(cell, golem.Facing);
            golem.SetHeld(false);
            CarriedGolem = null;

            LastStatusMessage = $"{UI.GolemNames.Short(golem)} placed at {UI.TileNames.Cell(cell)}.";
            Popup(Position, "Placed " + UI.GolemNames.Short(golem), InteractionPopupKind.Gain);
            return true;
        }

        // Nearest golem within a radius, reusing the same pure selector the routing highlight
        // uses so "the golem the game is talking about" is decided one way, not two.
        private GolemEntity SelectNearestGolem(float range)
        {
            FillGolemPositions();
            int index = RoutingFocus.SelectNearestIndex(Position, _golemPositions, range);
            return index >= 0 && index < _golems.Length ? _golems[index] : null;
        }

        /// <summary>Turns the golem in the player's hands one step clockwise, before it is set down.</summary>
        public bool RotateCarriedGolem()
        {
            GolemEntity golem = CarriedGolem;
            if (golem == null)
            {
                return false;
            }

            Facing rotated = FacingUtility.RotateClockwise(golem.Facing);
            golem.SetFacing(rotated);
            LastStatusMessage = $"{UI.GolemNames.Short(golem)} will face {FacingVisuals.Describe(rotated)}.";
            Popup(PositionOf(golem), "Facing " + FacingVisuals.Describe(rotated), InteractionPopupKind.Gain);
            return true;
        }

        /// <summary>
        /// Turns the nearest in-range golem one step clockwise. This is the move that makes
        /// facing a puzzle rather than a fact about where you happened to build.
        /// </summary>
        public bool RotateNearestGolem()
        {
            // The nearest GOLEM, not the winner of the multi-kind [E] pick. Those differ
            // constantly and the difference is fatal here: a golem is almost always placed right
            // next to the node it pulls from, so the node usually wins the combined pick and
            // rotation would refuse with "no golem in range" while the player stands next to one.
            GolemEntity golem = SelectNearestGolem(_interactRange);
            if (golem == null)
            {
                LastStatusMessage = "No golem in range to rotate.";
                return false;
            }

            Facing rotated = FacingUtility.RotateClockwise(golem.Facing);
            golem.SetFacing(rotated);
            LastStatusMessage = $"{UI.GolemNames.Short(golem)} now faces {FacingVisuals.Describe(rotated)}.";
            Popup(PositionOf(golem), "Facing " + FacingVisuals.Describe(rotated), InteractionPopupKind.Gain);
            return true;
        }

        // --- Per frame -----------------------------------------------------------------------------

        /// <summary>
        /// Whether [E] is held right now -- the Hand-Crank Bench's input. Held, not tapped: §9's
        /// manual era has to cost the player's attention, or it is just a slower golem that
        /// needs no supervision.
        /// </summary>
        public void SetInteractHeld(bool held) => _interactHeld = held;

        /// <summary>
        /// Unity's Update: drops a carried golem that was removed some other way, re-selects the
        /// affordance, and drives the crank.
        /// </summary>
        public void Poll()
        {
            if (CarriedGolem != null && CarriedGolem.IsRemoved)
            {
                CarriedGolem = null;
            }

            RefreshAffordance();
            DriveHandCrank();
        }

        /// <summary>
        /// Sets the flag the bench reads. Polled rather than event-driven because "is the key
        /// down right now" is a state, and the bench accrues on SIMULATION ticks -- this only
        /// sets the flag, and <c>HandCrankBench.Tick</c> decides what a tick of cranking is worth.
        /// Every other bench is cleared, so walking away from a half-turned crank stops it.
        /// </summary>
        private void DriveHandCrank()
        {
            HandCrankBench nearest = SelectNearestBench(_interactRange);
            NearestBench = nearest;
            ReportFinishedCrafts(nearest);

            for (int i = 0; i < _benches.Length; i++)
            {
                if (_benches[i] != null)
                {
                    _benches[i].IsCranking = _benches[i] == nearest && _interactHeld;
                }
            }
        }

        /// <summary>
        /// The "+1 Coke" confirmation a finished hand-crank gives, matching the one harvesting a
        /// node gives. Watched from here rather than announced by the bench: the bench is a
        /// simulation object, and the popup belongs to whoever is standing at the handle.
        /// </summary>
        /// <remarks>
        /// A batch COUNT, not a bool: at 4x speed several ticks land between two polls, so a short
        /// recipe can finish more than once; "+2 Coke" is truthful and quieter than a stack.
        /// Only the NEAREST bench is watched, because only the nearest bench is ever cranking.
        /// </remarks>
        private void ReportFinishedCrafts(HandCrankBench bench)
        {
            // Arriving at a bench (or leaving one) re-seeds the tally instead of reporting it.
            // Whatever this bench made before the player walked up is history, not news.
            if (bench != _watchedBench)
            {
                _watchedBench = bench;
                _watchedCraftCount = bench != null ? bench.CompletedCrafts : 0;
                return;
            }

            if (bench == null)
            {
                return;
            }

            int batches = bench.CompletedCrafts - _watchedCraftCount;
            _watchedCraftCount = bench.CompletedCrafts;

            // LastCompletedRecipe, not SelectedRecipe: [R] can cycle the dial in the same frame
            // the craft lands, and the caption has to name what was actually made.
            RecipeDefinition recipe = bench.LastCompletedRecipe;
            if (batches <= 0 || recipe == null)
            {
                return;
            }

            Vector3 at = BenchPosition(bench);
            Popup(at, YieldPopupText.IntoPack(recipe.outputItemType, recipe.outputQuantity * batches, Pack),
                InteractionPopupKind.Gain);

            // The byproduct gets its own line rather than sharing one: a different good arriving
            // in the same stockpile, and R4's Slag is the case the player most needs told plainly.
            if (recipe.HasByproduct)
            {
                Popup(at, YieldPopupText.IntoPack(recipe.byproductItemType, recipe.byproductQuantity * batches, Pack),
                    InteractionPopupKind.Refused, SecondaryPopupHeight);
            }
        }

        /// <summary>
        /// The bench the player is turning right now (<see cref="HandCrankBench.IsTurning"/>), for
        /// the Artificer's cranking frames: where it stands and its turn frame. False when no
        /// bench is turning, including [E] held at a recipe it can't afford.
        /// </summary>
        public bool TryGetCrank(out Vector3 benchAt, out int turnFrame)
        {
            HandCrankBench bench = NearestBench;
            if (bench == null || !bench.IsTurning)
            {
                benchAt = default;
                turnFrame = 0;
                return false;
            }

            benchAt = BenchPosition(bench);
            turnFrame = bench.TurnFrame;
            return true;
        }

        private Vector3 BenchPosition(HandCrankBench bench)
        {
            for (int i = 0; i < _benches.Length; i++)
            {
                if (_benches[i] == bench)
                {
                    return Resolve(bench, _benchCells[i]);
                }
            }
            return Position;
        }

        /// <summary>Nearest bench within arm's reach, or null. Same rule as the golem pick.</summary>
        public HandCrankBench SelectNearestBench(float range)
        {
            HandCrankBench nearest = null;
            float bestSqr = range * range;
            for (int i = 0; i < _benches.Length; i++)
            {
                if (_benches[i] == null)
                {
                    continue;
                }

                float sqr = (Resolve(_benches[i], _benchCells[i]) - Position).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    nearest = _benches[i];
                }
            }

            return nearest;
        }

        // --- The [E] affordance --------------------------------------------------------------------

        /// <summary>Re-selects the nearest interactable and updates the prompt.</summary>
        public void RefreshAffordance()
        {
            InteractionPick pick = SelectNearestPick();
            CurrentPick = pick;
            CurrentAffordance = InteractionTargeting.ClassifyAffordance(pick, _interactRange);

            // A full screen owns the player's attention and dims the world behind it; a
            // world-space prompt drawn under that dim is exactly the kind of leftover HUD the
            // presentation pass removed.
            if (_screens?.AnyOpen == true || !HudScreenPolicy.ShouldShowWorldHud(
                    _workbench != null && _workbench.IsOpen,
                    _managementScreen != null && _managementScreen.IsOpen,
                    _constructionScreen != null && _constructionScreen.IsOpen))
            {
                CurrentAffordance = InteractionAffordance.Hidden;
            }

            object target = ResolveTarget(pick, out Vector3 targetPosition);
            if (target == null)
            {
                CurrentAffordance = InteractionAffordance.Hidden;
            }

            if (CurrentAffordance == InteractionAffordance.Hidden)
            {
                CurrentPrompt = "";
                return;
            }

            // A depleted node is in range but cannot be harvested. Saying "[E] Harvest Aether -
            // depleted" told the player two contradictory things at once.
            bool packFull = false;
            if (CurrentAffordance == InteractionAffordance.Ready && IsUnavailable(pick, target, out packFull))
            {
                CurrentAffordance = InteractionAffordance.Unavailable;
            }

            DescribeTarget(pick, target, CarriedGolem != null, out string targetName, out string detail);
            if (packFull)
            {
                detail = "pack full";
            }
            // [I] opens a crate whatever E would do there: put into an empty one, label a full one.
            // A cart's panel opens the same way.
            // The office's crate only once its contract is taken: before that it takes nothing.
            bool officeTakes = pick.Kind == InteractionKind.Office && CurrentAffordance == InteractionAffordance.Ready
                && _contracts?.State == Contracts.ContractState.Accepted;
            if (((pick.Kind == InteractionKind.Sort || IsCartMarker(target)) && CurrentAffordance != InteractionAffordance.OutOfRange)
                || officeTakes)
            {
                detail = InteractionTargeting.AppendDetail(detail, "[" + InventoryKeyLabel + "] open");
            }
            // [I] takes a boiler's Coke whatever E would do there (2026-11-21).
            if (pick.Kind == InteractionKind.Refuel && CurrentAffordance != InteractionAffordance.OutOfRange
                && target is ICokeHolder { CokeStock: > 0 })
            {
                detail = InteractionTargeting.AppendDetail(detail, "[" + InventoryKeyLabel + "] take Coke");
            }

            // [G] AND [R] ACT ON THE NEAREST GOLEM, NOT ON THE WINNER OF THE [E] PICK, and the two
            // differ at exactly the moment the player most needs to be told the keys exist. A
            // freshly built golem is emitted onto the tile the station faces, so standing where
            // you were when you built it, the STATION is nearest -- and the golem's own caption,
            // the only line in the game that mentions [G], is not the one drawn. So it is appended.
            if (pick.Kind != InteractionKind.Program)
            {
                GolemEntity handled = SelectNearestGolem(_interactRange);
                if (handled != null)
                {
                    detail = InteractionTargeting.AppendDetail(
                        detail, InteractionTargeting.GolemHandlingHint(UI.GolemNames.Short(handled), CarriedGolem != null));
                }
            }

            CurrentPrompt = InteractionTargeting.BuildPrompt(
                pick.Kind, targetName, detail, CurrentAffordance, KeyNames.Interact);
            if (pick.Kind == InteractionKind.Office && CurrentAffordance == InteractionAffordance.Ready && OfficeWouldSell)
            {
                Contracts.GolemOrder order = _golemOrders.Current;
                CurrentPrompt = "[" + KeyNames.Interact + "]  Sell " + UI.GolemNames.Short(CarriedGolem) + "  -  to the "
                    + order.Requester + " · " + _golemOrders.Delivered + " of " + order.Count;
            }
            PromptPosition = targetPosition;
        }

        /// <summary>What's left of the layout whose outline E would act on, or null.</summary>
        public Layouts.LayoutStamp OutlinesInReach =>
            CurrentPick.Kind == InteractionKind.Outline && CurrentPick.IsInRange(_interactRange) && CurrentPick.Index < OutlineCount
                ? _buildMode.Outlines.PlanFor(_buildMode.Outlines.All[CurrentPick.Index]) : null;

        private int OutlineCount => _buildMode?.Outlines.All.Count ?? 0;

        private InteractionPick SelectNearestPick()
        {
            InteractionPick pick = SelectNearestThing();
            int nearest = -1;
            float best = float.PositiveInfinity;
            for (int i = 0; i < OutlineCount; i++)
            {
                float sqr = (CellCentre(_buildMode.Outlines.All[i].Cell) - Position).sqrMagnitude;
                if (sqr < best)
                {
                    best = sqr;
                    nearest = i;
                }
            }
            var outline = new InteractionPick(InteractionKind.Outline, nearest, Mathf.Sqrt(best));
            if (nearest < 0 || outline.Distance >= pick.Distance)
            {
                return pick;
            }
            // A drawing takes E from something in reach only when E would build it, or would do nothing
            // there either: an empty crate. A full one is what the player is there for.
            return !pick.IsInRange(_interactRange) || (outline.IsInRange(_interactRange)
                && (_buildMode.Outlines.PlanFor(_buildMode.Outlines.All[nearest]).Builds > 0
                    || (ResolveTarget(pick, out _) is object target && IsUnavailable(pick, target, out _))))
                ? outline : pick;
        }

        private InteractionPick SelectNearestThing()
        {
            InteractionPick pick = SelectNearestBuilt();
            IReadOnlyList<Album.WallFrame> frames = FramesNow;
            if (frames == null || _framePosition == null)
            {
                return pick;
            }
            for (int i = 0; i < frames.Count; i++)
            {
                float distance = (_framePosition(frames[i]) - Position).magnitude;
                if (distance < pick.Distance)
                {
                    pick = new InteractionPick(InteractionKind.Frame, i, distance);
                }
            }
            return pick;
        }

        private InteractionPick SelectNearestBuilt()
        {
            FillPositions();
            InteractionPick pick = InteractionTargeting.SelectNearest(
                Position, _nodePositions, _stationPositions, _golemPositions, _boilerPositions, _depotPositions,
                _spotPositions, _officePositions);

            // The golem in the player's hands rides with them, so it is always the nearest golem;
            // at the open office the office is what E is for: it sells a golem the order wants,
            // and opens the notice, which says what the order wants, for any other
            // (docs/golem-sales-design.md §2.1).
            if (CarriedGolem != null && _contracts != null && _contracts.IsOpen && _officePositions.Length > 0
                && pick.Kind != InteractionKind.Office)
            {
                float toOffice = (_officePositions[0] - Position).magnitude;
                if (toOffice <= _interactRange)
                {
                    return new InteractionPick(InteractionKind.Office, 0, toOffice);
                }
            }
            return pick;
        }

        private object ResolveTarget(InteractionPick pick, out Vector3 position)
        {
            position = default;
            int i = pick.Index;
            switch (pick.Kind)
            {
                case InteractionKind.Harvest when i >= 0 && i < _nodeMarkers.Length:
                    position = _nodePositions[i];
                    return _nodeMarkers[i];
                case InteractionKind.Construct when i >= 0 && i < _stations.Length:
                    position = _stationPositions[i];
                    return _stations[i];
                case InteractionKind.Program when i >= 0 && i < _golems.Length:
                    position = _golemPositions[i];
                    return _golems[i];
                case InteractionKind.Refuel when i >= 0 && i < _boilers.Length:
                    position = _boilerPositions[i];
                    return _boilers[i];
                case InteractionKind.Sort when i >= 0 && i < _depots.Length:
                    position = _depotPositions[i];
                    return _depots[i];
                case InteractionKind.Supply when i >= 0 && i < _spots.Length:
                    position = _spotPositions[i];
                    return _spots[i];
                case InteractionKind.Office when i == 0 && (_officeCrate != null || _dressing != null):
                    position = _officePositions[0];
                    return (object)_officeCrate ?? _dressing;
                case InteractionKind.Outline when i >= 0 && i < OutlineCount:
                    position = CellCentre(_buildMode.Outlines.All[i].Cell);
                    return _buildMode.Outlines.All[i];
                case InteractionKind.Frame when FramesNow is IReadOnlyList<Album.WallFrame> frames && i >= 0 && i < frames.Count:
                    position = _framePosition(frames[i]);
                    return frames[i];
                default:
                    return null;
            }
        }

        // A boiler with no Coke to give it, or no room for any (SteamBoiler.CokeCapacity), reads
        // Unavailable rather than Ready, for the same reason a depleted node does: "[E] Fuel
        // Boiler" there promises an action that will refuse.
        //
        // A full pack greys the prompt too (crates-design §4.2), with "pack full" for its detail:
        // at a stocked stall whose good it has no room for, and at a crate none of whose goods fit.
        private bool IsUnavailable(InteractionPick pick, object target, out bool packFull)
        {
            packFull = false;
            switch (pick.Kind)
            {
                case InteractionKind.Harvest:
                {
                    var marker = (ResourceNodeMarker)target;
                    if (!marker.IsDepleted && PackRoomFor(marker.ItemType) <= 0)
                    {
                        packFull = true;
                        return true;
                    }

                    return marker.IsDepleted;
                }
                case InteractionKind.Outline:
                    return _buildMode.Outlines.PlanFor((Layouts.Outline)target).Builds == 0;
                case InteractionKind.Refuel:
                    return BoilerRefuelPolicy.AmountToLoad(StockpileCoke, room: RoomIn(target)) <= 0;
                case InteractionKind.Office:
                    // Roped off until the first contract posts (contracts-design §1).
                    return _dressing != null ? !_dressing.IsOffered : _contracts == null || !_contracts.IsOpen;
                case InteractionKind.Sort:
                {
                    List<string> held = ((ICrate)target).Buffer?.HeldGoods();
                    if (held == null || held.Count == 0)
                    {
                        return true;
                    }
                    packFull = !held.Any(good => PackRoomFor(good) > 0);
                    return packFull;
                }
                default:
                    return false;
            }
        }

        // The pack's room alone: harvesting and collecting are what the player carries, never
        // the Post (crates-design §4.4). Unwired, there is no limit to say no with.
        private int PackRoomFor(string itemType) =>
            _stockpile == null ? int.MaxValue : _stockpile.RoomFor(_stockpileBufferId, itemType);

        private StorageBuffer Pack => _stockpile?.GetOrCreate(_stockpileBufferId);

        private PlayerWallet Wallet => _stockpile == null ? null : new PlayerWallet(_stockpile, _stockpileBufferId, _postBufferId);

        private static int RoomIn(object holder) => (holder as ICokeHolder)?.CokeRoom ?? 0;

        private int StockpileCoke => Wallet?.Quantity(ItemType.Coke) ?? 0;

        private void DescribeTarget(
            InteractionPick pick, object target, bool isCarrying, out string targetName, out string detail)
        {
            targetName = "";
            detail = "";
            switch (pick.Kind)
            {
                case InteractionKind.Harvest:
                {
                    var marker = (ResourceNodeMarker)target;
                    string itemType = marker.ItemType;
                    // "Copper Ore", not "CopperOre": a caption is English, not an id.
                    targetName = string.IsNullOrEmpty(itemType) ? marker.NodeId : ItemTiers.DisplayName(itemType);
                    detail = ResourceNodeVisualState.DescribeRemaining(marker.RemainingQuantity);
                    SupplyCart cart = _supply?.Invoke()?.SpotOf(marker.NodeId)?.Cart;
                    if (cart != null)
                    {
                        targetName += " cart";
                        detail = SupplyText.Holding(cart);
                    }
                    break;
                }
                case InteractionKind.Outline:
                    targetName = CurrentAffordance == InteractionAffordance.Unavailable ? "Outlines" : "the rest";
                    detail = _buildMode.Outlines.Needs(_buildMode.Outlines.PlanFor((Layouts.Outline)target));
                    break;
                case InteractionKind.Supply:
                    targetName = "this spot";
                    detail = "roped off";
                    break;
                case InteractionKind.Frame:
                    detail = ((Album.WallFrame)target).Caption;
                    break;
                case InteractionKind.Office:
                    targetName = Contracts.ContractText.OfficeName;
                    detail = _dressing != null ? "dress the city" : Contracts.ContractText.Prompt(_contracts);
                    break;
                case InteractionKind.Refuel:
                {
                    var holder = (ICokeHolder)target;
                    targetName = holder.CokeHolderName;
                    // The machine's own stock, not the player's: what the player wants to know
                    // standing here is whether this firebox needs feeding.
                    if (holder is PlaceableBoiler boiler)
                    {
                        detail = boiler.Boiler != null
                            ? SteamGaugeUtility.FormatBoiler(boiler.Boiler.CokeStock, boiler.Boiler.WorkingGolemCount)
                            : "cold";
                    }
                    else
                    {
                        detail = holder.CokeStock + "/" + holder.CokeCapacity + " Coke";
                    }
                    break;
                }
                case InteractionKind.Sort:
                {
                    var crate = (ICrate)target;
                    targetName = crate is PlaceableFreightMast ? "Freight Mast"
                        : crate is PlaceableGolemFoundry ? PlaceableGolemFoundry.Name
                        : crate.OwnsBuffer ? "Crate" : "Pneumatic Post";
                    detail = crate is PlaceableGolemFoundry foundry ? FoundryText.CapLine(foundry) : DescribeContents(crate.Buffer);
                    break;
                }
                case InteractionKind.Program:
                {
                    var golem = (GolemEntity)target;
                    targetName = UI.GolemNames.Short(golem);
                    // Facing is in the caption because it is routing, not decoration, and this is
                    // the only place the player is told [R] and [G] exist at all.
                    detail = InteractionTargeting.AppendDetail(
                        "faces " + FacingVisuals.Describe(golem.Facing) + " · [" + KeyNames.Rotate + "] turn",
                        // No id: the golem is already this caption's subject.
                        InteractionTargeting.GolemHandlingHint(null, isCarrying));
                    // A stopped golem's problem leads, for a player without a mouse
                    // (onboarding-feedback-design §11 question 5): the hover card's state line.
                    string problem = GolemProblem?.Invoke(golem);
                    if (!string.IsNullOrEmpty(problem))
                    {
                        detail = InteractionTargeting.AppendDetail(problem, detail);
                    }
                    break;
                }
            }
        }

        /// <summary>"holds 12 Scrap, 3 Coke", in tier order, or "empty".</summary>
        private static string DescribeContents(StorageBuffer crate)
        {
            List<string> goods = crate?.HeldGoods();
            if (goods == null || goods.Count == 0)
            {
                return "empty";
            }
            return "holds " + string.Join(", ", goods.Select(g => crate.GetQuantity(g) + " " + ItemTiers.DisplayName(g)));
        }

        // --- [E] -----------------------------------------------------------------------------------

        // Finds the single nearest interactable of any kind within range and acts on it.
        // Returns false (with LastStatusMessage explaining why) if nothing was in range or the
        // action itself failed.
        public bool Interact()
        {
            InteractionPick pick = SelectNearestPick();
            if (!pick.IsInRange(_interactRange))
            {
                LastStatusMessage = "Nothing in range to interact with.";
                return false;
            }

            object target = ResolveTarget(pick, out _);
            switch (pick.Kind)
            {
                case InteractionKind.Harvest:
                {
                    return TryHarvest(target as ResourceNodeMarker);
                }
                case InteractionKind.Construct:
                    return TryOpenConstruction(target as GolemConstructionStation);
                case InteractionKind.Program:
                    return TryProgram(target as GolemEntity);
                case InteractionKind.Refuel:
                    return TryRefuel(target as ICokeHolder);
                case InteractionKind.Sort:
                    return TryCollect(target as ICrate);
                case InteractionKind.Supply:
                    return TryOpenSupply(target as CartSpot);
                case InteractionKind.Office:
                    return OfficeWouldSell ? TrySellCarriedGolem() : TryOpenOffice();
                case InteractionKind.Outline:
                    bool built = _buildMode.BuildOutlines((Layouts.Outline)target);
                    LastStatusMessage = _buildMode.LastStatusMessage;
                    return built;
                case InteractionKind.Frame:
                    return _openFrame != null && _openFrame((Album.WallFrame)target);
                default:
                    LastStatusMessage = "Nothing in range to interact with.";
                    return false;
            }
        }

        /// <summary>
        /// E at a crate (docs/crates-design.md §4.2): everything it holds that fits goes into the
        /// pack, and the rest stays in the crate, as a golem's partial haul does. Labels don't
        /// apply on the way out, so a relabelled crate never strands its goods.
        /// </summary>
        public bool TryCollect(ICrate crate)
        {
            if (crate == null || crate.Buffer == null)
            {
                LastStatusMessage = "No crate in range.";
                return false;
            }

            Vector3 at = DepotPosition(crate);
            List<TransferResult> results = CrateTransfer.Collect(crate, Pack);
            List<TransferResult> moved = results.Where(r => r.Moved > 0).ToList();
            if (moved.Count == 0)
            {
                string refusal = results.Count == 0 ? "Empty" : results[0].Refusal;
                LastStatusMessage = results.Count == 0 ? "This crate is empty." : refusal + ".";
                Popup(at, refusal, InteractionPopupKind.Refused);
                return false;
            }

            LastStatusMessage = "Collected " + CrateTransfer.Describe(moved) + ".";
            Collected?.Invoke();
            // A good a line: with the pack's counts, several goods no longer fit across.
            Popup(at, string.Join("\n", moved.Select(r => YieldPopupText.IntoPack(r.ItemType, r.Moved, Pack))), InteractionPopupKind.Gain);
            return true;
        }

        /// <summary>
        /// [I] (docs/inventory-screens-design.md §1): the nearest crate within arm's reach opens
        /// the Crate screen on it; at a Coke holder with Coke in it, it takes that Coke
        /// (<see cref="TryTakeCoke"/>); anywhere else, the Pack screen.
        /// </summary>
        public bool OpenInventory()
        {
            CartSpot spot = SelectNearestSpot(_interactRange);
            if (spot != null && _supplyScreen != null)
            {
                return TryOpenSupply(spot);
            }
            // A boiler empties like a crate (2026-11-21), and so do a Slag Heap and a Scrap Recycler
            // (2026-11-26): [I] takes the Coke into the pack, so each can always be emptied, and
            // then demolished. An empty one is passed over (2026-11-26), as its prompt offers no
            // take: [I] then opens the nearest crate or the Pack screen. An outline or a frame has nothing to open.
            InteractionPick pick = SelectNearestBuilt();
            if (pick.Kind == InteractionKind.Refuel && pick.IsInRange(_interactRange)
                && ResolveTarget(pick, out _) is ICokeHolder { CokeStock: > 0 } boiler)
            {
                return TryTakeCoke(boiler);
            }
            ICrate crate = SelectNearestCrate(_interactRange);
            if (crate != null && _crateScreen != null)
            {
                _crateScreen.Open(crate);
                return true;
            }
            return OpenPack();
        }

        /// <summary>Opens the Pack screen, wherever the player stands: a click on the HUD's pack.</summary>
        public bool OpenPack()
        {
            if (_packScreen != null)
            {
                _packScreen.Open();
                return true;
            }
            LastStatusMessage = "No inventory screen available.";
            return false;
        }

        /// <summary>
        /// E at the City Office: its notice. Refused while it is roped off, saying when it opens.
        /// </summary>
        public bool TryOpenOffice()
        {
            if (_dressing != null && _dressingScreen != null && _dressing.IsOffered)
            {
                _dressingScreen.Open();
                return true;
            }
            if (_contracts == null || _contractScreen == null)
            {
                LastStatusMessage = "Nothing to open here.";
                return false;
            }
            if (!_contracts.IsOpen)
            {
                LastStatusMessage = Contracts.ContractText.Closed(_contracts);
                Popup(_officePositions.Length > 0 ? _officePositions[0] : Position, "Roped off", InteractionPopupKind.Refused);
                return false;
            }
            _contractScreen.Open();
            return true;
        }

        /// <summary>
        /// E at the office with a golem the order wants in hand (docs/golem-sales-design.md §2.1):
        /// the world sells it, and the player's hands are empty.
        /// </summary>
        public bool TrySellCarriedGolem()
        {
            GolemEntity golem = CarriedGolem;
            Vector3 at = _officePositions.Length > 0 ? _officePositions[0] : Position;
            if (golem == null || _sellGolem == null)
            {
                LastStatusMessage = "Carry a golem here to sell it.";
                return false;
            }
            string name = UI.GolemNames.Short(golem);
            bool named = golem.Record.Name != "";
            Contracts.GolemSaleResult sale = _sellGolem(golem);
            if (!sale.Done)
            {
                LastStatusMessage = sale.Refusal;
                Popup(at, "Not sold", InteractionPopupKind.Refused);
                return false;
            }
            CarriedGolem = null;
            LastStatusMessage = sale.CompletedOrder
                ? Contracts.GolemOrderText.SoldLast(name, sale.Order.Requester, named) + "."
                : Contracts.GolemOrderText.Sold(name, sale.Order, sale.Delivered, named) + ".";
            Popup(at, "Sold " + name, InteractionPopupKind.Gain);
            return true;
        }

        /// <summary>Opens the cart panel on a spot, empty or with its cart.</summary>
        public bool TryOpenSupply(CartSpot spot)
        {
            if (spot == null || _supplyScreen == null)
            {
                LastStatusMessage = "Nothing to open here.";
                return false;
            }
            _supplyScreen.Open(spot);
            return true;
        }

        private bool IsCartMarker(object target) =>
            target is ResourceNodeMarker marker && _supply?.Invoke()?.IsCart(marker.NodeId) == true;

        /// <summary>
        /// The nearest spot within <paramref name="range"/>, by a cart's marker or an empty spot's
        /// place, or null: what [I] opens on the street.
        /// </summary>
        private CartSpot SelectNearestSpot(float range)
        {
            SupplyStreet street = _supply?.Invoke();
            if (street == null)
            {
                return null;
            }
            CartSpot nearest = null;
            float bestSqr = range * range;
            foreach (CartSpot spot in street.Spots)
            {
                float sqr = (SpotPosition(spot) - Position).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    nearest = spot;
                }
            }
            return nearest;
        }

        /// <summary>The nearest crate (depot, mast or the open City Office's) within <paramref name="range"/>, or null.</summary>
        private ICrate SelectNearestCrate(float range)
        {
            FillPositions();
            ICrate nearest = null;
            float bestSqr = range * range;
            if (_officePositions.Length > 0 && _contracts != null && _contracts.IsOpen)
            {
                float sqr = (_officePositions[0] - Position).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    nearest = _officeCrate;
                }
            }
            for (int i = 0; i < _depots.Length; i++)
            {
                float sqr = (_depotPositions[i] - Position).sqrMagnitude;
                if (_depots[i] != null && sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    nearest = _depots[i];
                }
            }
            return nearest;
        }

        /// <summary>
        /// A line said to the player, rising from where they stand: what the game did that they
        /// did not ask for (a migrated save's notice, crates-design §7), or what an undo did.
        /// </summary>
        public void Announce(string text, bool refused = false) =>
            Popup(Position, text, refused ? InteractionPopupKind.Refused : InteractionPopupKind.Gain);

        private Vector3 DepotPosition(ICrate depot)
        {
            for (int i = 0; i < _depots.Length; i++)
            {
                if (_depots[i] == depot)
                {
                    return Resolve(depot, _depotCells[i]);
                }
            }
            return Position;
        }

        private Vector3 BoilerPosition(ICokeHolder boiler)
        {
            for (int i = 0; i < _boilers.Length; i++)
            {
                if (_boilers[i] == boiler)
                {
                    return Resolve(boiler, _boilerCells[i]);
                }
            }
            return Position;
        }

        /// <summary>
        /// Hand-loads Coke from the stockpile into a boiler -- §10's blackout backstop.
        ///
        /// <para>
        /// THE LOOP THIS BREAKS: a boiler's only other Coke writer is <c>BoilerFuelEndpoint</c>,
        /// which a golem Pushes into, and a golem needs a powered boiler to move at all. A
        /// player-built boiler starts at zero, so without this the first boiler could never be
        /// lit and a total blackout was permanent.
        /// </para>
        /// </summary>
        public bool TryRefuelBoiler(PlaceableBoiler boiler) => TryRefuel(boiler);

        /// <summary>
        /// [E] at any Coke holder (<see cref="ICokeHolder"/>): a hand-load of Coke from the pack,
        /// up to what it has room for. A boiler's line says how long it lasts; a Slag Heap's or a
        /// Scrap Recycler's (2026-11-26) says what it now holds.
        /// </summary>
        public bool TryRefuel(ICokeHolder holder)
        {
            if (holder == null || !holder.HasCokeStore)
            {
                LastStatusMessage = "No machine in range.";
                return false;
            }

            Vector3 at = BoilerPosition(holder);
            if (holder.CokeRoom <= 0)
            {
                LastStatusMessage = $"{Capitalised(holder.CokeHolderInSentence)} is full ({holder.CokeCapacity} Coke).";
                Popup(at, "Full", InteractionPopupKind.Refused);
                return false;
            }

            int amount = BoilerRefuelPolicy.AmountToLoad(StockpileCoke, room: holder.CokeRoom);
            if (amount <= 0)
            {
                LastStatusMessage = "No Coke in your pack.";
                Popup(at, "No Coke", InteractionPopupKind.Refused);
                return false;
            }

            // Withdraw first, then add. The reverse order would mint Coke if the withdrawal
            // failed -- and the withdrawal is the operation that can fail.
            if (!Wallet.TryCharge(new[] { new RecipeIngredient(ItemType.Coke, amount) }))
            {
                LastStatusMessage = "No Coke in your pack.";
                Popup(at, "No Coke", InteractionPopupKind.Refused);
                return false;
            }

            holder.AddCoke(amount);
            // How long it lasts, said at the moment the player pays for it (G10).
            LastStatusMessage = holder is PlaceableBoiler
                ? $"Loaded {amount} Coke: {SteamGaugeUtility.FormatLastsOneGolem(amount)} for one golem, "
                  + $"{SteamGaugeUtility.CokePerMinutePerGolem} Coke a minute per working golem."
                : $"Loaded {amount} Coke into {holder.CokeHolderInSentence}: it holds {holder.CokeStock}.";
            Popup(at, YieldPopupText.Gain(ItemType.Coke, amount), InteractionPopupKind.Gain);
            return true;
        }

        private static string Capitalised(string text) =>
            string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

        /// <summary>
        /// [I] at a boiler (2026-11-21), a Slag Heap or a Scrap Recycler (2026-11-26): its Coke into the pack, as much as fits, the rest left
        /// burning, as [E] at a crate collects. The pack only, never the Post, as any collect.
        /// </summary>
        public bool TryTakeCoke(ICokeHolder boiler)
        {
            // No pack wired, nowhere to put it: refused, so no Coke leaves the machine for nothing.
            if (boiler == null || !boiler.HasCokeStore || _stockpile == null)
            {
                LastStatusMessage = "No machine in range.";
                return false;
            }

            Vector3 at = BoilerPosition(boiler);
            if (boiler.CokeStock <= 0)
            {
                LastStatusMessage = Capitalised(boiler.CokeHolderInSentence) + " is empty.";
                Popup(at, "Empty", InteractionPopupKind.Refused);
                return false;
            }

            int room = PackRoomFor(ItemType.Coke);
            if (room <= 0)
            {
                LastStatusMessage = "Your pack is full of Coke.";
                Popup(at, "Pack full", InteractionPopupKind.Refused);
                return false;
            }

            int amount = boiler.TakeCoke(room < boiler.CokeStock ? room : boiler.CokeStock);
            // Room was asked first, so the whole amount lands.
            _stockpile.Deposit(_stockpileBufferId, ItemType.Coke, amount);
            LastStatusMessage = "Took " + amount + " Coke from " + boiler.CokeHolderInSentence + ".";
            Collected?.Invoke();
            Popup(at, YieldPopupText.IntoPack(ItemType.Coke, amount, Pack), InteractionPopupKind.Gain);
            return true;
        }

        /// <summary>Seconds [E] must stay down on a stall before harvesting starts to repeat.</summary>
        public const float HarvestRepeatDelay = 0.35f;

        /// <summary>Seconds between repeated harvests once the hold has begun repeating.</summary>
        public const float HarvestRepeatInterval = 0.15f;

        private float _harvestHoldSeconds;

        // When, in held seconds, the next repeat is due. Kept, not worked out from the frame
        // before: worked out each frame, it stayed one interval ahead of a 60 fps hold forever,
        // and holding [E] took two goods and stopped.
        private float _nextHarvestAt;

        /// <summary>
        /// Holding [E] on a stocked stall keeps harvesting, so the opening minutes are not sixty
        /// taps. Called once per frame; the first press is still <see cref="Interact"/>'s. It only
        /// ever harvests: an empty stall (an order) or any other target never repeats, so holding
        /// the key cannot buy a second truckload or reopen a panel. Returns harvests made.
        /// </summary>
        public int HoldHarvest(float deltaTime, bool held, bool justPressed)
        {
            if (!held || justPressed)
            {
                _harvestHoldSeconds = 0f;
                _nextHarvestAt = HarvestRepeatDelay;
                return 0;
            }

            InteractionPick pick = SelectNearestPick();
            var marker = pick.Kind == InteractionKind.Harvest && pick.IsInRange(_interactRange)
                ? ResolveTarget(pick, out _) as ResourceNodeMarker
                : null;
            if (marker == null || marker.IsDepleted)
            {
                _harvestHoldSeconds = 0f;
                _nextHarvestAt = HarvestRepeatDelay;
                return 0;
            }

            _harvestHoldSeconds += deltaTime;
            if (_nextHarvestAt < HarvestRepeatDelay)
            {
                _nextHarvestAt = HarvestRepeatDelay;
            }

            int made = 0;
            while (_nextHarvestAt <= _harvestHoldSeconds)
            {
                if (!TryHarvest(marker))
                {
                    break;
                }

                made++;
                _nextHarvestAt += HarvestRepeatInterval;
            }

            return made;
        }

        public bool TryHarvest(ResourceNodeMarker marker)
        {
            if (marker == null)
            {
                LastStatusMessage = "Nothing left to harvest here.";
                return false;
            }

            // Room BEFORE the take (crates-design §6.5): taking from the stall and then finding
            // the pack full would destroy the unit. A depleted stall is told apart below.
            if (!marker.IsDepleted && PackRoomFor(marker.ItemType) <= 0)
            {
                LastStatusMessage = $"Your pack is full of {ItemTiers.DisplayName(marker.ItemType)}.";
                Popup(marker.Position, "Pack full", InteractionPopupKind.Refused);
                return false;
            }

            if (!marker.TryHarvest(out ItemStack item))
            {
                LastStatusMessage = "Nothing left to harvest here.";
                // A refusal needs to say so where the player is looking.
                Popup(marker.Position, "Depleted", InteractionPopupKind.Refused);
                return false;
            }

            _stockpile?.Deposit(_stockpileBufferId, item.ItemType);

            LastStatusMessage = $"Harvested {item.ItemType}.";
            Popup(marker.Position, YieldPopupText.IntoPack(item.ItemType, 1, Pack), InteractionPopupKind.Gain);
            return true;
        }

        public bool TryOpenConstruction(GolemConstructionStation station)
        {
            if (station == null || _constructionScreen == null)
            {
                LastStatusMessage = "No construction panel available.";
                return false;
            }

            _constructionScreen.Open(station);
            LastStatusMessage = "";
            return true;
        }

        public bool TryProgram(GolemEntity golem)
        {
            if (golem == null || _workbench == null)
            {
                LastStatusMessage = "No Workbench available.";
                return false;
            }

            _workbench.Open();
            _workbench.RetargetGolem(golem);
            LastStatusMessage = $"Programming {UI.GolemNames.Short(golem)}.";
            return true;
        }

        private void Popup(Vector3 position, string text, InteractionPopupKind kind, float height = PopupHeight)
        {
            if (!string.IsNullOrEmpty(text))
            {
                PopupRaised?.Invoke(new InteractionPopup(position, text, kind, height));
            }
        }
    }
}
