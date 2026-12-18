using System;
using System.Collections.Generic;
using GolemFactory.PunchCards;

namespace GolemFactory.Save
{
    // JsonUtility can't serialize Dictionary or polymorphic ScriptableObject references,
    // so buffer contents are parallel lists and every asset reference is stored as its
    // name (resolved back via DefinitionCatalog on load). Deliberately excludes belt
    // contents/positions and tick count -- a "continue where you left off" save of the
    // economy/golem-programs, not a byte-for-byte simulation snapshot.
    [Serializable]
    public sealed class SaveData
    {
        /// <summary>The format this build writes: 1 since crates (docs/crates-design.md §7).</summary>
        public const int CurrentVersion = 1;

        /// <summary>
        /// The format a save was written in. Absent reads 0 -- the initializer must stay 0 for
        /// that -- which is a save from before crates: one stockpile, depots that held nothing.
        /// </summary>
        public int version;

        // The pack (and, once it exists, the Post store) by id. A crate that owns its buffer is
        // NOT here: buffers restore before buildings, and the load's sweep of the old buildings
        // removes their crates, so its contents ride on its BuildingEntry instead.
        public List<BufferEntry> buffers = new List<BufferEntry>();
        public List<BlueprintEntry> blueprints = new List<BlueprintEntry>();
        public List<GolemEntry> golems = new List<GolemEntry>();

        // Everything the player BUILT: belts, depots, boilers, steam pipes, the Clock Tower.
        // Absent until now, which made the rest of this file a save of a factory's contents with
        // no factory around them -- golems came back (see GolemEntry.wasRuntimeSpawned) and
        // stalled immediately, because the belts they push into and the depots they fill did not.
        public List<BuildingEntry> buildings = new List<BuildingEntry>();

        // The factory's progress (G10): what Unity's save never held. Null in a save written
        // before it existed, and a load then leaves progress exactly as it is.
        public ProgressEntry progress;

        /// <summary>
        /// The truckload market's stalls and the carts on their road, from a save written before
        /// supply carts. Never written now: a load reads it once, to turn each stall into a cart
        /// (docs/supply-design.md §5, <c>Supply.SupplyMigration</c>).
        /// </summary>
        public MarketEntry market;

        /// <summary>
        /// The street's supply carts (docs/supply-design.md §5): one entry per spot with a cart.
        /// Null in a save written before carts: a load then migrates its stalls, or, with none,
        /// starts the street as a new game does.
        /// </summary>
        public List<SupplyCartEntry> supply;

        /// <summary>
        /// The City Office's contracts (docs/contracts-design.md §7). Null in a save from before
        /// contracts: the sequence then starts at its first contract, nothing delivered.
        /// </summary>
        public ContractsEntry contracts;

        /// <summary>The civic works (docs/endless-design.md §1.2). Null in an older save: the first work, from its start.</summary>
        public CivicEntry civic;

        /// <summary>The city's dressed plots (docs/city-dressing-design.md). Null in an older save: every plot empty.</summary>
        public List<DressingEntry> dressing;

        /// <summary>The golem orders (docs/golem-sales-design.md). Null in an older save: the first order.</summary>
        public GolemOrdersEntry golemOrders;

        /// <summary>
        /// The outlines still to build (docs/layouts-design.md §3), one entry for what each stamp left.
        /// Null with none, and in an older save.
        /// </summary>
        public List<LayoutEntry> outlines;

        /// <summary>The layouts the player kept (docs/layouts-design.md §5). Null with none, and in an older save.</summary>
        public List<SavedLayoutEntry> savedLayouts;

        /// <summary>
        /// The city's time, in ticks since its first morning (docs/day-night-design.md §0.7): the clock's own count
        /// starts again at a load. 0 in an older save, which opens in the morning.
        /// </summary>
        public long skyTicks;

        /// <summary>The Clock Tower is finished and its finale hasn't played to the end (docs/finale-design.md). False in an older save.</summary>
        public bool finaleDue;

