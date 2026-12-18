using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Belts;
using GolemFactory.Buildings;
using GolemFactory.ClockTower;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Events;
using GolemFactory.Golems;
using GolemFactory.Layouts;
using GolemFactory.PunchCards;
using GolemFactory.Steam;
using GolemFactory.World;

namespace GolemFactory.Player
{
    /// <summary>What a build-mode popup is saying, which decides its colour in the scene.</summary>
    public enum BuildPopupKind
    {
        /// <summary>A refusal: off the ground, unaffordable, nothing to remove, no room.</summary>
        Refused,

        /// <summary>Goods spent on a placement ("-15 Scrap").</summary>
        Spent,

        /// <summary>Goods coming back from a demolition or dismantle ("+15 Scrap").</summary>
        Refund,
    }

    /// <summary>A short message at a cell, for the scene to float above it.</summary>
    public readonly struct BuildPopup
    {
        public readonly Vector2Int Cell;
        public readonly string Text;
        public readonly BuildPopupKind Kind;

        public BuildPopup(Vector2Int cell, string text, BuildPopupKind kind)
        {
            Cell = cell;
            Text = text;
            Kind = kind;
        }
    }

    /// <summary>
    /// Click-to-place, click-to-remove, and click-and-drag runs against <see cref="GridMap"/>.
    ///
    /// <para>
    /// PORTED FROM Unity's MonoBehaviour of the same name (milestone G2b). Every rule is the
    /// Unity one, with its reasoning kept beside it. What changed is the engine glue:
    /// </para>
    /// <list type="bullet">
    ///   <item>Input became verbs -- <see cref="Click"/>, <see cref="Hover"/>,
    ///   <see cref="Release"/>, <see cref="RotateKey"/>, <see cref="CancelPlacement"/> -- so a
    ///   Godot node forwards events and decides nothing.</item>
    ///   <item>The ghost sprite became <see cref="GhostStateFor"/>, the rule it was coloured by.</item>
    ///   <item>Instantiate / Destroy / GetComponent became <see cref="PlaceableBuilding.Instantiate"/>,
    ///   <see cref="PlaceableBuilding.MarkRemoved"/> and <see cref="PlaceableBuilding.GetPart{T}"/>;
    ///   the scene learns of both through <see cref="BuildingPlaced"/> and
    ///   <see cref="BuildingRemoved"/>.</item>
    ///   <item>FloatingPopup.Spawn became the <see cref="PopupRaised"/> event.</item>
    ///   <item>FindObjectsByType became <see cref="Buildings"/> (every building this mode knows
    ///   of) and a golem roster the host supplies (<see cref="ConfigureGolemRoster"/>).</item>
    ///   <item>The static belt/pipe rosters behind the shape refresh became that same list.</item>
    /// </list>
    /// </summary>
    public sealed class BuildModeController
    {
        private GridMap _gridMap;
        private PlaceableBuilding _buildingPrefab;

        // Left null in a scene that never wires an economy -- placement there stays free.
        private StorageBufferRegistry _stockpile;
        private PlayerWallet _wallet;
        private string _stockpileBufferId = "FactoryStockpile";
        private PlaceableBuilding[] _availablePrefabs;

        // Belt placement. Optional: with no network wired, a belt prefab still places as a
        // plain building (it just never registers a lane).
        private BeltNetwork _beltNetwork;
        private SpatialEndpointRegistry _spatialEndpoints;
        private ConveyorSystem _conveyor;

        // Steam power (docs/progression-design.md §3.1). Optional in exactly the same additive
        // way belts are: with no network wired, a Boiler or Steam Pipe still places as a plain
        // building -- it just never publishes itself into the steam grid.
        private SteamNetwork _steamNetwork;

        // §6's Freight Mast. Optional in the same additive way steam is.
        private FreightMastRegistry _mastRegistry;

        // A placed GolemConstructionStation needs SCENE services, so the scene hands over
        // something that can wire one, and this asks it as each station is built. Unwired, a
        // station places as a plain building.
        private IPlacedStationConfigurator _stationConfigurator;

        // The scene's Clock Tower site, for a tower placed without one of its own.
        private ClockTowerSite _clockTowerSite;

        // The scene's golem dismantler. Optional: unwired, the wrecking bar refuses a golem's
        // tile with "not a building", as it did before golems were removable.
        private IGolemDismantler _golemDismantler;

        // Undo's way back for a golem the wrecking bar took. Late-wired with it.
        private IGolemRebuilder _golemRebuilder;

        // Every golem standing in the world, for TryFindGolemAt. Unity scanned the scene with
        // FindObjectsByType; Core has no scene, so whoever owns the golems supplies them.
        private Func<IEnumerable<GolemEntity>> _golemRoster;

        private readonly List<PlaceableBuilding> _buildings = new List<PlaceableBuilding>();
        private Vector2Int _hoveredCell;

        // The pipes that run under a belt (docs/crossings-design.md). The belt is the tile's GridMap
        // occupant, so everything that asks what stands there finds the belt; the pipe waits here,
        // and takes the tile back when the belt goes.
        private readonly Dictionary<Vector2Int, PlaceableBuilding> _pipesUnder = new Dictionary<Vector2Int, PlaceableBuilding>();

        public BuildModeController()
        {
            History = new BuildHistory(this);
            Layouts = new LayoutTool(this);
            Outlines = new LayoutOutlines(this);
        }

        /// <summary>The copy tool, and the layout in hand (docs/layouts-design.md §2).</summary>
        public LayoutTool Layouts { get; }

        /// <summary>What was stamped and couldn't be paid for yet (docs/layouts-design.md §3).</summary>
        public LayoutOutlines Outlines { get; }

        /// <summary>What the player built and demolished, and the way back (docs/layouts-design.md §4).</summary>
        public BuildHistory History { get; }

        /// <summary>Raised for every popup Unity spawned; the scene floats the text over the cell.</summary>
        public event Action<BuildPopup> PopupRaised;

        /// <summary>Raised once a building is fully placed and registered.</summary>
        public event Action<PlaceableBuilding> BuildingPlaced;

        /// <summary>Raised once a building has been unregistered and removed.</summary>
        public event Action<PlaceableBuilding> BuildingRemoved;

        /// <summary>
        /// Raised after any change that can alter a belt's or pipe's picture -- the scene
        /// redraws <see cref="PlaceableBelt.Shape"/> and <see cref="PlaceableSteamPipe.Shape"/>.
        /// </summary>
        public event Action ConnectedShapesChanged;

        /// <summary>
        /// Every building this mode knows of: the ones it placed or rebuilt, plus any the scene
        /// registered with <see cref="RegisterExistingBuilding"/>. Removed buildings leave it.
        /// </summary>
        public IReadOnlyList<PlaceableBuilding> Buildings => _buildings;

        /// <summary>
        /// Direction the next placed building/belt will face. Cycled with R. Held here rather
        /// than on the prefab because it must persist between placements -- laying a run of
        /// belts means orienting once and clicking several times.
        /// </summary>
        public Facing PlacementFacing { get; private set; } = Facing.North;

        /// <summary>
        /// Whether the player is currently holding a placeable. Used to arbitrate the shared R
        /// key: in build mode R turns the ghost, otherwise the interactor uses it to turn the
        /// nearest golem. One binding, two meanings, decided by whether a tool is in hand.
        /// </summary>
        public bool IsPlacementActive => _buildingPrefab != null;

        /// <summary>
        /// Whether the wrecking bar is in hand: clicks remove buildings and place nothing.
        ///
        /// <para>
        /// <b>Why this had to exist.</b> Removal was only ever reachable by clicking an occupied
        /// cell <em>while holding a placeable</em> -- every click is gated on
        /// <c>BuildClickPolicy.ShouldPlace</c>. That was invisible while there was no way out of
        /// build mode, because a placeable was then always in hand. The moment a way out
        /// shipped, "click a depot to take it back" quietly stopped working for anyone who had
        /// put their tool down -- found in playtest.
        /// </para>
        ///
        /// <para>
        /// A mode rather than a modifier key, and rather than simply letting any click demolish:
        /// demolition is destructive and the cursor is already overloaded (harvest, interact,
        /// place). It sits in the build menu beside the things it undoes.
        /// </para>
        /// </summary>
        public bool IsDemolishActive { get; private set; }

        /// <summary>
        /// Whether a click belongs to build mode at all -- either tool counts. Distinct from
        /// <see cref="IsPlacementActive"/>, which arbitrates R: there is nothing to rotate while
        /// demolishing, so R must still reach a bench or a golem.
        /// </summary>
        public bool IsBuildToolActive => IsPlacementActive || IsDemolishActive || Layouts.IsActive;

        /// <summary>Whether R turns what's in hand, a placeable or a layout, rather than a bench or a golem.</summary>
        public bool TakesRotateKey => IsPlacementActive || Layouts.Held != null;

