using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Album;
using GolemFactory.Audio;
using GolemFactory.Belts;
using GolemFactory.Blueprints;
using GolemFactory.Buildings;
using GolemFactory.Civic;
using GolemFactory.ClockTower;
using GolemFactory.Compat;
using GolemFactory.Contracts;
using GolemFactory.Data;
using GolemFactory.Diagnostics;
using GolemFactory.Economy;
using GolemFactory.Events;
using GolemFactory.Golems;
using GolemFactory.AssemblyLine;
using GolemFactory.Progression;
using GolemFactory.Player;
using GolemFactory.PunchCards;
using GolemFactory.Save;
using GolemFactory.Simulation;
using GolemFactory.Steam;
using GolemFactory.Supply;
using GolemFactory.UI;

namespace GolemFactory.World
{
    /// <summary>
    /// The whole Sandbox, composed: every registry Unity kept on a Holder, and the wiring
    /// SandboxBootstrap.Start did by sweeping the scene (milestone G5).
    ///
    /// <para>
    /// Unity needed four late-wiring seams because a prefab could not hold a scene reference, so
    /// a building placed after the one-shot sweep had to ask the bootstrap to wire it. Here the
    /// composition IS the bootstrap and outlives startup, so a station the player places is
    /// wired by the same <see cref="ConfigureStation"/> call the starter station was -- the seam
    /// survives only as the interface BuildModeController already asks through.
    /// </para>
    ///
    /// <para>
    /// Engine-free on purpose: the Godot scene wraps one of these (WorldNode), and a test or a
    /// scenario can build the same world with no scene at all. The registration ORDER below is
    /// SandboxBootstrap's, and it matters in two places -- the buffer policy runs before anything
    /// creates the stockpile (a buffer takes its capacity at creation), and belts register on the
    /// clock before any golem, so a golem sees this tick's belt state.
    /// </para>
    /// </summary>
    public sealed class SandboxWorld : IPlacedStationConfigurator
    {
        private static readonly GridCoordinateConverter UnitCells = new GridCoordinateConverter(new Vector2(1f, 1f));

        private readonly List<GolemEntity> _golems = new List<GolemEntity>();
        private readonly List<GolemConstructionStation> _stations = new List<GolemConstructionStation>();
        private GolemConstructionStation _stationTemplate;
        private bool _requireSteamPower;
        private string _stockpileBufferId = "FactoryStockpile";

        public SimulationClock Clock { get; } = new SimulationClock();
        public ConveyorSystem Conveyor { get; } = new ConveyorSystem();
        public SpatialEndpointRegistry Endpoints { get; } = new SpatialEndpointRegistry();
        public ResourceNodeRegistry Nodes { get; } = new ResourceNodeRegistry();
        public StorageBufferRegistry Buffers { get; } = new StorageBufferRegistry();
        public BeltNetwork Belts { get; } = new BeltNetwork();
        public GridMap Grid { get; } = new GridMap();
        public SteamNetwork Steam { get; } = new SteamNetwork();
        public FreightMastRegistry Masts { get; } = new FreightMastRegistry();
        public ClockTowerSiteHolder ClockTower { get; } = new ClockTowerSiteHolder();
        public NodeExtractorRegistry ExtractorCap { get; } = new NodeExtractorRegistry();
        public AssemblyBayStructure AssemblyBay { get; } = new AssemblyBayStructure();

        /// <summary>
        /// The city's vouchers: what contracts and golem orders pay (2026-11-19), each the next step
        /// of any upgrade or unlock, spent on the Assembly Line tab or at a cart.
        /// </summary>
        public CityVouchers Vouchers { get; } = new CityVouchers();
        public BuildModeController Build { get; } = new BuildModeController();
        public FloorExpansionService FloorExpansion { get; } = new FloorExpansionService();

        /// <summary>The pack's cap ladder (docs/pack-upgrades-design.md): the Assembly Line tab's Pack row.</summary>
        public PackUpgradeService PackUpgrade { get; } = new PackUpgradeService();

        /// <summary>The Docks' floor rows (docs/region-design.md §1).</summary>
        public DocksExpansionService DocksExpansion { get; } = new DocksExpansionService();

        public FloorBounds Bounds { get; private set; } = new FloorBounds();
        public DefinitionSet Definitions { get; private set; }
        public SandboxSetup Setup { get; private set; }

        /// <summary>The street's supply carts (docs/supply-design.md); never null once composed.</summary>
        public SupplyStreet Supply { get; private set; }

        /// <summary>The cart panel's rules (docs/supply-design.md §2).</summary>
        public SupplyPanel SupplyPanel => _supplyPanel ??= new SupplyPanel(Supply, () => Wallet, item => TechTree.Ledger.HasItem(item)) { Vouchers = Vouchers };
        private SupplyPanel _supplyPanel;

        /// <summary>The city's lit windows (docs/city-backdrop-design.md §3). Looks only. Null on the bare (slice) world.</summary>
        public CityLights CityLights { get; private set; }

        /// <summary>What the civic works have put in the city: rails and trams, the dome, the belfry (looks only).</summary>
        public CityExtras CityExtras { get; private set; }

        /// <summary>Whether the workshop has its roof on and the city is dimmed (docs/city-backdrop-design.md §2a).</summary>
        public WorkshopView WorkshopView { get; private set; }

        /// <summary>The golems' hellos to the player (docs/golem-character-design.md §2). Looks and sound only.</summary>
        public GolemGreetings Greetings { get; } = new GolemGreetings();

        /// <summary>The light of the hour (docs/day-night-design.md): looks only.</summary>
        public WorldSky Sky { get; } = new WorldSky();

        /// <summary>
        /// The City Office is drawn see-through: what the view is on is behind it, or a build tool is out, which
        /// also takes the workshop's roof off, so every cell can be seen.
        /// </summary>
        public bool OfficeSeeThrough => (Build.IsBuildToolActive && Finale?.Playing != true && !Photo.IsOpen) || TownSquare.IsBehindOffice(ViewPoint());

        /// <summary>What the view is on, in cells: the player, or what the camera was sent to.</summary>
        private Vector2 ViewPoint()
        {
            switch (Camera.Focus)
            {
                case CameraFocus.Showcase:
                    return Camera.ShowcaseCentre;
                case CameraFocus.Place:
                    return Camera.Place;
                case CameraFocus.Photo:
                    return Photo.Point;
                case CameraFocus.TowerEvent:
                    return new Vector2(TownSquare.TowerCentre.x, TownSquare.TowerCentre.y);
                case CameraFocus.Alert:
                    foreach (GolemEntity golem in _golems)
                    {
                        if (golem != null && !golem.IsRemoved && golem.GolemId == Camera.AlertGolemId)
                        {
                            return new Vector2(golem.Cell.x, golem.Cell.y);
                        }
                    }
                    break;
            }
            return new Vector2(Interactor.Position.x, Interactor.Position.y);
        }

        private int StagesBuilt() => ClockTower.Site.IsComplete ? ClockTower.Site.StageCount : ClockTower.Site.StageIndex;

        // The tower's piece joins once its finale has played, so that it comes first after it (docs/music-design.md §2):
        // until then the music counts the stages before the last.
        private int MusicStages() => Finale != null && (Finale.Due || Finale.HasTheMusic)
            ? Math.Min(StagesBuilt(), ClockTower.Site.StageCount - 1)
            : StagesBuilt();

        // The tower's new lights wait for its bell, and any wait for a full screen to close: the player sees them.
        private bool CityHidden => Finale?.HoldsCity == true || (Screens.AnyOpen && Finale?.Playing != true) || Camera.TowerPhase == TowerEventPhase.GlideIn
            || (Camera.TowerPhase == TowerEventPhase.Reveal && !Camera.TowerRevealed);

        /// <summary>What finishing the Clock Tower plays (docs/finale-design.md). Null on the bare (slice) world.</summary>
        public Finale Finale { get; private set; }

        /// <summary>The finale can be watched again: the tower is finished, and it has played, or was finished before there was one.</summary>
        public bool CanWatchFinale => Finale != null && !Finale.Due && ClockTower?.Site?.IsComplete == true;

        /// <summary>Plays the finale again, closing whatever screen asked.</summary>
        public void WatchFinale()
        {
            if (CanWatchFinale)
            {
                Screens.Opening(Finale);
                Finale.WatchAgain();
            }
        }

        /// <summary>What the factory has done, for the finale's card.</summary>
        public FinaleFacts FinaleFacts => new FinaleFacts(DayCycle.DayOf(Sky.Ticks), GolemsOnTheFloor(), GoodsMadeEver,
            Patents.Blueprints.Count, Contracts?.Done.Count ?? 0, CityLights?.LitByThePlayer() ?? 0);

        private int GolemsOnTheFloor()
        {
            int count = 0;
            for (int i = 0; i < _golems.Count; i++)
            {
                count += _golems[i] != null && !_golems[i].IsRemoved ? 1 : 0;
            }
            return count;
        }

        /// <summary>The City Office's notice: its lines and rows, and what a click does.</summary>
        public ContractPanel ContractPanel => _contractPanel ??= new ContractPanel(Contracts, GolemOrders, Dressing);
        private ContractPanel _contractPanel;

        /// <summary>Hands [E] at the office its notice. Null keeps one already handed over.</summary>
        public void ConfigureContractScreen(IContractScreen screen) => Interactor.ConfigureContractScreen(screen);

        /// <summary>Hands the office its "Dress the city" panel, which [E] opens itself in Creative.</summary>
        public void ConfigureDressingScreen(IDressingScreen screen) => Interactor.ConfigureDressingScreen(screen);

        /// <summary>The build menu: every placeable the player may place.</summary>
        public IReadOnlyList<PlaceableEntry> Placeables { get; private set; } = new List<PlaceableEntry>();

        /// <summary>
        /// Every placeable the world knows how to draw: the menu's, and the fixtures (the Clock
        /// Tower), which stand on their own sites and are never in the menu (G10).
        /// </summary>
        public IReadOnlyList<PlaceableEntry> AllPlaceables { get; private set; } = new List<PlaceableEntry>();

        /// <summary>The placeables that are the world's, not the player's to place.</summary>
        public static readonly IReadOnlyCollection<string> FixtureKeys = new[] { ClockTowerKey };

        public const string ClockTowerKey = "ClockTowerPrefab";

        /// <summary>The Clock Tower, standing on its site in the town square; null in a world without one.</summary>
        public PlaceableBuilding ClockTowerBuilding { get; private set; }

        /// <summary>
        /// The City Office's contracts (docs/contracts-design.md): one at a time, from
        /// <c>data/contracts.json</c>, opened in chapter 5. None in Creative (invariant 12).
        /// </summary>
        public ContractBoard Contracts { get; private set; }

        /// <summary>
        /// The City Office's golem orders (docs/golem-sales-design.md): one at a time beside the
        /// contract, from the office's opening. None in Creative.
        /// </summary>
        public GolemOrderBoard GolemOrders { get; private set; }

        /// <summary>The office's crate: golems, belts and the Crate screen fill the contract through it.</summary>
        public CityOfficeCrate OfficeCrate { get; private set; }

        /// <summary>The office in the square, a fixture like the tower; null without one.</summary>
        public PlaceableBuilding CityOfficeBuilding { get; private set; }

