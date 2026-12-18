using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Economy;
using GolemFactory.AssemblyLine;
using GolemFactory.Blueprints;
using GolemFactory.Buildings;
using GolemFactory.Golems;
using GolemFactory.PunchCards;

namespace GolemFactory.UI
{
    /// <summary>How a drop zone is lit while a card is held over the screen.</summary>
    public enum DropZoneHighlight
    {
        Neutral,
        Valid,
        Invalid,
    }

    /// <summary>
    /// A card as the Workbench sees it: the appendage it carries, and where it was picked up from.
    /// There are no trigger cards: every program the Workbench writes runs Always On (2026-11-19).
    /// </summary>
    public readonly struct WorkbenchCardRef
    {
        public readonly AppendageActionDefinition Appendage;
        public readonly bool IsVaultOrigin;
        public readonly int SourceAppendageIndex;

        private WorkbenchCardRef(AppendageActionDefinition appendage, bool vault, int source)
        {
            Appendage = appendage;
            IsVaultOrigin = vault;
            SourceAppendageIndex = source;
        }

        public static WorkbenchCardRef FromVault(AppendageActionDefinition appendage) => new WorkbenchCardRef(appendage, true, -1);
        public static WorkbenchCardRef FromSocket(AppendageActionDefinition appendage, int index) => new WorkbenchCardRef(appendage, false, index);
    }

    /// <summary>Where a card was released: an action socket, or nowhere (null).</summary>
    public readonly struct WorkbenchZone
    {
        public readonly DropZoneKind Kind;
        public readonly int AppendageIndex;

        public WorkbenchZone(DropZoneKind kind, int appendageIndex)
        {
            Kind = kind;
            AppendageIndex = appendageIndex;
        }

        public static WorkbenchZone Socket(int index) => new WorkbenchZone(DropZoneKind.Appendage, index);
    }

    /// <summary>
    /// The Workbench's state and every decision it makes, without a screen: Unity's
    /// WorkbenchController with its UGUI taken out (milestone G7).
    ///
    /// <para>
    /// THE RULE THE WHOLE SCREEN EXISTS FOR: dragging cards edits a local DRAFT only. Nothing
    /// touches the golem's real program until <see cref="Engage"/> -- the Engage Gears lever --
    /// commits it, and then only if the draft can represent the whole program (a program with
    /// more steps than this Workbench has sockets is refused, never truncated). Opening the
    /// screen or retargeting re-reads the target's committed program, so a stale draft is
    /// never committed over a golem it did not come from.
    /// </para>
    ///
    /// <para>
    /// The view (Godot's WorkbenchScreen) draws from this and turns gestures into its calls;
    /// <see cref="Version"/> ticks whenever what a rebuild would draw has changed, which is the
    /// "always re-render from data" idiom Unity's RebuildUI followed. The lever's throw and the
    /// rejected-chassis flash are presentation, signalled through <see cref="LeverPulled"/>,
    /// <see cref="LeverRefused"/> and <see cref="ChassisRejected"/>.
    /// </para>
    /// </summary>
    public sealed class WorkbenchSession : IWorkbenchTarget
    {
        public const string NoTargetMessage = "No golem selected. Walk up to a golem and interact to program it.";

        private ChassisDefinition[] _chassisRoster = new ChassisDefinition[0];
        private LogicCoreDefinition[] _coreRoster = new LogicCoreDefinition[0];
        private AppendageActionDefinition[] _appendageRoster = new AppendageActionDefinition[0];
        private PatentRegistry _patents;
        private AssemblyLineState _line;
        private string _claimUserId = PlaceableBuilding.LocalPlayerOwnerId;

        private ChassisDefinition _draftChassis;

        // Always the roster's Always On core (DefaultCore): the player never picks a trigger. A
        // roster with no core (a bare test) keeps whatever the golem or patent had.
        private LogicCoreDefinition _draftLogicCore;
        private readonly AppendageActionDefinition[] _draftAppendages;
        private readonly int[] _draftQuantities;
        private readonly string[] _draftItemTypes;
        private int _nextBlueprintNumber = 1;

        private float _statusShownSeconds;
        private int _statusChassisSlotLimit;