        // Set by PlaceOrRemove on a failed cost check (and the other refusals), for the build
        // menu (or a test) to surface.
        public string LastStatusMessage { get; private set; } = "";

        public PlaceableBuilding ActivePrefab => _buildingPrefab;
        public IReadOnlyList<PlaceableBuilding> AvailablePrefabs => _availablePrefabs;

        /// <summary>The cell the pointer is over, as of the last <see cref="Hover"/>.</summary>
        public Vector2Int HoveredCell => _hoveredCell;

        // --- Wiring --------------------------------------------------------------------------

        // Programmatic setup used by tests and the scene.
        public void Configure(GridMap gridMap, PlaceableBuilding buildingPrefab)
        {
            _gridMap = gridMap;
            _buildingPrefab = buildingPrefab;
        }

        // Wires the economy separately from Configure so a scene that never calls this keeps
        // placement free.
        // postBufferId: the Pneumatic Post's store, spent and refunded after the pack
        // (crates-design §10); null for none.
        public void ConfigureEconomy(StorageBufferRegistry stockpile, string stockpileBufferId, PlaceableBuilding[] availablePrefabs,
            string postBufferId = null)
        {
            _stockpile = stockpile;
            _stockpileBufferId = stockpileBufferId;
            _wallet = stockpile == null ? null : new PlayerWallet(stockpile, stockpileBufferId, postBufferId);
            _availablePrefabs = availablePrefabs;
        }

        /// <summary>
        /// Wires belt placement. Separate again for the same reason ConfigureEconomy is: a scene
        /// with no belts never calls it and nothing changes there.
        /// </summary>
        public void ConfigureBelts(BeltNetwork beltNetwork, SpatialEndpointRegistry spatialEndpoints, ConveyorSystem conveyor)
        {
            _beltNetwork = beltNetwork;
            _spatialEndpoints = spatialEndpoints;
            _conveyor = conveyor;
        }

        /// <summary>Wires steam placement. Separate again, for the same reason ConfigureBelts is.</summary>
        public void ConfigureSteam(SteamNetwork steamNetwork) => _steamNetwork = steamNetwork;

        public void ConfigureFreight(FreightMastRegistry mastRegistry) => _mastRegistry = mastRegistry;

        public void ConfigureStationWiring(IPlacedStationConfigurator configurator) =>
            _stationConfigurator = configurator;

        public void ConfigureClockTower(ClockTowerSite site) => _clockTowerSite = site;

        /// <summary>
        /// Late-wired by the scene, for the same reason <see cref="ConfigureStationWiring"/> is.
        /// </summary>
        public void ConfigureGolemDismantling(IGolemDismantler dismantler) => _golemDismantler = dismantler;

        public void ConfigureGolemRebuilding(IGolemRebuilder rebuilder) => _golemRebuilder = rebuilder;

        /// <summary>The golems standing in the world -- what Unity found with FindObjectsByType.</summary>
        public void ConfigureGolemRoster(Func<IEnumerable<GolemEntity>> golems) => _golemRoster = golems;

        /// <summary>
        /// Puts a building the scene authored onto the grid and into <see cref="Buildings"/>,
        /// without charging or marking it runtime-placed -- scene furniture, which the refund
        /// and the save system both leave alone. Its parts are NOT registered: an authored
        /// building is wired by whoever authored it.
        /// </summary>
        public void RegisterExistingBuilding(PlaceableBuilding building, Vector2Int cell)
        {
            if (building == null || _gridMap == null)
            {
                return;
            }

            building.Cell = cell;
            if (_gridMap.TryOccupy(cell, building))
            {
                _buildings.Add(building);
            }
        }

        // --- The buildable area (docs/progression-design.md §3.3) -------------------------
        // -1 means UNBOUNDED, following ResourceNode.Infinite and StorageBuffer.Unlimited's
        // sentinel idiom, and it is the default: a rig that never calls ConfigurePlacementBounds
        // places exactly where it always could.
        private int _placementHalfExtent = -1;
        private int _placementStreetDepth;

        /// <summary>
        /// Bounds placement to the ground that is actually drawn.
        ///
        /// <para>
        /// The bound is the WORLD (workshop + street), not the workshop: the five traders stand
        /// out on the street, so bounding to the room would forbid the belts and depots that
        /// reach them. See <see cref="FloorLayout.IsInsideWorld(Vector2Int, int, int)"/>.
        /// </para>
        /// </summary>
        public void ConfigurePlacementBounds(int halfExtent, int streetDepth)
        {
            _placementHalfExtent = halfExtent;
            _placementStreetDepth = streetDepth;
        }

        // The live room, for Floor Expansion (§11 item 15). Held rather than copied: new floor
        // has to be buildable the moment it is paid for, without a second call to re-bound.
        private FloorBounds _placementBounds;

        public void ConfigurePlacementBounds(FloorBounds bounds, int streetDepth)
        {
            _placementBounds = bounds;
            if (bounds != null)
            {
                _placementHalfExtent = bounds.HalfExtent;
                _placementStreetDepth = streetDepth;
            }
        }

        /// <summary>
        /// Whether a building may stand on <paramref name="cell"/> at all. Public so the ghost,
        /// the click and a test all read one answer -- a ghost that promises a tile placement
        /// then refuses is the bug this replaced, not an improvement on it.
        /// </summary>
        public bool IsCellBuildable(Vector2Int cell)
        {
            if (_placementHalfExtent < 0)
            {
                return true;
            }

            if (_placementBounds != null)
            {
                return _placementBounds.IsGround(cell, _placementStreetDepth);
            }

            return FloorLayout.IsInsideWorld(cell, _placementHalfExtent, _placementStreetDepth);
        }

        // --- The three tools ---------------------------------------------------------------------

        /// <summary>
        /// Picks up the wrecking bar, putting down any placeable or layout first -- they are one
        /// cursor and cannot both be held.
        /// </summary>
        public void EnterDemolishMode()
        {
            _buildingPrefab = null;
            Layouts.PutAway();
            IsDemolishActive = true;
            LastStatusMessage = "";
            EndDrag();
        }

        /// <summary>
        /// Called by the build menu when the player picks a placeable type. Takes the wrecking
        /// bar out of the player's hand, because <b>the two are one cursor and cannot both be
        /// held</b> -- the exact mirror of what <see cref="EnterDemolishMode"/> does to a
        /// placeable.
        ///
        /// <para>
        /// <b>That mirror was missing once, and it did far more than leave a row highlighted.</b>
        /// Every mode question here is asked as <c>IsDemolishActive</c> FIRST, so a player who
        /// picked Demolish and then Depot got: no placement at all, an inverted ghost, no facing
        /// arrow -- so R went silently invisible -- and any drag turned into a demolition sweep.
        /// Fixed HERE rather than in the menu that reported it: the invariant belongs to the
        /// state, or the next caller reintroduces it.
        /// </para>
        /// </summary>
        public void SetActivePrefab(PlaceableBuilding prefab)
        {
            _buildingPrefab = prefab;
            IsDemolishActive = false;
            Layouts.PutAway();
            LastStatusMessage = "";
            // A run in progress belonged to the tool being put down, exactly as it does when the
            // bar is picked up.
            EndDrag();
        }

        /// <summary>
        /// Puts the held placeable (or the wrecking bar) down -- leaves build mode. The build
        /// menu, a test and the key binding all take this path.
        ///
        /// <para>
        /// <b>Why this had to exist.</b> There was once no way out of build mode at all, so once
        /// a row was clicked <see cref="IsPlacementActive"/> stayed true for the rest of the
        /// session, and -- because R is arbitrated on exactly that flag -- <b>R could never again
        /// reach the Hand-Crank Bench or a golem</b>.
        /// </para>
        /// </summary>
        public bool CancelPlacement()
        {
            if (!IsBuildToolActive)
            {
                return false;
            }

            _buildingPrefab = null;
            Layouts.PutAway();
            EndDrag();
            // The wrecking bar leaves by the same doors the placeables do.
            IsDemolishActive = false;
            LastStatusMessage = "";
            return true;
        }

        /// <summary>Turns the ghost one step clockwise.</summary>
        public void RotatePlacement() => PlacementFacing = FacingUtility.RotateClockwise(PlacementFacing);

        /// <summary>
        /// The R key. Turns the ghost only when a placeable or a layout is actually in hand; otherwise R
        /// belongs to the interactor, which turns the nearest golem. Returns whether build mode
        /// took the key.
        /// </summary>
        public bool RotateKey()
        {
            if (!TakesRotateKey)
            {
                return false;
            }
            if (Layouts.Held != null)
            {
                Layouts.Turn();
            }
            else
            {
                RotatePlacement();
            }
            return true;
        }