        /// <summary>
        /// The civic works after the tower (docs/endless-design.md §1.2): three works in stages, on
        /// the tower's machinery, at a site west of it. None in Creative (invariant 10).
        /// </summary>
        public CivicWorks Civic { get; private set; }

        /// <summary>
        /// The city's plots (docs/city-dressing-design.md): lamps, benches and a centrepiece bought
        /// with vouchers once the tower stands, free in Creative. Looks only.
        /// </summary>
        public CityDressing Dressing { get; private set; }

        /// <summary>The "Dress the city" panel's rows and choices.</summary>
        public DressingPanel DressingPanel => _dressingPanel ??= new DressingPanel(Dressing);
        private DressingPanel _dressingPanel;

        /// <summary>
        /// The office's rope is down: its contracts have begun, or, in Creative, which has none, it
        /// is there to dress the city.
        /// </summary>
        public bool OfficeOpen => Contracts?.IsOpen == true || (Creative && Dressing?.IsOffered == true);

        /// <summary>The civic works' site in the square, a fixture; null without one.</summary>
        public PlaceableBuilding CivicBuilding { get; private set; }
        public List<ResourceNodeMarker> Markers { get; } = new List<ResourceNodeMarker>();
        public HandCrankBench StarterBench { get; private set; }
        public GolemConstructionStation StarterStation { get; private set; }

        /// <summary>
        /// Buildings the setup authored rather than the player placed: the starter bench and
        /// station. Unity's were scene objects carrying a PlaceableBuilding, which is how the
        /// player's [E] found them; here they are buildings for the same reason. They are NOT
        /// GridMap occupants and NOT in BuildModeController.Buildings, matching Unity -- a click
        /// with a placeable on an occupied tile demolishes, and these were never bought.
        /// </summary>
        public IReadOnlyList<PlaceableBuilding> AuthoredBuildings => _authoredBuildings;

        /// <summary>
        /// The Workbench's state and decisions (G7). Six sockets, as WorkbenchCanvas.prefab has.
        /// Ungated until the Assembly Line panel exists to claim cards from (G8) -- Sandbox.unity
        /// gates it (gateWorkbenchRoster: 1), but gating with no way to claim would leave the
        /// player with the two starting verbs and nothing else.
        /// </summary>
        public WorkbenchSession Workbench { get; } = new WorkbenchSession(WorkbenchSockets);

        public const int WorkbenchSockets = 6;

        /// <summary>The named-program library the Workbench's Patent button stamps into.</summary>
        public PatentRegistry Patents { get; } = new PatentRegistry();

        /// <summary>The layouts the player kept, listed beside the patents.</summary>
        public Layouts.SavedLayouts SavedLayouts { get; } = new Layouts.SavedLayouts();

        /// <summary>The player's hands: [E], hold-to-crank, [R], [G], the prompt. Wired to this world.</summary>
        public PlayerInteractor Interactor { get; } = new PlayerInteractor();

        private readonly List<PlaceableBuilding> _authoredBuildings = new List<PlaceableBuilding>();

        public string StockpileBufferId => _stockpileBufferId;

        /// <summary>
        /// The Pneumatic Post's shared store (docs/crates-design.md §10): every Post crate
        /// publishes this one buffer. A registry buffer like any other, saved by its id.
        /// </summary>
        public const string PostBufferId = "PneumaticPost";

        /// <summary>
        /// The player's wallet (docs/crates-design.md §4.4): the pack, which keeps the stockpile's
        /// id because saves name it, then the Post store. Every cost is charged through it;
        /// golems never reach the pack.
        /// </summary>
        public PlayerWallet Wallet => _wallet ??= new PlayerWallet(Buffers, _stockpileBufferId, PostBufferId);

        private PlayerWallet _wallet;

        /// <summary>Every live golem, whichever station built it.</summary>
        public IReadOnlyList<GolemEntity> Golems => _golems;

        /// <summary>The step-by-step guide (G10), when sandbox.json turns it on; else null.</summary>
        public Tutorial.TutorialGuide Tutorial { get; private set; }

        /// <summary>A station built a golem. The scene hosts a node for it.</summary>
        public event Action<GolemEntity> GolemSpawned;

        /// <summary>The wrecking bar took a golem. The scene frees its node.</summary>
        public event Action<GolemEntity> GolemDismantled;

        /// <summary>
        /// A world with only the belts and clock -- what the spike's slice and the older test
        /// scenes ran on. <see cref="Compose"/> builds the full Sandbox.
        /// </summary>
        public SandboxWorld(DefinitionSet definitions, int beltSegmentLengthTicks = 4, float ticksPerSecond = 10f)
        {
            Definitions = definitions;
            Audio = new AudioDirector(definitions != null && definitions.Tables.ContainsKey(typeof(AudioSlotDefinition))
                ? definitions.AudioSlots
                : null, musicSeed: Environment.TickCount);
            Audio.Attach();
            Belts.Configure(Conveyor, Endpoints, beltSegmentLengthTicks);
            Clock.TicksPerSecond = ticksPerSecond;
            Clock.Register(Conveyor);
            Photo = new PhotoMode(ClampToStanding, PhotoClosed);
            Screens.Register(Photo);
            Album.Reached += m => Alerts?.Log.Note(Alerts.Seconds, Milestones.Note(m.Title));
            WallView = new WallView(Album);
            Screens.Register(WallView);
        }

        /// <summary>The full Sandbox: <paramref name="setup"/> applied, the build menu stocked.</summary>
        public static SandboxWorld Compose(
            DefinitionSet definitions, SandboxSetup setup, IReadOnlyList<PlaceableEntry> placeables,
            int beltSegmentLengthTicks = 4, float ticksPerSecond = 10f)
        {
            var world = new SandboxWorld(definitions, beltSegmentLengthTicks, ticksPerSecond);
            world.Apply(setup, placeables);
            return world;
        }

        private void Apply(SandboxSetup setup, IReadOnlyList<PlaceableEntry> placeables)
        {
            Setup = setup;
            Creative = setup.creativeMode;
            Buffers.CostsWaived = Creative;
            AllPlaceables = placeables ?? new List<PlaceableEntry>();
            Placeables = AllPlaceables.Where(p => !FixtureKeys.Contains(p.Key)).ToList();
            _stockpileBufferId = setup.stockpileBufferId;
            _requireSteamPower = setup.requireSteamPower;
            Bounds = new FloorBounds(FloorLayout.HalfExtent, setup.startingNorthExtent);
            if (setup.beltCellsPerSecond > 0f)
            {
                // A cell is segmentLengthTicks progress units; at TicksPerSecond ticks a second.
                Conveyor.StepPerTick = setup.beltCellsPerSecond * Belts.SegmentLengthTicks / Clock.TicksPerSecond;
            }

            // SandboxBootstrap.Start, in its order.
            setup.ApplyBufferPolicy(Buffers);

            // Steam ticks on the simulation clock: Coke burns per unit of work, so the burn has
            // to follow Play/Pause and the speed multiplier.
            _steamTick = new TickAdapter(Steam.Tick);
            Clock.Register(_steamTick);

            FloorExpansion.Configure(Bounds, Buffers, _stockpileBufferId, PostBufferId);
            if (setup.floorExpansion != null)
            {
                FloorExpansion.ConfigureCost(setup.floorExpansion.purchases, setup.floorExpansion.rowsPerPurchase);
            }
            PackUpgrade.Configure(Buffers, _stockpileBufferId, PostBufferId, setup.packCapacityPerType, setup.packUpgrades);
            // The Docks open with the first Zeppelin, as the tower's rope comes down (region-design §3);
            // in Creative from the start.
            Bounds.DocksGate = () => Creative || TechTree.Ledger.HasChassis(ZeppelinChassis);
            DocksExpansion.Configure(Bounds, Buffers, _stockpileBufferId, PostBufferId,
                setup.docks?.purchases.Select(c => (IReadOnlyList<RecipeIngredient>)c).ToList(), setup.docks?.rowsPerPurchase ?? 2);
            PackUpgrade.EndlessOpen = () => EndlessOpen;
            if (setup.golemCap > 0)
            {
                AssemblyBay.ConfigureCap(setup.golemCap);
            }

            // Ticked whether or not a tower is built: an unbuilt tower accrues nothing.
            // EMPTY, as ManagerHolders.prefab's site holder was (stages: []): the site stays
            // dormant until a tower is BUILT, and the placed tower hands it the stages it carries
            // (PlaceableClockTower.RegisterAsSpatialEndpoint). Configured with every stage at
            // startup, the HUD said "Clock Tower starved of FrameSection" over an empty workshop.
            ClockTower.Configure(new ClockTowerStageDefinition[0]);
            ClockTower.Attach();
            Clock.Register(ClockTower);

            if (setup.starterBench != null)
            {
                var bench = new PlaceableBuilding { name = "StarterHandCrankBench", Cell = SandboxSetup.CellOf(setup.starterBench) };
                StarterBench = bench.AddPart(new HandCrankBench());
                StarterBench.Configure(Buffers, _stockpileBufferId, Definitions.Recipes.Values.OrderBy(r => r.name), PostBufferId);
                Clock.Register(StarterBench);
                _authoredBuildings.Add(bench);
            }

            // The market street: every raw good comes from a cart (docs/supply-design.md).
            Supply = setup.BuildSupply(
                Nodes, Endpoints, UnitCells, Markers, () => Wallet, item => TechTree.Ledger.HasItem(item),
                (int)System.Math.Round(60f * Clock.TicksPerSecond), cell => Grid.IsOccupied(cell));
            Clock.Register(Supply);
            foreach (CartLadder ladder in Supply.Ladders)
            {
                ladder.EndlessOpen = () => EndlessOpen;
            }
            // The quay's barges: eight spots of the street's own kind, open with the Docks.
            foreach (Vector2Int cell in Docks.QuaySpots())
            {
                Supply.AddSpot(cell);
            }
            Supply.SpotOpen = spot => !Docks.IsQuaySpot(spot.Cell) || Bounds.DocksOpen;

            WireBuildMode();
            RaiseClockTower();
            RaiseCityOffice();
            RaiseCivicSite();
            Dressing = new CityDressing(
                Definitions?.Dressing.Values, Vouchers, () => EndlessOpen,
                cell => Grid.IsOccupied(cell) || GolemOn(cell), free: Creative);
            CityLights = new CityLights(Contracts, StagesBuilt, Creative);
            // The music's pieces join with the tower's stages, and all at once in Creative; the lamps call the night's
            // piece, and with "Day and night" off they're never lit (docs/music-design.md §2).
            Audio.Music.Stages = MusicStages;
            Audio.Music.EveryPiece = Creative;
            Audio.Music.Night = () => Sky.LampsLit;
            CityExtras = new CityExtras(Civic, Creative);
            WorkshopView = new WorkshopView(Bounds);
            _underTheRoof = WorkshopView.Hides;
            Finale = new Finale(ClockTower?.Site?.LastStage, Camera, Sky, CityLights, Motion,
                slot => Audio.Play(slot), slot => Audio.FadeOut(slot), GolemsOnTheFloor);
            Screens.Register(Finale);

            if (setup.starterStation != null)
            {
                var stationBuilding = new PlaceableBuilding
                {
                    name = "StarterConstructionStation",
                    Cell = SandboxSetup.CellOf(setup.starterStation),
                    Facing = SandboxSetup.FacingOf(setup.starterStation),
                };
                StarterStation = stationBuilding.AddPart(new GolemConstructionStation());
                _authoredBuildings.Add(stationBuilding);
                StarterStation.SetPlacement(SandboxSetup.CellOf(setup.starterStation), SandboxSetup.FacingOf(setup.starterStation));
                StarterStation.ConfigureBuildRoster(RosterFor(setup.starterStation.roster), () => new GolemEntity());
                AddStation(StarterStation);
            }

            WireInteractor();
            Interactor.GolemProblem = GolemProblem;
            WireWorkbench(setup.workbench);
            Alerts = new AlertsStrip(() => _golems) { Names = TileNames };
            Alerts.Attach();
            WireProgression(setup.assemblyLine);
            WireAudio();
            EventBus.ClockTowerStageCompleted += OnTowerStageCompleted;
            EventBus.Contract += OnContract;
            EventBus.CivicStageCompleted += OnCivicStage;
            if (Creative)
            {
                OpenEverything();
            }
            if (setup.tutorial && !setup.creativeMode)
            {
                Tutorial = new Tutorial.TutorialGuide(this);
                // The Workbench's next-drag hint follows the guide's program plans.
                Workbench.HintSource = Tutorial.PlanFor;
                AssemblyLineBoard?.ConfigureWanted(card => card != null && GolemFactory.Tutorial.TutorialGuide.CardKey(card) == Tutorial.WantedCardAppendage);
                if (setup.playtest)
                {
                    Tutorial.AttachPlaytest(new Tutorial.PlaytestSession(), () => _realSeconds);
                }
            }
        }