        /// <summary>The city's time, in ticks, at which the finale's long night is over. 0 with none, and in an older save.</summary>
        public long longNightUntil;

        /// <summary>
        /// What a save slot shows about this save (docs/menus-design.md §7): when it was written,
        /// where the guide was, how big the factory is. Null in a save from before slots; a slot
        /// then falls back to the file's own time. Nothing here is read back into the world.
        /// </summary>
        public MetaEntry meta;

        /// <summary>
        /// A Creative world's save (docs/menus-design.md §9). Absent, false, in every save before
        /// Creative, which were all campaign games. A load refuses a save of the other kind.
        /// </summary>
        public bool creative;

        /// <summary>The game's album (docs/photo-milestones-design.md §4). Null in an older save: its album begins at the load.</summary>
        public AlbumEntry album;
    }

    /// <summary>The milestones a game has passed, and its id, which names its pictures' folder.</summary>
    [Serializable]
    public sealed class AlbumEntry
    {
        public string gameId;

        /// <summary>The album has had its first check: what passed before it began is in <see cref="before"/>.</summary>
        public bool started;
        public List<string> before = new List<string>();
        public List<MilestoneEntry> passed = new List<MilestoneEntry>();

        /// <summary>The frames on the workshop's wall (§3). Null in a save from before the wall: its milestones hang in order.</summary>
        public List<WallEntry> wall;

        /// <summary>How many photos the player has hung, taken down or not: the next is one more.</summary>
        public int photos;
    }

    /// <summary>
    /// One frame on the wall: its place, from 0 at the west, and either the milestone it shows or the photo, with its
    /// number, its caption's detail and its copy's file name in the game's album folder.
    /// </summary>
    [Serializable]
    public sealed class WallEntry
    {
        public int place;
        public string milestone;
        public int number;
        public string detail;
        public string picture;
    }

    /// <summary>One milestone passed: its id, its caption's two lines, and its picture's file name, empty until it's taken.</summary>
    [Serializable]
    public sealed class MilestoneEntry
    {
        public string id;
        public string title;
        public string detail;
        public string picture;
    }

    /// <summary>One dressed plot: its name and its piece's, as <c>data/city_dressing.json</c> names them.</summary>
    [Serializable]
    public sealed class DressingEntry
    {
        public string plot;
        public string piece;
    }

    /// <summary>
    /// The contract board: the contracts done (by name, in order) and which earned their bonus,
    /// the one on the notice and how far it has got, and the rewards waiting on the shelf. The
    /// par is saved as ticks elapsed, since the clock's tick count starts again at a load.
    /// </summary>
    [Serializable]
    public sealed class ContractsEntry
    {
        public List<string> done = new List<string>();
        public List<string> bonusEarned = new List<string>();

        /// <summary>The contract on the notice, or null while the office waits.</summary>
        public string current;

        /// <summary><c>Contracts.ContractState</c> by value: 0 waiting, 1 posted, 2 taken.</summary>
        public int state;

        public long elapsedTicks;
        public List<string> deliveredItems = new List<string>();
        public List<int> deliveredCounts = new List<int>();
        public List<string> shelfItems = new List<string>();
        public List<int> shelfCounts = new List<int>();
        public List<string> shelfRungItems = new List<string>();

        /// <summary><c>Contracts.ContractRungKind</c> by value: 1 Rate, 2 Capacity.</summary>
        public List<int> shelfRungKinds = new List<int>();
    }

    /// <summary>The golem orders (docs/golem-sales-design.md): orders done, golems sold, and the open order.</summary>
    [Serializable]
    public sealed class GolemOrdersEntry
    {
        public int done;
        public int sold;

        /// <summary>The open order's chassis, or null with none.</summary>
        public string chassis;
        public int count;
        public int delivered;

        // rewardGood and worthDelivered went when orders started paying vouchers (2026-11-19); an
        // older save's are ignored.
    }