        /// <summary>
        /// The pick key (docs/layouts-design.md §4): takes the tool for the building on
        /// <paramref name="cell"/>, facing the way it faces, or a copy of the golem there, to set down
        /// as a layout of one. Over bare ground it puts the tool down. A building that isn't in the menu
        /// leaves the hands as they are.
        /// </summary>
        public void Pick(Vector2Int cell)
        {
            if (OccupantAt(cell) is PlaceableBuilding building)
            {
                PlaceableBuilding prefab = FindPrefab(building.PrefabKey);
                if (prefab != null)
                {
                    SetActivePrefab(prefab);
                    PlacementFacing = building.Facing;
                }
                return;
            }
            if (!TryFindGolemAt(cell, out GolemEntity golem))
            {
                CancelPlacement();
                return;
            }
            if (!Layouts.IsOpen)
            {
                Say(cell, LayoutTool.Closed);
                return;
            }
            GolemCopy copy = GolemCopy.Of(golem);
            if (copy != null)
            {
                _hoveredCell = cell;
                Layouts.Hold(FactoryLayout.Of(copy, FindPrefab));
                Layouts.Hover(cell);
            }
        }

        // --- Pointer -----------------------------------------------------------------------------

        /// <summary>
        /// The pointer moved over <paramref name="cell"/>. Carries a live drag there -- what
        /// Unity's Update did with the hovered cell.
        /// </summary>
        public void Hover(Vector2Int cell)
        {
            _hoveredCell = cell;
            if (Layouts.IsActive)
            {
                Layouts.Hover(cell);
                return;
            }
            ExtendDrag(cell);
        }

        /// <summary>
        /// A click at <paramref name="cell"/>. A click over UI belongs to that UI, not to the
        /// world underneath it: without this, closing a panel also tried to build on whatever
        /// tile the panel was covering, and *selecting* a placeable in the menu immediately
        /// tried to place one.
        /// </summary>
        public void Click(Vector2Int cell, bool pointerOverUi)
        {
            _hoveredCell = cell;
            if (!BuildClickPolicy.ShouldPlace(IsBuildToolActive, pointerOverUi))
            {
                return;
            }
            if (Layouts.IsActive)
            {
                Layouts.Press(cell);
                return;
            }

            History.BeginGesture();
            int before = _buildings.Count;
            bool crossing = _pipesUnder.ContainsKey(cell);
            PlaceOrRemove(cell);
            // A run goes on from what the click laid, or from a tile left empty. It never goes on from
            // something that was standing there already: the drag's first step would turn it.
            if (IsDemolishActive || _buildings.Count > before || _gridMap?.IsOccupied(cell) != true)
            {
                BeginDrag(cell);
                _sweepOwes = IsDemolishActive && crossing ? cell : (Vector2Int?)null;
            }
        }

        /// <summary>
        /// The button came up: the run ends. The host must also call this if a drag ever
        /// outlives its button -- a drag that kept laying belts wherever the cursor went is the
        /// one failure mode of this feature a player could not undo in a single gesture.
        /// </summary>
        public void Release()
        {
            Layouts.Release();
            EndDrag();
        }

        /// <summary>
        /// What the ghost should show over <paramref name="cell"/> -- the rule the Unity ghost
        /// was coloured by, so the ghost and the click can never disagree.
        /// </summary>
        public BuildGhostState GhostStateFor(Vector2Int cell)
        {
            if (IsDemolishActive)
            {
                // The wrecking bar inverts the ghost: an OCCUPIED tile is the good one.
                return BuildGhostVisuals.ClassifyRemoval(HasRemovableThing(cell));
            }

            // Off the ground reads as Blocked rather than as a fourth state: the player's move
            // is the same one an occupied tile asks for -- put the cursor somewhere else.
            bool refused = !HasRoomFor(_buildingPrefab, cell, PlacementFacing, out _) || !IsCellBuildable(cell);
            return BuildGhostVisuals.Classify(refused, CanAffordActivePrefab());
        }

        /// <summary>
        /// Whether the player can lay <paramref name="prefab"/> on <paramref name="cell"/>: the tile is
        /// empty, or the two make a crossing, a belt straight over a pipe (docs/crossings-design.md §2).
        /// Otherwise <paramref name="why"/> is a few words for the cursor, or empty for a plain occupied tile.
        /// </summary>
        internal bool HasRoomFor(PlaceableBuilding prefab, Vector2Int cell, Facing facing, out string why)
        {
            why = "";
            if (_gridMap == null || !_gridMap.TryGetOccupant(cell, out object there))
            {
                return true;
            }
            if (_pipesUnder.ContainsKey(cell) || !(there is PlaceableBuilding building)
                || !PipeCrossingRules.IsBeltAndPipe(prefab, building))
            {
                return false;
            }
            if (!PipeCrossingRules.CanShareTile(prefab, building))
            {
                why = "can't cross a splitter";
                return false;
            }
            if (building.GetPart<PlaceableBelt>() is PlaceableBelt belt)
            {
                why = "can't cross a corner";
                return belt.Shape == BeltShape.Straight;
            }
            // The belt goes over a pipe. Steam will pass straight across it and no other way, so a
            // pipe that joins anything along the belt would be cut by it.
            if (_steamNetwork != null && (_steamNetwork.JoinsToward(cell, facing)
                || _steamNetwork.JoinsToward(cell, FacingUtility.Opposite(facing))))
            {
                why = "only straight across a pipe";
                return false;
            }
            why = "can't turn over a pipe";
            return _beltNetwork == null || _beltNetwork.ShapeIfLaid(cell, facing) == BeltShape.Straight;
        }

        /// <summary>
        /// Whether a saved or undone building can stand on <paramref name="cell"/> again. Looser than the
        /// player's rule: it stood there before, and its neighbours may not be back yet.
        /// </summary>
        internal bool CanStandAgain(string prefabKey, Vector2Int cell) =>
            _gridMap != null && (!_gridMap.TryGetOccupant(cell, out object there)
                || (!_pipesUnder.ContainsKey(cell) && PipeCrossingRules.CanShareTile(FindPrefab(prefabKey), there as PlaceableBuilding)));

        // Puts a building on its tile: on its own, or as the belt over a pipe or the pipe under a belt.
        private void Stand(PlaceableBuilding building, Vector2Int cell)
        {
            if (_gridMap.TryOccupy(cell, building))
            {
                return;
            }
            if (building.GetPart<PlaceableSteamPipe>() != null)
            {
                _pipesUnder[cell] = building;
                return;
            }
            _gridMap.TryGetOccupant(cell, out object pipe);
            _gridMap.Free(cell);
            _gridMap.TryOccupy(cell, building);
            _pipesUnder[cell] = (PlaceableBuilding)pipe;
        }

        // Takes a building off its tile. A pipe whose belt goes has the tile to itself again.
        private void Leave(PlaceableBuilding building, Vector2Int cell)
        {
            bool crossing = _pipesUnder.Remove(cell, out PlaceableBuilding pipe);
            if (crossing && pipe == building)
            {
                return;
            }
            _gridMap?.Free(cell);
            if (crossing)
            {
                _gridMap?.TryOccupy(cell, pipe);
            }
        }

        // Tells the steam which way it runs on this tile, from what stands there.
        private void RefreshCrossing(Vector2Int cell) =>
            _steamNetwork?.SetCrossing(cell, _pipesUnder.ContainsKey(cell) && OccupantAt(cell) is PlaceableBuilding belt
                ? PipeCrossingRules.AxisUnder(belt.Facing) : (Facing?)null);

        // --- What is on a cell ----------------------------------------------------------------------

        /// <summary>
        /// Whether this cell holds something the wrecking bar can actually take. A golem may
        /// share the tile and is not a building, so "occupied" is the wrong question.
        /// </summary>
        public bool HasRemovableBuilding(Vector2Int cell) =>
            _gridMap != null
            && _gridMap.TryGetOccupant(cell, out object occupant)
            && occupant is PlaceableBuilding building
            && !building.IsFixture;

        /// <summary>
        /// The golem standing on <paramref name="cell"/>, if any.
        ///
        /// <para>
        /// <b>Golems are NOT <c>GridMap</c> occupants</b> -- only buildings are (the TryOccupy
        /// calls in this file are the only ones in the project). A golem knows its own cell
        /// instead, so finding one is a scan rather than a lookup. Affordable because this runs
        /// on a click and on the hovered cell, never per golem per frame.
        /// </para>
        /// </summary>
        public bool TryFindGolemAt(Vector2Int cell, out GolemEntity golem)
        {
            golem = null;
            if (_golemRoster == null)
            {
                return false;
            }

            foreach (GolemEntity candidate in _golemRoster())
            {
                if (candidate != null && !candidate.IsRemoved && candidate.Cell == cell)
                {
                    golem = candidate;
                    return true;
                }
            }

            return false;
        }