        public WorkbenchSession(int socketCount)
        {
            _draftAppendages = new AppendageActionDefinition[socketCount];
            _draftQuantities = Enumerable.Repeat(WorkbenchQuantityPolicy.MinQuantity, socketCount).ToArray();
            _draftItemTypes = Enumerable.Repeat("", socketCount).ToArray();
            AppendageHighlights = new DropZoneHighlight[socketCount];
        }

        // --- Events (presentation hooks) ---------------------------------------------------

        /// <summary>A commit went through: run the lever's full throw.</summary>
        public event Action LeverPulled;

        /// <summary>A golem that had nothing to run has its first program, right after <see cref="LeverPulled"/>.</summary>
        public event Action<GolemEntity> CameAlive;

        /// <summary>A commit was refused: the lever's judder.</summary>
        public event Action LeverRefused;

        /// <summary>A chassis button was refused (too few slots): flash it at the click.</summary>
        public event Action<ChassisDefinition> ChassisRejected;

        /// <summary>A card was dropped into a socket and took it: the card's snap.</summary>
        public event Action CardSeated;

        /// <summary>The draft was patented: the stamp.</summary>
        public event Action<Blueprint> Patented;

        // --- Wiring ------------------------------------------------------------------------

        public void ConfigureRoster(ChassisDefinition[] chassis, LogicCoreDefinition[] cores, AppendageActionDefinition[] appendages)
        {
            _chassisRoster = chassis ?? new ChassisDefinition[0];
            _coreRoster = cores ?? new LogicCoreDefinition[0];
            _appendageRoster = appendages ?? new AppendageActionDefinition[0];
            _draftLogicCore = DefaultCore ?? _draftLogicCore;
            Version++;
        }

        /// <summary>
        /// The trigger every program the Workbench writes gets: the roster's Always On core (its
        /// first core if none is Always On), or null for a roster with none. Never the player's
        /// choice: a trigger slot with one right answer was a drag that decided nothing.
        /// </summary>
        public LogicCoreDefinition DefaultCore =>
            _coreRoster.FirstOrDefault(c => c != null && c.triggerType == TriggerType.AlwaysOn)
            ?? _coreRoster.FirstOrDefault(c => c != null);

        public void ConfigurePatents(PatentRegistry patents) => _patents = patents;

        /// <summary>
        /// §8.3's gate on the vault: with a line wired, only cards the player has CLAIMED are
        /// offered. Null leaves the Workbench ungated, offering the whole roster.
        /// </summary>
        public void ConfigureCardGating(AssemblyLineState line, string userId)
        {
            _line = line;
            if (!string.IsNullOrEmpty(userId))
            {
                _claimUserId = userId;
            }
            Version++;
        }

        /// <summary>Sets the target WITHOUT re-reading its program -- Unity's ConfigureGolem.</summary>
        public void ConfigureGolem(GolemEntity golem)
        {
            TargetGolem = golem;
            Version++;
        }

        // --- Availability ------------------------------------------------------------------

        public bool IsRosterGated => _line != null;

        public bool IsCardAvailable(AppendageActionDefinition card) =>
            card != null && (!IsRosterGated || _line.GetClaimedCards(_claimUserId).Any(c => c != null && c.appendage == card));

        public bool IsChassisAvailable(ChassisDefinition chassis) =>
            chassis != null && (!IsRosterGated || _line.GetClaimedCards(_claimUserId).Any(c => c != null && c.chassis == chassis));

        public IEnumerable<ChassisDefinition> RackChassis => _chassisRoster.Where(IsChassisAvailable);
        public IEnumerable<AppendageActionDefinition> VaultAppendages => _appendageRoster.Where(IsCardAvailable);

        // --- The screen and its target -----------------------------------------------------

        public bool IsOpen { get; private set; }

        public GolemEntity TargetGolem { get; private set; }

        /// <summary>Bumped whenever a redraw would show something different.</summary>
        public int Version { get; private set; }

        public void Open()
        {
            IsOpen = true;
            LoadDraftFromGolem();
        }

        public void Close() => IsOpen = false;

        public void RetargetGolem(GolemEntity golem)
        {
            TargetGolem = golem;
            LoadDraftFromGolem();
        }