    /// <summary>The civic works: the one under way by name, works built, and its stage and progress.</summary>
    [Serializable]
    public sealed class CivicEntry
    {
        public string work;
        public int worksBuilt;
        public int stageIndex;
        public long progressUnits;

        /// <summary>The site's supply meters (<c>ClockTowerSite.CaptureMeters</c>); empty in an older save.</summary>
        public List<string> meterItemTypes = new List<string>();
        public List<int> meterScaled = new List<int>();
    }

    /// <summary>A save's summary for its slot: display only, never restored.</summary>
    [Serializable]
    public sealed class MetaEntry
    {
        /// <summary>
        /// When it was written, in UTC and the round-trip format ("o"): the file's own time
        /// changes when the file is copied, this doesn't.
        /// </summary>
        public string savedAtUtc;

        /// <summary>Written by the game, not the player: on quit, or when a tower stage completes.</summary>
        public bool autosave;

        /// <summary>Why an autosave was made ("on quit", "Tower stage 2 complete"); empty for the player's own.</summary>
        public string reason;

        /// <summary>The guide's chapter and its title, or 0 when the guide is finished or put away.</summary>
        public int chapter;
        public string chapterTitle;

        public int golems;
        public int buildings;

        /// <summary>Clock Tower stages completed, and whether the tower stands.</summary>
        public int towerStagesDone;
        public bool towerComplete;
    }

    /// <summary>
    /// One supply cart: its spot, its good, its two rungs, its stock and the trickle's remainder,
    /// and what was paid for it, which a removal refunds.
    /// </summary>
    [Serializable]
    public sealed class SupplyCartEntry
    {
        public int x;
        public int y;
        public string itemType;
        public int rateRung;
        public int capacityRung;
        public int stock;
        public long accumulator;
        public List<RecipeIngredient> addPaid = new List<RecipeIngredient>();
        public List<RecipeIngredient> rungsPaid = new List<RecipeIngredient>();
    }

    /// <summary>
    /// A pre-cart save's stalls' stock and the truckloads in flight, as parallel lists like
    /// <see cref="BufferEntry"/>. Read only by the migration to carts.
    /// </summary>
    [Serializable]
    public sealed class MarketEntry
    {
        public List<string> stallIds = new List<string>();
        public List<int> stallStocks = new List<int>();
        public List<string> cartStallIds = new List<string>();
        public List<int> cartQuantities = new List<int>();
        public List<long> cartTicksLeft = new List<long>();
    }

    /// <summary>
    /// Progress a session earns beyond its goods and buildings: Assembly Line claims, the tech
    /// tree's ledger, the Floor Expansion purchases, and the clock's setting.
    /// Cards, chassis and buildings are by NAME, like the rest of this file.
    /// </summary>
    [Serializable]
    public sealed class ProgressEntry
    {
        public List<string> claimedCards = new List<string>();
        public List<string> ledgerItems = new List<string>();
        public List<string> ledgerChassis = new List<string>();
        public List<string> ledgerBuildings = new List<string>();
        public List<string> ledgerCards = new List<string>();
        public int ledgerTowerStages;

        /// <summary>
        /// Every good golems have made since the game began (docs/endless-design.md §3): the
        /// overview's running total. Absent in an older save, so 0: that game counts from its load.
        /// </summary>
        public long goodsMadeEver;

        /// <summary>Rows bought north of the Docks' opening floor (docs/region-design.md). Absent in an older save: 0.</summary>
        public int docksRows;
        public int floorNorthExtent;

        // assemblyBayTier went with the bay upgrades (2026-11-19); an older save's is ignored.

        /// <summary>Pack upgrades bought (docs/pack-upgrades-design.md): absent in an older save, so 0, the base cap.</summary>
        public int packUpgradeTier;

        /// <summary>City vouchers held (2026-11-19): absent in an older save, so 0.</summary>
        public int vouchers;
        public float clockSpeed = 1f;
        public bool clockPaused;
        public int tutorialStep;

