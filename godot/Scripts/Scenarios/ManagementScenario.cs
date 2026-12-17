using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.AssemblyLine;
using GolemFactory.Economy;
using GolemFactory.Events;
using GolemFactory.Progression;
using GolemFactory.PunchCards;
using GolemFactory.Simulation;
using GolemFactory.Steam;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// G8's exit check: every screen opens and works, and only one is ever up. Real keys and
    /// clicks throughout.
    ///
    /// <list type="number">
    ///   <item>The HUD: the alerts strip says all golems are running, and every sentence it can
    ///   write for a stopped golem would show whole; the clock's plate holds all its buttons; PAUSE
    ///   stops the clock and PLAY restarts it.</item>
    ///   <item>Tab opens Management; the world HUD and the build menu hide while it is up
    ///   (HudScreenExclusivityTests' build-menu case).</item>
    ///   <item>Inventory: a header and one row per good, each with an icon slot.</item>
    ///   <item>Every tab button shows only its own content and lights only itself.</item>
    ///   <item>Workshop (the Assembly Line tab until 2026-11-21): no card rows, one line saying how
    ///   many cards wait in the Ledger; the Pack row's Upgrade makes the pack 150, which the Pack
    ///   screen's cap line shows; Extend twice (the second at 120 Scrap) buys four rows, planked
    ///   and walled.</item>
    ///   <item>Patents: a patented program is listed; Load opens the Workbench with it in the
    ///   draft and closes Management.</item>
    ///   <item>Ledger: one clickable plaque per node; clicking R4 opens its recipe; redrawing the
    ///   chart keeps the selection and the pane (the two TechTreeRecipeReadoutTests that were
    ///   about the drawn chart); R4's plaque wears its CLAIM tag once on offer and the header counts
    ///   the cards to claim; the pane's Claim, clicked, claims R4's card into the vault.</item>
    ///   <item>Escape closes; Tab while the Workbench is up does not stack Management on it.</item>
    /// </list>
    /// </summary>
    public sealed class ManagementScenario : IScenario
    {
        private const int FramesBetweenSteps = 4;

        private readonly Queue<(string name, Func<string> step)> _steps = new Queue<(string, Func<string>)>();
        private readonly List<string> _log = new List<string>();
        private SceneTree _tree;
        private SandboxWorld _world;
        private ManagementScreen _screen;
        private HudOverlay _hud;
        private BuildMenuNode _menu;
        private WorkbenchScreen _workbench;
        private PackScreen _pack;
        private int _wait;
        private Key? _heldTap;

        public void Begin(ScenarioRunner runner)
        {
            _tree = runner.GetTree();
            _world = runner.World.Sandbox;
            _screen = _tree.Root.FindChild("Management", true, false) as ManagementScreen;
            _hud = _tree.Root.FindChild("Hud", true, false) as HudOverlay;
            _menu = _tree.Root.FindChild("BuildMenu", true, false) as BuildMenuNode;
            _workbench = _tree.Root.FindChild("Workbench", true, false) as WorkbenchScreen;
            _pack = _tree.Root.FindChild("PackScreen", true, false) as PackScreen;
            if (_screen == null || _hud == null || _menu == null || _workbench == null || _pack == null)
            {
                Do("scene", () => "Sandbox.tscn is missing Management, the HUD, the build menu, the Workbench or the Pack screen");
                return;
            }

            PlanHud();
            PlanOpenAndInventory();
            PlanTabs();
            PlanAssemblyLine();
            PlanPatents();
            PlanLedger();
            PlanCloseAndExclusivity();
        }

        public ScenarioResult? Step(double delta)
        {
            if (_wait-- > 0)
            {
                return null;
            }
            if (_heldTap is Key held)
            {
                Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = held, Keycode = held, Pressed = false });
                _heldTap = null;
            }
            if (_steps.Count == 0)
            {
                return new ScenarioResult(true, string.Join("; ", _log));
            }
            (string name, Func<string> step) = _steps.Dequeue();
            string failure = step();
            if (failure != null)
            {
                return new ScenarioResult(false, $"{name}: {failure}");
            }
            _wait = FramesBetweenSteps;
            return null;
        }

        private void PlanHud()
        {
            Do("let the alerts strip reconcile", () => null);
            Do("the strip says all golems are running", () =>
                _hud.AlertsText.Contains("running") ? null : $"strip reads '{_hud.AlertsText}'");
            Do("every sentence the strip can write shows whole", () =>
            {
                string cut = LongestAlerts().FirstOrDefault(s => !_hud.Alerts.Fits(s));
                return cut == null ? null : $"cut off on the strip: '{cut}'";
            });
            Do("the clock bar holds all its buttons", () =>
            {
                Rect2 bar = _hud.ControlBar.GetGlobalRect();
                return Enumerable.Range(0, ClockReadout.SpeedPresets.Length).Select(_hud.SpeedButton)
                    .Append(_hud.PlayPauseButton).All(b => bar.Encloses(b.GetGlobalRect()))
                    ? null : $"a button hangs off the clock bar, {bar}";
            });
            Do("capture the HUD", () => { ScenarioCapture.Shot(_tree.Root, "screen-hud"); return null; });
            Do("click PAUSE", () => { Click(_hud.PlayPauseButton); return null; });
            Do("the clock is paused", () => _world.Clock.State == ClockState.Paused ? null : "PAUSE did not pause the clock");
            Do("click PLAY", () => { Click(_hud.PlayPauseButton); return null; });
            Do("the clock runs", () =>
            {
                if (_world.Clock.State != ClockState.Running)
                {
                    return "PLAY did not restart the clock";
                }
                _log.Add($"HUD: strip '{_hud.AlertsText}', PAUSE/PLAY drive the clock, time '{_hud.Clock.TimeText}'");
                return null;
            });
        }

        /// <summary>
        /// The strip's longest sentence for every reason a golem can stop: the longest golem name,
        /// tile names and good, and a full factory's "more" behind it.
        /// </summary>
        private static IEnumerable<string> LongestAlerts()
        {
            string good = typeof(ItemType).GetFields().Where(f => f.IsLiteral)
                .Select(f => ItemTiers.DisplayName((string)f.GetRawConstantValue())).OrderByDescending(n => n.Length).First();
            foreach (StallReason reason in Enum.GetValues<StallReason>())
            {
                foreach (SteamShortage steam in Enum.GetValues<SteamShortage>())
                {
                    string resource = reason switch
                    {
                        StallReason.NodeEmpty or StallReason.NodeCrowded => "Copper Ore cart",
                        StallReason.BeltFull or StallReason.BeltEmpty => "Belt(-38,-30)#112",
                        StallReason.BufferEmpty => "Scrap Recycler (-38,-30)",
                        StallReason.NoSourceAtTile or StallReason.NoTargetAtTile or StallReason.NoSteam => "(-38,-30)",
                        _ => good,
                    };
                    yield return StallDiagnostics.ComposeStripText(112,
                        new StallSnapshot("Overclocker #112", reason, resource, 10, steam));
                }
            }
        }

        private void PlanOpenAndInventory()
        {
            Do("stock the stockpile", () =>
            {
                _world.Buffers.Deposit(_world.StockpileBufferId, ItemType.Scrap, 500);
                _world.Buffers.Deposit(_world.StockpileBufferId, ItemType.IronPlate, 200);
                _world.Buffers.Deposit(_world.StockpileBufferId, ItemType.Coal, 5);
                // Some Scrap in the Post, so the Assembly Line's header names it beside the pack.
                _world.Buffers.Deposit(SandboxWorld.PostBufferId, ItemType.Scrap, 40);
                return null;
            });
            Do("press Tab", () => { Tap(Key.Tab); return null; });
            Do("Management is up, the HUD and build menu are not", () =>
            {
                if (!_screen.IsOpen)
                {
                    return "Tab did not open Management";
                }
                if (_hud.Showing || _menu.IsBodyVisible)
                {
                    return $"HUD showing={_hud.Showing}, build menu showing={_menu.IsBodyVisible} under a full screen";
                }
                return null;
            });
            Do("Inventory lists the stockpile, every good with an icon slot", () =>
            {
                // Rows are found by their quantity column (Godot renames duplicate sibling names, so
                // "Item" is only the first one's name), and must each also carry the icon slot.
                List<Control> items = _screen.InventoryList.GetChildren().OfType<Control>()
                    .Where(c => c.FindChild("Quantity", true, false) != null).ToList();
                if (items.Count < 3)
                {
                    return $"{items.Count} item rows";
                }
                if (items.Any(r => r.FindChild("Icon", true, false) == null))
                {
                    return "an item row without its icon slot";
                }
                string id = Texts(_screen.InventoryList).FirstOrDefault(IsInternalId);
                if (id != null)
                {
                    return $"the Inventory shows an internal id: '{id}'";
                }
                _log.Add($"Inventory: {items.Count} item rows with icons, titled for the player");
                return null;
            });
            // The rows update in place as goods move (docs/steam-deck-design.md D8): rebuilding
            // every row on each change cost about a millisecond a row while the tab was open.
            Control plateRow = null;
            Do("20 more Coal while the tab is open", () =>
            {
                plateRow = _screen.InventoryList.GetChildren().OfType<Control>()
                    .FirstOrDefault(c => (c.FindChild("Name", true, false) as Label)?.Text == "Coal");
                if (plateRow == null)
                {
                    return "no Coal row";
                }
                _world.Buffers.Deposit(_world.StockpileBufferId, ItemType.Coal, 20);
                return null;
            });
            Do("the same row reads the new count: updated in place, not rebuilt", () =>
            {
                Control now = _screen.InventoryList.GetChildren().OfType<Control>()
                    .FirstOrDefault(c => !c.IsQueuedForDeletion() && (c.FindChild("Name", true, false) as Label)?.Text == "Coal");
                if (now == null)
                {
                    return "no Coal row";
                }
                if (now != plateRow)
                {
                    return "the Coal row was rebuilt for a count";
                }
                string text = (now.FindChild("Quantity", true, false) as Label)?.Text ?? "";
                return text.StartsWith("25") ? null : $"the row reads '{text}'";
            });
        }

        private static IEnumerable<string> Texts(Node root) =>
            root.FindChildren("*", "Label", true, false).OfType<Label>().Select(l => l.Text);

        private static bool IsInternalId(string text) =>
            text.Contains("FactoryStockpile") || text.Contains("PneumaticPost") || text.Contains("IronPlate");

        private void PlanTabs()
        {
            foreach (ManagementTab tab in (ManagementTab[])Enum.GetValues(typeof(ManagementTab)))
            {
                ManagementTab captured = tab;
                Do($"click the {tab} tab", () => { Click(_screen.TabButtons[captured]); return null; });
                Do($"only {tab} shows and only it is lit", () =>
                {
                    var shown = _screen.TabContent.Where(e => e.Value.Visible).Select(e => e.Key).ToList();
                    if (shown.Count != 1 || shown[0] != captured)
                    {
                        return $"showing {string.Join(",", shown)}";
                    }
                    Color lit = _screen.TabButtons[captured].SelfModulate;
                    int sameAsLit = _screen.TabButtons.Values.Count(b => b.SelfModulate == lit);
                    return sameAsLit == 1 ? null : $"{sameAsLit} tab buttons wear the lit plate";
                });
                Do($"capture the {tab} tab", () => { ScenarioCapture.Shot(_tree.Root, $"screen-management-{captured}"); return null; });
            }
            Do("tabs", () => { _log.Add("each tab shows only itself, lit alone"); return null; });
        }

        private void PlanAssemblyLine()
        {
            Do("open the Workshop tab", () => { Click(_screen.TabButtons[ManagementTab.AssemblyLine]); return null; });
            // The header used to read "Wallet: 500 Scrap (FactoryStockpile)", blind to the Post.
            Do("the header names the pack and the Post, never a buffer id", () =>
            {
                string expected = _world.AssemblyLineBoard.WalletLine();
                List<string> texts = Texts(_screen.AssemblyLine.RowList).ToList();
                if (!texts.Contains(expected) || !expected.StartsWith("Pack: ") || !expected.EndsWith("  ·  Post: 40 Scrap"))
                {
                    return $"header '{expected}', labels [{string.Join(" | ", texts.Take(3))}]";
                }
                string id = texts.FirstOrDefault(IsInternalId);
                return id == null ? null : $"the Workshop tab shows an internal id: '{id}'";
            });
            // The line offers cards the player can actually use: never the opening hand, which the
            // player already owns.
            Do("the line offers nothing the player already owns", () =>
            {
                var owned = new HashSet<DraftableCardDefinition>(_world.AssemblyLine.GetClaimedCards("LocalPlayer"));
                var offered = _world.AssemblyLine.Offers.ToList();
                return offered.Count == 0 || offered.Any(owned.Contains)
                    ? $"line offers [{string.Join(", ", offered.Select(c => c?.name ?? "empty"))}]"
                    : null;
            });
            // 2026-11-21: cards are claimed in the Ledger. The tab has no Claim, and says how many wait.
            Do("no Claim on the tab, and a line counting the Ledger's cards", () =>
            {
                List<string> texts = Texts(_screen.AssemblyLine.RowList).ToList();
                bool claim = _screen.AssemblyLine.RowList.GetChildren().OfType<Control>()
                    .Any(r => r.FindChild("Claim", true, false) != null);
                string cards = AssemblyLineBoard.ReadyToClaim(_world.AssemblyLine.Offers.Count);
                if (claim || !texts.Contains(cards))
                {
                    return $"Claim button {claim}; looked for '{cards}' in [{string.Join(" | ", texts)}]";
                }
                return null;
            });

            // docs/pack-upgrades-design.md §5: the Pack row's Upgrade, then two extensions -- the
            // second asks 120 Scrap, more than a 100 pack holds.
            Do("stock the upgrade's goods", () =>
            {
                _world.Buffers.Deposit(_world.StockpileBufferId, ItemType.IronPlate, 200);
                _world.Buffers.Deposit(_world.StockpileBufferId, ItemType.Gear, 60);
                _world.TechTree.Poll(); // the Ledger sees the Gear now, not at its next second
                return null;
            });
            Do("click Upgrade on the Pack row", () =>
            {
                Button upgrade = _screen.AssemblyLine.RowList.FindChild("PackRow", true, false)?.FindChild("Upgrade", true, false) as Button;
                if (upgrade == null || upgrade.Disabled)
                {
                    return "no live Upgrade on the Pack row";
                }
                Click(upgrade);
                return null;
            });
            Do("the pack is upgraded; open the Pack screen", () =>
            {
                if (_world.PackUpgrade.Tier != 1)
                {
                    return $"tier {_world.PackUpgrade.Tier} ({_world.AssemblyLineBoard.Status})";
                }
                _pack.Open();
                return null;
            });
            Do("its cap line reads 150", () =>
            {
                if (!_pack.IsOpen || _pack.CapText != "Carries 150 of each good")
                {
                    return $"Pack screen open={_pack.IsOpen}, cap line '{_pack.CapText}'";
                }
                _pack.Close();
                return null;
            });
            Do("press Tab", () => { Tap(Key.Tab); return null; });
            Do("back to the Workshop tab", () => { Click(_screen.TabButtons[ManagementTab.AssemblyLine]); return null; });

            int northBefore = 0;
            for (int purchase = 1; purchase <= 2; purchase++)
            {
                int n = purchase;
                Do($"fill the pack past 100 Scrap ({n})", () =>
                {
                    _world.Buffers.Deposit(_world.StockpileBufferId, ItemType.Scrap, 500);
                    _world.Buffers.Deposit(_world.StockpileBufferId, ItemType.IronPlate, 500);
                    int scrap = _world.Buffers.GetQuantity(_world.StockpileBufferId, ItemType.Scrap);
                    if (scrap < 120)
                    {
                        return $"the pack holds {scrap} Scrap";
                    }
                    if (n == 1)
                    {
                        northBefore = _world.Bounds.NorthExtent;
                    }
                    return null;
                });
                Do($"click Extend ({n})", () =>
                {
                    Button extend = _screen.AssemblyLine.RowList.FindChild("FloorRow", true, false)?.FindChild("Extend", true, false) as Button;
                    if (extend == null || extend.Disabled)
                    {
                        return $"no live Extend button ({_world.FloorExpansion.NextCost().Count} goods, {_world.AssemblyLineBoard.Status})";
                    }
                    Click(extend);
                    return null;
                });
            }
            Do("four rows of workshop were bought, planked and walled", () =>
            {
                int north = _world.Bounds.NorthExtent;
                if (north != northBefore + 4)
                {
                    return $"north wall {northBefore} -> {north} ({_world.AssemblyLineBoard.Status})";
                }
                var floor = _tree.Root.FindChild("Floor", true, false) as TileMapLayer;
                if (floor == null || floor.GetCellSourceId(new Vector2I(0, -north)) < 0)
                {
                    return "the new rows were not planked";
                }
                var wall = _tree.Root.FindChild("WallNorth_0", true, false) as Node2D;
                float expectedY = -(north + 0.5f) * GridConversions.CellPixels;
                if (wall == null || Mathf.Abs(wall.Position.Y - expectedY) > 1f)
                {
                    return $"the north wall stands at y={wall?.Position.Y}, expected {expectedY}";
                }
                _log.Add($"Workshop: no card rows, the Ledger's count shown; the Pack row's Upgrade made the pack 150; Extend twice {northBefore}->{north} (the second at 120 Scrap), planked and walled");
                return null;
            });
        }

        private void PlanPatents()
        {
            AppendageActionDefinition push = _world.Definitions.Appendages["PushOutput"];
            Do("patent a program", () =>
            {
                _world.Workbench.LoadBlueprintIntoDraft(new Blueprints.Blueprint("BP-x", "LocalPlayer", null, null, new List<AppendageActionDefinition> { push }));
                _world.Workbench.Patent();
                return null;
            });
            Do("open the Patents tab", () => { Click(_screen.TabButtons[ManagementTab.Patents]); return null; });
            Do("it is listed", () =>
                _screen.PatentList.GetChildren().OfType<Control>().Count(c => c.FindChild("Load", true, false) != null) == 1 ? null : "no blueprint row");
            Do("click Load", () =>
            {
                Button load = _screen.PatentList.FindChild("Load", true, false) as Button;
                if (load == null)
                {
                    return "no Load button";
                }
                Click(load);
                return null;
            });
            Do("the Workbench opens with it in the draft, Management closed", () =>
            {
                if (!_workbench.IsOpen || _screen.IsOpen)
                {
                    return $"workbench open={_workbench.IsOpen}, management open={_screen.IsOpen}";
                }
                if (_world.Workbench.DraftAppendageAt(0) != push)
                {
                    return "the loaded blueprint is not in the draft";
                }
                _workbench.Close();
                _log.Add("Patents: listed, Load opened the Workbench with the program");
                return null;
            });
        }

        private void PlanLedger()
        {
            Do("press Tab", () => { Tap(Key.Tab); return null; });
            Do("open the Ledger", () => { Click(_screen.TabButtons[ManagementTab.TechTree]); return null; });
            Do("one clickable plaque per node", () =>
            {
                int plaques = _screen.Ledger.Plaques.Count(p => p.MouseFilter != Control.MouseFilterEnum.Ignore && !p.Disabled);
                return plaques == TechTreeCatalog.Nodes.Count ? null : $"{plaques} clickable plaques for {TechTreeCatalog.Nodes.Count} nodes";
            });
            Do("bring R4's plaque into view", () =>
            {
                Button r4 = _screen.Ledger.PlaqueFor("r4.ironsmelting");
                var scroll = (ScrollContainer)_screen.Ledger.Chart.GetParent();
                scroll.EnsureControlVisible(r4);
                return null;
            });
            Do("click R4", () => { Click(_screen.Ledger.PlaqueFor("r4.ironsmelting")); return null; });
            Do("its recipe opens", () =>
                _screen.Ledger.PaneBody.Contains("2 Scrap + 1 Coke") ? null : $"pane reads '{_screen.Ledger.PaneBody}'");
            Do("redraw the chart", () => { _screen.Ledger.RebuildChart(); return null; });
            Do("the selection and the pane survive", () =>
            {
                if (_screen.Ledger.Readout.SelectedNodeId != "r4.ironsmelting" || !_screen.Ledger.PaneBody.Contains("2 Scrap + 1 Coke"))
                {
                    return "the rebuild lost the selection or the pane";
                }
                return null;
            });
            // 2026-11-19: a plaque is an unlock button. R4's card offered (its goods seen) and paid for.
            Do("R4's card on offer, its price in the pack", () =>
            {
                _world.TechTree.Ledger.RecordItem(ItemType.Scrap);
                _world.TechTree.Ledger.RecordItem(ItemType.Coke);
                GolemFactory.AssemblyLine.DraftableCardDefinition card = _screen.Ledger.Readout.SelectedCard;
                if (card == null || card.appendage?.name != "AssembleIronSmelting")
                {
                    return "R4's plaque names no card: " + (card?.name ?? "none");
                }
                if (_world.AssemblyLine.IsClaimed(card))
                {
                    return "R4 was already claimed";
                }
                foreach (var cost in GolemFactory.AssemblyLine.AssemblyLineState.PriceOf(card))
                {
                    _world.Buffers.Deposit(_world.StockpileBufferId, cost.itemType, cost.quantity);
                }
                return null;
            });
            Do("a frame for the pane to redraw", () => null);
            Do("R4's plaque wears its CLAIM tag, and the header counts the cards", () =>
            {
                if (!_screen.Ledger.TagShown("r4.ironsmelting"))
                {
                    return "R4's card is on offer but its plaque has no CLAIM tag";
                }
                return _screen.Ledger.HeaderText.Contains(_world.AssemblyLine.Offers.Count + " to claim")
                    ? null : $"header '{_screen.Ledger.HeaderText}'";
            });
            Do("the pane offers it, with a live Claim", () =>
            {
                if (!_screen.Ledger.PaneUnlock.StartsWith("Claim for ") || !_screen.Ledger.PaneClaim.IsVisibleInTree() || _screen.Ledger.PaneClaim.Disabled)
                {
                    return $"pane unlock '{_screen.Ledger.PaneUnlock}', Claim visible {_screen.Ledger.PaneClaim.IsVisibleInTree()} disabled {_screen.Ledger.PaneClaim.Disabled}";
                }
                ScenarioCapture.Shot(_tree.Root.GetViewport(), "ledger-claim");
                Click(_screen.Ledger.PaneClaim);
                return null;
            });
            Do("claimed from the plaque: the vault has it, the pane says so", () =>
            {
                if (!_world.Workbench.VaultAppendages.Any(a => a.name == "AssembleIronSmelting"))
                {
                    return "the Workbench's vault doesn't offer Iron Smelting: " + _world.AssemblyLineBoard.Status;
                }
                if (_screen.Ledger.PaneUnlock != "Claimed" || _screen.Ledger.PaneClaim.IsVisibleInTree()
                    || _screen.Ledger.TagShown("r4.ironsmelting"))
                {
                    return $"pane unlock '{_screen.Ledger.PaneUnlock}', Claim visible {_screen.Ledger.PaneClaim.IsVisibleInTree()}";
                }
                _log.Add($"Ledger: {TechTreeCatalog.Nodes.Count} clickable plaques; R4's recipe opened and survived a rebuild, and its plaque claimed its card; '{_screen.Ledger.HeaderText.Split("·")[0].Trim()}'");
                return null;
            });
        }

        private void PlanCloseAndExclusivity()
        {
            Do("press Escape", () => { Tap(Key.Escape); return null; });
            Do("Management closed, the HUD is back", () =>
                !_screen.IsOpen && _hud.Showing && _menu.IsBodyVisible ? null : $"open={_screen.IsOpen} hud={_hud.Showing} menu={_menu.IsBodyVisible}");
            Do("open the Workbench, then press Tab", () => { _workbench.Open(); return null; });
            Do("press Tab", () => { Tap(Key.Tab); return null; });
            Do("Tab does not stack Management on the Workbench", () =>
            {
                if (_world.Screens.OpenCount != 1)
                {
                    return $"{_world.Screens.OpenCount} screens up";
                }
                _workbench.Close();
                _log.Add("Escape closed it and the HUD came back; one screen at a time");
                return null;
            });
        }

        // --- Input --------------------------------------------------------------------------

        private void Do(string name, Func<string> step) => _steps.Enqueue((name, step));

        private void Click(Control control)
        {
            Vector2 at = control.GetGlobalRect().GetCenter();
            _tree.Root.WarpMouse(at); // canvas pixels, where an event takes window pixels
            Vector2 window = at * _tree.Root.ContentScaleFactor;
            Input.ParseInputEvent(new InputEventMouseMotion { Position = window, GlobalPosition = window });
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = window, GlobalPosition = window });
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = window, GlobalPosition = window });
        }

        private void Tap(Key key)
        {
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = true });
            _heldTap = key;
        }
    }
}
