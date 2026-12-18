using System.Collections.Generic;
using System.Linq;
using GolemFactory.Blueprints;
using GolemFactory.Economy;
using GolemFactory.Layouts;
using GolemFactory.PunchCards;

namespace GolemFactory.UI
{
    public enum ManagementTab
    {
        Inventory,
        AssemblyLine,
        Patents,
        SaveLoad,
        TechTree,

        /// <summary>Sound volumes and mute (docs/audio-design.md §5). Appended.</summary>
        Settings,

        /// <summary>The factory at a glance (docs/menus-design.md §8). Appended; first on the bar.</summary>
        Overview,
    }

    /// <summary>
    /// The Management screen's open state and tab: Unity's ManagementPanel minus its UGUI (G8).
    /// Exactly one tab's content shows and exactly one tab button is lit -- the only thing on the
    /// screen telling the player which tab they are on. The tab survives a close, so Tab twice
    /// returns the player where they were.
    /// </summary>
    public sealed class ManagementTabs
    {
        public bool IsOpen { get; private set; }

        public ManagementTab ActiveTab { get; private set; } = ManagementTab.Inventory;

        public void Open() => IsOpen = true;

        public void Close() => IsOpen = false;

        public void Toggle()
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        public void SelectTab(ManagementTab tab) => ActiveTab = tab;

        /// <summary>The tab bar, left to right: the overview first, the rest as they always were.</summary>
        public static readonly IReadOnlyList<ManagementTab> BarOrder = new[]
        {
            ManagementTab.Overview, ManagementTab.Inventory, ManagementTab.AssemblyLine, ManagementTab.Patents,
            ManagementTab.SaveLoad, ManagementTab.TechTree, ManagementTab.Settings,
        };

        /// <summary>Whether a tab's content is drawn: only the active one.</summary>
        public bool IsContentShown(ManagementTab tab) => tab == ActiveTab;

        /// <summary>Whether a tab button wears the lit plate: only the active one.</summary>
        public bool IsHighlighted(ManagementTab tab) => tab == ActiveTab;

        /// <summary>
        /// The tab bar's labels, as the docs name the tabs (docs/pack-upgrades-design.md §8.15):
        /// "Save / Load", and the tech tree as "Ledger". The AssemblyLine tab reads "Workshop"
        /// (2026-11-21): its cards moved to the Ledger, and what it still sells is the workshop's
        /// own growth (floor, Docks, pack). Display text only; nothing finds a tab by it.
        /// </summary>
        public static string Label(ManagementTab tab)
        {
            switch (tab)
            {
                case ManagementTab.AssemblyLine: return "Workshop";
                case ManagementTab.SaveLoad: return "Save / Load";
                case ManagementTab.TechTree: return "Ledger";
                default: return tab.ToString();
            }
        }
    }

    /// <summary>The kept layouts' list, under the patents (docs/layouts-design.md §5).</summary>
    public static class LayoutBrowser
    {
        public const string PatentsHeading = "Patents";
        public const string Heading = "Layouts";
        public const string NoLayoutsMessage = "None saved yet. Copy a line with the copy tool, then press Save layout on the plate over the tools.";
        public const string Use = "Use";
        public const string Rename = "Rename";
        public const string Delete = "Delete";
        public const string DeleteArmed = "Sure?";

        /// <summary>"2 golems, 6 buildings · 150 Scrap, 19 Iron Plate, 4 Gear", or Free in Creative.</summary>
        public static string Describe(FactoryLayout layout, bool free) => layout.Summary + " · " + (free || layout.Price.Count == 0
            ? BuildMenuLabels.Free : string.Join(", ", layout.Price.Select(c => c.quantity + " " + ItemTiers.DisplayName(c.itemType))));
    }

    /// <summary>The Patents tab: the named-program library's rows, and loading one.</summary>
    public static class PatentBrowser
    {
        public const string NoRegistryMessage = "Patent registry unavailable: no registry wired.";
        public const string NoPatentsMessage = "No patents filed yet. Configure a golem, then press Patent on the Workbench.";

        /// <summary>The blueprints to list, in id order (BP-001, BP-002, ...).</summary>
        public static List<Blueprint> Rows(PatentRegistry registry) =>
            registry == null ? new List<Blueprint>() : registry.Blueprints.Values.OrderBy(b => b.BlueprintId).ToList();

        /// <summary>
        /// A patent's program on one line, for the construction station's patent rows:
        /// "Always On Core · Haul Scrap · Push Output". A step whose good the player changed
        /// from the card's own names it, since "Haul Scrap" that hauls Coke would read wrong.
        /// </summary>
        public static string Summary(Blueprint blueprint)
        {
            if (blueprint == null)
            {
                return "";
            }
            var parts = new List<string>();
            if (blueprint.LogicCore != null)
            {
                parts.Add(WorkbenchDiagnostics.Humanize(blueprint.LogicCore.name));
            }
            for (int i = 0; i < blueprint.Appendages.Count; i++)
            {
                AppendageActionDefinition card = blueprint.Appendages[i];
                if (card == null)
                {
                    continue;
                }
                string step = WorkbenchDiagnostics.Humanize(card.name);
                string good = blueprint.ItemTypeAt(i);
                if (!string.IsNullOrEmpty(good) && good != card.inputItemType)
                {
                    step += " (" + ItemTiers.DisplayName(good) + ")";
                }
                parts.Add(step);
            }
            return parts.Count == 0 ? "No program" : string.Join(" · ", parts);
        }

        /// <summary>The line drawn when there is nothing to list, or null when there is.</summary>
        public static string EmptyMessage(PatentRegistry registry) =>
            registry == null ? NoRegistryMessage : registry.Blueprints.Count == 0 ? NoPatentsMessage : null;

        /// <summary>
        /// The Load button: open the Workbench, THEN load the blueprint into its draft.
        ///
        /// <para>
        /// Unity did these the other way round, and its Open re-reads the draft from the
        /// targeted golem -- so with a golem targeted, the blueprint the player clicked Load on
        /// was replaced by that golem's program before the screen drew. Its test only asserted
        /// that the Workbench opened. Found in the port; LoadingABlueprint_SurvivesOpeningTheWorkbench
        /// pins the order.
        /// </para>
        /// </summary>
        public static void Load(Blueprint blueprint, IWorkbenchScreen screen, WorkbenchSession session)
        {
            if (blueprint == null || session == null)
            {
                return;
            }
            screen?.Open();
            session.LoadBlueprintIntoDraft(blueprint);
        }
    }
}