        private void LoadDraftFromGolem()
        {
            Version++;
            if (TargetGolem == null)
            {
                DraftOverflowCount = 0;
                return;
            }

            GolemProgram program = TargetGolem.Program;
            _draftChassis = program.chassis;
            _draftLogicCore = DefaultCore ?? program.logicCore;
            // EVERY socket is cleared before the incoming program fills any: the draft used to
            // overwrite only the indices the new program filled, so a retarget onto a golem with
            // fewer steps leaked the old golem's tail onto it.
            for (int i = 0; i < _draftAppendages.Length; i++)
            {
                _draftAppendages[i] = null;
                _draftQuantities[i] = WorkbenchQuantityPolicy.MinQuantity;
                _draftItemTypes[i] = "";
            }
            for (int i = 0; i < program.appendages.Count && i < _draftAppendages.Length; i++)
            {
                _draftAppendages[i] = program.appendages[i];
                _draftQuantities[i] = WorkbenchQuantityPolicy.Clamp(program.GetQuantityAt(i));
                _draftItemTypes[i] = program.GetItemTypeAt(i);
            }
            DraftOverflowCount = Math.Max(0, program.appendages.Count - _draftAppendages.Length);
        }

        // --- The draft ---------------------------------------------------------------------

        public int SocketCount => _draftAppendages.Length;
        public ChassisDefinition DraftChassis => _draftChassis;
        public LogicCoreDefinition DraftLogicCore => _draftLogicCore;

        /// <summary>Program steps the draft could not hold (more steps than sockets).</summary>
        public int DraftOverflowCount { get; private set; }

        public AppendageActionDefinition DraftAppendageAt(int index) =>
            index >= 0 && index < _draftAppendages.Length ? _draftAppendages[index] : null;

        public int DraftQuantityAt(int index) =>
            index >= 0 && index < _draftQuantities.Length ? _draftQuantities[index] : WorkbenchQuantityPolicy.MinQuantity;

        /// <summary>
        /// The dial's top for a slot: the hold for a Haul, and for a Repeat the most runs the
        /// Assemble before it can finish (RepeatRules, docs/tuning-data-spec.md §13.1).
        /// </summary>
        public int DraftQuantityMax(int index) => WorkbenchQuantityPolicy.MaxFor(_draftAppendages, index);

        public int AssignedAppendageCount => _draftAppendages.Count(a => a != null);

        private int DraftMaxSlots => _draftChassis != null ? _draftChassis.maxAppendageSlots : 0;

        private bool SlotActive(int index) => WorkbenchDropRules.SlotWithinChassis(index, DraftMaxSlots);

        /// <summary>
        /// Whether a socket is drawn: inside the chassis, or holding a card anyway (a step with
        /// no chassis -- old demo golems -- must still be visible and draggable back out).
        /// </summary>
        public bool SlotVisible(int index) => WorkbenchDropRules.SlotVisible(index, DraftMaxSlots, DraftAppendageAt(index) != null);

        /// <summary>Only a socketed card whose quantity changes something gets a batch-size dial.</summary>
        public bool SlotHasStepper(int index)
        {
            AppendageActionDefinition card = DraftAppendageAt(index);
            return card != null && WorkbenchQuantityPolicy.TakesQuantity(card);
        }

        // --- Drag and drop -----------------------------------------------------------------

        public DropZoneHighlight[] AppendageHighlights { get; }

        /// <summary>Lights the sockets that would take <paramref name="card"/>, and reds the rest.</summary>
        public void BeginCardDrag(WorkbenchCardRef card)
        {
            int maxSlots = DraftMaxSlots;
            for (int i = 0; i < AppendageHighlights.Length; i++)
            {
                AppendageHighlights[i] = card.Appendage != null && WorkbenchDropRules.SlotWithinChassis(i, maxSlots)
                    ? DropZoneHighlight.Valid : DropZoneHighlight.Invalid;
            }
        }

        public void EndCardDrag()
        {
            for (int i = 0; i < AppendageHighlights.Length; i++)
            {
                AppendageHighlights[i] = DropZoneHighlight.Neutral;
            }
        }