        /// <summary>What a refusal calls a fixture: its own display name, else the building's.</summary>
        private static string FixtureName(PlaceableBuilding building) =>
            building.GetPart<PlaceableClockTower>()?.DisplayName ?? building.name;

        /// <summary>
        /// Puts a fixture on the world across a whole footprint (G10: the Clock Tower is three
        /// cells square). Every cell is occupied by it, so nothing can be built over the
        /// footprint, and a click on any of them finds it -- and is refused.
        /// </summary>
        public void RegisterFixture(PlaceableBuilding building, Vector2Int cell, IEnumerable<Vector2Int> footprint)
        {
            if (building == null || _gridMap == null)
            {
                return;
            }

            // NOT in Buildings: that list is the factory, which the save, the refund and every
            // count of "what the player built" read. A fixture is the town's.
            building.IsFixture = true;
            building.Cell = cell;
            _gridMap.TryOccupy(cell, building);
            foreach (Vector2Int other in footprint)
            {
                if (other != cell)
                {
                    _gridMap.TryOccupy(other, building);
                }
            }
        }

        /// <summary>Whether the wrecking bar has something to take back at this cell.</summary>
        public bool HasRemovableThing(Vector2Int cell) =>
            HasRemovableBuilding(cell) || (_golemDismantler != null && TryFindGolemAt(cell, out _)) || Outlines.All.Any(o => o.Cell == cell);

        /// <summary>
        /// Whether the active prefab's cost is currently payable. With no stockpile wired
        /// placement is free, so this is always true there -- exactly matching PlaceOrRemove's
        /// own cost check, so the ghost can never promise something placement will then refuse.
        /// </summary>
        public bool CanAffordActivePrefab()
        {
            if (_buildingPrefab == null || _stockpile == null)
            {
                return true;
            }

            return _wallet?.CanAfford(_buildingPrefab.Cost) ?? UI.ConstructionCostPolicy.CanAfford(ReadStock, _buildingPrefab.Cost);
        }

        private int ReadStock(string itemType) => _wallet?.Quantity(itemType) ?? 0;

        private void Popup(Vector2Int cell, string text, BuildPopupKind kind)
        {
            if (!string.IsNullOrEmpty(text) && !History.Undoing)
            {
                PopupRaised?.Invoke(new BuildPopup(cell, text, kind));
            }
        }

        // ===================================================================================
        // Click-and-drag: laying a RUN.
        // ===================================================================================
        //
        // Belts and steam pipes are the two things a player lays fifteen of in a row. A drag
        // lays the run and POINTS IT ALONG ITSELF, which is the half that matters: the facing of
        // every belt but the last is only knowable once the drag has reached the next cell, so
        // each cell is laid facing the cursor and then turned as the run goes on (Reface /
        // BeltNetwork.TrySetFacing, neither of which disturbs the lane or its cargo).
        //
        // THE WRECKING BAR DRAGS TOO, and its run is deliberately not the mirror image of a
        // placement run: it never stops, and it never takes a golem. See DemolishDragged.
        private bool _dragActive;

        /// <summary>Whether this run is the wrecking bar's rather than a placeable's.</summary>
        private bool _dragDemolishing;

        private Vector2Int _dragLastCell;

        /// <summary>The crossing a sweep started on: the click took its pipe, and the sweep's first step takes its belt.</summary>
        private Vector2Int? _sweepOwes;
        private readonly List<Vector2Int> _dragStepScratch = new List<Vector2Int>();

        // Cells this drag laid. Purely so the player can wiggle back over their own run without
        // it counting as "blocked": every OTHER occupied cell ends the drag, because a run that
        // silently skipped a wall would leave the belt before the gap pointing into it.
        private readonly HashSet<Vector2Int> _dragPlacedCells = new HashSet<Vector2Int>();

        /// <summary>Whether a run is being laid right now.</summary>
        public bool IsDragging => _dragActive || Layouts.IsBoxing;

        /// <summary>Starts a run at the cell the click just landed on.</summary>
        public void BeginDrag(Vector2Int anchor)
        {
            if (IsDemolishActive)
            {
                // The wrecking bar drags unconditionally -- the tool IS the flag. Safe to make
                // destructive-by-the-gesture for the same reason removal is a full refund: a
                // swept building comes back for nothing.
                _dragActive = true;
                _dragDemolishing = true;
                _dragLastCell = anchor;
                _dragPlacedCells.Clear();
                return;
            }

            if (_buildingPrefab == null || !_buildingPrefab.IsDragPlaceable)
            {
                return;
            }

            _dragActive = true;
            _dragDemolishing = false;
            _dragLastCell = anchor;
            _dragPlacedCells.Clear();
            // The anchor counts as ours whether or not the click actually placed anything: if it
            // did, the run may need to turn it; if it did not, the very first step will find it
            // occupied or refused and end the drag there.
            _dragPlacedCells.Add(anchor);
        }

        public void EndDrag()
        {
            History.EndGesture();
            _dragActive = false;
            _dragDemolishing = false;
            _sweepOwes = null;
            _dragPlacedCells.Clear();
        }

        /// <summary>Carries a live drag up to <paramref name="cell"/>, laying every cell on the way.</summary>
        public void ExtendDrag(Vector2Int cell)
        {
            if (!_dragActive || cell == _dragLastCell || _gridMap == null)
            {
                return;
            }

            _dragStepScratch.Clear();
            BuildDragPath.AppendCells(_dragLastCell, cell, _dragStepScratch);

            for (int i = 0; i < _dragStepScratch.Count; i++)
            {
                Vector2Int next = _dragStepScratch[i];
                if (_dragDemolishing)
                {
                    if (_sweepOwes is Vector2Int start)
                    {
                        _sweepOwes = null;
                        DemolishDragged(start);
                    }
                    DemolishDragged(next);
                    _dragLastCell = next;
                    continue;
                }

                Facing stepFacing = BuildDragPath.StepFacing(_dragLastCell, next, PlacementFacing);

                if (_dragPlacedCells.Contains(next))
                {
                    // Wiggled back over our own run. Re-anchor and carry on, laying nothing --
                    // and pointedly NOT re-facing the cell we came from, which would turn the
                    // run backwards into itself. The next forward step re-faces it correctly.
                    _dragLastCell = next;
                    continue;
                }

                if (!LeavesCrossingStraight(_dragLastCell, stepFacing))
                {
                    // A run can't turn on a crossing. It waits there rather than ending, so a hand
                    // that wavers on the way across doesn't lose the run.
                    return;
                }

                if (!TryPlaceDragged(next, stepFacing))
                {
                    // Blocked, off the ground, or unaffordable. The run stops where it stopped
                    // rather than skipping the obstruction, because a run with a hole in it
                    // leaves the belt before the hole pointing at nothing.
                    EndDrag();
                    return;
                }

                // Only now does the cell we came from know which way the run leaves it -- after
                // the next cell is really there, so a refusal never leaves a belt aimed at a wall.
                RefaceDragged(_dragLastCell, stepFacing);

                _dragPlacedCells.Add(next);
                _dragLastCell = next;

                // The ghost keeps the direction the run is going, so letting go and clicking
                // again continues the line rather than restarting it at whatever R last chose.
                PlacementFacing = stepFacing;
            }
        }

        /// <summary>
        /// One cell of a wrecking-bar run: takes back the building standing here, if any.
        ///
        /// <para>
        /// <b>It does NOT stop at an empty cell, and that is the deliberate asymmetry with the
        /// placement run.</b> A placed run has to be CONTINUOUS to mean anything; a demolition
        /// has no such requirement. Sweeping the bar across a corner of the factory is meant to
        /// clear what is there and pass over what is not.
        /// </para>
        ///
        /// <para>
        /// <b>It does not take GOLEMS, and a click still does.</b> The full refund does not make
        /// a golem whole: a demolished building re-placed is identical, while a dismantled golem
        /// hands back its chassis and cargo and loses <em>the program</em>. Undo brings that back
        /// (<see cref="BuildHistory"/>), but only while it's one of the last few things done, so a
        /// golem still costs one deliberate click.
        /// </para>
        ///
        /// <para>
        /// Every other rule is the click's, unchanged, because this calls the same
        /// <see cref="DemolishBuilding"/>: full refund, runtime-placed only, and refused outright
        /// if the stockpile has no room. A refusal leaves that one building standing and the
        /// sweep carries on.
        /// </para>
        /// </summary>
        private void DemolishDragged(Vector2Int cell)
        {
            // Both halves of a crossing: the sweep is meant to clear what is there.
            if (_pipesUnder.TryGetValue(cell, out PlaceableBuilding pipe))
            {
                DemolishBuilding(pipe, cell, refund: true);
            }
            if (_gridMap.TryGetOccupant(cell, out object occupant) && occupant is PlaceableBuilding building)
            {
                DemolishBuilding(building, cell, refund: true);
            }
            Outlines.Clear(cell);
        }