        /// <summary>The tech tree's progress ledger, read by the Assembly Line's unlocks and the Ledger tab.</summary>
        public TechTreeProgressTracker TechTree { get; } = new TechTreeProgressTracker();

        /// <summary>The Assembly Line (§8): draft slots, claims, the cards waiting on prerequisites.</summary>
        public AssemblyLineState AssemblyLine { get; private set; }

        /// <summary>The Assembly Line tab's rows and actions.</summary>
        public AssemblyLineBoard AssemblyLineBoard { get; private set; }

        /// <summary>
        /// SandboxBootstrap.RegisterAssemblyLine and WireTechTree, in their order. THE UNLOCK
        /// CONTEXT IS WIRED BEFORE THE POOL IS SEEDED (root CLAUDE.md): seeding first makes every
        /// prerequisite unanswerable, which deliberately passes, and §8.3's gating goes inert. The
        /// context reads the tech tree's ledger, which only grows, so spending a good cannot
        /// re-lock a card.
        /// </summary>
        private void WireProgression(SandboxSetup.AssemblyLineSetup setup)
        {
            TechTree.Configure(Buffers, ClockTower.Site);
            TechTree.ConfigureWorld(() => _golems, InteractableBuildings);
            TechTree.ConfigureFloorBounds(Bounds);
            TechTree.Attach();
            Production.Attach();
            Consumption.Attach();

            if (setup == null || string.IsNullOrEmpty(setup.deck) || !Definitions.Decks.TryGetValue(setup.deck, out DraftableCardCatalog deck))
            {
                return;
            }

            _deck = deck;
            _claimUserId = setup.claimUserId;
            AssemblyLine = new AssemblyLineState();
            AssemblyLine.ConfigureUnlockContext(itemType => TechTree.Ledger.HasItem(itemType));
            // The opening hand: the movement verbs, held from the first minute.
            foreach (DraftableCardDefinition card in deck.OpeningHand)
            {
                AssemblyLine.GrantClaim(setup.claimUserId, card);
            }
            AssemblyLine.SeedCandidates(deck.Cards);
            if (setup.gateWorkbench)
            {
                Workbench.ConfigureCardGating(AssemblyLine, setup.claimUserId);
            }
            TechTree.ConfigureCardClaims(AssemblyLine, setup.claimUserId);

            // A Haul offers the goods the factory has made (G10): the ledger only grows, so a good
            // once offered stays offered.
            Workbench.HaulableGood = item => TechTree.Ledger.HasItem(item);

            AssemblyLineBoard = new AssemblyLineBoard(AssemblyLine, Buffers, _stockpileBufferId, setup.claimUserId, PostBufferId);
            AssemblyLineBoard.ConfigureBays(AssemblyBay);
            AssemblyLineBoard.ConfigureFloorExpansion(FloorExpansion);
            AssemblyLineBoard.ConfigureDocks(DocksExpansion);
            AssemblyLineBoard.ConfigurePackUpgrade(PackUpgrade);
            AssemblyLineBoard.ConfigureVouchers(Vouchers);
            AssemblyLineBoard.ConfigureSeen(item => TechTree.Ledger.HasItem(item));
            AssemblyLineBoard.ConfigurePostShown(() => TechTree.Ledger.HasBuilding(TechTreeCatalog.BuildingPneumaticPost));
        }

        /// <summary>
        /// What the game sounds like (docs/audio-design.md): the director, and the player's
        /// moments it hears. The golems' work, red stalls and the loops it reads each frame in
        /// <see cref="Advance"/>; the Clock Tower's stages off the event bus.
        /// </summary>
        public AudioDirector Audio { get; }

        /// <summary>
        /// The camera's decisions (docs/game-feel-design.md §2–§3): zoom levels, the pan to a
        /// stopped golem, the Clock Tower's stage event. <c>CameraRigNode</c> follows it.
        /// </summary>
        public CameraDirector Camera { get; } = new CameraDirector();

        /// <summary>
        /// The player's Reduced motion (<see cref="MotionPreference"/>; docs/menus-design.md §5).
        /// The camera reads it too. Set by the Godot layer from the player's settings.
        /// </summary>
        public MotionPreference Motion => Camera.Motion;

        /// <summary>Photo mode (docs/photo-milestones-design.md §1): a full screen to the rest of the game.</summary>
        public PhotoMode Photo { get; }

        // Photo mode set the sky's hour, so its closing gives it back.
        private bool _photoLit;

        /// <summary>The milestones passed and their pictures (docs/photo-milestones-design.md §2). Looks only.</summary>
        public MilestoneAlbum Album { get; } = new MilestoneAlbum();

        /// <summary>A picture from the workshop's wall, large (§3): a full screen.</summary>
        public WallView WallView { get; }

        /// <summary>Where a frame on the wall is, in cells: on the north wall's line, which moves with a Floor Expansion.</summary>
        public Vector3 FramePosition(WallFrame frame) => AlbumWall.Position(frame.Place, Bounds.NorthExtent);

        /// <summary>E at a frame: its picture, large. Refused over another screen and while the finale plays.</summary>
        public bool OpenWall(WallFrame frame)
        {
            if (Screens.AnyOpen || Finale?.Playing == true || frame == null)
            {
                return false;
            }
            Screens.Opening(WallView);
            return WallView.Open(frame);
        }

        /// <summary>What hanging the last photo does: hang it now, ask which photo of the player's it replaces, or nothing, with no room.</summary>
        public PhotoHang HangChoice => Album.PhotoRoom > 0 ? PhotoHang.Hang : Album.HasPhotos ? PhotoHang.Choose : PhotoHang.NoRoom;

        /// <summary>
        /// The wall has no room for <paramref name="photo"/>: photo mode closes and the wall's view opens on the player's
        /// photos, to choose the one it takes the place of (§3). False with none of theirs hung.
        /// </summary>
        public bool ChoosePhotoDown(PendingPhoto photo)
        {
            if (!Album.HasPhotos || photo == null)
            {
                return false;
            }
            Screens.Opening(WallView);
            Photo.Close();
            return WallView.OpenToChoose(photo);
        }

        /// <summary>A photo's caption detail, as it's taken: "Day 41 · 8:12 PM · 112 golems at work".</summary>
        public string PhotoDetail() => Milestones.Detail(Sky.Ticks, ReadMilestoneFacts().Golems);

        /// <summary>The facts the milestones ask: read by the album twice a second, never by a rule.</summary>
        public MilestoneFacts ReadMilestoneFacts()
        {
            GolemEntity first = null, recorded = null;
            int golems = 0;
            for (int i = 0; i < _golems.Count; i++)
            {
                GolemEntity golem = _golems[i];
                if (golem == null || golem.IsRemoved)
                {
                    continue;
                }
                golems++;
                first ??= golem;
                if (recorded == null && golem.Record.Total >= Milestones.RecordGoods)
                {
                    recorded = golem;
                }
            }
            ClockTowerSite site = ClockTower.Site;
            return new MilestoneFacts(golems, GoodsMadeEver, site.IsComplete ? site.StageCount : site.StageIndex, site.StageCount, site.IsComplete,
                Contracts?.Done.Count ?? 0, Bounds.DocksNorth != Docks.Closed,
                first == null ? null : GolemNames.Short(first), recorded == null ? null : GolemNames.Short(recorded), site.StageName);
        }

        /// <summary>
        /// The next milestone picture to take now, or null: one waits until its place is drawn as it
        /// is from there (§2), so the floor's waits for the roof to come off and the square's for the
        /// city not to be dimmed. None while photo mode turns the hour, or a tower's event is on.
        /// </summary>
        public Milestone NextPicture => Album.NextPicture(CanPicture);

        /// <summary>Whether <paramref name="m"/>'s place looks now as it does from there, so its picture can be taken.</summary>
        public bool CanPicture(Milestone m)
        {
            if (Photo.IsOpen || Camera.Focus == CameraFocus.Showcase || Camera.TowerPhase != TowerEventPhase.None || WorkshopView == null)
            {
                return false;
            }
            if (m.Id == Milestones.TowerFinished)
            {
                // The finished tower is taken as its lanterns burn, or, with no finale to wait for, after it.
                return Finale == null || (Finale.Playing ? Finale.LanternLight >= 1f && Finale.LanternSeconds >= 2f : !Finale.Due);
            }
            if (Finale?.Playing == true || Finale?.HoldsTower == true)
            {
                return false;
            }
            return m.Place == MilestonePlace.Floor ? WorkshopView.Roof <= 0f : WorkshopView.CityDim <= 0f;
        }

        /// <summary>
        /// Opens photo mode on <paramref name="at"/>, in cells: where the camera is. Refused, false,
        /// over another screen, while the finale plays, during the tower's event and on the title.
        /// </summary>
        public bool OpenPhoto(Vector2 at)
        {
            if (Photo.IsOpen || Screens.AnyOpen || Finale?.Playing == true || !Camera.BeginPhoto())
            {
                return false;
            }
            Screens.Opening(Photo);
            Photo.Open(at);
            return true;
        }

        /// <summary>Whether the golems' badges are put away: over a full screen, unless photo mode's player brought them back.</summary>
        public bool BadgesHidden => Screens.AnyOpen && !(Photo.IsOpen && Photo.Badges);

        /// <summary>Where photo mode's view may go: anywhere the player could stand, so the city is drawn out to every edge of it.</summary>
        private Vector2 ClampToStanding(Vector2 point)
        {
            Vector3 at = FloorLayout.ClampToFloor(new Vector3(point.x, point.y, 0f), UnitCells, FloorLayout.HalfExtent,
                FloorLayout.StreetDepth, Bounds.NorthExtent, Bounds.DocksNorth);
            return new Vector2(at.x, at.y);
        }