        /// <summary>
        /// A card released over <paramref name="zone"/>, or over nothing (null): a socketed card
        /// dropped on nothing leaves its socket; a vault card dropped on nothing changes nothing.
        /// A card carries its batch size with it between sockets; a fresh vault card starts at
        /// its own authored default.
        /// </summary>
        public void HandleDrop(WorkbenchCardRef card, WorkbenchZone? zone)
        {
            bool seated = false;
            if (zone == null)
            {
                if (!card.IsVaultOrigin && card.SourceAppendageIndex >= 0 && card.SourceAppendageIndex < _draftAppendages.Length)
                {
                    _draftAppendages[card.SourceAppendageIndex] = null;
                    _draftQuantities[card.SourceAppendageIndex] = WorkbenchQuantityPolicy.MinQuantity;
                    _draftItemTypes[card.SourceAppendageIndex] = "";
                }
            }
            else if (zone.Value.Kind == DropZoneKind.Appendage && card.Appendage != null
                     && zone.Value.AppendageIndex >= 0 && zone.Value.AppendageIndex < _draftAppendages.Length
                     && SlotActive(zone.Value.AppendageIndex))
            {
                int target = zone.Value.AppendageIndex;
                bool fromSocket = !card.IsVaultOrigin && card.SourceAppendageIndex >= 0;
                int arriving = fromSocket
                    ? _draftQuantities[card.SourceAppendageIndex]
                    : WorkbenchQuantityPolicy.Clamp(card.Appendage.haulQuantity);
                string arrivingType = fromSocket ? _draftItemTypes[card.SourceAppendageIndex] : card.Appendage.inputItemType ?? "";
                if (fromSocket && card.SourceAppendageIndex != target)
                {
                    _draftAppendages[card.SourceAppendageIndex] = null;
                    _draftQuantities[card.SourceAppendageIndex] = WorkbenchQuantityPolicy.MinQuantity;
                    _draftItemTypes[card.SourceAppendageIndex] = "";
                }
                _draftAppendages[target] = card.Appendage;
                _draftQuantities[target] = arriving;
                _draftItemTypes[target] = arrivingType;
                seated = true;
            }
            EndCardDrag();
            Version++;
            if (seated)
            {
                CardSeated?.Invoke();
            }
        }

        public void RemoveFromSlot(WorkbenchCardRef card) => HandleDrop(card, null);

        public const string StepsFullMessage = "Every step is full: take a card out first.";
        public const string NoChassisMessage = "Fit a chassis from the rack first.";

        /// <summary>
        /// The socket a pad's send puts a vault card in (docs/steam-deck-design.md D6.W): the
        /// first empty step inside the chassis. Null when no step is free.
        /// </summary>
        public WorkbenchZone? NextSocketFor(WorkbenchCardRef card)
        {
            if (card.Appendage == null)
            {
                return null;
            }
            for (int i = 0; i < _draftAppendages.Length; i++)
            {
                if (SlotActive(i) && _draftAppendages[i] == null)
                {
                    return WorkbenchZone.Socket(i);
                }
            }
            return null;
        }

        /// <summary>
        /// A pad's send: the mouse's own drag, start to finish, at <see cref="NextSocketFor"/>, so
        /// every drop rule is the mouse's. With no socket free nothing moves, and the status says
        /// why. Returns the socket the card went to, or null.
        /// </summary>
        public WorkbenchZone? SendToNextSocket(WorkbenchCardRef card)
        {
            WorkbenchZone? zone = NextSocketFor(card);
            if (zone == null)
            {
                SetStatus(DraftMaxSlots == 0 ? NoChassisMessage : StepsFullMessage, WorkbenchStatusReason.Info);
                Version++;
                return null;
            }
            BeginCardDrag(card);
            HandleDrop(card, zone);
            return zone;
        }

        /// <summary>The good the draft's Haul in <paramref name="index"/> takes ("" for a non-Haul slot).</summary>
        public string DraftItemTypeAt(int index) =>
            IsDraftHaul(index) ? (_draftItemTypes[index] ?? "") : "";

        /// <summary>Whether the draft slot holds a Haul -- the one card with a good to pick.</summary>
        public bool IsDraftHaul(int index) =>
            index >= 0 && index < _draftAppendages.Length && _draftAppendages[index] != null
            && _draftAppendages[index].actionType == AppendageActionType.Haul;

