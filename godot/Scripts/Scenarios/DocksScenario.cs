using System.Linq;
using Godot;
using GolemFactory.Buildings;
using GolemFactory.Diagnostics;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Menus;
using GolemFactory.Player;
using GolemFactory.Supply;
using GolemFactory.UI;
using GolemFactory.World;
using CoreVector2Int = GolemFactory.Compat.Vector2Int;
using CoreVector3 = GolemFactory.Compat.Vector3;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// The Docks (docs/region-design.md), with real keys and clicks:
    /// <list type="number">
    ///   <item>Walking east down the street stops at its end: the gate is roped.</item>
    ///   <item>A Zeppelin built, the gate opens and the Docks are paved; D walks down the lane onto
    ///   them.</item>
    ///   <item>E at a quay spot opens the cart panel, and a click adds a Coal barge.</item>
    ///   <item>The Workshop tab's Docks row: a click buys two rows north, paved at once.</item>
    ///   <item>A Zeppelin built at the station is carried to the Docks with G and flies Coke home to a
    ///   Freight Mast in the workshop, none of it lost.</item>
    ///   <item>Saved to Slot 1, a row and the barge removed, loaded with two clicks: back as saved, and
    ///   the Zeppelin flies to the same mast again.</item>
    /// </list>
    /// Writes only <c>user://scenario-saves</c> and <c>user://scenario-settings.cfg</c>.
    /// </summary>
    public sealed class DocksScenario : StepScenario
    {
        private WorldNode World => WorldNode.Find(Runner);
        private SandboxWorld Sandbox => World.Sandbox;
        private PlayerInteractor Hands => Sandbox.Interactor;
        private SandboxNode Shell => Tree.GetFirstNodeInGroup(SandboxNode.GroupName) as SandboxNode;
        private FloorLayer Floor => Tree.Root.FindChild("Floor", true, false) as FloorLayer;
        private SupplyScreen Carts => SupplyScreen.Find(Runner);
        private HudOverlay Hud => Tree.Root.FindChild("Hud", true, false) as HudOverlay;
        private ManagementScreen Management => Tree.Root.FindChild("Management", true, false) as ManagementScreen;
        private static readonly CoreVector2Int Quay = Docks.QuaySpots().First();

        private Button DocksExtend() =>
            Management.AssemblyLine.RowList.FindChild("DocksRow", true, false)?.FindChild("Extend", true, false) as Button;

        protected override void Plan()
        {
            GameSettingsStore.ResetForScenario(Tree.Root);
            Do("no saves", () => { ScenarioSaves.Clear(); return null; });
            Wait(0.5);
            Do("out on the street, near its east end", () =>
            {
                Sandbox.Tutorial?.Dismiss();
                Sandbox.Clock.Play();
                Hands.Teleport(new CoreVector3(28f, -16f, 0f));
                return Sandbox.Bounds.DocksOpen ? "the Docks are open on a fresh game" : null;
            });
            Wait(0.3);
            PlanRoped();
            PlanOpen();
            PlanQuay();
            PlanRows();
            PlanFlight();
            PlanSaveLoad();
        }

        protected override void Cleanup() => ScenarioSaves.Clear();

        private void PlanRoped()
        {
            Do("D east; no region named on the street", () =>
            {
                Press(Key.D, true);
                return Hud.RegionLine == "" ? null : "region " + Hud.RegionLine;
            });
            Wait(1.5);
            Do("stopped at the street's end; the gate is roped", () =>
            {
                Press(Key.D, false);
                if (Hands.Position.x > FloorLayout.StreetHalfExtent + 0.01f)
                {
                    return $"walked to x {Hands.Position.x:0.00}";
                }
                if (Shell.Gate.Shown != DocksGateView.ClosedSprite)
                {
                    return "the gate shows " + Shell.Gate.Shown;
                }
                if (Hud.RegionLine != Docks.ShutLine)
                {
                    return $"at the gate the plate reads '{Hud.RegionLine}'";
                }
                ScenarioCapture.Shot(Runner.GetViewport(), "docks-gate");
                return null;
            });
        }

        private void PlanOpen()
        {
            Do("the factory builds its first Zeppelin", () =>
            {
                Sandbox.TechTree.Ledger.RecordChassis(SandboxWorld.ZeppelinChassis);
                return null;
            });
            Until("the city notes it", 2, () =>
                Sandbox.Alerts.Log.Entries.Any(e => e.IsNote && e.Text == Docks.OpenedNote) ? null : "no note");
            Until("the gate opens, the Docks paved", 2, () =>
                Shell.Gate.Shown == DocksGateView.OpenSprite && Floor.DocksPainted == Docks.StartNorth
                    ? null : $"gate {Shell.Gate.Shown}, painted {Floor.DocksPainted}");
            Do("D down the lane", () => { Press(Key.D, true); return null; });
            Until("on the Docks", 6, () => Hands.Position.x >= Docks.West + 2 ? null : $"at x {Hands.Position.x:0.0}");
            Do("stop", () => { Press(Key.D, false); return null; });
            Until("the HUD names the Docks", 1, () => Hud.RegionLine == Docks.Name ? null : $"region '{Hud.RegionLine}'");
            Do("look", () =>
            {
                ScenarioCapture.Shot(Runner.GetViewport(), "docks-open");
                return null;
            });
        }

        private void PlanQuay()
        {
            Do("at a quay spot, the barge's price in the pack", () =>
            {
                Supply.CartLadder coal = Sandbox.Supply.TryGetLadder(ItemType.Coal, out Supply.CartLadder l) ? l : null;
                EndgameLoad.Grant(Sandbox, coal.AddPrice);
                Sandbox.TechTree.Poll(); // the Ledger sees the price's goods, so the cart is offered
                Hands.Teleport(new CoreVector3(Quay.x, Quay.y + 1, 0f));
                return null;
            });
            Wait(0.3);
            Do("the prompt offers a cart; E opens the panel", () =>
            {
                if (Hands.CurrentPick.Kind != InteractionKind.Supply || !Hands.CurrentPrompt.Contains("Add a cart at"))
                {
                    return $"pick {Hands.CurrentPick.Kind}, prompt '{Hands.CurrentPrompt}'";
                }
                Tap(Key.E);
                return null;
            });
            Do("click Coal cart", () =>
            {
                if (!Carts.IsOpen || Carts.Spot?.Cell != Quay)
                {
                    return $"panel open {Carts.IsOpen} on {Carts.Spot?.Cell}";
                }
                Button coal = Carts.Button(SupplyAction.Add, ItemType.Coal);
                if (coal == null)
                {
                    return "no Coal cart offered: " + string.Join(", ", Carts.Rows.Select(r => r.row.Action + " " + r.row.ItemType));
                }
                Click(coal);
                return null;
            });
            Do("a Coal barge on the quay", () =>
            {
                if (Sandbox.Supply.SpotAt(Quay).Cart?.ItemType != ItemType.Coal)
                {
                    return "no barge: " + Carts.Status;
                }
                Tap(Key.Escape);
                return null;
            });
            Wait(0.3);
            Do("look at the quay", () => { ScenarioCapture.Shot(Runner.GetViewport(), "docks-quay"); return null; });
        }

        private void PlanRows()
        {
            Do("the next rows' price in the pack; Tab", () =>
            {
                EndgameLoad.Grant(Sandbox, Sandbox.DocksExpansion.NextCost());
                Sandbox.TechTree.Poll();
                Tap(Key.Tab);
                return null;
            });
            Do("click Workshop", () => { Click(Management.TabButtons[ManagementTab.AssemblyLine]); return null; });
            Wait(0.1);
            Do("click Extend on the Docks row", () =>
            {
                Button extend = DocksExtend();
                if (extend == null || extend.Disabled)
                {
                    return "no live Extend on the Docks row";
                }
                Click(extend);
                return null;
            });
            Until("two rows north, paved", 2, () =>
                Sandbox.Bounds.DocksNorth == Docks.StartNorth + 2 && Floor.DocksPainted == Docks.StartNorth + 2
                    ? null : $"north {Sandbox.Bounds.DocksNorth}, painted {Floor.DocksPainted}: {Sandbox.AssemblyLineBoard.Status}");
            Do("Escape", () => { Tap(Key.Escape); return null; });
        }

        // --- The Freight Link between the regions (region-design §7) -------------------------------

        private static readonly CoreVector2Int MastCell = new CoreVector2Int(6, 4);
        private static readonly CoreVector2Int FlightCell = new CoreVector2Int(Docks.West + 6, -8);
        // A golem comes off the station facing north, so its crate is the tile to its south.
        private static readonly CoreVector2Int FlightCrateCell = new CoreVector2Int(FlightCell.x, FlightCell.y - 1);
        private const int Flown = 10;

        private GolemEntity Zeppelin =>
            Sandbox.Golems.SingleOrDefault(g => !g.IsRemoved && g.Program.chassis?.name == SandboxWorld.ZeppelinChassis);

        private PlaceableBuilding At(CoreVector2Int cell) =>
            Sandbox.Build.Buildings.FirstOrDefault(b => !b.IsRemoved && b.Cell == cell);

        private int Landed => At(MastCell)?.GetPart<ICrate>()?.Buffer?.GetQuantity(ItemType.Coke) ?? 0;

        /// <summary>Places a building, its price granted first; null when it stands, else why not.</summary>
        private string Place(string key, CoreVector2Int cell)
        {
            PlaceableBuilding prefab = Sandbox.Placeables.First(p => p.Key == key).Prefab;
            EndgameLoad.Grant(Sandbox, prefab.Cost);
            Sandbox.Build.SetActivePrefab(prefab);
            Sandbox.Build.PlaceOrRemove(cell);
            string status = Sandbox.Build.LastStatusMessage;
            Sandbox.Build.CancelPlacement();
            return At(cell)?.PrefabKey == key ? null : $"{key} at {cell}: {status}";
        }

        private void PlanFlight()
        {
            Do("a mast in the workshop; a crate of Coke and a fuelled boiler on the Docks", () =>
            {
                string refused = Place("FreightMastPrefab", MastCell) ?? Place("DepotPrefab", FlightCrateCell)
                    ?? Place("BoilerPrefab", new CoreVector2Int(FlightCell.x + 1, FlightCell.y));
                if (refused != null)
                {
                    return refused;
                }
                At(FlightCrateCell).GetPart<ICrate>().Buffer.Deposit(ItemType.Coke, Flown);
                At(new CoreVector2Int(FlightCell.x + 1, FlightCell.y)).GetPart<PlaceableBoiler>().Boiler.SetCoke(50);
                return null;
            });
            Do("a Zeppelin built and programmed at the station; stand at it", () =>
            {
                EndgameLoad.Grant(Sandbox, Sandbox.Definitions.Chassis[SandboxWorld.ZeppelinChassis].cost);
                if (!Sandbox.StarterStation.TryConstructGolem(Sandbox.Definitions.Chassis[SandboxWorld.ZeppelinChassis], out GolemEntity golem))
                {
                    return "no Zeppelin: " + Sandbox.StarterStation.LastRefusalReason;
                }
                var cards = new[] { "HaulScrap", "FreightLaunch" }.Select(c => Sandbox.Definitions.Appendages[c]).ToList();
                if (!GolemProgramWriter.TryWrite(golem.Program, null, Sandbox.Definitions.LogicCores["AlwaysOnCore"],
                    cards, new[] { ItemType.Coke, "" }, new[] { Flown / 2, 1 }, out string refusal))
                {
                    return refusal;
                }
                Hands.Teleport(new CoreVector3(golem.Cell.x, golem.Cell.y, 0f));
                return null;
            });
            Wait(0.3);
            Do("G picks it up", () => { Tap(Key.G); return null; });
            Until("in hand", 1, () => Zeppelin.IsHeld ? null : $"not carried: pick {Hands.CurrentPick.Kind}, '{Hands.LastStatusMessage}'");
            Do("to the Docks", () => { Hands.Teleport(new CoreVector3(FlightCell.x, FlightCell.y, 0f)); return null; });
            Wait(0.3);
            Do("G puts it down", () => { Tap(Key.G); return null; });
            Until("on its tile, its mast the workshop's", 1, () =>
                !Zeppelin.IsHeld && Zeppelin.Cell == FlightCell && Zeppelin.BoundMastCell == MastCell
                    ? null : $"held {Zeppelin.IsHeld}, at {Zeppelin.Cell}, bound to {Zeppelin.BoundMastCell}");
            Until("every Coke lands in the workshop", 60, () => Landed == Flown ? null : Where());
            Do("none lost, none made", () =>
            {
                int left = At(FlightCrateCell).GetPart<ICrate>().Buffer.GetQuantity(ItemType.Coke);
                int held = Zeppelin.Inventory.GetInput(ItemType.Coke) + Zeppelin.Inventory.GetOutput(ItemType.Coke);
                ScenarioCapture.Shot(Runner.GetViewport(), "docks-zeppelin");
                return left == 0 && held == 0 ? null : Where();
            });
        }

        private string Where() =>
            $"{Landed} Coke landed of {Flown}, {At(FlightCrateCell)?.GetPart<ICrate>()?.Buffer?.GetQuantity(ItemType.Coke)} in the Docks' crate; "
            + $"the Zeppelin {(Zeppelin == null ? "is gone" : Zeppelin.StallReason + " " + Zeppelin.Cell + " to " + Zeppelin.BoundMastCell)}";

        private void PlanSaveLoad()
        {
            Do("Tab", () => { Tap(Key.Tab); return null; });
            Do("click Save / Load", () => { Click(Management.TabButtons[ManagementTab.SaveLoad]); return null; });
            Do("click Save on Slot 1", () => { Click(Management.Slots.Button("slot-1", SlotAction.Save)); return null; });
            Do("saved; the barge removed and the rows taken back", () =>
            {
                if (Management.SlotBoard.Row("slot-1")?.Empty != false)
                {
                    return "Slot 1 is empty";
                }
                Sandbox.Supply.Remove(Sandbox.Supply.SpotAt(Quay));
                Sandbox.Bounds.RestoreDocks(0);
                return null;
            });
            Do("click Load on Slot 1", () => { Click(Management.Slots.Button("slot-1", SlotAction.Load)); return null; });
            Do("click Load now", () => { Click(Management.Slots.Button("slot-1", SlotAction.Load)); return null; });
            Until("loaded: the rows and the barge as saved", 3, () =>
            {
                if (Sandbox.Bounds.DocksNorth != Docks.StartNorth + 2 || Sandbox.Supply.SpotAt(Quay).Cart?.ItemType != ItemType.Coal)
                {
                    return $"north {Sandbox.Bounds.DocksNorth}, quay {Sandbox.Supply.SpotAt(Quay).Cart?.ItemType}";
                }
                return Floor.DocksPainted == Docks.StartNorth + 2 ? null : "painted " + Floor.DocksPainted;
            });
            Do("Escape; more Coke in the Zeppelin's crate", () =>
            {
                Tap(Key.Escape);
                if (Zeppelin?.Cell != FlightCell || Landed != Flown)
                {
                    return "after the load: " + Where();
                }
                At(FlightCrateCell).GetPart<ICrate>().Buffer.Deposit(ItemType.Coke, Flown / 2);
                Sandbox.Clock.Play();
                return null;
            });
            Until("the loaded Zeppelin flies it to the same mast", 40, () => Landed == Flown + Flown / 2 ? null : Where());
            Do("done", () =>
            {
                Log("the street ended at the roped gate; the first Zeppelin opened and paved the Docks; walked down the lane onto them, added a Coal barge on the quay with E and a click, bought two rows with the Docks row's Extend, flew 10 Coke to a mast in the workshop by a Zeppelin carried over with G, saved and loaded it all back and flew 5 more");
                return null;
            });
        }
    }
}