        private void PhotoClosed()
        {
            Camera.EndPhoto();
            if (_photoLit)
            {
                Sky.LookHour = null;
                _photoLit = false;
            }
        }

        /// <summary>
        /// The overview's map or alerts picked a golem: the camera goes to it, as the alerts
        /// strip's click does. False for a golem that is gone.
        /// </summary>
        public bool FocusGolem(string golemId)
        {
            bool live = _golems.Any(g => g != null && !g.IsRemoved && g.GolemId == golemId);
            return live && Camera.LookAt(golemId);
        }

        /// <summary>The alert strip was clicked: the camera goes to the next stopped golem. Its id, or null with none.</summary>
        public string FocusNextAlert()
        {
            Alerts?.Reconcile();
            return Camera.NextAlert(Alerts?.Tracker.StallsWorstFirst());
        }

        /// <summary>
        /// Takes the world off the static <see cref="EventBus"/>: its golems, the guide, the
        /// alerts, the tower, the tech tree, the tally, the hands and the sound. Called when its
        /// scene goes (a new game or a load from the title reloads the scene,
        /// docs/menus-design.md §6); without it the old world went on reacting to the new one's
        /// events. The world is not used again after.
        /// </summary>
        public void Dispose()
        {
            if (Disposed)
            {
                return;
            }
            Disposed = true;
            foreach (GolemEntity golem in _golems)
            {
                golem?.Detach();
            }
            Tutorial?.Detach();
            Alerts?.Detach();
            ClockTower.Detach();
            TechTree.Detach();
            Production.Detach();
            Consumption.Detach();
            Interactor.Detach();
            Audio.Detach();
            EventBus.ClockTowerStageCompleted -= OnTowerStageCompleted;
            EventBus.Contract -= OnContract;
            EventBus.CivicStageCompleted -= OnCivicStage;
        }

        // --- Creative Mode (docs/menus-design.md §9) ------------------------------------------

        /// <summary>
        /// A Creative world: costs waived (every wallet, through <see cref="StorageBufferRegistry.CostsWaived"/>),
        /// every card claimed and every good, chassis and building seen, the pack kept full of
        /// every good, no guide, and no tower stage. Set from the setup when the world is composed
        /// and never changed: a save records it, and a load refuses the other kind.
        /// </summary>
        public bool Creative { get; private set; }

        /// <summary>Why the tower's site is shut in Creative. The HUD's card says what kind of world it is instead (<c>UI/TowerCard</c>).</summary>
        public const string CreativeTowerReason = "is closed in Creative";

        /// <summary>How often Creative tops the pack up, in the player's seconds.</summary>
        public const float CreativeRefillSeconds = 1f;

        private float _untilRefill;

        private void OpenEverything()
        {
            if (AssemblyLine != null && _deck != null)
            {
                foreach (DraftableCardDefinition card in _deck.OpeningHand.Concat(_deck.Cards))
                {
                    AssemblyLine.GrantClaim(_claimUserId, card);
                }
            }
            foreach (string item in ItemTiers.CanonicalOrder)
            {
                TechTree.Ledger.RecordItem(item);
            }
            foreach (string chassis in Definitions.Chassis.Keys)
            {
                TechTree.Ledger.RecordChassis(chassis);
            }
            // What the build menu places; not the tower (there is none in Creative) nor a bought floor row.
            foreach (string building in Progression.TechTreeCatalog.AllBuildings.Where(b =>
                b != Progression.TechTreeCatalog.BuildingClockTower && b != Progression.TechTreeCatalog.BuildingFloorExpansion))
            {
                TechTree.Ledger.RecordBuilding(building);
            }
            ClockTower.Site.OpenWhen = () => false;
            ClockTower.Site.ClosedReason = CreativeTowerReason;
            FillPack();
        }

        /// <summary>Every good the game has, to the pack's cap: Creative's way to feed a line by hand.</summary>
        private void FillPack()
        {
            StorageBuffer pack = Wallet.Pack;
            foreach (string item in ItemTiers.CanonicalOrder)
            {
                int missing = pack.CapacityPerType - pack.GetQuantity(item);
                if (missing > 0 && pack.CapacityPerType != StorageBuffer.Unlimited)
                {
                    pack.Deposit(item, missing);
                }
            }
        }

        /// <summary>Whether <see cref="Dispose"/> has run.</summary>
        public bool Disposed { get; private set; }

        // The overview's alerts log a contract posted and done (docs/contracts-design.md §5).
        private void OnContract(ContractEvent e)
        {
            if (e.Kind != ContractEventKind.Accepted && Alerts != null)
            {
                Alerts.Log.Note(Alerts.Seconds, ContractText.Alert(e));
            }
        }

        // The overview's alerts log a civic stage built (docs/endless-design.md §3).
        private void OnCivicStage(CivicStageCompletedEvent e)
        {
            if (Alerts != null)
            {
                Alerts.Log.Note(Alerts.Seconds, CivicText.Built(e));
            }
        }

        private void OnTowerStageCompleted(ClockTowerStageCompletedEvent e)
        {
            if (!Restoring)
            {
                if (e.IsFinalStage && Finale != null)
                {
                    Finale.TowerFinished();
                }
                else
                {
                    Camera.BeginTowerEvent(e.StageNumber, e.StageName);
                }
                // A stage is tens of minutes of the factory's output: worth an autosave
                // (docs/menus-design.md §7). Taken by the scene between frames, not mid-tick.
                if (SaveFolder != null)
                {
                    AutosaveDue = $"Tower stage {e.StageNumber} complete";
                }
            }
        }

        private void WireAudio()
        {
            Workbench.CardSeated += () => Audio.Play(AudioRules.CardSnap);
            Workbench.LeverPulled += () => Audio.Play(AudioRules.Engage);
            Workbench.Patented += _ => Audio.Play(AudioRules.Patent);
            Workbench.CameAlive += Greetings.ComeAlive;
            Greetings.Chirped += (golem, voice) =>
                Audio.Play(voice, new Vector2(golem.Cell.x, golem.Cell.y), GolemGreetings.PitchOf(golem.GolemId));
            if (AssemblyLineBoard != null)
            {
                AssemblyLineBoard.Claimed += () => Audio.Play(AudioRules.Claim);
            }
            Dressing.Dressed += _ => Audio.Play(AudioRules.Claim);
            Build.BuildingPlaced += _ => Audio.Play(AudioRules.Place);
            Build.BuildingRemoved += _ => Audio.Play(AudioRules.Demolish);
            Interactor.Collected += () => Audio.Play(AudioRules.Collect);
            Inventory.Collected += () => Audio.Play(AudioRules.Collect);
        }

        private void WireWorkbench(SandboxSetup.WorkbenchRoster roster)
        {
            Workbench.ConfigurePatents(Patents);
            if (roster == null)
            {
                return;
            }
            Workbench.ConfigureRoster(
                roster.chassis.Select(n => Definitions.Chassis[n]).ToArray(),
                roster.logicCores.Select(n => Definitions.LogicCores[n]).ToArray(),
                roster.appendages.Select(n => Definitions.Appendages[n]).ToArray());
        }

        /// <summary>
        /// SandboxBootstrap's PlayerInteractor wiring. The screens (construction, Workbench,
        /// Management) are the scene's to hand over, through <see cref="PlayerInteractor.Configure"/>
        /// again once it has them; until then [E] at a station reports that no panel is available.
        /// </summary>
        private void WireInteractor()
        {
            Interactor.Configure(InteractRange, Buffers, _stockpileBufferId, null, null);
            Interactor.ConfigurePost(PostBufferId);
            Interactor.ConfigureAffordance(null);
            Interactor.ConfigureWorld(() => Markers, InteractableBuildings, () => _golems);
            Interactor.ConfigureSupply(() => Supply);
            Interactor.ConfigureOffice(Contracts, OfficeCrate, TownSquare.OfficeCells());
            Interactor.ConfigureDressing(Creative ? Dressing : null, TownSquare.OfficeCells());
            Interactor.ConfigureGolemOrders(GolemOrders, SellGolem);
            Interactor.ConfigureBuildMode(Build);
            Interactor.ConfigureGolemPlacement(Grid, new Vector2(1f, 1f));
            Interactor.ConfigureScreenCoordinator(Screens);
            Interactor.ConfigureWall(() => Album.Wall, FramePosition, OpenWall);
            Interactor.Attach();
        }

        // --- Save and load (G9) ---------------------------------------------------------------

        /// <summary>
        /// The Ledger's recipe pane (G10: on the world rather than the tab, so the guide can see a
        /// recipe was opened). The Godot Ledger tab draws this one.
        /// </summary>
        public TechTreeReadout LedgerReadout
        {
            get
            {
                if (_ledgerReadout == null)
                {
                    _ledgerReadout = new TechTreeReadout(Definitions.Recipes.Values.ToList(), Throughput, ProductionTally.SeriesId, Clock.TicksPerSecond);
                    _ledgerReadout.ConfigureUnlocks(AssemblyLine, AssemblyLineBoard);
                    _ledgerReadout.ConfigureFinale(() => CanWatchFinale, WatchFinale);
                }
                return _ledgerReadout;
            }
        }

        private TechTreeReadout _ledgerReadout;

        /// <summary>Saves and loads this session, for the guide's save/load steps.</summary>
        public int SavesMade { get; private set; }
        public int LoadsMade { get; private set; }

        /// <summary>
        /// The folder the save slots live in (docs/menus-design.md §7) -- set by the Godot layer
        /// (user://saves, globalized) -- so the autosave and the playtest kit's save step write
        /// where the player's own saves are. Null for a world that never saves: the title's
        /// showcase.
        /// </summary>
        public string SaveFolder { get; set; }

        /// <summary>
        /// Why an autosave is wanted, or null: a tower stage completed. The scene takes it
        /// (<see cref="Autosave"/>) between frames. Never set while loading, or with no folder.
        /// </summary>
        public string AutosaveDue { get; private set; }

        /// <summary>Autosaves made this session; they never count as the player's <see cref="SavesMade"/>.</summary>
        public int AutosavesMade { get; private set; }

        /// <summary>The clock a save's time is read from; a test fixes it.</summary>
        public Func<DateTime> UtcNow { get; set; } = () => DateTime.UtcNow;

        /// <summary>
        /// The SaveLoad tab's Save: the stockpile and every buffer, the patent library, every
        /// golem's program and placement, and every building the player placed, with the
        /// summary its slot shows. Returns the status line Unity's SaveLoadPanel printed.
        /// </summary>
        public string SaveTo(string path)
        {
            SavesMade++;
            return Write(path, null);
        }

        /// <summary>
        /// Writes the autosave slot (docs/menus-design.md §7): on quit, and when a tower stage
        /// completes. It isn't the player saving, so the guide's Save step doesn't count it.
        /// Returns the status line, or null for a world with no save folder.
        /// </summary>
        public string Autosave(string reason)
        {
            AutosaveDue = null;
            if (SaveFolder == null)
            {
                return null;
            }
            AutosavesMade++;
            return Write(Menus.SaveSlots.PathIn(SaveFolder, Menus.SaveSlots.AutosaveKey), reason ?? "");
        }