        /// <summary>
        /// The goods a Haul can be set to, in the economy's own order: every good the factory has
        /// made (the tech tree's ledger, which only grows), plus Scrap, which every Haul starts on.
        /// Unknown context -- a test, or a scene with no ledger -- offers every good.
        /// </summary>
        public Func<string, bool> HaulableGood { get; set; }

        public IReadOnlyList<string> HaulOptions =>
            ItemTiers.CanonicalOrder.Where(t => t == ItemType.Scrap || HaulableGood == null || HaulableGood(t)).ToList();

        /// <summary>The good picker's arrows: step a Haul slot's good through <see cref="HaulOptions"/>.</summary>
        public void CycleDraftItemType(int index, int delta)
        {
            if (!IsDraftHaul(index))
            {
                return;
            }
            IReadOnlyList<string> options = HaulOptions;
            if (options.Count == 0)
            {
                return;
            }
            int at = -1;
            for (int i = 0; i < options.Count; i++)
            {
                if (options[i] == _draftItemTypes[index])
                {
                    at = i;
                }
            }
            int next = at < 0 ? 0 : ((at + delta) % options.Count + options.Count) % options.Count;
            _draftItemTypes[index] = options[next];
            Version++;
        }

        public void AdjustDraftQuantity(int index, int delta)
        {
            if (index < 0 || index >= _draftQuantities.Length || _draftAppendages[index] == null)
            {
                return;
            }
            _draftQuantities[index] = WorkbenchQuantityPolicy.Step(_draftQuantities[index], delta, DraftQuantityMax(index));
            Version++;
        }

        /// <summary>Fits <paramref name="chassis"/> to the draft, unless the draft already uses more slots than it has.</summary>
        public bool SelectChassis(ChassisDefinition chassis)
        {
            int assigned = AssignedAppendageCount;
            if (chassis != null && assigned > chassis.maxAppendageSlots)
            {
                ChassisRejected?.Invoke(chassis);
                SetStatus(
                    $"Cannot switch chassis: {WorkbenchDiagnostics.Humanize(chassis.name)} has {chassis.maxAppendageSlots} slots, the draft uses {assigned}.",
                    WorkbenchStatusReason.ChassisTooSmall, chassis.maxAppendageSlots);
                return false;
            }
            _draftChassis = chassis;
            ClearStatus();
            Version++;
            return true;
        }

        // --- Commit: the lever, the patent, a loaded blueprint ------------------------------

        /// <summary>
        /// The Engage Gears lever: rebuilds the target's program from the draft. Refused --
        /// with a status saying why, and the lever's judder -- when there is no target or when
        /// the draft could not hold the whole program.
        /// </summary>
        public bool Engage()
        {
            if (TargetGolem == null)
            {
                SetStatus(NoTargetMessage, WorkbenchStatusReason.NoTarget);
                LeverRefused?.Invoke();
                return false;
            }

            if (DraftOverflowCount > 0)
            {
                SetStatus(
                    $"Cannot engage: this golem's program has {DraftOverflowCount} more " +
                    $"appendage{(DraftOverflowCount == 1 ? "" : "s")} than this Workbench has " +
                    $"sockets ({_draftAppendages.Length}). Engaging would discard them.",
                    WorkbenchStatusReason.DraftTruncated);
                LeverRefused?.Invoke();
                return false;
            }

            bool hadProgram = TargetGolem.HasRunnableProgram;
            if (!GolemProgramWriter.TryWrite(TargetGolem.Program, _draftChassis, _draftLogicCore,
                    _draftAppendages, _draftItemTypes, _draftQuantities, out string refusal))
            {
                SetStatus($"Cannot engage: {refusal}.", WorkbenchStatusReason.Info);
                LeverRefused?.Invoke();
                return false;
            }

            SetStatus("Gears engaged. New configuration is live.", WorkbenchStatusReason.Info);
            LeverPulled?.Invoke();
            if (!hadProgram && TargetGolem.HasRunnableProgram)
            {
                CameAlive?.Invoke(TargetGolem);
            }
            Version++;
            return true;
        }

