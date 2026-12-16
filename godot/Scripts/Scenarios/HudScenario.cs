using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.Civic;
using GolemFactory.ClockTower;
using GolemFactory.Contracts;
using GolemFactory.Events;
using GolemFactory.PunchCards;
using GolemFactory.Simulation;
using GolemFactory.Steam;
using GolemFactory.UI;
using GolemFactory.World;
using CoreVector3 = GolemFactory.Compat.Vector3;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// The HUD as one picture (docs/hud-design.md §0, §6): in each state the game can put it in, no
    /// piece is over another on any layer, every text shows whole, and text is in the HUD's fonts at
    /// their sizes (<see cref="HudCheck"/>). With the real mouse and keys:
    /// <list type="number">
    ///   <item>The plates' and buttons' art is the colours HudColoursTests measures the inks on.</item>
    ///   <item>A new game. A clock button lifts when pointed at and lights when picked; PAUSE stops
    ///   the clock; every tile's card shows whole, clear of the bar; a click between two tiles isn't
    ///   one on the floor.</item>
    ///   <item>The guide's red note, over something in the way.</item>
    ///   <item>The fullest column: the longest contract's and golem order's lines, a starved stage,
    ///   and every step of the guide under them. Then each stage of the tower and the civic works,
    ///   starved; and the last stage's banner.</item>
    ///   <item>The same HUD at each UI scale, in a window smaller than the layout, and on a 16:10 and
    ///   a very wide screen.</item>
    ///   <item>The guide's Workbench steps, in the chassis rack, which is narrower.</item>
    /// </list>
    /// The longest lines are found by measuring everything the data can say, so a longer name added
    /// later is checked without a change here.
    /// </summary>
    public sealed class HudScenario : StepScenario
    {
        private SandboxWorld Sandbox => WorldNode.Find(Runner).Sandbox;
        private HudOverlay Hud => Tree.Root.FindChild("Hud", true, false) as HudOverlay;
        private BuildMenuNode Menu => Tree.Root.FindChild("BuildMenu", true, false) as BuildMenuNode;
        private TutorialPanel Guide => Tree.Root.FindChild("Tutorial", true, false) as TutorialPanel;
        private ClockTowerSite Tower => Sandbox.ClockTower.Site;
        private List<ClockTowerStageDefinition> Stages => Sandbox.Definitions.ClockTowerStages.Values.OrderBy(s => s.stageNumber).ToList();

        // The HUD's readouts refresh every quarter of a second.
        private const double Refresh = 0.3;

        protected override void Plan()
        {
            GameSettingsStore.ResetForScenario(Tree.Root);
            Do("no saves", () => { ScenarioSaves.Clear(); return null; });
            Wait(0.5);
            PlanArt();
            PlanNewGame();
            PlanNote();
            PlanLongestReadings();
            PlanDocks();
            PlanFullestColumn();
            PlanScreens();
            PlanEveryStage();
            PlanBanner();
            PlanWorkbench();
        }

        protected override void Cleanup() => ScenarioSaves.Clear();

        private void Shot(string name) => ScenarioCapture.Shot(Runner.GetViewport(), name);

        private Label Line(string name) => Hud.FindChild(name, true, false) as Label;

        // --- The art ------------------------------------------------------------------------------

        private void PlanArt()
        {
            Do("the plates and buttons are the colours the contrast test uses", () =>
                Face("hud_panel_bolted", HudColours.Plate) ?? Face("hud_panel_slim", HudColours.Plate)
                ?? Face("hud_button", HudColours.ButtonFace) ?? Face("hud_button_active", HudColours.ButtonFace));
        }

        private static string Face(string sprite, Compat.Color expected)
        {
            Image image = GD.Load<Texture2D>($"res://art/UI/Hud/{sprite}.png").GetImage();
            Color face = image.GetPixel(image.GetWidth() / 2, image.GetHeight() / 2);
            return face.IsEqualApprox(Ugui.ToGodot(expected)) ? null : $"{sprite}'s face is #{face.ToHtml(false)}, not #{Ugui.ToGodot(expected).ToHtml(false)}";
        }

        // --- A new game -----------------------------------------------------------------------------

        private void PlanNewGame()
        {
            Button Speed(float times) => Hud.SpeedButton(ClockReadout.IndexOfSpeed(times));

            Do("a new game", () =>
            {
                Shot("hud-new-game");
                return HudCheck.Problem(Tree) ?? (Guide.Plate.IsVisibleInTree() ? null : "no guide to check");
            });
            Do("point at 2x", () => { PointAt(Speed(2f)); return null; });
            Do("it lifts, and 1x stays lit", () =>
                Drawn(Speed(2f), HudColours.ButtonHover) ?? Drawn(Speed(1f), HudColours.ButtonActive) ?? Drawn(Speed(4f), HudColours.Button));
            Do("click 2x", () => { Click(Speed(2f)); return null; });
            Do("the clock is at 2x, and 2x alone is lit", () =>
                Sandbox.Clock.Speed != 2f ? $"the clock is at {Sandbox.Clock.Speed}"
                : Drawn(Speed(2f), HudColours.ButtonActive) ?? Drawn(Speed(1f), HudColours.Button));
            Do("click PAUSE", () => { Click(Hud.PlayPauseButton); return null; });
            Do("the clock has stopped", () =>
                Sandbox.Clock.State == ClockState.Paused && Line("StateLabel").Text == "PAUSED" ? HudCheck.Problem(Tree) : $"the bar says '{Line("StateLabel").Text}'");
            Do("click PLAY", () => { Click(Hud.PlayPauseButton); return null; });
            Do("click 1x", () => { Click(Speed(1f)); return null; });
            Do("the clock runs at 1x", () =>
                Sandbox.Clock.State == ClockState.Running && Sandbox.Clock.Speed == 1f ? null : $"{Sandbox.Clock.State} at {Sandbox.Clock.Speed}");

            foreach (Button tile in Menu.Rows.Select(r => r.row).Append(Menu.DemolishRow))
            {
                string name = tile.GetNode<Label>("Label").Text;
                Do("point at " + name, () => { PointAt(tile); return null; });
                Do($"{name}'s card", () =>
                {
                    Rect2 card = Menu.HoverCard.GetGlobalRect();
                    if (!Menu.HoverCard.IsVisibleInTree() || !Menu.HoverCardName.StartsWith(name))
                    {
                        return $"no card, or another's: '{Menu.HoverCardName}'";
                    }
                    return card.Intersects(Menu.Panel.GetGlobalRect()) || !Tree.Root.GetVisibleRect().Encloses(card)
                        ? $"the card {card} is over the bar or off the screen"
                        : HudCheck.CutOff(Tree) ?? HudCheck.WrongType(Tree);
                });
            }
            Do("Scrap for a Depot, and 1", () =>
            {
                Sandbox.Buffers.Deposit(Sandbox.StockpileBufferId, Economy.ItemType.Scrap, 100);
                Tap(Key.Key1);
                return null;
            });
            Do("click the bar between two tiles", () =>
            {
                Rect2 left = Menu.Rows[3].row.GetGlobalRect();
                Rect2 right = Menu.Rows[4].row.GetGlobalRect();
                Click(new Vector2((left.End.X + right.Position.X) / 2f, left.GetCenter().Y));
                return null;
            });
            Do("the bar took it: nothing built, the Depot still in hand", () =>
                Sandbox.Build.Buildings.Count > 0 ? "a click on the bar built on the floor behind it"
                : Sandbox.Build.ActivePrefab == Menu.Rows[0].prefab ? null : "the Depot was put down");
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Do("the clock's buttons, the cards", () =>
            {
                Log($"a new game: a clock button lifts and lights, {Menu.Rows.Count + 1} cards whole, the bar keeps its clicks");
                ParkPointer();
                return null;
            });
        }

        private static string Drawn(Button button, Compat.Color tint) =>
            button.SelfModulate.IsEqualApprox(Ugui.ToGodot(tint)) ? null : $"{button.Name} is tinted {button.SelfModulate}, not {Ugui.ToGodot(tint)}";

        // --- The guide's note -----------------------------------------------------------------------

        private void PlanNote()
        {
            Do("the guide asks for a Boiler, and a belt is on its marked tile", () =>
            {
                Sandbox.Tutorial.Restore("boiler", 0, false);
                Sandbox.Buffers.Deposit(Sandbox.StockpileBufferId, Economy.ItemType.IronPlate, 10);
                Sandbox.Build.SetActivePrefab(Sandbox.Placeables.Single(p => p.Key == "BeltPrefab").Prefab);
                Sandbox.Build.PlaceOrRemove(Sandbox.Tutorial.BoilerSpot);
                Sandbox.Build.CancelPlacement();
                return Sandbox.Build.Buildings.Count == 1 ? null : "no belt placed";
            });
            Do("the guide says so on its red note, whole and clear of the bar", () =>
            {
                if (!Guide.NoticeVisible || !Guide.NoticeText.Contains("marked tile"))
                {
                    return $"no note: '{Guide.NoticeText}'";
                }
                Shot("hud-note");
                return HudCheck.Problem(Tree);
            });
        }

        // --- The longest each reading gets ------------------------------------------------------

        private void PlanLongestReadings()
        {
            Do("every reading fits its place at its longest", () =>
            {
                var cut = new List<string>();
                void Fits(string label, string text)
                {
                    float wide = HudCheck.Width(Line(label), text);
                    if (wide > Line(label).Size.X)
                    {
                        cut.Add($"'{text}' is {wide:0} px wide, in {Line(label).Size.X:0}");
                    }
                }
                Fits("TickLabel", "TICK " + ClockReadout.FormatTick(9_999_999)); // eleven days at 10 ticks a second
                foreach (float speed in ClockReadout.SpeedPresets)
                {
                    Fits("StateLabel", ClockReadout.Describe(ClockState.Running, Sandbox.Clock.TicksPerSecond, speed));
                }
                Fits("GaugeText", "Boiler fuel  " + SteamGaugeUtility.Format(new SteamGaugeReading(99999, 160, 9999, true, 999 * 60 + 59, false)));
                foreach (ClockTowerStageDefinition stage in Stages)
                {
                    Fits("Headline", ClockTowerReadout.FormatHeadline(AtItsLongest(stage.stageNumber, stage.stageName)));
                    Fits("BannerText", Player.TowerBanner.Text(stage.stageNumber, stage.stageName));
                }
                return cut.Count == 0 ? null : string.Join("; ", cut);
            });
        }

        // A stage's numbers at their widest: done, and three times as fast as asked.
        private static ClockTowerReading AtItsLongest(int number, string name) =>
            ClockTowerReading.Running(number, name, 100, 3000, null, null, 0, null);

        // --- The Docks' plate -----------------------------------------------------------------------

        private void PlanDocks()
        {
            Do("the player at the Docks' gate", () =>
            {
                Sandbox.Interactor.Teleport(new CoreVector3(Docks.GateCell.x - 1, Docks.GateCell.y, 0f));
                return null;
            });
            Wait(Refresh);
            Do("the plate says why they're shut, whole and clear of the rest", () =>
                Hud.RegionLine == Docks.ShutLine ? HudCheck.Problem(Tree) : $"the plate says '{Hud.RegionLine}'");
        }

        // --- The fullest column ---------------------------------------------------------------------

        private void PlanFullestColumn()
        {
            string contract = null;
            string order = null;
            Do("the longest lines a contract and an order can have, over a stage starved of three goods", () =>
            {
                contract = LongestContract();
                order = LongestOrder();
                Sandbox.TechTree.Ledger.RecordChassis("ZeppelinFreightLoader");
                List<ClockTowerStageDefinition> stages = Stages;
                Starve(Tower, stages.FindIndex(s => s.demands.Count == stages.Max(m => m.demands.Count)));
                return null;
            });
            Wait(Refresh);
            Do("both lines show whole, under the tower's panel", () =>
            {
                if (Hud.ContractLine != contract || Hud.OrderLine != order)
                {
                    return $"the HUD says '{Hud.ContractLine}' and '{Hud.OrderLine}', not '{contract}' and '{order}'";
                }
                return Line("Alert").Text.Length == 0 ? "the stage isn't starved" : HudCheck.Problem(Tree);
            });
            PlanSteps("under the fullest column", _ => true, () => HudCheck.Problem(Tree));
            Do("the longest lines", () =>
            {
                Log($"the fullest column holds '{contract}' on {Line("ContractText").GetLineCount()} lines and '{order}'");
                return null;
            });
        }

        private string LongestContract()
        {
            ContractBoard board = Sandbox.Contracts;
            Save.ContractsEntry longest = null;
            string said = "";
            float most = 0f;
            // Every authored contract, and a round of every good with every requester after them.
            foreach (ContractDefinition contract in board.Sequence.Concat(Enumerable.Range(0, 50).Select(board.Generator.Generate)))
            {
                foreach (ContractState state in new[] { ContractState.Posted, ContractState.Accepted })
                {
                    var entry = new Save.ContractsEntry { current = contract.name, state = (int)state };
                    foreach (RecipeIngredient ask in contract.asks)
                    {
                        entry.deliveredItems.Add(ask.itemType);
                        entry.deliveredCounts.Add(ask.quantity - 1);
                    }
                    board.Restore(entry);
                    string line = ContractText.HudLine(board);
                    float wide = HudCheck.Width(Line("ContractText"), line);
                    if (wide > most)
                    {
                        (longest, said, most) = (entry, line, wide);
                    }
                }
            }
            board.Restore(longest);
            return said;
        }

        private string LongestOrder()
        {
            GolemOrderBoard board = Sandbox.GolemOrders;
            Save.GolemOrdersEntry longest = null;
            string said = "";
            float most = 0f;
            foreach (string chassis in Sandbox.Definitions.Chassis.Keys)
            {
                var entry = new Save.GolemOrdersEntry { chassis = chassis, count = board.Setup.maxCount, delivered = board.Setup.maxCount - 1 };
                board.Restore(entry);
                string line = GolemOrderText.HudLine(board);
                float wide = HudCheck.Width(Line("OrderText"), line);
                if (wide > most)
                {
                    (longest, said, most) = (entry, line, wide);
                }
            }
            board.Restore(longest);
            return said;
        }

        // Part built, so its alarm is armed, and nothing arriving.
        private static void Starve(ClockTowerSite site, int stage) => site.RestoreProgress(stage, 1L, false);

        /// <summary>
        /// Each of the guide's steps that <paramref name="which"/> picks, for one drawn frame: the
        /// world moves the guide past a step already done, but only on the next. Its words, its
        /// goods and any note are checked where the plate is docked. Leaves the guide on the tallest.
        /// </summary>
        private void PlanSteps(string where, Func<Tutorial.TutorialStep, bool> which, Func<string> check)
        {
            int at = -1;
            float most = 0f;
            string tallest = null;
            string problem = null;
            List<Tutorial.TutorialStep> steps = Sandbox.Tutorial.Steps.Where(which).ToList();
            Until($"the guide's steps {where}", 10, () =>
            {
                if (at >= 0)
                {
                    if (Guide.ShownStepId != steps[at].Id)
                    {
                        problem ??= $"the plate shows '{Guide.ShownStepId}', not '{steps[at].Id}'";
                    }
                    problem ??= check() is string wrong ? $"on '{steps[at].Id}', {wrong}" : null;
                    if (Guide.Plate.Size.Y > most && Sandbox.Tutorial.CurrentStepId == steps[at].Id)
                    {
                        most = Guide.Plate.Size.Y;
                        tallest = steps[at].Id;
                    }
                }
                if (problem != null || ++at >= steps.Count)
                {
                    return null;
                }
                Sandbox.Tutorial.Restore(steps[at].Id, 0, false);
                return "at " + steps[at].Id;
            });
            Do("whole, and clear of everything, at all of them", () =>
            {
                Log($"{steps.Count} guide steps whole {where}, '{tallest}' the tallest at {most:0} px");
                return problem;
            });
            Do("the tallest", () => { Sandbox.Tutorial.Restore(tallest, 0, false); return null; });
        }

        // --- Screens ----------------------------------------------------------------------------------

        private void PlanScreens()
        {
            foreach ((string name, int width, int height, float setting) in new[]
            {
                ("1x", 1280, 720, 1f), ("1.25x", 1600, 900, 1.25f), ("1.5x", 1920, 1080, 1.5f), ("2x", 2560, 1440, 2f),
                ("small", 1024, 576, 1f), ("16-10", 1280, 800, 1f), ("wide", 3440, 1440, 2f),
            })
            {
                Do($"a {width} x {height} window, UI scale {setting}", () =>
                {
                    GameSettingsStore.Current.SetUiScale(setting);
                    Tree.Root.Size = new Vector2I(width, height);
                    GameSettingsStore.Apply(Tree.Root);
                    return null;
                });
                Wait(Refresh);
                Do($"the HUD is whole on it ({name})", () =>
                {
                    float scale = Tree.Root.ContentScaleFactor;
                    if (!Mathf.IsEqualApprox(scale, GameSettingsStore.EffectiveScale(Tree.Root)))
                    {
                        return $"drawn at {scale}";
                    }
                    // Drawn once and scaled with the sprites, a pixel font keeps its strokes; scaled
                    // down it loses some, so there it's smoothed.
                    FontFile font = HudStyle.TitleFont;
                    bool crisp = font.Antialiasing == TextServer.FontAntialiasing.None && font.Oversampling == 1f;
                    if (crisp != scale >= 1f)
                    {
                        return $"at {scale} the pixel font is {(crisp ? "unsmoothed" : "not drawn pixel for pixel")}";
                    }
                    Shot("hud-" + name);
                    return HudCheck.Problem(Tree);
                });
            }
            Do("the window as it was", () =>
            {
                Tree.Root.Size = new Vector2I(1280, 720);
                GameSettingsStore.ResetForScenario(Tree.Root);
                Log("the same at UI scales 1 to 2, in a small window, at 16:10 and very wide");
                return null;
            });
        }

        // --- The tower and the civic works -----------------------------------------------------------

        private void PlanEveryStage()
        {
            for (int i = 0; i < Tower.StageCount; i++)
            {
                int stage = i;
                Do($"stage {stage + 1} starved", () => { Starve(Tower, stage); return null; });
                Wait(Refresh);
                Do($"stage {stage + 1} shows whole", () => Starved($"Stage {stage + 1} "));
            }
            Do("the tower stands, and a work isn't open yet", () =>
            {
                Tower.RestoreProgress(Tower.StageCount, 0L, true);
                return null;
            });
            foreach (CivicWorkDefinition work in Sandbox.Civic.Works)
            {
                for (int i = 0; i < work.stages.Count; i++)
                {
                    int stage = i;
                    Do($"{work.workName}, stage {stage + 1}, starved", () =>
                    {
                        Sandbox.Civic.Restore(new Save.CivicEntry { work = work.name, stageIndex = stage, progressUnits = 1L });
                        string longest = CivicText.Headline(Sandbox.Civic, AtItsLongest(stage + 1, work.stages[stage].stageName));
                        float wide = HudCheck.Width(Line("Headline"), longest);
                        return wide <= Line("Headline").Size.X ? null : $"'{longest}' is {wide} px wide";
                    });
                    Wait(Refresh);
                    Do($"{work.workName}, stage {stage + 1}, shows whole", () => Starved($"{work.workName} {stage + 1}/"));
                }
            }
            Do("every civic work built", () =>
            {
                Sandbox.Civic.Restore(new Save.CivicEntry { worksBuilt = Sandbox.Civic.Works.Count });
                return null;
            });
            Wait(Refresh);
            Do("the tower's sentence, and where the game goes on, show whole", () =>
            {
                if (Hud.TowerHeadline != ClockTowerReadout.FormatHeadline(Tower.BuildReading()) || Hud.TowerDetail != ContractText.EndlessInvitation)
                {
                    return $"'{Hud.TowerHeadline}' / '{Hud.TowerDetail}'";
                }
                Log($"{Tower.StageCount} tower stages and {Sandbox.Civic.Works.Sum(w => w.stages.Count)} civic ones whole, starved, and the finished tower");
                Shot("hud-tower-stands");
                return HudCheck.Problem(Tree);
            });
        }

        private string Starved(string headline) =>
            !Hud.TowerHeadline.StartsWith(headline) ? $"the panel says '{Hud.TowerHeadline}'"
            : Line("Alert").Text.Length == 0 ? "no alarm"
            : HudCheck.Problem(Tree);

        private void PlanBanner()
        {
            Do("the last stage completes, as it does in play", () =>
            {
                EventBus.Publish(new ClockTowerStageCompletedEvent(Tower.StageCount, Stages.Last().stageName, true, Sandbox.Clock.CurrentTick));
                return null;
            });
            Until("its banner", 15, () => Hud.BannerText.Length > 0 && Hud.BannerNext.Length > 0 ? null : "no banner");
            Do("it shows whole, clear of everything", () =>
            {
                Shot("hud-banner");
                return HudCheck.Problem(Tree);
            });
        }

        // --- The guide in the Workbench ---------------------------------------------------------------

        private void PlanWorkbench()
        {
            string InTheRack()
            {
                Rect2 rack = (Sandbox.WorkbenchScreen as WorkbenchScreen).RackArea.GetGlobalRect();
                Rect2 plate = Guide.Plate.GetGlobalRect();
                return rack.Grow(1f).Encloses(plate) ? HudCheck.Problem(Tree) : $"the plate {plate} is out of the chassis rack {rack}";
            }

            Do("the Workbench, on a new golem", () =>
            {
                ChassisDefinition chassis = Sandbox.Definitions.Chassis["ClockworkScavenger"];
                foreach (RecipeIngredient good in chassis.cost)
                {
                    Sandbox.Buffers.Deposit(Sandbox.StockpileBufferId, good.itemType, good.quantity);
                }
                if (!Sandbox.StarterStation.TryConstructGolem(chassis, out _))
                {
                    return "no golem built";
                }
                Sandbox.WorkbenchScreen.Open();
                return null;
            });
            PlanSteps("in the Workbench's rack", s => s.Workbench, InTheRack);
            Do("the tallest, in its place", () =>
            {
                Shot("hud-workbench");
                return InTheRack();
            });
        }
    }
}