        private string Write(string path, string autosaveReason)
        {
            // The guide's Save step is done by saving, so it moves on BEFORE the save records its
            // place: otherwise a load lands back on Save, and saving again loops (the kit did).
            Tutorial?.Settle();
            List<GolemEntity> live = LiveGolems();
            SaveData data = SaveLoadService.CaptureState(Buffers, Patents, live, Build.Buildings);
            data.progress = CaptureProgress();
            data.supply = Supply.Capture();
            data.contracts = Contracts?.Capture();
            data.civic = Civic?.Capture();
            data.golemOrders = GolemOrders?.Capture();
            data.dressing = Dressing?.Capture();
            data.outlines = Build.Outlines.Capture();
            data.savedLayouts = SavedLayouts.Capture();
            data.skyTicks = Sky.Ticks;
            data.finaleDue = Finale?.Due == true;
            data.longNightUntil = Finale?.LongNightUntil ?? 0;
            data.meta = CaptureMeta(live.Count, data.buildings.Count, autosaveReason);
            data.creative = Creative;
            data.album = Album.Capture();
            SaveFileIO.WriteToFile(data, path);
            _writtenHere.Add(System.IO.Path.GetFullPath(path));
            return $"Saved {Count(live.Count, "golem")} and {Count(data.buildings.Count, "building")}.";
        }

        // Every file this world has saved to: loading one back is no break in the playtest's clock.
        private readonly HashSet<string> _writtenHere = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private MetaEntry CaptureMeta(int golems, int buildings, string autosaveReason)
        {
            bool guiding = Tutorial != null && Tutorial.IsShowing;
            int chapter = guiding ? Tutorial.ChapterOf(Tutorial.Index) : 0;
            ClockTowerSite site = ClockTower.Site;
            return new MetaEntry
            {
                savedAtUtc = UtcNow().ToUniversalTime().ToString("o", System.Globalization.CultureInfo.InvariantCulture),
                autosave = autosaveReason != null,
                reason = autosaveReason ?? "",
                chapter = chapter,
                chapterTitle = guiding ? Tutorial.ChapterTitle(chapter) : "",
                golems = golems,
                buildings = buildings,
                towerStagesDone = site.StageIndex, // stages done: it counts past the last
                towerComplete = site.IsComplete,
            };
        }

        /// <summary>
        /// The SaveLoad tab's Load: the built world first (cleared WITHOUT a refund -- a load
        /// replaces the factory, and refunding the swept buildings on top of the restored buffers
        /// would make save/load/save/load an infinite duplicator, root CLAUDE.md), then its
        /// inhabitants: a golem still standing gets its program back in place, a player-built one
        /// that is gone is rebuilt by the station, any other is reported as skipped. The status
        /// line reports what the load DID, not how many entries the file held.
        /// </summary>
        public string LoadFrom(string path)
        {
            SaveData data = SaveFileIO.ReadFromFile(path);
            // Creative and campaign never mix (decision 2): a save of the other kind is refused
            // untouched, and isn't a load the guide counts.
            if (data != null && data.creative != Creative)
            {
                return WrongKind(data.creative);
            }
            LoadsMade++;
            if (data == null)
            {
                return "No save file found.";
            }
            if (!_writtenHere.Contains(System.IO.Path.GetFullPath(path)))
            {
                Tutorial?.Playtest?.RecordEarlierSaveLoaded(Tutorial.Now);
            }

            // A load's first minute isn't silent (docs/music-design.md §2): a rest ends soon, and a
            // piece already playing, the title's, plays on.
            Audio.Music.Loaded();

            // A load rebuilding the factory isn't the player placing and wrecking it: no sound,
            // and no landing or dust (Restoring).
            return Quietly(() => Restore(data));
        }

        /// <summary>The refusal for a save of the other kind: "That save is a Creative world, ...".</summary>
        public static string WrongKind(bool saveIsCreative) => saveIsCreative
            ? "That save is a Creative world, and this is a campaign game: load it from the title."
            : "That save is a campaign game, and this is a Creative world: load it from the title.";

        /// <summary>
        /// True while a load (or the title's showcase, docs/menus-design.md §6) rebuilds the world:
        /// buildings appear and go without their landing or dust, and nothing pops up.
        /// </summary>
        public bool Restoring { get; private set; }

        /// <summary>
        /// Runs <paramref name="rebuild"/> as a load runs: silent, with <see cref="Restoring"/> set,
        /// so a world built in one frame doesn't land, dust, ring and pop all at once.
        /// </summary>
        public T Quietly<T>(Func<T> rebuild)
        {
            bool wasSuppressed = Audio.Suppressed, wasRestoring = Restoring;
            Audio.Suppressed = true;
            Restoring = true;
            try
            {
                return rebuild();
            }
            finally
            {
                Audio.Suppressed = wasSuppressed;
                Restoring = wasRestoring;
            }
        }

        private string Restore(SaveData data)
        {
            Glance.Forget();
            Inventory.ForgetDiscards(); // the pack is the save's now: nothing thrown away before it comes back

            RestoreProgress(data.progress);
            bool migrated = RestoreSupply(data.supply, data.market);
            // After the Ledger and the tower: a save without contracts posts its first one if it can.
            Contracts?.Restore(data.contracts);
            Civic?.Restore(data.civic);
            GolemOrders?.Restore(data.golemOrders);
            Dressing?.Restore(data.dressing);
            CityLights?.Settle();
            WorkshopView?.Settle();
            Sky.Restore(data.skyTicks, Clock.CurrentTick);
            _strikes = DayCycle.StrikesBy(Sky.Ticks);
            Finale?.Restore(data.finaleDue, data.longNightUntil);
            Album.Restore(data.album);
            WallView.Close();

            IGolemRespawner respawner = _stationTemplate != null ? new StationGolemRespawner(_stationTemplate) : null;
            SaveLoadService.RestoreReport report = SaveLoadService.RestoreState(
                data, Buffers, Patents, LiveGolems(), Definitions.ToCatalog(), respawner,
                new BuildModeBuildingRebuilder(Build), Wallet.PackId);
            Build.Outlines.Restore(data.outlines, Definitions.ToCatalog());
            SavedLayouts.Restore(data.savedLayouts, Definitions.ToCatalog(), Build.FindPrefab);
            Interactor.RefreshInteractables();
            Greetings.Reset(_golems);
            foreach (GolemEntity golem in _golems)
            {
                golem.Record.EnterService(Today); // a save from before records
            }

            // The guide last, once its golems are back: entering a step notes which golems were
            // already standing, and a role names a golem by id, so both want the loaded world.
            if (data.progress != null && Tutorial != null)
            {
                Tutorial.RestoreRoles(data.progress.tutorialRoles);
                Tutorial.Restore(data.progress.tutorialStepId, data.progress.tutorialStep, data.progress.tutorialDismissed);
            }

            string golems = report.Skipped > 0
                ? $"Loaded {Count(report.Restored, "golem")}, rebuilt {report.Respawned}, skipped {report.Skipped}"
                : $"Loaded {Count(report.Restored, "golem")}, rebuilt {report.Respawned}";
            string buildings = report.BuildingsSkipped > 0
                ? $"{Count(report.BuildingsRebuilt, "building")}, {report.BuildingsSkipped} skipped"
                : Count(report.BuildingsRebuilt, "building");
            string status = golems + "; " + buildings + ".";

            // A save from before crates (crates-design §7): its stockpile is the pack now, kept
            // whole even above the cap, and its depots come back as empty crates. Said once, here
            // and at the player, so the empty crates read as a change rather than a loss.
            if (data.version < 1)
            {
                Interactor.Announce(CratesMigrationNotice);
                status += " " + CratesMigrationNotice;
            }
            // A save from before carts (supply-design §5): its stalls are carts now. Said once.
            if (migrated)
            {
                Interactor.Announce(SupplyMigration.Notice);
                status += " " + SupplyMigration.Notice;
            }
            return status;
        }

        /// <summary>"1 golem", "3 golems".</summary>
        private static string Count(int n, string noun) => n + " " + noun + (n == 1 ? "" : "s");

        public const string CratesMigrationNotice =
            "Crates are local now. Your depots start empty; everything you had is in your pack.";

        private DraftableCardCatalog _deck;
        private string _claimUserId;

        /// <summary>
        /// The street's carts as the save left them. A save from before carts has none: its
        /// stalls become carts on their places (§5), and one with no stalls either starts the
        /// street as a new game does. Returns whether stalls were migrated.
        /// </summary>
        private bool RestoreSupply(List<SupplyCartEntry> carts, MarketEntry market)
        {
            Supply.Restore(carts ?? new List<SupplyCartEntry>());
            bool migrate = carts == null && SupplyMigration.HasStalls(market);
            if (migrate)
            {
                Supply.Restore(SupplyMigration.CartsFor(market, Setup.supply?.legacyStalls));
            }
            else if (carts == null)
            {
                Setup.PlaceStartingCarts(Supply);
            }
            return migrate;
        }

        private ProgressEntry CaptureProgress()
        {
            var progress = new ProgressEntry
            {
                ledgerTowerStages = TechTree.Ledger.CompletedTowerStages,
                goodsMadeEver = GoodsMadeEver,
                docksRows = Bounds.DocksRows,
                floorNorthExtent = Bounds.NorthExtent,
                packUpgradeTier = PackUpgrade.Tier,
                vouchers = Vouchers.Count,
                clockSpeed = Clock.Speed,
                clockPaused = Clock.State == ClockState.Paused,
                tutorialStep = Tutorial?.Index ?? 0,
                tutorialStepId = Tutorial?.CurrentStepId,
                tutorialDismissed = Tutorial?.Dismissed ?? false,
                clockTowerStageIndex = ClockTower.Site.StageIndex,
                clockTowerProgressUnits = ClockTower.Site.ProgressUnits,
                clockTowerComplete = ClockTower.Site.IsComplete,
            };
            ClockTower.Site.CaptureMeters(progress.clockTowerMeterItemTypes, progress.clockTowerMeterScaled);
            progress.ledgerItems.AddRange(TechTree.Ledger.Items.OrderBy(x => x));
            progress.ledgerChassis.AddRange(TechTree.Ledger.Chassis.OrderBy(x => x));
            progress.ledgerBuildings.AddRange(TechTree.Ledger.Buildings.OrderBy(x => x));
            progress.ledgerCards.AddRange(TechTree.Ledger.ClaimedCards.OrderBy(x => x));
            if (AssemblyLine != null)
            {
                progress.claimedCards.AddRange(AssemblyLine.GetClaimedCards(_claimUserId).Select(c => c.name));
            }
            if (Tutorial != null)
            {
                progress.tutorialRoles.AddRange(Tutorial.RoleEntries);
            }
            return progress;
        }