        /// <summary>Stamps the draft into the patent registry as the next BP-nnn. Free (root CLAUDE.md).</summary>
        public Blueprint Patent()
        {
            if (DraftOverflowCount > 0)
            {
                SetStatus(
                    $"Cannot patent: the draft is missing {DraftOverflowCount} appendage" +
                    $"{(DraftOverflowCount == 1 ? "" : "s")} this Workbench has no socket for.",
                    WorkbenchStatusReason.DraftTruncated);
                return null;
            }

            // A draft ENGAGE would refuse is not a patent either: the station would refuse to
            // build it (GolemConstructionStation.BlueprintRefusal), so filing it files nothing.
            string refusal = RepeatRules.Refusal(_draftAppendages);
            if (refusal != null)
            {
                SetStatus($"Cannot patent: {refusal}.", WorkbenchStatusReason.Info);
                return null;
            }

            string id = $"BP-{_nextBlueprintNumber:D3}";
            _nextBlueprintNumber++;
            var filled = Enumerable.Range(0, _draftAppendages.Length).Where(i => _draftAppendages[i] != null).ToList();
            var blueprint = new Blueprint(id, PlaceableBuilding.LocalPlayerOwnerId, _draftChassis, _draftLogicCore,
                filled.Select(i => _draftAppendages[i]).ToList(),
                filled.Select(i => _draftItemTypes[i]).ToList(),
                filled.Select(i => _draftQuantities[i]).ToList());
            _patents?.TryPatent(blueprint);
            SetStatus($"Patented as {id}.", WorkbenchStatusReason.Info);
            Patented?.Invoke(blueprint);
            return blueprint;
        }

        public void LoadBlueprintIntoDraft(Blueprint blueprint)
        {
            if (blueprint == null)
            {
                return;
            }
            _draftChassis = blueprint.Chassis;
            _draftLogicCore = DefaultCore ?? blueprint.LogicCore;
            for (int i = 0; i < _draftAppendages.Length; i++)
            {
                bool inPatent = i < blueprint.Appendages.Count;
                _draftAppendages[i] = inPatent ? blueprint.Appendages[i] : null;
                // A patent keeps each slot's good and batch (G10); one from before falls back to the card's.
                _draftItemTypes[i] = inPatent ? blueprint.ItemTypeAt(i) : "";
                _draftQuantities[i] = inPatent ? blueprint.QuantityAt(i) : WorkbenchQuantityPolicy.MinQuantity;
            }
            DraftOverflowCount = Math.Max(0, blueprint.Appendages.Count - _draftAppendages.Length);
            SetStatus($"Loaded {blueprint.BlueprintId} into the draft.", WorkbenchStatusReason.Info);
            Version++;
        }

        // --- The next-drag hint (docs/onboarding-feedback-design.md §2) ----------------------

        /// <summary>
        /// The plan the hint follows for a golem, or null: wired by the Sandbox to the guide's
        /// <c>PlanFor</c>. Without one, a golem never programmed still gets the fallback.
        /// </summary>
        public Func<GolemEntity, ProgramPlan> HintSource { get; set; }

        /// <summary>Whether the vault offers the appendage card of this name.</summary>
        public bool OffersCard(string appendageName) =>
            VaultAppendages.Any(a => a.name == appendageName);

        /// <summary>
        /// What the hint outlines now, worked out on every read from the draft and the target's
        /// committed program. Reading it changes nothing: the player makes every drag.
        /// </summary>
        public WorkbenchHintTarget Hint
        {
            get
            {
                if (!IsOpen || TargetGolem == null)
                {
                    return WorkbenchHintTarget.None;
                }
                ProgramPlan plan = HintSource?.Invoke(TargetGolem);
                return plan != null
                    ? WorkbenchHint.Next(this, plan, plan.Matches(TargetGolem.Program))
                    : WorkbenchHint.Fallback(this, TargetGolem.HasRunnableProgram);
            }
        }

        // --- The read head ------------------------------------------------------------------

        /// <summary><see cref="ReadHeadRow"/>: the golem isn't running the cards on the bench.</summary>
        public const int NoReadHead = -2;