        /// <summary>
        /// The guide's step by id, which survives steps being inserted; <see cref="tutorialStep"/>
        /// stays for saves written before it.
        /// </summary>
        public string tutorialStepId;

        /// <summary>
        /// Which golem each guide role names ("scav2=PlayerGolem-004"), so a load keeps talking
        /// about the golem the player built for it rather than guessing by build order.
        /// </summary>
        public List<string> tutorialRoles = new List<string>();
        public bool tutorialDismissed;

        /// <summary>
        /// The Clock Tower on its town-square site (G10). A fixture is never in the building
        /// list -- only what the player placed is -- so its progress rides here instead of on a
        /// BuildingEntry, which is where a placed tower's always went.
        /// </summary>
        public int clockTowerStageIndex;
        public long clockTowerProgressUnits;
        public bool clockTowerComplete;
        /// <summary>The tower's supply meters (<c>ClockTowerSite.CaptureMeters</c>); empty in an older save.</summary>
        public List<string> clockTowerMeterItemTypes = new List<string>();
        public List<int> clockTowerMeterScaled = new List<int>();
    }

    /// <summary>
    /// One player-placed building. Buildings authored into the scene are never captured -- see
    /// <c>PlaceableBuilding.IsRuntimePlaced</c> -- because the scene brings those back by itself
    /// and rebuilding them would double them on the floor.
    /// </summary>
    [Serializable]
    public sealed class BuildingEntry
    {
        /// <summary>The prefab's name, resolved back through BuildModeController's own roster.</summary>
        public string prefabKey;

        public int cellX;
        public int cellY;

        /// <summary>
        /// Load-bearing, not decoration: a belt's facing IS its routing, and a construction
        /// station's decides which tile its golems step out onto. A factory restored with every
        /// belt pointing North is a different factory.
        /// </summary>
        public int facing;

        // --- Per-type state, each meaningless on the buildings that do not have it ------------
        // Kept as flat fields rather than a polymorphic hierarchy because JsonUtility cannot
        // serialize one, which is the same constraint that made buffer contents parallel lists.

        /// <summary>A boiler's remaining fuel. Dropping it would burn the player's Coke on load.</summary>
        public int cokeStock;

        /// <summary>
        /// The goods a depot is labelled for (docs/inventory-screens-design.md §10), empty for "any goods".
        ///
        /// <para>
        /// Saved for the same reason a belt's facing is: it is routing, not decoration. A
        /// factory restored with every crate unlabelled is a factory whose sorters have all been
        /// wiped, and the player would find out one stalled golem at a time.
        /// </para>
        /// </summary>
        public List<string> depotLabels;

        /// <summary>
        /// The one good a depot was labelled for in a save from before labels held several. Only
        /// read, when <see cref="depotLabels"/> is missing; never written.
        /// </summary>
        public string depotFilterItemType;

        /// <summary>
        /// A crate's own goods (a depot's or a mast's), parallel lists as <see cref="BufferEntry"/>
        /// keeps. Empty in a save from before crates, whose depots held nothing of their own.
        /// </summary>
        public List<string> crateItemTypes = new List<string>();
        public List<int> crateQuantities = new List<int>();

        /// <summary>
        /// A Scrap Recycler's fuel, its uncollected Scrap, and its banked remainder
        /// (docs/cozy-automation-design.md §4b). All three, because dropping the remainder would
        /// silently round every hopper's ratio down on every load -- the exact thing the integer
        /// accumulator exists to prevent.
        /// </summary>
        public int recyclerCokeStock;

        public int recyclerScrapStock;

        public int recyclerPendingPoints;

        /// <summary>
        /// A Slag Heap's fuel and the Slag it has voided toward its next Coke (2026-11-26; before,
        /// a load restarted every heap empty, so it refused Slag and its smelter stalled). Both,
        /// for the recycler's reason: dropping the remainder rounds the ratio down on every load.
        /// A save from before has neither, and its heaps start empty, as they always did.
        /// </summary>
        public int heapCokeStock;

        public int heapPendingSlag;