        /// <summary>
        /// Restores progress BEFORE the world: the ledger first (the Assembly Line's unlock
        /// context reads it), then the line and
        /// the floor (a building beyond the original back wall needs its row to rebuild on).
        /// </summary>
        private void RestoreProgress(ProgressEntry progress)
        {
            if (progress == null)
            {
                return; // a save from before progress was saved: leave it as it is
            }

            TechTreeProgressLedger ledger = TechTree.Ledger;
            ledger.Clear();
            progress.ledgerItems.ForEach(x => ledger.RecordItem(x));
            progress.ledgerChassis.ForEach(x => ledger.RecordChassis(x));
            progress.ledgerBuildings.ForEach(x => ledger.RecordBuilding(x));
            progress.ledgerCards.ForEach(x => ledger.RecordClaimedCard(x));
            ledger.RecordCompletedTowerStages(progress.ledgerTowerStages);
            // The running total carries on from the save's: what this session made before the load
            // was the abandoned game's.
            _goodsMadeBefore = progress.goodsMadeEver - SessionGoodsMade;

            if (AssemblyLine != null)
            {
                var byName = _deck.Cards.Concat(_deck.OpeningHand).Where(c => c != null)
                    .GroupBy(c => c.name).ToDictionary(g => g.Key, g => g.First());
                AssemblyLine.Restore(
                    _claimUserId,
                    progress.claimedCards.Where(byName.ContainsKey).Select(n => byName[n]),
                    _deck.Cards);
            }

            FloorExpansion.Restore(progress.floorNorthExtent);
            Bounds.RestoreDocks(progress.docksRows);
            PackUpgrade.Restore(progress.packUpgradeTier);
            Vouchers.Restore(progress.vouchers);

            // The tower on its site (G10), a fixture the building list never holds.
            if (ClockTowerBuilding != null)
            {
                // From a clean site: the windows, meters and armed alarms are the session being
                // abandoned, and kept, they credited the loaded tower with goods never delivered
                // in its timeline (from review).
                ClockTower.Site.Reset();
                ClockTower.Site.RestoreProgress(
                    progress.clockTowerStageIndex, progress.clockTowerProgressUnits, progress.clockTowerComplete);
                ClockTower.Site.RestoreMeters(progress.clockTowerMeterItemTypes, progress.clockTowerMeterScaled);
            }


            Clock.Speed = progress.clockSpeed > 0f ? progress.clockSpeed : 1f;
            if (progress.clockPaused)
            {
                Clock.Pause();
            }
            else
            {
                Clock.Play();
            }
        }

        // Golems are not in the grid, so a golem standing on a cell is a scan. A held one stands nowhere.
        private bool GolemOn(Vector2Int cell)
        {
            for (int i = 0; i < _golems.Count; i++)
            {
                GolemEntity golem = _golems[i];
                if (golem != null && !golem.IsRemoved && !golem.IsHeld && golem.Cell == cell)
                {
                    return true;
                }
            }
            return false;
        }

        private List<GolemEntity> LiveGolems() => _golems.Where(g => g != null && !g.IsRemoved).ToList();

        /// <summary>
        /// Adds a golem no station built -- a scene-authored one, as Unity's Main.unity demos
        /// were -- to the world's roster, so it is saved, loaded,
        /// reachable by [E] and reported by the alerts strip like any other.
        /// </summary>
        public void AdoptGolem(GolemEntity golem)
        {
            if (golem != null && !_golems.Contains(golem))
            {
                _golems.Add(golem);
                GolemLayout.Changed();
                Interactor.RefreshInteractables();
            }
        }

        public void ConfigureScreens(IConstructionScreen construction, IWorkbenchScreen workbench, IScreen management)
        {
            ConstructionScreen = construction ?? ConstructionScreen;
            WorkbenchScreen = workbench ?? WorkbenchScreen;
            ManagementScreen = management ?? ManagementScreen;
            Interactor.Configure(InteractRange, Buffers, _stockpileBufferId, ConstructionScreen, WorkbenchScreen);
            Interactor.ConfigureAffordance(ManagementScreen);
        }

        /// <summary>
        /// Hands [I] the Pack and Crate screens (docs/inventory-screens-design.md §2), as
        /// <see cref="ConfigureScreens"/> does the others. Null keeps one already handed over.
        /// </summary>
        public void ConfigureInventoryScreens(IPackScreen pack, ICrateScreen crate) =>
            Interactor.ConfigureInventory(pack, crate);

        /// <summary>Hands [E] at a spot and [I] at a cart the cart panel. Null keeps one already handed over.</summary>
        public void ConfigureSupplyScreen(ISupplyScreen screen) => Interactor.ConfigureSupplyScreen(screen);

        /// <summary>
        /// Adds a cart through the street with its price granted first, into the pack and then
        /// the Post, as the playtest kit grants a building's (<c>PlaceGranted</c>). For the kit,
        /// the scenarios, the endgame load and tests; play pays with <see cref="SupplyStreet.Add"/>.
        /// The Ledger is polled after the grant, so the price's goods count as seen at once.
        /// </summary>
        public SupplyResult GrantCart(Vector2Int cell, string itemType)
        {
            CartSpot spot = Supply.SpotAt(cell);
            if (spot == null || !spot.IsEmpty || !Supply.TryGetLadder(itemType, out CartLadder ladder))
            {
                return SupplyResult.Refused("No empty spot there, or no cart sells that."); // nothing granted
            }
            GrantToWallet(ladder.AddPrice);
            TechTree.Poll();
            return Supply.Add(spot, itemType);
        }

        /// <summary>The next Rate rung for the cart on <paramref name="cell"/>, its price granted first (as <see cref="GrantCart"/>).</summary>
        public SupplyResult GrantRateRung(Vector2Int cell)
        {
            CartSpot spot = Supply.SpotAt(cell);
            if (spot?.Cart == null || SupplyStreet.NextRateCost(spot.Cart) is not IReadOnlyList<RecipeIngredient> cost)
            {
                return SupplyResult.Refused("No rung to buy.");
            }
            GrantToWallet(cost);
            TechTree.Poll();
            return Supply.UpgradeRate(spot);
        }

        private void GrantToWallet(IEnumerable<RecipeIngredient> cost)
        {
            foreach (RecipeIngredient line in cost ?? Enumerable.Empty<RecipeIngredient>())
            {
                int put = Buffers.Deposit(_stockpileBufferId, line.itemType, line.quantity);
                if (put < line.quantity)
                {
                    Buffers.Deposit(PostBufferId, line.itemType, line.quantity - put);
                }
            }
        }

        /// <summary>
        /// What the Pack and Crate screens show and what their clicks do: rows, transfers through
        /// <see cref="CrateTransfer"/>, and the labels a crate is offered (every good the ledger has seen).
        /// </summary>
        public CrateScreenReadout Inventory =>
            _inventory ??= new CrateScreenReadout(Buffers, _stockpileBufferId, () => TechTree.Ledger.Items, PostBufferId,
                store => StallFacts.TakersFrom(store));

        private CrateScreenReadout _inventory;

        /// <summary>
        /// The screens handed over so far. Each screen registers itself (passing null for the
        /// others keeps theirs), so they can be built in any order and still find each other --
        /// the construction panel opens the Workbench on a golem it just built.
        /// </summary>
        public IConstructionScreen ConstructionScreen { get; private set; }
        public IWorkbenchScreen WorkbenchScreen { get; private set; }
        public IScreen ManagementScreen { get; private set; }

        /// <summary>Unity PlayerInteractor's _interactRange in Sandbox.unity, in cells.</summary>
        public const float InteractRange = 1.5f;

        /// <summary>Everything [E] may reach: what the player built, and what the setup authored.</summary>
        public IEnumerable<PlaceableBuilding> InteractableBuildings() => Build.Buildings.Concat(_authoredBuildings);

        /// <summary>
        /// The Clock Tower on its fixed site in the town square (G10). A fixture: not in the
        /// build menu, not the wrecking bar's, and never in a save's building list (it is not
        /// runtime-placed), so a load finds it where it always stands. Every footprint cell takes
        /// deliveries, so a golem can feed it from any side; until the factory has built a
        /// Zeppelin, none of them will.
        /// </summary>
        private void RaiseClockTower()
        {
            PlaceableEntry entry = AllPlaceables.FirstOrDefault(p => p.Key == ClockTowerKey);
            if (entry == null)
            {
                return;
            }

            PlaceableBuilding tower = entry.Prefab.Instantiate();
            Vector2Int centre = TownSquare.TowerCentre;
            Build.RegisterFixture(tower, centre, TownSquare.TowerCells());
            PlaceableClockTower part = tower.GetPart<PlaceableClockTower>();
            if (part != null && part.RegisterAsSpatialEndpoint(Endpoints, ClockTower.Site, centre))
            {
                foreach (Vector2Int cell in TownSquare.TowerCells().Where(c => c != centre))
                {
                    Endpoints.Register(cell, part.Endpoint);
                }
            }

            ClockTower.Site.OpenWhen = () => TechTree.Ledger.HasChassis(ZeppelinChassis);
            ClockTower.Site.ClosedReason = "opens with your first " + GolemNames.ChassisShortName(ZeppelinChassis);
            ClockTowerBuilding = tower;
            _authoredBuildings.Add(tower);
        }

        /// <summary>
        /// The City Office beside the tower (docs/contracts-design.md §1): a fixture, not in the
        /// build menu and refused by the wrecking bar. Its crate's endpoint is on every footprint
        /// cell, so a golem or a belt can deliver from any side; until a contract is taken, it takes
        /// nothing. It is not an interactable building: E opens its notice and I its crate, through
        /// the interactor's office (<see cref="PlayerInteractor.ConfigureOffice"/>), so E never
        /// collects from it as from a depot.
        /// </summary>
        private void RaiseCityOffice()
        {
            ClockTowerSite site = ClockTower.Site;
            Contracts = new ContractBoard(
                Definitions?.Contracts.Values,
                item => TechTree.Ledger.HasItem(item),
                () => site.IsComplete ? site.StageCount : site.IsOpen ? site.StageIndex + 1 : 0,
                () => Wallet,
                () => Supply,
                (int)System.Math.Round(Clock.TicksPerSecond),
                enabled: !Creative);
            Contracts.Generator = Setup?.endlessContracts == null || Definitions == null
                ? null
                : new ContractGenerator(Setup.endlessContracts, Definitions.Recipes.Values);
            Contracts.TowerComplete = () => site.IsComplete;
            Contracts.Vouchers = Vouchers;
            Clock.Register(Contracts);
            OfficeCrate = new CityOfficeCrate(Contracts);
            ContractBoard board = Contracts;
            GolemOrders = new GolemOrderBoard(
                Setup?.golemOrders,
                Definitions?.Chassis,
                Definitions == null ? null : ContractGenerator.RawCosts(Definitions.Recipes.Values),
                () => board.IsOpen,
                chassis => TechTree.Ledger.HasChassis(chassis),
                count => board.PayVouchers(count),
                enabled: !Creative);
            Clock.Register(GolemOrders);

            var office = new PlaceableBuilding { name = "CityOffice" };
            Build.RegisterFixture(office, TownSquare.OfficeCell, TownSquare.OfficeCells());
            var endpoint = new StorageBufferEndpoint(Contracts.OfficeBuffer);
            foreach (Vector2Int cell in TownSquare.OfficeCells())
            {
                Endpoints.Register(cell, endpoint);
            }
            CityOfficeBuilding = office;
        }