        // One cell of a run. Deliberately NOT PlaceOrRemove: that method is the player's CLICK,
        // and a click on an occupied cell demolishes what is there. Dragging a belt run across
        // your own depot must never eat the depot.
        private bool TryPlaceDragged(Vector2Int cell, Facing facing)
        {
            if (_buildingPrefab == null || !IsCellBuildable(cell) || !HasRoomFor(_buildingPrefab, cell, facing, out _))
            {
                return false;
            }

            // A pipe dragged ALONG a belt would be a row of crossings that join nothing, each paid for.
            if (OccupantAt(cell) is PlaceableBuilding there && there.GetPart<PlaceableBelt>() != null
                && !PipeCrossingRules.IsAlong(PipeCrossingRules.AxisUnder(there.Facing), facing))
            {
                return false;
            }

            Facing previous = PlacementFacing;
            PlacementFacing = facing;
            int before = _buildings.Count;
            PlaceInternal(cell);
            PlacementFacing = previous;

            // PlaceInternal reports a refusal by building nothing (it withdraws the cost atomically
            // and returns early on a shortfall). Not by occupancy: a crossing's tile had something on it.
            return _buildings.Count > before;
        }

        // Whether a run on a crossing's tile can go on toward `step`: a belt only the way it faces, a
        // pipe only across the belt above it.
        private bool LeavesCrossingStraight(Vector2Int cell, Facing step)
        {
            if (!_pipesUnder.ContainsKey(cell) || !(OccupantAt(cell) is PlaceableBuilding belt))
            {
                return true;
            }
            return _buildingPrefab?.GetPart<PlaceableSteamPipe>() != null
                ? PipeCrossingRules.IsAlong(PipeCrossingRules.AxisUnder(belt.Facing), step)
                : belt.Facing == step;
        }

        // Turns a cell the current drag already laid, so the run points along itself.
        private void RefaceDragged(Vector2Int cell, Facing facing)
        {
            // Nothing on a crossing turns: the steam's way across is read off the belt, and the belt
            // may be one that was there before this run.
            if (!_dragPlacedCells.Contains(cell) || _pipesUnder.ContainsKey(cell) || _gridMap == null
                || !_gridMap.TryGetOccupant(cell, out object occupant))
            {
                return;
            }

            var building = occupant as PlaceableBuilding;
            if (building == null || building.Facing == facing)
            {
                return;
            }

            building.Facing = facing;

            // A belt's facing IS its routing, so the lane graph has to be told before the
            // picture is. Both are no-ops for a pipe, whose Facing is read only as the
            // orientation of an ISOLATED stub.
            PlaceableBelt belt = building.GetPart<PlaceableBelt>();
            if (belt != null && _beltNetwork != null)
            {
                _beltNetwork.TrySetFacing(cell, facing);
                belt.Reface(facing);
            }

            RefreshConnectedShapes();
        }

        /// <summary>
        /// Re-derives every belt and pipe picture from the networks that own them. Called
        /// wherever the built world changes. Recomputed wholesale rather than patched per cell,
        /// for the reason BeltNetwork.Relink is.
        /// </summary>
        private void RefreshConnectedShapes()
        {
            if (IsBatching)
            {
                return; // once, when the batch ends
            }
            for (int i = 0; i < _buildings.Count; i++)
            {
                PlaceableBuilding building = _buildings[i];
                if (_steamNetwork != null)
                {
                    building.GetPart<PlaceableSteamPipe>()?.RefreshShape(_steamNetwork, building.Facing);
                }
                if (_beltNetwork != null)
                {
                    building.GetPart<PlaceableBelt>()?.RefreshShape(_beltNetwork, building.Cell);
                }
            }

            ConnectedShapesChanged?.Invoke();
        }

        private int _batches;

        /// <summary>
        /// Many pieces are being built or taken back as one act. What's worked out from the whole
        /// factory, the pictures of every belt and pipe and what the player can use, waits for the
        /// last of them: worked out again for each, the largest stamp stopped the game for a third
        /// of a second.
        /// </summary>
        public bool IsBatching => _batches > 0;

        internal void Batch(Action work)
        {
            _batches++;
            _beltNetwork?.BeginBatch();
            try
            {
                work();
            }
            finally
            {
                _batches--;
                _beltNetwork?.EndBatch();
                if (!IsBatching)
                {
                    RefreshConnectedShapes();
                    EventBus.Publish(new WorldInteractablesChangedEvent("a layout"));
                }
            }
        }

        // ===================================================================================
        // The click.
        // ===================================================================================

        public void PlaceOrRemove(Vector2Int cell)
        {
            if (_gridMap == null)
            {
                return;
            }

            GridMap map = _gridMap;
            if (!IsDemolishActive && map.TryGetOccupant(cell, out object standing) && !_pipesUnder.ContainsKey(cell)
                && PipeCrossingRules.IsBeltAndPipe(_buildingPrefab, standing as PlaceableBuilding))
            {
                // A belt over a pipe or a pipe under a belt, never a demolition: whoever clicks a pipe
                // with a belt in hand means to cross it, even where it can't be done.
                if (HasRoomFor(_buildingPrefab, cell, PlacementFacing, out string why))
                {
                    PlaceInternal(cell);
                }
                else
                {
                    LastStatusMessage = "A belt and a steam pipe cross only where the belt runs straight and the pipe goes square across it.";
                    Popup(cell, why, BuildPopupKind.Refused);
                }
                return;
            }

            if (map.IsOccupied(cell))
            {
                if (map.TryGetOccupant(cell, out object occupant) && occupant is PlaceableBuilding building)
                {
                    // The player's own click at a cell: a sale being reversed, so it pays back. On a
                    // crossing it takes the pipe, and the belt above goes on running.
                    DemolishBuilding(_pipesUnder.TryGetValue(cell, out PlaceableBuilding pipe) ? pipe : building, cell, refund: true);
                }
                else if (IsDemolishActive && !TryDismantleGolemAt(cell))
                {
                    // Not a building, and not a golem either. Says so rather than doing nothing,
                    // because a silent click on the wrecking bar reads as the tool being broken.
                    LastStatusMessage = "Nothing to remove there -- that tile is not a building.";
                    Popup(cell, "not a building", BuildPopupKind.Refused);
                }

                return;
            }

            // A golem standing on an UNoccupied tile, which is the normal case: golems are not
            // GridMap occupants. Checked before the empty-tile refusal below, or the wrecking
            // bar would say "nothing here" while the player is looking straight at a golem.
            if (IsDemolishActive && TryDismantleGolemAt(cell))
            {
                return;
            }

            if (IsDemolishActive)
            {
                bool cleared = Outlines.Clear(cell) > 0;
                Popup(cell, cleared ? "outline cleared" : "nothing here", cleared ? BuildPopupKind.Refund : BuildPopupKind.Refused);
                return;
            }

            if (_buildingPrefab == null)
            {
                return;
            }

            // REMOVAL is checked above and is deliberately NOT bounded: a building standing off
            // the ground (an old save, a bound that moved) must always be removable, or it is
            // litter the player cannot clear.
            if (!IsCellBuildable(cell))
            {
                LastStatusMessage = "Can't build there -- that is outside the workshop and the street.";
                Popup(cell, "off the ground", BuildPopupKind.Refused);
                return;
            }

            PlaceInternal(cell);
        }

        /// <summary>
        /// Rebuilds a building a save file describes, at the cell and facing it was saved with.
        ///
        /// <para>
        /// DOES NOT CHARGE THE COST, for the same reason
        /// <c>GolemConstructionStation.TryRespawnGolem</c> does not: the player paid for this
        /// building in the session that placed it, and charging on load would be a tax that
        /// simply fails for anyone who has since spent their stockpile.
        /// </para>
        ///
        /// <para>
        /// Everything else goes through the same occupancy and endpoint registration a placement
        /// does, because a restored belt that never reached BeltNetwork would be a lane the
        /// player can see and items cannot use.
        /// </para>
        /// </summary>
        public bool TryRebuildSavedBuilding(
            string prefabKey, Vector2Int cell, Facing facing, out PlaceableBuilding instance)
        {
            instance = null;
            PlaceableBuilding prefab = FindPrefab(prefabKey);
            if (prefab == null || _gridMap == null)
            {
                return false;
            }

            if (!CanStandAgain(prefabKey, cell))
            {
                return false;
            }

            instance = prefab.Instantiate();
            instance.Cell = cell;
            instance.Facing = facing;
            instance.MarkRuntimePlaced(prefabKey);
            Stand(instance, cell);
            _buildings.Add(instance);
            RegisterPlacedEndpoints(instance, cell, facing);
            Outlines.Built(instance);
            BuildingPlaced?.Invoke(instance);

            // Its own publish: a save restore builds the instance here rather than through
            // PlaceInternal, so it would otherwise be the one path that left a loaded factory
            // full of buildings the player could not interact with.
            EventBus.Publish(new WorldInteractablesChangedEvent("building restored"));
            return true;
        }