        /// <summary>A Golem Foundry's chassis under way or held (docs/golem-sales-design.md §2.2); null idle.</summary>
        public string foundryChassis;
        public long foundryProgressTicks;
        public bool foundryHolding;

        /// <summary>
        /// Clock Tower progress: which stage is running and how far into it, in the same
        /// millionths-of-a-tick units the site accrues. Saved because a stage is measured in
        /// tens of minutes of a whole factory's output -- by far the most expensive single
        /// number in a save file.
        /// </summary>
        public int clockTowerStageIndex;
        public long clockTowerProgressUnits;
        public bool clockTowerComplete;
    }

    [Serializable]
    public sealed class BufferEntry
    {
        public string bufferId;
        public List<string> itemTypes = new List<string>();
        public List<int> quantities = new List<int>();
    }

    [Serializable]
    public sealed class BlueprintEntry
    {
        public string blueprintId;
        public string ownerId;
        public string chassisName;
        public string logicCoreName;
        public List<string> appendageNames = new List<string>();

        // G10: each slot's hauled good and batch. Absent in an older save: the cards' own.
        public List<string> appendageItemTypes = new List<string>();
        public List<int> appendageQuantities = new List<int>();
    }

    [Serializable]
    public sealed class GolemEntry
    {
        public string golemId;
        public string chassisName;
        public string logicCoreName;
        public List<string> appendageNames = new List<string>();
        public int currentStepIndex;
        public int state;

        // Where the golem stands and which way it points. Saved because facing is now
        // load-bearing routing, not decoration: a spatially placed golem restored with its
        // program but not its facing would come back pointing North at empty ground and stall
        // for reasons the player has no way to connect to loading. Defaults (0,0)/North are
        // harmless for a golem that was never placed spatially, since such a golem ignores
        // cell and facing entirely.
        public int cellX;
        public int cellY;
        public int facing;

        // Whether this golem was BUILT DURING PLAY, and can therefore be rebuilt on load rather
        // than only reprogrammed. Captured from GolemEntity.IsRuntimeSpawned.
        //
        // The whole point of the flag is what happens when it is FALSE: a scene golem is
        // hand-wired and cannot be reconstructed from GolemPrefab, so it is left to be matched
        // by id against the live scene exactly as before. An older save has no field at all and
        // deserializes to false, which restores it byte for byte as it always did -- the same
        // opt-in fork the machine model, spatial routing and steam all ride.
        public bool wasRuntimeSpawned;

        // Per-slot Haul batch sizes, parallel to appendageNames. Absent in a pre-machine-model
        // save, which restores fine -- GolemProgram self-heals a short list back to the
        // authored per-card defaults.
        public List<int> appendageQuantities = new List<int>();

        /// <summary>G10: each slot's hauled good. Absent in an older save: the cards' own.</summary>
        public List<string> appendageItemTypes = new List<string>();

        // The golem's internal input/output stock. Parallel string/int lists per stock rather
        // than a dictionary, following BufferEntry exactly, because JsonUtility serializes
        // neither Dictionary nor a List of KeyValuePair. Saved because a golem mid-cycle can be
        // holding up to 12 of several types: dropping that on load would quietly delete goods
        // the player watched it collect, and would also reset a nearly-finished batch.
        public List<string> inputStockTypes = new List<string>();
        public List<int> inputStockQuantities = new List<int>();
        public List<string> outputStockTypes = new List<string>();
        public List<int> outputStockQuantities = new List<int>();

        // Its record (docs/golem-character-design.md §3): the city's day it was built on, what it has made, by good, and how
        // many goods it has moved. 0 and empty in an older save: its record starts when that save is first loaded.
        public long serviceSinceDay;
        public List<string> madeTypes = new List<string>();
        public List<long> madeQuantities = new List<long>();
        public long goodsMoved;

        /// <summary>What the player calls it (docs/golem-character-design.md §4); empty for its chassis's name, and in an older save.</summary>
        public string name = "";
    }
}