        /// <summary>
        /// The civic works' site (docs/endless-design.md §1.2): a fixture west of the tower, every
        /// footprint cell taking deliveries for the stage under way, roped off until the tower stands.
        /// </summary>
        private void RaiseCivicSite()
        {
            ClockTowerSite tower = ClockTower.Site;
            Civic = new CivicWorks(Definitions?.CivicWorks.Values, () => tower.IsComplete, enabled: !Creative);
            Clock.Register(Civic);
            var site = new PlaceableBuilding { name = "CivicWorksSite" };
            Build.RegisterFixture(site, TownSquare.CivicCentre, TownSquare.CivicCells());
            var endpoint = new ClockTowerInputEndpoint(Civic.Site, CivicWorks.SiteName);
            foreach (Vector2Int cell in TownSquare.CivicCells())
            {
                Endpoints.Register(cell, endpoint);
            }
            CivicBuilding = site;
        }

        /// <summary>
        /// Endless play (docs/endless-design.md): not a mode but what follows the Clock Tower. Its
        /// rungs on the pack and the carts are offered once the tower stands, and in
        /// Creative, where every rung is free.
        /// </summary>
        public bool EndlessOpen => Creative || ClockTower.Site.IsComplete;

        /// <summary>What opens the tower's site: the factory has built one of these.</summary>
        public const string ZeppelinChassis = Progression.TechTreeCatalog.ChassisZeppelin;

        private void WireBuildMode()
        {
            Build.Configure(Grid, null);
            Build.ConfigureEconomy(Buffers, _stockpileBufferId, Placeables.Select(p => p.Prefab).ToArray(), PostBufferId);
            Build.ConfigureBelts(Belts, Endpoints, Conveyor);
            // "I can walk there" and "I can build there" are one boundary (§3.3): the same live
            // bounds object the player's clamp reads, so new floor is buildable the moment it is
            // walkable.
            Build.ConfigurePlacementBounds(Bounds, FloorLayout.StreetDepth);
            Build.ConfigureSteam(Steam);
            Build.ConfigureFreight(Masts);
            Build.ConfigureClockTower(ClockTower.Site);
            Build.ConfigureStationWiring(this);
            Build.ConfigureGolemRoster(() => _golems);
            Build.History.Suspended = () => Restoring || Tutorial?.KitRunning == true;
            Build.Authored = () => _authoredBuildings;
            Interactor.HoldRefresh = () => Build.IsBatching;
            Build.Layouts.OpenWhen = () => Creative || Patents.Blueprints.Count > 0;
            Build.BuildingPlaced += OnBuildingPlaced;
            Build.BuildingRemoved += OnBuildingRemoved;
        }

        /// <summary>A roster field: chassis names, comma-separated, or "all".</summary>
        private ChassisDefinition[] RosterFor(string roster)
        {
            List<string> list = (roster ?? "").Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
            return list.Contains("all")
                ? Definitions.Chassis.Values.OrderBy(c => c.maxAppendageSlots).ThenBy(c => c.name).ToArray()
                : list.Select(n => Definitions.Chassis[n]).ToArray();
        }

        /// <summary>Wires <paramref name="station"/> into the world and starts hosting its golems.</summary>
        public void AddStation(GolemConstructionStation station)
        {
            if (_stations.Contains(station))
            {
                return;
            }
            _stations.Add(station);
            station.GolemSpawned += OnGolemSpawned;
            station.GolemDismantled += OnGolemDismantled;
            station.GolemBuilt += Build.History.GolemBuilt;
            ConfigureStation(station);

            // The first station that can build anything is the template a placed one copies,
            // and the dismantler the wrecking bar asks: birth and death in one place.
            if (_stationTemplate == null && station.HasBuildRoster)
            {
                _stationTemplate = station;
                Build.ConfigureGolemDismantling(station);
                Build.ConfigureGolemRebuilding(station);
            }
        }

        /// <summary>
        /// The ONE definition of "a construction station, fully wired" -- SandboxBootstrap's, for
        /// the starter station and for every one the player places. Only ever FILLS IN a roster,
        /// never overwrites one.
        /// </summary>
        public bool ConfigureStation(GolemConstructionStation station)
        {
            if (station == null)
            {
                return false;
            }

            if (!station.HasBuildRoster && _stationTemplate != null && _stationTemplate != station)
            {
                station.ConfigureBuildRoster(_stationTemplate.ChassisRoster, _stationTemplate.GolemSource);
            }
            if (_stationTemplate != null)
            {
                station.ConfigureNumbering(_stationTemplate);
            }

            // The Workbench session is the target a new golem is handed to, as Unity's station
            // retargeted the WorkbenchController on spawn.
            station.ConfigureSceneServices(Conveyor, Nodes, Buffers, Clock, Workbench, _stockpileBufferId, PostBufferId);
            station.ConfigureSpatial(Endpoints, Grid);

            // THE ONE LINE THE SWITCH GATES: handing a station the steam network is what makes
            // its golems steam-gated.
            if (_requireSteamPower)
            {
                station.ConfigureSteam(Steam);
            }

            // Not behind a switch: neither cap consumes anything or can soft-lock.
            station.ConfigureNodeExtractorCap(ExtractorCap);
            station.ConfigureAssemblyBay(AssemblyBay);
            station.ConfigureFreight(Masts);
            return station.HasBuildRoster;
        }

        private void OnBuildingPlaced(PlaceableBuilding building)
        {
            InvalidateStallFacts();
            // BuildModeController already asked ConfigureStation through the seam; hosting the
            // station's golems is the part only the world can do.
            GolemConstructionStation station = building.GetPart<GolemConstructionStation>();
            if (station != null)
            {
                AddStation(station);
            }

            // A bench from the build menu is a clone of the catalog's prefab, which has no
            // registry: wired here to the wallet and the clock, as the starter bench is in
            // Compose, or it never crafts (found in the Phase 1 critique; older than crates).
            HandCrankBench bench = building.GetPart<HandCrankBench>();
            if (bench != null)
            {
                bench.ConfigureStockpile(Buffers, _stockpileBufferId, PostBufferId);
                Clock.Register(bench);
            }

            // A Golem Foundry (docs/golem-sales-design.md §2.2): its intake on its tile, the
            // orders it fills, and the clock it builds on.
            PlaceableGolemFoundry foundry = building.GetPart<PlaceableGolemFoundry>();
            if (foundry != null)
            {
                foundry.Attach(Endpoints, building.Cell, GolemOrders, Definitions?.Chassis,
                    (int)System.Math.Round(Clock.TicksPerSecond));
                Clock.Register(foundry);
            }
        }

        private void OnBuildingRemoved(PlaceableBuilding building)
        {
            InvalidateStallFacts();
            HandCrankBench bench = building.GetPart<HandCrankBench>();
            if (bench != null)
            {
                bench.IsCranking = false;
                Clock.Unregister(bench);
            }
            PlaceableGolemFoundry foundry = building.GetPart<PlaceableGolemFoundry>();
            if (foundry != null)
            {
                Clock.Unregister(foundry);
            }
        }

        /// <summary>
        /// The undo key (docs/layouts-design.md §4): takes back the last thing built, or puts back
        /// the last thing demolished, and tells the player which. It may be off the screen, so it's
        /// said where they stand.
        /// </summary>
        public BuildHistory.Result Undo()
        {
            BuildHistory.Result result = Build.History.Undo();
            Interactor.Announce(result.Text, refused: !result.Done);
            return result;
        }

        /// <summary>
        /// The copy key and its tile (docs/layouts-design.md §2): the copy tool out, or put down. Before
        /// the player's first patent it says what opens it.
        /// </summary>
        public void ToggleCopyTool()
        {
            if (!Build.Layouts.Take())
            {
                Interactor.Announce(Layouts.LayoutTool.Closed, refused: true);
            }
        }

        /// <summary>The player wants to name a kept layout: the Management screen shows it, ready to type.</summary>
        public event Action<Layouts.SavedLayout> NamingLayout;

        /// <summary>
        /// The plate's button, and the carry key while a layout is in hand (docs/layouts-design.md §5):
        /// keeps it, or for one that's kept, asks for its name. Returns whether there was anything to keep.
        /// </summary>
        public bool KeepLayout()
        {
            Layouts.FactoryLayout held = Build.Layouts.Held;
            if (held == null)
            {
                return false;
            }
            if (SavedLayouts.Find(held) is Layouts.SavedLayout kept)
            {
                NamingLayout?.Invoke(kept);
                return true;
            }
            Interactor.Announce("Saved as " + SavedLayouts.Save(held).Name);
            return true;
        }

        /// <summary>The pick key: what's on <paramref name="cell"/>, unless the workshop's roof hides it (city-backdrop-design §2a).</summary>
        public void Pick(Vector2Int cell)
        {
            if (WorkshopView == null || !WorkshopView.Hides(cell))
            {
                Build.Pick(cell);
            }
        }

        /// <summary>
        /// What a stalled golem's neighbours look like: the facts that tell waiting (grey) from
        /// stuck (red) (docs/onboarding-feedback-design.md §3.2).
        /// </summary>
        public StallFactsProbe StallFacts =>
            _stallFacts ??= new StallFactsProbe(() => _golems, Endpoints, Belts, id => Supply.Refills(id)) { Frame = () => PresentationFrame };

        private StallFactsProbe _stallFacts;

        /// <summary>
        /// Moves on once a frame, after the frame's ticks, and whenever a building or a golem
        /// comes or goes: the stall-facts probe keeps its indices until it moves, or until a
        /// golem moves, turns, is carried or changes whether it runs
        /// (docs/performance-report-template.md §5.2 step 2).
        /// </summary>
        public long PresentationFrame { get; private set; }

        /// <summary>Says the world changed outside a frame's ticks, so this frame's stall facts are stale.</summary>
        public void InvalidateStallFacts() => PresentationFrame++;

        /// <summary>
        /// The endgame profile's sampler (docs/performance-report-template.md §3): null, the
        /// default, unless a perf run sets it, so the game pays a null check. Setting it reaches
        /// the clock (each tick, by registrant), the probe, every golem's mood, the alerts strip
        /// and the hover card.
        /// </summary>
        public PerfSampler Perf
        {
            get => _perf;
            set
            {
                _perf = value;
                Clock.Perf = value;
                Clock.PerfGroup = value != null ? PerfGroupOf : (Func<Simulation.ITickable, string>)null;
                StallFacts.Perf = value;
                if (Alerts != null)
                {
                    Alerts.Perf = value;
                }
            }
        }

        private PerfSampler _perf;

        private string PerfGroupOf(Simulation.ITickable tickable)
        {
            switch (tickable)
            {
                case GolemEntity _: return PerfSampler.TickGolems;
                case ConveyorSystem _: return PerfSampler.TickBelts;
                default: return tickable == _steamTick ? PerfSampler.TickSteam : PerfSampler.TickOther;
            }
        }

        /// <summary>Which golem the mouse is over (onboarding-feedback-design §4.1).</summary>
        public GolemInspector Inspector => _inspector ??= new GolemInspector(() => _golems);

        private GolemInspector _inspector;

        /// <summary>What the player calls the thing on a tile: "Crate (3,4)", "Scrap stall".</summary>
        public TileNames TileNames => _tileNames ??= new TileNames(Endpoints, Masts);