        /// <summary>
        /// Removes every building the player placed, leaving the ones authored into the scene
        /// alone. The counterpart of <c>StorageBufferRegistry.Clear()</c>: a load must REPLACE
        /// the built world, not merge into it, or loading twice stacks two factories on one
        /// floor.
        /// </summary>
        public int ClearRuntimePlacedBuildings()
        {
            var placed = new List<PlaceableBuilding>();
            foreach (PlaceableBuilding building in _buildings)
            {
                if (building != null && building.IsRuntimePlaced)
                {
                    placed.Add(building);
                }
            }

            foreach (PlaceableBuilding building in placed)
            {
                // refund: false, and this is NOT a detail. A load REPLACES the built world, and
                // it sweeps exactly the buildings a refund pays out on -- the runtime-placed
                // ones. Paying them back here would hand the player their whole factory's cost
                // in goods on every single load, on top of the buffers the save is about to
                // restore: save, load, save, load is an infinite resource duplicator. Only a
                // player's own click at a cell is a sale being reversed.
                DemolishBuilding(building, building.Cell, refund: false);
            }

            // What the player did, and what they copied, belong to the world this one replaces.
            History.Clear();
            Layouts.PutAway();
            Outlines.ClearAll();

            return placed.Count;
        }

        internal PlaceableBuilding FindPrefab(string prefabKey)
        {
            if (string.IsNullOrEmpty(prefabKey) || _availablePrefabs == null)
            {
                return null;
            }

            foreach (PlaceableBuilding prefab in _availablePrefabs)
            {
                if (prefab != null && prefab.name == prefabKey)
                {
                    return prefab;
                }
            }

            return null;
        }

        /// <summary>
        /// The wrecking bar's golem branch. Returns whether this click was <em>about</em> a golem
        /// at all -- true even when the dismantle was refused, because a refusal that reported
        /// "that tile is not a building" over a visible golem would be a lie.
        ///
        /// <para>
        /// Every rule here lives on the other side of <c>IGolemDismantler</c>: this method owns
        /// the status line and the popups, and nothing else. That split is why the refund cannot
        /// diverge between a golem removed with the wrecking bar and one removed by anything
        /// added later.
        /// </para>
        /// </summary>
        private bool TryDismantleGolemAt(Vector2Int cell)
        {
            if (_golemDismantler == null || !TryFindGolemAt(cell, out GolemEntity golem))
            {
                return false;
            }

            // Copied now: once it's gone there is no program to read.
            GolemCopy copy = GolemCopy.Of(golem);
            if (!_golemDismantler.TryDismantleGolem(golem, out IReadOnlyList<RecipeIngredient> refunded, out string refusalReason))
            {
                LastStatusMessage = refusalReason;
                Popup(cell, "kept", BuildPopupKind.Refused);
                return true;
            }

            History.GolemDismantled(golem, copy);
            LastStatusMessage = "";
            // A golem that cost nothing and carried nothing still has to say something happened,
            // or the click reads as the tool failing. "dismantled" is that floor.
            Popup(cell,
                refunded != null && refunded.Count > 0
                    ? "+" + UI.ConstructionCostPolicy.FormatCost(refunded)
                    : "dismantled",
                BuildPopupKind.Refund);
            return true;
        }

        // Every registration a placement made, undone in one place, so removal and a save's
        // "replace the built world" sweep can never drift apart.
        private void DemolishBuilding(PlaceableBuilding building, Vector2Int cell, bool refund)
        {
            // A landmark is part of the world, not the factory (G10): the Clock Tower stands on
            // its site whatever the wrecking bar thinks, and a load's sweep never reaches it
            // either, since it is not runtime-placed.
            if (building.IsFixture)
            {
                LastStatusMessage = $"The {FixtureName(building)} is part of the town. It stays.";
                return;
            }

            // COZY RULE: never take goods away as the price of tidying up. If the refund will
            // not fit, the building stays standing and says so -- a demolition that destroyed
            // what it could not hand back would be exactly the punishment a full refund exists
            // to remove. Checked before anything is torn down, so the refusal leaves the world
            // untouched rather than half-dismantled.
            // The wallet names the first good that won't fit (crates-design §4.6): with a 100 pack
            // and crates holding goods, "pack full of Scrap" is a thing the player can act on.
            string misfit = refund ? RefundMisfit(building) : null;
            if (misfit != null)
            {
                string full = "pack full of " + ItemTiers.DisplayName(misfit);
                LastStatusMessage = "Not demolished: " + full + ".";
                // A boiler, a Slag Heap and a Scrap Recycler empty by hand (2026-11-21, 2026-11-26):
                // say how, since their Coke is the usual misfit.
                if (misfit == ItemType.Coke && building.GetPart<ICokeHolder>()?.CokeStock > 0)
                {
                    LastStatusMessage += " Take its Coke out with [" + Settings.KeyNames.Inventory + "] first: what fits goes in your pack.";
                }
                Popup(cell, full, BuildPopupKind.Refused);
                return;
            }

            // Read what goes back NOW, before anything is torn down: unregistering a boiler from
            // the steam grid drops its SteamBoiler, and the Coke in it with it.
            List<RecipeIngredient> refundBundle = refund ? RefundFor(building) : null;

            // Tear the lane down BEFORE removing the building. BeltNetwork.TryRemove is what
            // clears any upstream belt's Next pointer; skipping it would leave a live belt
            // handing items to an unregistered segment that never ticks.
            if (_beltNetwork != null && building.GetPart<PlaceableBelt>() != null)
            {
                _beltNetwork.TryRemove(cell);
            }

            // A removed depot must stop being an endpoint too, or golems keep pushing into a
            // building that is no longer there. The same is true of everything else that
            // publishes an input tile, so the test is "did this building publish an endpoint",
            // not "was it a depot".
            if (_spatialEndpoints != null &&
                (building.GetPart<PlaceableDepot>() != null ||
                 building.GetPart<PlaceableClockTower>() != null ||
                 building.GetPart<PlaceableBoiler>() != null ||
                 building.GetPart<PlaceableFreightMast>() != null ||
                 building.GetPart<PlaceableSlagHeap>() != null ||
                 building.GetPart<PlaceableScrapRecycler>() != null ||
                 building.GetPart<PlaceableGolemFoundry>() != null))
            {
                _spatialEndpoints.Unregister(cell);
            }

            // The crate goes with its building, after its endpoint (crates-design §4.6): what it
            // held was read into the refund above, and a depot re-placed here starts empty. A
            // load's sweep removes it too; the save brings its contents back on the rebuilt one.
            ICrate crate = building.GetPart<ICrate>();
            if (crate != null && crate.OwnsBuffer && crate.CrateId != null)
            {
                _stockpile?.Remove(crate.CrateId);
            }

            // A demolished mast must leave the registry too, or a Zeppelin stays bound to a cell
            // with nothing on it.
            building.GetPart<PlaceableFreightMast>()?.UnregisterFromMastNetwork(_mastRegistry, cell);

            // Steam has to come out of the grid before the building goes, for the same reason a
            // belt does: a paved-over pipe that stayed registered would keep carrying steam
            // through a gap the player can see.
            if (_steamNetwork != null)
            {
                building.GetPart<PlaceableSteamPipe>()?.UnregisterFromSteamNetwork(_steamNetwork);
                building.GetPart<PlaceableBoiler>()?.UnregisterFromSteamNetwork(_steamNetwork);
            }

            // Pay back, in full, what was read before the teardown began.
            if (refundBundle != null)
            {
                RefundBuilding(refundBundle, cell);
            }

            Leave(building, cell);
            RefreshCrossing(cell);
            _buildings.Remove(building);
            building.MarkRemoved();
            Outlines.StandingChanged();
            BuildingRemoved?.Invoke(building);
            if (refund)
            {
                History.Demolished(building);
            }

            // Same sweep as after a placement, and it matters MORE here: a tee whose third arm
            // has just been lifted has to stop drawing an arm into an empty cell.
            RefreshConnectedShapes();

            // Removal matters as much as placement: the interactor's cached lists would
            // otherwise keep offering a demolished depot.
            EventBus.Publish(new WorldInteractablesChangedEvent("building demolished"));
        }