        /// <summary>
        /// The socket whose card the target golem is on this tick: a step's index while it works
        /// or is stopped on that step, or between cycles, the first step's, which runs next.
        /// <see cref="NoReadHead"/> unless the cards on the bench are, in order, the cards
        /// the golem runs: once the draft moves on from the engaged program, a mark on it would
        /// point at a card the golem isn't reading. A readout only; it decides nothing.
        /// </summary>
        public int ReadHeadRow
        {
            get
            {
                if (TargetGolem == null || TargetGolem.IsRemoved || !TargetGolem.HasRunnableProgram)
                {
                    return NoReadHead;
                }
                GolemProgram program = TargetGolem.Program;
                if (program.chassis != _draftChassis)
                {
                    return NoReadHead;
                }
                // The draft may hold gaps; the program never does. Walk both in step.
                int step = 0, row = NoReadHead;
                for (int i = 0; i < _draftAppendages.Length; i++)
                {
                    if (_draftAppendages[i] == null)
                    {
                        continue;
                    }
                    if (step >= program.appendages.Count || program.appendages[step] != _draftAppendages[i])
                    {
                        return NoReadHead;
                    }
                    if (step == program.CurrentStepIndex)
                    {
                        row = i;
                    }
                    step++;
                }
                if (step != program.appendages.Count)
                {
                    return NoReadHead;
                }
                return row;
            }
        }

        // --- Status line -------------------------------------------------------------------

        public string StatusText { get; private set; } = "";
        public WorkbenchStatusReason StatusReason { get; private set; } = WorkbenchStatusReason.None;
        public bool StatusIsInfo => StatusReason == WorkbenchStatusReason.Info;

        /// <summary>The lever is live only with a golem to program.</summary>
        public bool CanEngage => TargetGolem != null;

        /// <summary>
        /// Per frame: retires a status line once what it described stops being true (or, for a
        /// one-off report, once it has gone stale), and says so when there is nothing targeted.
        /// </summary>
        public void Tick(float seconds)
        {
            if (StatusReason != WorkbenchStatusReason.None)
            {
                _statusShownSeconds += seconds;
                if (WorkbenchStatusPolicy.ShouldClear(StatusReason, _statusShownSeconds, AssignedAppendageCount,
                        _statusChassisSlotLimit, TargetGolem != null, DraftOverflowCount > 0))
                {
                    ClearStatus();
                }
            }
            if (TargetGolem == null && StatusReason == WorkbenchStatusReason.None)
            {
                SetStatus(NoTargetMessage, WorkbenchStatusReason.NoTarget);
            }
        }

        private void SetStatus(string message, WorkbenchStatusReason reason, int chassisSlotLimit = 0)
        {
            StatusReason = string.IsNullOrEmpty(message) ? WorkbenchStatusReason.None : reason;
            StatusText = message ?? "";
            _statusShownSeconds = 0f;
            _statusChassisSlotLimit = chassisSlotLimit;
        }

        private void ClearStatus() => SetStatus(string.Empty, WorkbenchStatusReason.None);

        // --- Readouts ----------------------------------------------------------------------

        /// <summary>The loop label under socket <paramref name="index"/>: "STEP 2  ·  loops back to 1".</summary>
        public string SlotCaption(int index) =>
            WorkbenchLoopLabels.Compose(index + 1, DraftAppendageAt(index) != null, LastFilledStep, DraftMaxSlots);

        private int LastFilledStep => WorkbenchLoopLabels.LastFilledStep(
            _draftAppendages.Length, step => step >= 1 && step <= _draftAppendages.Length && _draftAppendages[step - 1] != null);

        /// <summary>The diagnostic tape along the bottom.</summary>
        public string Ticker(float ticksPerSecond = 2f)
        {
            int steps = AssignedAppendageCount;
            int cycle = _draftAppendages.Where(a => a != null)
                .Sum(a => Math.Max(a.durationTicks, WorkbenchDiagnostics.MinimumStepTicks));
            int tier = _draftChassis != null ? _draftChassis.tier : 1;
            return WorkbenchDiagnostics.ComposeTicker(
                _draftChassis?.name, steps, DraftMaxSlots,
                cycle, WorkbenchDiagnostics.ComputeSteamDraw(steps, tier),
                WorkbenchDiagnostics.ComputeCyclesPerMinute(cycle, ticksPerSecond));
        }