        private TileNames _tileNames;

        /// <summary>
        /// The hover card for <paramref name="golem"/> drawn in <paramref name="mood"/>
        /// (onboarding-feedback-design §4.3).
        /// </summary>
        /// <remarks>
        /// A waiting golem whose source is fed names its feeders (§17.4); they are found here, for
        /// the one hovered golem, never per frame for every golem (§17.2 invariant 3).
        /// </remarks>
        public HoverCard HoverCard(GolemEntity golem, GolemMood mood, bool strainingHeld = false)
        {
            using (Perf.Measure(PerfSampler.Hover))
            {
                GolemFactory.Golems.StallFacts facts = golem?.StallFacts ?? default;
                IReadOnlyList<GolemEntity> feeders = GolemHoverText.NamesFeeders(mood, facts) ? StallFacts.FeedersOf(golem) : null;
                return GolemHoverText.Compose(golem, mood, facts, TileNames, strainingHeld, feeders, Today);
            }
        }

        /// <summary>
        /// The problem a stopped golem's [E] prompt carries (§11 question 5): the hover card's
        /// state line, or null for a golem that hasn't stopped.
        /// </summary>
        public string GolemProblem(GolemEntity golem) =>
            golem != null && GolemMoodRules.IsStopped(golem.Mood) ? HoverCard(golem, golem.Mood).State : null;

        private void OnGolemSpawned(GolemEntity golem)
        {
            GolemLayout.Changed();
            if (!_golems.Contains(golem))
            {
                _golems.Add(golem);
                Greetings.Meet(golem);
                golem.Record.EnterService(Today);
            }

            // Spawned and respawned alike (the respawner builds through the station), so a
            // golem's birth stays in one file and every one the world hosts reads grey or red.
            InvalidateStallFacts();
            golem.ConfigureStallFacts(StallFacts.Read);
            golem.ConfigurePerf(() => _perf);

            // The station publishes WorldInteractablesChanged from inside SpawnGolem, BEFORE it
            // raises GolemSpawned -- so the interactor's re-snapshot ran against a roster one
            // golem short. Unity's snapshot was a scene scan, which already saw the new object;
            // a roster kept by events has to refresh again once it has actually changed. Found
            // by the `interact` scenario: [G] next to a fresh golem said "no golem in range".
            Interactor.RefreshInteractables();
            GolemSpawned?.Invoke(golem);
        }

        private void OnGolemDismantled(GolemEntity golem)
        {
            InvalidateStallFacts();
            _golems.Remove(golem);
            Interactor.RefreshInteractables(); // the same ordering, the other way round
            GolemDismantled?.Invoke(golem);
        }

        /// <summary>Advances the simulation by real seconds (WorldNode calls this every frame).</summary>
        private int _docksNorthSeen = int.MaxValue; // never a north row, so the first Advance refreshes

        public void Advance(float seconds)
        {
            Clock.Advance(seconds);
            InvalidateStallFacts();

            // The Docks open when the Ledger records a Zeppelin, with no event of their own: the
            // quay's spots become targets the frame it happens (docs/region-design.md §2).
            int docksNorth = Bounds.DocksNorth;
            if (docksNorth != _docksNorthSeen)
            {
                // The moment they open in play, the city says so (a load that finds them open
                // already, the first Advance, says nothing).
                if (_docksNorthSeen == Docks.Closed && docksNorth != Docks.Closed)
                {
                    Alerts.Log.Note(Alerts.Seconds, Docks.OpenedNote);
                }
                _docksNorthSeen = docksNorth;
                Interactor.RefreshInteractables();
            }

            // Unity's BufferThroughputMonitor and AlertsPanel ran on Update in real time, not on
            // simulation ticks: the rate column reads "per minute of the player's time", and
            // the strip must keep reconciling while the clock is paused.
            _realSeconds += seconds;
            if (_realSeconds >= _nextThroughputSample)
            {
                _nextThroughputSample = _realSeconds + BufferRateTracker.DefaultSampleIntervalSeconds;
                Throughput.Sample(_realSeconds, Buffers);
                Production.Sample(_realSeconds, Throughput);
            }
            History.Record(_realSeconds, Production.Totals, Consumption.Totals);
            if (Creative && (_untilRefill -= seconds) <= 0f)
            {
                _untilRefill = CreativeRefillSeconds;
                FillPack();
            }
            Alerts?.Update(seconds);
            TechTree.Update(_realSeconds);
            // After the Ledger's poll, so a contract posts the frame its good is first seen; and
            // every frame, so goods put in by hand count while the clock is paused.
            Contracts?.Settle();
            GolemOrders?.Settle();
            Finale?.Advance(seconds, Clock.CurrentTick, free: !Screens.AnyOpen && Camera.Focus != CameraFocus.Showcase);
            CityLights?.Advance(seconds, held: CityHidden, atOnce: Motion.Reduced);
            Build.Layouts.Advance(seconds);
            Build.Outlines.Advance(seconds);
            if (Photo.IsOpen && Camera.Focus != CameraFocus.Photo)
            {
                Photo.Close(); // the tower's event took the camera: the moment is the player's to see
            }
            Photo.Advance(seconds);
            if (Camera.Focus != CameraFocus.Showcase)
            {
                Album.Advance(seconds, ReadMilestoneFacts, Sky.Ticks);
            }
            if (Photo.IsOpen && Photo.Hour is float photoHour)
            {
                Sky.LookHour = photoHour;
                _photoLit = true;
            }
            WorkshopView?.Advance(seconds, ViewPoint(), building: Build.IsBuildToolActive && Finale?.Playing != true && !Photo.IsOpen,
                atOnce: Motion.Reduced);
            Sky.Advance(Clock.CurrentTick, WorkshopView?.CityDim ?? 0f);
            StrikeTheHour();
            Tutorial?.Update();
            Greetings.Advance(seconds, new Vector2(Interactor.Position.x, Interactor.Position.y), _golems, Interactor.CarriedGolem,
                Clock.State == ClockState.Running ? Clock.TickFraction : 0f, free: !Screens.AnyOpen && Finale?.Playing != true, _underTheRoof);
            Audio.LayersRest = Finale?.HasTheMusic == true;
            Audio.Update(seconds, Clock, _golems, Steam.LastEvaluatedWorkingCount);
        }

        private Func<Vector2Int, bool> _underTheRoof;

        private long _strikes = DayCycle.StrikesBy(0);

        /// <summary>The finished tower's bell, at 8 in the morning and the evening. It only sounds: nothing waits for it.</summary>
        private void StrikeTheHour()
        {
            long strikes = DayCycle.StrikesBy(Sky.Ticks);
            if (strikes > _strikes && ClockTower?.Site?.IsComplete == true && Finale?.Due != true) // the finale strikes its own
            {
                Audio.Play(AudioRules.TowerBell);
            }
            _strikes = strikes;
        }

        private float _realSeconds;
        private float _nextThroughputSample;
        private TickAdapter _steamTick;

        /// <summary>The Inventory tab's rate history (Unity's BufferThroughputMonitor), sampled in real time.</summary>
        public BufferRateTracker Throughput { get; } = new BufferRateTracker();

        /// <summary>
        /// Every good golems have assembled, sampled into <see cref="Throughput"/> beside the
        /// buffers: the Ledger's live rate (docs/crates-design.md §4.5).
        /// </summary>
        public ProductionTally Production { get; } = new ProductionTally();

        /// <summary>
        /// Every good the factory has used up: the overview's "goods spent" (docs/supply-design.md
        /// §4), beside <see cref="Production"/>.
        /// </summary>
        public ConsumptionTally Consumption { get; } = new ConsumptionTally();

        /// <summary>Every good golems have made since the game began, over saves (docs/endless-design.md §3).</summary>
        public long GoodsMadeEver => _goodsMadeBefore + SessionGoodsMade;

        private long SessionGoodsMade => Production.Totals.Values.Sum(n => (long)n);

        private long _goodsMadeBefore;

        /// <summary>The city's day, from 1. Only words may read it.</summary>
        public long Today => DayCycle.DayOf(Sky.Ticks);

        /// <summary>The overview's hardest worker, or null (docs/golem-character-design.md §3).</summary>
        public GolemEntity HardestWorker => UI.GolemRecordText.HardestWorker(_golems);

        /// <summary>The overview's running totals line.</summary>
        public string RunTotalsLine => Overview.RunTotals.Text(GoodsMadeEver, Contracts?.Done.Count ?? 0,
            Civic != null && Civic.Works.Count > 0 && EndlessOpen && !Creative ? Civic.StagesBuilt : -1,
            GolemOrders != null && GolemOrders.Enabled && Contracts.IsOpen ? GolemOrders.GolemsSold : -1,
            Dressing?.IsOffered == true ? Dressing.DressedCount : -1, Dressing?.Sites.Count ?? 0);

        /// <summary>
        /// Sells a golem to the city (docs/golem-sales-design.md §2.1): refused unless the open
        /// order wants its chassis; then it leaves through the station's teardown, its cargo to
        /// the pack, and the order counts it, worth its chassis and its cards.
        /// </summary>
        public GolemSaleResult SellGolem(GolemEntity golem)
        {
            string chassis = golem?.Program?.chassis?.name;
            string refusal = GolemOrders == null ? "The city has no order for golems" : GolemOrders.Refusal(chassis);
            if (refusal != null)
            {
                return GolemSaleResult.Refused(refusal + ".");
            }
            if (_stationTemplate == null)
            {
                return GolemSaleResult.Refused("No golem to sell.");
            }
            GolemOrder order = GolemOrders.Current;
            if (!_stationTemplate.TrySellGolem(golem, out IReadOnlyList<RecipeIngredient> cargo, out string why))
            {
                return GolemSaleResult.Refused(why);
            }
            GolemOrders.Deliver(chassis);
            return GolemSaleResult.Sold(order, GolemOrders.Current == order ? GolemOrders.Delivered : order.Count, cargo);
        }

        /// <summary>An hour of what the factory made and spent, for the overview's graph (docs/menus-design.md §8).</summary>
        public Overview.ProductionHistory History { get; } = new Overview.ProductionHistory();

        /// <summary>The HUD's alerts strip. Null on the bare (slice) world.</summary>
        public AlertsStrip Alerts { get; private set; }

        /// <summary>The goods of the pack the HUD shows (docs/hud-design.md §2.6). <see cref="LookInPack"/> refreshes it.</summary>
        public PackGlance Glance { get; } = new PackGlance();

        /// <summary>
        /// Looks at the pack for the HUD, the tool in hand's price first; with empty hands, the price of
        /// the outlines beside the player. Creative charges none.
        /// </summary>
        public void LookInPack() => Glance.Look(Wallet.Pack, Wallet.CostsWaived ? null
            : Build.Layouts.Stamp?.Price ?? Build.ActivePrefab?.Cost ?? Interactor.OutlinesInReach?.Price);

        /// <summary>The full screens, one up at a time.</summary>
        public ScreenCoordinator Screens { get; } = new ScreenCoordinator();

        private sealed class TickAdapter : ITickable
        {
            private readonly Action<long> _tick;
            public TickAdapter(Action<long> tick) => _tick = tick;
            public void Tick(long currentTick) => _tick(currentTick);
        }
    }
}