        /// <summary>
        /// Pays a demolished building's cost back into the stockpile, in full.
        ///
        /// <para>
        /// <b>Full, not a percentage, and that is a settled design call rather than a starting
        /// value.</b> The game is cozy, so placing and reorganising must not be punitive. A
        /// salvage fraction is a tax on changing your mind, in a game whose whole loop is laying
        /// something down, watching it be wrong, and moving it. Do not reintroduce one as
        /// "balance". It also makes "move a building" something the existing tools already do --
        /// remove, then place -- at no cost.
        /// </para>
        ///
        /// <para>
        /// <b>Only what the player actually paid for.</b> <see cref="PlaceableBuilding.IsRuntimePlaced"/>
        /// is false for anything authored into the scene, and refunding those would mint goods
        /// out of the furniture.
        /// </para>
        /// </summary>
        private void RefundBuilding(List<RecipeIngredient> refund, Vector2Int cell)
        {
            if (_wallet == null || refund.Count == 0)
            {
                return;
            }

            // Room was checked before a single registration was torn down (RefundMisfit), so
            // every unit lands.
            _wallet.Refund(refund);

            LastStatusMessage = "";
            Popup(cell, "+" + UI.ConstructionCostPolicy.FormatCost(refund), BuildPopupKind.Refund);
        }

        /// <summary>
        /// What demolishing <paramref name="building"/> hands back: its cost, if the player paid
        /// for it, plus everything it holds -- whoever built it.
        ///
        /// <para>
        /// <b>The contents are the G10 addition</b> (from playtest: "the coke is lost if you
        /// demolish the boiler"). A boiler's firebox, a slag heap's and a recycler's Coke, and the
        /// recycler's finished Scrap are real goods the player put in or the factory made, and the
        /// same argument that refunds a dismantled golem's cargo applies: the building most worth
        /// moving is often the one full of fuel, and burning that fuel as the price of moving it
        /// puts back the sting the full refund exists to remove. Contents are refunded whether or
        /// not the building was runtime-placed, exactly as golem cargo is; only the PRICE is gated
        /// on <see cref="PlaceableBuilding.IsRuntimePlaced"/>, because only the price could be
        /// minted out of scene furniture.
        /// </para>
        /// </summary>
        public static List<RecipeIngredient> RefundFor(PlaceableBuilding building)
        {
            var refund = new List<RecipeIngredient>();
            if (building == null)
            {
                return refund;
            }

            if (building.IsRuntimePlaced && building.Cost != null)
            {
                foreach (RecipeIngredient c in building.Cost)
                {
                    Add(refund, c.itemType, c.quantity);
                }
            }

            Add(refund, ItemType.Coke, building.GetPart<PlaceableBoiler>()?.Boiler?.CokeStock ?? 0);
            Add(refund, ItemType.Coke, building.GetPart<PlaceableSlagHeap>()?.Heap?.CokeStock ?? 0);
            ScrapRecycler recycler = building.GetPart<PlaceableScrapRecycler>()?.Recycler;
            Add(refund, ItemType.Coke, recycler?.CokeStock ?? 0);
            Add(refund, ItemType.Scrap, recycler?.ScrapStock ?? 0);

            // A Golem Foundry's golem under way, or built and waiting: its goods were the player's
            // (docs/golem-sales-design.md §2.2).
            PlaceableGolemFoundry foundry = building.GetPart<PlaceableGolemFoundry>();
            if (foundry != null)
            {
                foreach (RecipeIngredient c in foundry.GolemUnderWayRefund)
                {
                    Add(refund, c.itemType, c.quantity);
                }
            }

            // A crate's goods, if they are its own (crates-design §4.6). A Post crate's are the
            // shared store's, and stay there.
            ICrate crate = building.GetPart<ICrate>();
            if (crate != null && crate.OwnsBuffer && crate.Buffer != null)
            {
                foreach (string good in crate.Buffer.HeldGoods())
                {
                    Add(refund, good, crate.Buffer.GetQuantity(good));
                }
            }
            return refund;
        }

        /// <summary>A price with each good named once, in first-named order.</summary>
        internal static List<RecipeIngredient> Totals(IEnumerable<RecipeIngredient> bundle)
        {
            var totals = new List<RecipeIngredient>();
            foreach (RecipeIngredient c in bundle)
            {
                Add(totals, c.itemType, c.quantity);
            }
            return totals;
        }

        // --- A layout's doors (LayoutTool) ---------------------------------------------------------

        internal PlaceableBuilding PipeUnder(Vector2Int cell) => _pipesUnder.TryGetValue(cell, out PlaceableBuilding pipe) ? pipe : null;

        /// <summary>What the setup put in the world, which is on no tile of the grid: a box names it rather than copying it.</summary>
        internal Func<IEnumerable<PlaceableBuilding>> Authored { get; set; }

        internal IEnumerable<GolemEntity> Golems() => _golemRoster?.Invoke() ?? Array.Empty<GolemEntity>();

        internal int GolemRoom => _golemRebuilder?.GolemRoom ?? 0;

        /// <summary>A refusal, in a few words at <paramref name="cell"/>.</summary>
        internal void Say(Vector2Int cell, string text)
        {
            LastStatusMessage = text;
            Popup(cell, text, BuildPopupKind.Refused);
        }

        /// <summary>
        /// Builds what <paramref name="stamp"/> says this click can and leaves the rest as outlines, as
        /// one step for undo, and says at <paramref name="pointer"/> what it took and how much is left.
        /// Blocked anywhere, it does nothing.
        /// </summary>
        internal void Stamp(LayoutStamp stamp, Vector2Int pointer)
        {
            if (stamp.Refusal != null)
            {
                Say(pointer, stamp.Refusal);
                return;
            }
            if (stamp.ToBuild == 0)
            {
                Say(pointer, "already built here");
                return;
            }
            string rest = RestOf(stamp);
            if (stamp.Builds == 0 && !Outlines.WouldChange(stamp))
            {
                Say(pointer, rest);
                return;
            }

            History.BeginGesture();
            Outlines.MakeWay(stamp);
            BuildPieces(stamp);
            Outlines.Leave(stamp);
            History.EndGesture();
            SayBuilt(stamp, pointer, rest);
        }

        /// <summary>
        /// E beside an outline (docs/layouts-design.md §3): builds what the pack can pay for of all that
        /// was stamped with it, one step for undo. What's blocked is passed over. Returns false, having
        /// said why, when nothing can be built.
        /// </summary>
        public bool BuildOutlines(Outline outline)
        {
            LayoutStamp plan = Outlines.PlanFor(outline, fresh: true);
            string rest = RestOf(plan);
            if (plan.Builds == 0 && plan.ToBuild > 0)
            {
                Say(outline.Cell, rest);
                return false;
            }
            List<Outline> done = Outlines.DoneBy(plan, outline.Site);
            History.BeginGesture();
            BuildPieces(plan);
            Outlines.Remove(done);
            History.EndGesture();
            SayBuilt(plan, outline.Cell, rest);
            return true;
        }

        // Why a plan's other pieces aren't built: the workshop is full, the goods that are short, or what's in the way.
        private string RestOf(LayoutStamp plan)
        {
            string shortfall = plan.WorkshopFull ? LayoutStamp.NoMoreGolems
                : _wallet?.CostsWaived == true ? "" : UI.ConstructionCostPolicy.FormatShortfall(_wallet, plan.Price);
            return shortfall.Length > 0 ? shortfall : plan.Refusal ?? "";
        }

        private void BuildPieces(LayoutStamp stamp)
        {
            if (stamp.Builds == 0)
            {
                return;
            }
            Batch(() =>
            {
                foreach (StampPiece piece in stamp.Pieces.Where(p => p.State == StampState.Built))
                {
                    if (piece.Building != null)
                    {
                        History.Placed(PutBack(piece.Building));
                    }
                    else if (_golemRebuilder.TryStampGolem(piece.Golem, out GolemEntity golem, out string refusal))
                    {
                        History.GolemStamped(golem);
                    }
                    else
                    {
                        throw new InvalidOperationException("a stamp was told a golem could be built: " + refusal);
                    }
                }
            });
        }

        private void SayBuilt(LayoutStamp stamp, Vector2Int pointer, string rest)
        {
            LastStatusMessage = "";
            if (stamp.Builds == 0 && stamp.ToBuild > 0)
            {
                LastStatusMessage = rest;
                Popup(pointer, "outlined  ·  " + rest, BuildPopupKind.Spent);
                return;
            }
            var said = new List<string>();
            if (_wallet != null && !_wallet.CostsWaived && stamp.Cost.Count > 0)
            {
                said.Add("-" + UI.ConstructionCostPolicy.FormatCost(stamp.Cost));
            }
            if (stamp.Builds < stamp.ToBuild)
            {
                said.Add($"built {stamp.Builds} of {stamp.ToBuild}");
                LastStatusMessage = rest;
            }
            Popup(pointer, string.Join("  ·  ", said), BuildPopupKind.Spent);
        }

        // --- Undo's doors (BuildHistory): the demolition, charge and registration a click makes ---

        internal PlayerWallet Wallet => _wallet;

        internal object OccupantAt(Vector2Int cell) =>
            _gridMap != null && _gridMap.TryGetOccupant(cell, out object occupant) ? occupant : null;