        /// <summary>"Clockwork Scavenger #4": the chassis on the bench, and the target's number.</summary>
        public string ChassisNameLine =>
            _draftChassis == null ? "No chassis fitted"
            : TargetGolem == null || GolemNames.NumberMark(TargetGolem) == "" ? WorkbenchDiagnostics.Humanize(_draftChassis.name)
            : WorkbenchDiagnostics.Humanize(_draftChassis.name) + " " + GolemNames.NumberMark(TargetGolem);

        /// <summary>What the player calls the target, "" for its chassis's name (docs/golem-character-design.md §4).</summary>
        public string TargetName => TargetGolem?.Record.Name ?? "";

        /// <summary>Names the target what was typed, at once: a name isn't part of the program, so it waits for no lever.</summary>
        public void NameTarget(string typed)
        {
            if (TargetGolem != null && GolemNaming.Clean(typed) != TargetGolem.Record.Name)
            {
                TargetGolem.Record.Rename(typed);
                Version++;
            }
        }

        /// <summary>The die: a name from the list, never the one it has.</summary>
        public void RollTargetName(System.Random random) => NameTarget(GolemNaming.Roll(TargetName, random));

        public string ChassisStatsLine =>
            _draftChassis != null
                ? $"{AssignedAppendageCount} / {_draftChassis.maxAppendageSlots} slots filled  ·  tier {_draftChassis.tier}"
                : "Pick a chassis from the rack";

        /// <summary>
        /// "TARGET  ·  Scavenger #3": the player's name for the golem (<see cref="GolemNames"/>),
        /// from its GolemId, never the id itself nor the object's name.
        /// </summary>
        public string TargetHeader => TargetGolem != null ? $"TARGET  ·  {GolemDisplayName(TargetGolem)}" : "TARGET  ·  none";

        public static string GolemDisplayName(GolemEntity golem) => GolemNames.Short(golem);

        public static string CardDisplayName(LogicCoreDefinition core, AppendageActionDefinition appendage)
        {
            if (core != null)
            {
                return WorkbenchDiagnostics.DisplayName(core.name, core.triggerType + "Core");
            }
            return appendage != null ? WorkbenchDiagnostics.DisplayName(appendage.Label, appendage.actionType.ToString()) : string.Empty;
        }

        public static string CardSubtitle(LogicCoreDefinition core, AppendageActionDefinition appendage)
        {
            if (core != null)
            {
                switch (core.triggerType)
                {
                    case TriggerType.Interval: return $"trigger · every {core.intervalTicks} ticks";
                    case TriggerType.Threshold: return $"trigger · {core.thresholdBufferId} ≥ {core.thresholdQuantity}";
                    case TriggerType.Signal:
                        return GolemNames.Number(core.signalGolemId) is int n && n >= 0
                            ? $"trigger · on signal from golem #{n}"
                            : $"trigger · on signal from {core.signalGolemId}";
                    default: return "trigger · always on";
                }
            }
            if (appendage == null)
            {
                return string.Empty;
            }
            // Where the card acts, as a placed golem does it: the tile behind, the tile in front.
            // The authored sourceId/destinationId ("ScrapNode → ScrapBeltA") only route the
            // id-routed demo golems; on a card the player reads they were ids, not directions
            // (Phase 2 critique).
            string where = CardDirection(appendage.actionType);
            return $"action · {appendage.durationTicks}t{(where.Length > 0 ? " · " + where : "")}";
        }

        /// <summary>Where a card acts on a placed golem, in a few words, or "".</summary>
        public static string CardDirection(AppendageActionType action)
        {
            switch (action)
            {
                case AppendageActionType.Haul:
                case AppendageActionType.ExtractFromNode:
                    return "from the tile behind";
                case AppendageActionType.Push:
                case AppendageActionType.LoadIntoBuffer:
                    return "onto the tile in front";
                case AppendageActionType.FreightLaunch:
                    return "to its Freight Mast";
                case AppendageActionType.Assemble:
                case AppendageActionType.Refine:
                    return "in its hold";
                default:
                    return "";
            }
        }

        public static string ChassisSubtitle(ChassisDefinition chassis)
        {
            string cost = chassis.cost != null && chassis.cost.Count > 0 ? $"  ·  {chassis.cost.Count} goods" : string.Empty;
            return $"{chassis.maxAppendageSlots} slots  ·  tier {chassis.tier}{cost}";
        }
    }
}