        internal void TakeBack(PlaceableBuilding building) => DemolishBuilding(building, building.Cell, refund: true);

        internal IReadOnlyList<RecipeIngredient> RefundFor(GolemEntity golem) =>
            _golemDismantler?.RefundFor(golem) ?? Array.Empty<RecipeIngredient>();

        // Null when the golem is gone and paid back, else why it stays.
        internal string TakeBack(GolemEntity golem, List<RecipeIngredient> refunded)
        {
            if (_golemDismantler == null)
            {
                return BuildHistory.Nothing;
            }
            if (!_golemDismantler.TryDismantleGolem(golem, out IReadOnlyList<RecipeIngredient> paid, out string refusal))
            {
                return refusal;
            }
            refunded.AddRange(paid);
            return null;
        }

        // Charges the building's price and stands it on the copy's tile. The caller has asked first.
        internal PlaceableBuilding PutBack(BuildingCopy copy)
        {
            IReadOnlyList<RecipeIngredient> cost = FindPrefab(copy.PrefabKey)?.Cost;
            if ((_wallet != null && !_wallet.TryCharge(cost))
                || !TryRebuildSavedBuilding(copy.PrefabKey, copy.Cell, copy.Facing, out PlaceableBuilding building))
            {
                throw new InvalidOperationException("the plan said " + copy.PrefabKey + " could be built");
            }
            copy.Label(building);
            return building;
        }

        // Null when the golem stands again, else why not.
        internal string PutBack(GolemCopy copy, out GolemEntity golem)
        {
            golem = null;
            if (_golemRebuilder == null)
            {
                return BuildHistory.Nothing;
            }
            return _golemRebuilder.TryRebuildGolem(copy, out golem, out string refusal) ? null : refusal;
        }

        private static void Add(List<RecipeIngredient> bundle, string itemType, int quantity)
        {
            if (quantity <= 0)
            {
                return;
            }
            for (int i = 0; i < bundle.Count; i++)
            {
                if (bundle[i].itemType == itemType)
                {
                    bundle[i] = new RecipeIngredient(itemType, bundle[i].quantity + quantity);
                    return;
                }
            }
            bundle.Add(new RecipeIngredient(itemType, quantity));
        }

        /// <summary>
        /// The first good of <see cref="RefundFor"/> the wallet has no room for, or null when the
        /// whole refund fits. Asked BEFORE the demolition so a refusal is a no-op rather than a
        /// half-dismantled building.
        ///
        /// <para>
        /// Null for anything that would not be refunded anyway -- no wallet wired, scene-authored
        /// furniture holding nothing, a free building -- so the check never blocks a removal it
        /// has no stake in.
        /// </para>
        /// </summary>
        private string RefundMisfit(PlaceableBuilding building) =>
            _wallet?.FirstMisfit(RefundFor(building));

        private void PlaceInternal(Vector2Int cell)
        {
            // Atomic (PlayerWallet.TryCharge): a Boiler is 30 Scrap + 10 Iron Plate, and taking
            // the Scrap for a placement that then refuses would be a straight theft at the cursor.
            if (_wallet != null && !_wallet.TryCharge(_buildingPrefab.Cost))
            {
                LastStatusMessage = $"Not enough resources to build {_buildingPrefab.name} " +
                                     $"(needs {UI.ConstructionCostPolicy.FormatCost(_buildingPrefab.Cost)}).";
                // The refusal has to appear at the cursor, or a click that could not be paid for
                // is indistinguishable from a click that did not register.
                Popup(cell, UI.ConstructionCostPolicy.FormatShortfall(_wallet, _buildingPrefab.Cost),
                    BuildPopupKind.Refused);
                return;
            }

            LastStatusMessage = "";
            PlaceableBuilding instance = _buildingPrefab.Instantiate();
            instance.Cell = cell;
            instance.Facing = PlacementFacing;
            // What tells the save system this building is rebuildable, and which prefab to
            // rebuild it from. Recorded here, at the one place a building is ever placed.
            instance.MarkRuntimePlaced(_buildingPrefab.name);
            Stand(instance, cell);
            _buildings.Add(instance);
            RegisterPlacedEndpoints(instance, cell, PlacementFacing);
            Outlines.Built(instance);
            BuildingPlaced?.Invoke(instance);
            History.Placed(instance);
            if (_stockpile != null && _buildingPrefab.Cost != null && _buildingPrefab.Cost.Count > 0)
            {
                Popup(cell, "-" + UI.ConstructionCostPolicy.FormatCost(_buildingPrefab.Cost), BuildPopupKind.Spent);
            }
        }

        // Every placeable that must also exist in the *simulation*, not just the scene, is
        // published here, so one place owns "this building is now really in the world".
        //
        // Takes the facing explicitly rather than reading PlacementFacing, so the save system can
        // rebuild a belt pointing the way it pointed when it was placed instead of the way the
        // cursor happens to point now. A belt's facing IS its routing, so inheriting the
        // cursor's would silently re-plumb a restored factory.
        private void RegisterPlacedEndpoints(PlaceableBuilding instance, Vector2Int cell, Facing facing)
        {
            //   * a belt: BeltNetwork creates the BeltSegment, registers it with the
            //     ConveyorSystem so it ticks, publishes a spatial endpoint on the cell, and
            //     auto-chains it to whatever it points into. The part is only told the result.
            PlaceableBelt belt = instance.GetPart<PlaceableBelt>();
            if (belt != null && _beltNetwork != null)
            {
                // A splitter is placed through the identical call with one flag.
                bool isSplitter = instance.GetPart<PlaceableBeltSplitter>() != null;
                if (_beltNetwork.TryPlace(cell, facing, isSplitter, out PlacedBelt placed))
                {
                    belt.BindSegment(placed.Segment, facing);
                }
            }

            //   * a depot: publishes its StorageBuffer on the cell, giving a routed chain
            //     somewhere to actually end.
            instance.GetPart<PlaceableDepot>()?.RegisterAsSpatialEndpoint(_spatialEndpoints, _stockpile, cell);

            //   * a construction station: stands where it was placed, facing where it was turned,
            //     and gets the scene services that let it actually build a golem. Without this a
            //     station the player PAID for was inert -- the money went and the building did
            //     not work.
            GolemConstructionStation station = instance.GetPart<GolemConstructionStation>();
            if (station != null)
            {
                station.SetPlacement(cell, facing);
                _stationConfigurator?.ConfigureStation(station);
            }

            //   * a clock tower: publishes its input tile, giving the megaproject somewhere for a
            //     golem to Push into.
            PlaceableClockTower tower = instance.GetPart<PlaceableClockTower>();
            tower?.RegisterAsSpatialEndpoint(_spatialEndpoints, tower.Site ?? _clockTowerSite, cell);

            //   * a slag heap: publishes its tile -- §5.3(c)'s costed sink.
            instance.GetPart<PlaceableSlagHeap>()?.RegisterAsSpatialEndpoint(_spatialEndpoints, cell);

            //   * a scrap recycler: publishes its tile, in BOTH directions.
            instance.GetPart<PlaceableScrapRecycler>()?.RegisterAsSpatialEndpoint(_spatialEndpoints, cell);

            //   * a freight mast: publishes its tile like a depot AND joins the mast registry.
            PlaceableFreightMast mast = instance.GetPart<PlaceableFreightMast>();
            if (mast != null)
            {
                mast.RegisterAsSpatialEndpoint(_spatialEndpoints, _stockpile, cell);
                mast.RegisterWithMastNetwork(_mastRegistry, cell);
            }

            //   * a boiler or a steam pipe: publishes itself into the SteamNetwork, which
            //     re-derives every boiler's reach on the spot. A PIPE is not an IItemEndpoint --
            //     steam is not a good that travels on tiles -- but a BOILER is, on its fuel side.
            if (_steamNetwork != null)
            {
                PlaceableBoiler boiler = instance.GetPart<PlaceableBoiler>();
                if (boiler != null)
                {
                    boiler.RegisterWithSteamNetwork(_steamNetwork, cell);
                    boiler.RegisterAsSpatialEndpoint(_spatialEndpoints, cell);
                }

                instance.GetPart<PlaceableSteamPipe>()?.RegisterWithSteamNetwork(_steamNetwork, cell);
            }

            // After both networks know the tile: a pipe under a belt conducts only across it.
            RefreshCrossing(cell);

            // Neighbours change shape when something is laid beside them: a straight pipe
            // becomes a tee, a belt fed from its flank becomes a corner.
            RefreshConnectedShapes();

            // LAST, after every registration above. A listener re-scans on this, and the thing it
            // will find must already be fully wired -- a depot found before its endpoint was
            // published would be interactable and routing-invisible at once.
            EventBus.Publish(new WorldInteractablesChangedEvent("building placed"));
        }
    }
}
