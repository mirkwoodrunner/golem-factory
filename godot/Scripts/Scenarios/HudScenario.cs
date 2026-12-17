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
using CoreVector2Int = GolemFactory.Compat.Vector2Int;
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
    ///   the clock; every tile's card shows whole, clear of the rack; a click between two tiles isn't
    ///   one on the floor.</item>
    ///   <item>The tool rack: each tile's picture inside it; a tile dim until the pack, or the Post,
    ///   can pay; a dim one still picked up by its key. Every tool's plate, at its longest price, over
    ///   the rack and gone under a card; and the bench's panel over both.</item>
    ///   <item>The pack glance: not there with an empty pack; its goods stay put as others come, go and
    ///   run out; the tool in hand's price comes first; a good pointed at is named; and a click, with a
    ///   tool in hand, opens the Pack screen and builds nothing.</item>
    ///   <item>The guide's red note, over something in the way.</item>
    ///   <item>The city's column at its fullest: every contract and golem order there can be, over a
    ///   stage starved of three goods, then every step of the guide under the tallest of them. The
    ///   tower's card as a stage moves, with the good that holds it back. Each stage of the tower and
    ///   the civic works, starved; and the last stage's banner.</item>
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
            PlanRack();
            PlanPack();
            PlanNote();
            PlanDial();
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
                ?? Face("hud_panel_stopped", HudColours.StoppedPlate) ?? Face("hud_panel_no_steam", HudColours.NoSteamPlate)
                ?? Face("hud_sign", HudColours.Sign)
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
            Do("no steam dial before there's a boiler, and no word on golems before there's one", () =>
                Hud.Steam.Body.IsVisibleInTree() ? $"the dial says '{Hud.Steam.HeadlineText}'"
                : Hud.AlertsStrip.IsVisibleInTree() ? $"the strip says '{Hud.AlertsText}'"
                : Hud.Pack.Plate.IsVisibleInTree() ? "an empty pack is shown" : null);
            Do("point at the clock's face", () => { PointAt(Hud.Clock.Body.GetGlobalRect().Position + new Vector2(12f, 24f)); return null; });
            Do("it says the hour and the tick, clear of everything", () =>
            {
                Shot("hud-clock-hint");
                return Hud.Clock.HintText.StartsWith("Day 1 · 8:0") && Hud.Clock.HintText.Contains(" AM\nTick ") && Hud.Clock.HintText.EndsWith(" · 10 a second")
                    ? HudCheck.Problem(Tree) : $"the plate says '{Hud.Clock.HintText}'";
            });
            Do("the tower is one line until it opens, and the guide is close under it", () =>
            {
                HudTowerCard tower = Hud.City.Tower;
                if (tower.Kind != TowerCardKind.Line || tower.TitleText != TowerCard.For(Sandbox).Title)
                {
                    return $"the column starts with '{tower.TitleText}', a {tower.Kind}";
                }
                float room = Guide.Plate.GetGlobalRect().Position.Y - tower.Plate.GetGlobalRect().Position.Y;
                return room <= 45f ? null : $"the guide is {room} px under the line's top";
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
                Sandbox.Clock.State == ClockState.Paused && Hud.Clock.TimeText == "Paused" && Hud.Clock.HintText.EndsWith(" · paused")
                    ? HudCheck.Problem(Tree) : $"the clock says '{Hud.Clock.TimeText}', '{Hud.Clock.HintText}'");
            Do("its button is an arrow now", () =>
            {
                Shot("hud-paused");
                string sign = Hud.PlayPauseButton.GetNode<TextureRect>("Sign").Texture.ResourcePath;
                return sign.EndsWith("hud_icon_play.png") ? null : "it's " + sign;
            });
            Do("click PLAY", () => { Click(Hud.PlayPauseButton); return null; });
            Do("click 1x", () => { Click(Speed(1f)); return null; });
            Do("the clock runs at 1x", () =>
                Sandbox.Clock.State == ClockState.Running && Sandbox.Clock.Speed == 1f ? null : $"{Sandbox.Clock.State} at {Sandbox.Clock.Speed}");

            foreach ((string name, Button tile) in Tiles)
            {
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
                Log($"a new game: no dial and no strip, the clock says its tick, a clock button lifts and lights, {Menu.Rows.Count + 1} cards whole, the bar keeps its clicks");
                ParkPointer();
                return null;
            });
        }

        private IEnumerable<(string name, Button tile)> Tiles =>
            Menu.Rows.Select(r => (BuildMenuLabels.NameFor(r.prefab.name), r.row)).Append((BuildMenuLabels.DemolishName, Menu.DemolishRow));

        // --- The tool rack --------------------------------------------------------------------------

        private void PlanRack()
        {
            Button Tile(string key) => Menu.Rows.Single(r => r.prefab.name == key).row;
            string Dim(params string[] bright)
            {
                string wrong = string.Join(", ", Menu.Rows.Where(r => Menu.IsDim(r.row) == bright.Contains(r.prefab.name)).Select(r => r.prefab.name));
                return wrong.Length == 0 && !Menu.IsDim(Menu.DemolishRow) ? null : "dimmed wrongly, or not: " + wrong;
            }

            Do("an empty pack", () =>
            {
                Economy.StorageBuffer pack = Sandbox.Wallet.Pack;
                Sandbox.Buffers.TryWithdraw(Sandbox.StockpileBufferId, Economy.ItemType.Scrap, pack.GetQuantity(Economy.ItemType.Scrap));
                return pack.GetQuantity(Economy.ItemType.Scrap) == 0 ? null : "Scrap is left";
            });
            Wait(Refresh);
            Do("only the bench, which is free, and the wrecking bar are bright", () => Dim("HandCrankBenchPrefab"));
            Do("every picture is on its tile, clear of its key", () =>
            {
                foreach ((string name, Button tile) in Tiles)
                {
                    Rect2 picture = tile.GetNode<Control>("Picture").GetGlobalRect();
                    Label key = tile.GetNode<Label>("Key");
                    var digit = new Rect2(key.GlobalPosition + new Vector2(0f, 5f), HudStyle.WidthOf(key, key.Text), 10f);
                    if (!tile.GetGlobalRect().Grow(-3f).Encloses(picture) || picture.Intersects(digit))
                    {
                        return $"{name}'s picture {picture}, on {tile.GetGlobalRect()}, its key at {digit}";
                    }
                }
                Shot("hud-rack-dim");
                return null;
            });
            Do("3, the Belt, which nobody can pay for", () => { Tap(Key.Key3); return null; });
            Do("it's in hand, its plate says the price is short", () =>
                Sandbox.Build.ActivePrefab?.name != "BeltPrefab" || !Menu.IsLit(Tile("BeltPrefab")) ? "a dim tile isn't picked up"
                : Plate("Belt", "Scrap 0 of 1", HudColours.Alarm) ?? HudCheck.Problem(Tree));
            Do("15 Scrap in the pack, an Iron Plate in the Post", () =>
            {
                Sandbox.Buffers.Deposit(Sandbox.StockpileBufferId, Economy.ItemType.Scrap, 15);
                Sandbox.Buffers.Deposit(SandboxWorld.PostBufferId, Economy.ItemType.IronPlate, 1);
                return null;
            });
            Wait(Refresh);
            Do("what they pay for is bright, and the Belt's plate says only its price", () =>
                Dim("HandCrankBenchPrefab", "DepotPrefab", "BeltPrefab", "BeltSplitterPrefab", "SteamPipePrefab") ?? Plate("Belt", "Scrap 1", HudColours.Title));
            Do("point at the Boiler", () => { PointAt(Tile("BoilerPrefab")); return null; });
            Do("its card takes the plate's place", () =>
                Menu.Held.Plate.IsVisibleInTree() ? "the plate is under the card" : Menu.HoverCardName.StartsWith("Boiler") ? null : $"the card says '{Menu.HoverCardName}'");
            Do("away from the rack", () => { ParkPointer(); return null; });
            Do("the plate is back", () => Plate("Belt", "Scrap 1", HudColours.Title));
            Do("the player at the bench", () =>
            {
                SandboxSetup.Placement bench = Sandbox.Setup.starterBench;
                Sandbox.Interactor.Teleport(new CoreVector3(bench.x, bench.y - 1, 0f));
                return null;
            });
            foreach ((string name, Button tile) in Tiles)
            {
                Do(name + " in hand", () =>
                {
                    if (tile == Menu.DemolishRow)
                    {
                        Sandbox.Build.EnterDemolishMode();
                    }
                    else
                    {
                        Sandbox.Build.SetActivePrefab(Menu.Rows.Single(r => r.row == tile).prefab);
                    }
                    return null;
                });
                Wait(0.05);
                Do($"{name}'s plate, whole, between the rack and the bench's panel", () =>
                {
                    Rect2 plate = Menu.Held.Plate.GetGlobalRect();
                    if (!Menu.Held.Plate.IsVisibleInTree() || Menu.Held.NameText != name || Menu.Held.PriceText != LongestPrice(tile))
                    {
                        return $"'{Menu.Held.NameText}', '{Menu.Held.PriceText}', not '{LongestPrice(tile)}'";
                    }
                    if (plate.End.Y > Menu.Panel.GetGlobalRect().Position.Y)
                    {
                        return "the plate is over the rack";
                    }
                    _widestPlate = Mathf.Max(_widestPlate, plate.Size.X);
                    if (name == "Golem Foundry")
                    {
                        Shot("hud-held");
                    }
                    Control bench = (Tree.Root.FindChild("HandCrankPanel", true, false) as HandCrankPanelNode).Body;
                    return !bench.IsVisibleInTree() ? "no bench's panel" : ArrowClear(bench) ?? HudCheck.Problem(Tree);
                });
            }
            Do("empty hands", () =>
            {
                Log($"the rack dims what can't be paid for; {Menu.Rows.Count + 1} tools named over it, the widest plate {_widestPlate:0} px");
                Sandbox.Build.CancelPlacement();
                Sandbox.Interactor.Teleport(new CoreVector3(0f, 0f, 0f));
                return null;
            });
            Do("no plate", () => Menu.Held.Plate.IsVisibleInTree() ? "the plate stayed" : HudCheck.Problem(Tree));
        }

        private float _widestPlate;

        /// <summary>The guide's arrow at the screen's foot, where it points at the street: over what stands there, it hid a price.</summary>
        private string ArrowClear(Control bench)
        {
            Control arrow = Guide.Arrow;
            if (!arrow.IsVisibleInTree() || !Guide.OffScreen)
            {
                return "no arrow at the screen's edge to check";
            }
            // As turned: a circle round its middle.
            Vector2 middle = arrow.GetGlobalTransform() * (arrow.Size / 2f);
            float foot = middle.Y + arrow.Size.Y * arrow.Scale.Y / 2f;
            return foot <= bench.GetGlobalRect().Position.Y ? null : $"the guide's arrow reaches {foot}, under the panel's top at {bench.GetGlobalRect().Position.Y}";
        }

        /// <summary>The tool's price as its plate words it with what is in the pack and the Post now.</summary>
        private string LongestPrice(Button tile)
        {
            if (tile == Menu.DemolishRow)
            {
                return BuildMenuLabels.DemolishPrice;
            }
            IReadOnlyList<RecipeIngredient> cost = Menu.Rows.Single(r => r.row == tile).prefab.Cost;
            return cost.Count == 0 ? BuildMenuLabels.Free : string.Join(" · ", cost.Select(c =>
            {
                int have = Sandbox.Wallet.Quantity(c.itemType);
                return Economy.ItemTiers.DisplayName(c.itemType) + " " + (have < c.quantity ? have + " of " + c.quantity : c.quantity.ToString());
            }));
        }

        private string Plate(string name, string price, Compat.Color ink)
        {
            HudHeldTool held = Menu.Held;
            Label count = held.Plate.FindChild("Count0", true, false) as Label;
            return !held.Plate.IsVisibleInTree() ? "no plate over the rack"
                : held.NameText != name || held.PriceText != price ? $"the plate says '{held.NameText}', '{held.PriceText}'"
                : count.GetThemeColor("font_color").IsEqualApprox(Ugui.ToGodot(ink)) ? null : $"its price is in {count.GetThemeColor("font_color")}";
        }

        private static string Drawn(Button button, Compat.Color tint) =>
            button.SelfModulate.IsEqualApprox(Ugui.ToGodot(tint)) ? null : $"{button.Name} is tinted {button.SelfModulate}, not {Ugui.ToGodot(tint)}";

        // --- The pack glance ------------------------------------------------------------------------

        private void PlanPack()
        {
            Economy.StorageBuffer pack = null;
            var places = new Rect2[PackGlance.Places];
            string before = null;
            string Shown() => string.Join(", ", Enumerable.Range(0, PackGlance.Places).Select(Hud.Pack.TextAt));
            string Reads(string goods) => Shown() == goods ? null : "it reads " + Shown();
            // Where each good is, to the pixel, whatever came and went around it.
            string Stayed()
            {
                for (int i = 0; i < places.Length; i++)
                {
                    Rect2 now = Hud.Pack.Cell(i).GetGlobalRect();
                    if (places[i].Size.X > 0f && now != places[i])
                    {
                        return $"place {i} moved from {places[i]} to {now}";
                    }
                }
                return null;
            }
            void Note()
            {
                for (int i = 0; i < places.Length; i++)
                {
                    places[i] = Hud.Pack.TextAt(i).Length > 0 ? Hud.Pack.Cell(i).GetGlobalRect() : default;
                }
            }
            PackScreen Screen() => Tree.Root.FindChild("PackScreen", true, false) as PackScreen;

            Do("an empty pack, and a good in the Post", () =>
            {
                pack = Sandbox.Wallet.Pack;
                foreach (string good in pack.HeldGoods())
                {
                    pack.TryWithdraw(good, pack.GetQuantity(good));
                }
                return Sandbox.Wallet.Quantity(Economy.ItemType.IronPlate) > 0 ? null : "the Post is empty";
            });
            Wait(Refresh);
            Do("isn't shown", () => Hud.Pack.Plate.IsVisibleInTree() ? "the glance reads " + Shown() : null);
            Do("30 Scrap", () => { pack.Deposit(Economy.ItemType.Scrap, 30); return null; });
            Wait(Refresh);
            Do("are the one good on it", () => { Note(); return Reads("Scrap 30, , , , , ") ?? HudCheck.Problem(Tree); });
            foreach ((string good, int count, string reads) in new[]
            {
                (Economy.ItemType.Coal, 100, "Scrap 30, Coal 100, , , , "),
                (Economy.ItemType.Coke, 8, "Scrap 30, Coal 100, Coke 8, , , "),
                (Economy.ItemType.Slag, 1, "Scrap 30, Coal 100, Coke 8, Slag 1, , "),
                (Economy.ItemType.Glass, 12, "Scrap 30, Coal 100, Coke 8, Slag 1, Glass 12, "),
                (Economy.ItemType.Gear, 64, "Scrap 30, Coal 100, Coke 8, Slag 1, Glass 12, Gear 64"),
            })
            {
                Do(count + " " + good, () => { pack.Deposit(good, count); return null; });
                Wait(Refresh);
                Do("beside the rest, which stay put", () =>
                {
                    string wrong = Reads(reads) ?? Stayed() ?? HudCheck.Problem(Tree);
                    Note();
                    return wrong;
                });
            }
            Do("full, it's as tall as the rack", () =>
            {
                Shot("hud-pack");
                Rect2 plate = Hud.Pack.Plate.GetGlobalRect();
                Rect2 rack = Menu.Panel.GetGlobalRect();
                return plate.Position.Y == rack.Position.Y && plate.End.Y == rack.End.Y ? null : $"the glance is {plate}, the rack {rack}";
            });
            Do("5, the Boiler", () => { before = Shown(); Tap(Key.Key5); return null; });
            Wait(0.05);
            // Scrap changed longest ago, but it's the Boiler's price too; so Coal makes room for the Iron Plate.
            Do("its price has its places at once, and the rest stay put", () =>
            {
                Shot("hud-pack-held");
                return Reads("Scrap 30, Iron Plate 0, Coke 8, Slag 1, Glass 12, Gear 64") ?? Stayed() ?? HudCheck.Problem(Tree);
            });
            Do("click it, the Boiler in hand", () => { Click(Hud.Pack.Plate.GetGlobalRect().GetCenter()); return null; });
            Do("the Pack screen is open, and nothing is built", () =>
                !Screen().IsOpen ? "the Pack screen is shut" : Hud.Pack.Plate.IsVisibleInTree() ? "the glance is over it"
                : Sandbox.Build.Buildings.Count > 0 ? "the click built on the floor behind" : null);
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Do("back to the factory", () => Screen().IsOpen ? "the Pack screen is still open" : null);
            // Every three frames, far more often than the glance looks at the pack by itself, so it
            // can't be right by luck.
            int frame = 0;
            string late = null;
            Until("the Boiler put down and picked up, and the glance is never behind", 2, () =>
            {
                bool held = frame / 3 % 2 == 1;
                if (frame % 3 == 0)
                {
                    if (held)
                    {
                        Sandbox.Build.SetActivePrefab(Sandbox.Placeables.Single(p => p.Key == "BoilerPrefab").Prefab);
                    }
                    else
                    {
                        Sandbox.Build.CancelPlacement();
                    }
                }
                else if (frame % 3 == 2 && Hud.Pack.TextAt(1) != (held ? "Iron Plate 0" : "Coal 100"))
                {
                    late ??= $"with {(held ? "the Boiler" : "empty hands")} it reads {Shown()}";
                }
                return ++frame < 36 ? "switching" : late;
            });
            Do("empty hands", () => { Sandbox.Build.CancelPlacement(); return null; });
            Wait(0.05);
            Do("it reads as before", () => Reads(before));
            Do("the Glass is used up", () => { pack.TryWithdraw(Economy.ItemType.Glass, 12); return null; });
            Wait(Refresh);
            Do("it says 0, in its place", () =>
                Reads("Scrap 30, Coal 100, Coke 8, Slag 1, Glass 0, Gear 64") ?? Stayed()
                ?? ((Hud.Pack.Cell(4).FindChild("Count4", true, false) as Label).GetThemeColor("font_color").IsEqualApprox(Ugui.ToGodot(HudColours.Quiet)) ? null : "its 0 isn't grey"));
            Do("point at the Coke", () => { PointAt(Hud.Pack.Cell(2)); return null; });
            Do("it's named, whole and clear of the rest", () =>
            {
                Shot("hud-pack-name");
                return Hud.Pack.HintText == "Coke" ? HudCheck.Problem(Tree) : $"the name reads '{Hud.Pack.HintText}'";
            });
            Do("away from it", () => { ParkPointer(); return null; });
            Do("no name", () => Hud.Pack.HintText.Length > 0 ? "the name stayed" : null);
            Do("every good's name fits the screen's corner", () =>
            {
                Log("the pack glance: hidden while empty, six goods that stay put, the price of the tool in hand, a name when pointed at, a click to the Pack screen");
                float widest = Economy.ItemTiers.CanonicalOrder.Max(g => HudCheck.Width(Line("PackHint"), Economy.ItemTiers.DisplayName(g)));
                // The bench's panel stands at the same height, in the middle.
                return 8f + widest + 2f * HudStyle.Inset < 1280f / 2f - 220f ? null : $"a name is {widest} px wide";
            });
        }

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

        // --- The steam dial ---------------------------------------------------------------------

        private void PlanDial()
        {
            SteamBoiler boiler = null;
            float before = 0f;
            string Dial(string headline, string detail, Compat.Color ink) =>
                !Hud.Steam.Body.IsVisibleInTree() ? "no dial"
                : Hud.Steam.HeadlineText != headline || Hud.Steam.DetailText != detail ? $"the dial says '{Hud.Steam.HeadlineText}', '{Hud.Steam.DetailText}'"
                : Line("SteamHeadline").GetThemeColor("font_color").IsEqualApprox(Ugui.ToGodot(ink)) ? HudCheck.Problem(Tree)
                : $"'{headline}' is in {Line("SteamHeadline").GetThemeColor("font_color")}";
            string Needle(float share) => Mathf.IsEqualApprox(Hud.Steam.Needle, share, 0.001f) ? null : $"the needle is at {Hud.Steam.Needle:0.000}, not {share:0.000}";

            Do("the first boiler", () =>
            {
                Buildings.PlaceableBuilding prefab = Sandbox.Placeables.Single(p => p.Key == "BoilerPrefab").Prefab;
                foreach (RecipeIngredient good in prefab.Cost)
                {
                    Sandbox.Buffers.Deposit(Sandbox.StockpileBufferId, good.itemType, good.quantity);
                }
                Sandbox.Build.SetActivePrefab(prefab);
                Sandbox.Build.PlaceOrRemove(BoilerCell);
                Sandbox.Build.CancelPlacement();
                boiler = Sandbox.Steam.BoilersInOrder.SingleOrDefault();
                return boiler != null ? null : "no boiler placed";
            });
            Wait(Refresh);
            Do("brings the dial, cold", () => Dial("Idle", "0 Coke · not burning", HudColours.Quiet) ?? Needle(0f));
            Do("80 Coke", () => { boiler.AddCoke(SteamBoiler.CokeCapacity); before = 0f; return null; });
            Until("the needle swings up the scale, not at once", 3.0, () =>
            {
                float now = Hud.Steam.Needle;
                if (now > 0f && now < 1f)
                {
                    before = now;
                }
                return now < 1f ? "on its way" : before > 0f ? null : "it jumped";
            });
            Do("full", () => { Shot("hud-dial"); return Dial("Idle", "80 Coke · not burning", HudColours.Quiet) ?? Needle(1f); });
            Do("a quarter of it left", () => { boiler.SetCoke(SteamBoiler.CokeCapacity / 4); return null; });
            Wait(2.0);
            Do("is low, the needle on the edge of the painted quarter", () => Dial("Idle", "20 Coke · not burning", HudColours.Alarm) ?? Needle(0.25f));
            Do("none left", () => { boiler.SetCoke(0); return null; });
            Wait(2.0);
            Do("says so", () => { Shot("hud-dial-out"); return Dial("Out of Coke", "The fires are out", HudColours.Alarm) ?? Needle(0f); });
            Do("Reduced motion, and 80 Coke again", () =>
            {
                GameSettingsStore.Current.ReducedMotion = true;
                GameSettingsStore.Apply(Tree.Root);
                boiler.SetCoke(SteamBoiler.CokeCapacity);
                before = 0f;
                return null;
            });
            Until("the needle is there without a swing", 1.0, () =>
            {
                float now = Hud.Steam.Needle;
                before = now > 0f && now < 1f ? now : before;
                return now < 1f ? "on its way" : before == 0f ? null : $"it swung through {before:0.00}";
            });
            Do("motion as it was", () =>
            {
                GameSettingsStore.Current.ReducedMotion = false;
                GameSettingsStore.Apply(Tree.Root);
                Log("the dial comes with the first boiler, swings to its Coke, and says when it's low and out");
                return null;
            });
        }

        // A free cell of the workshop's floor, away from the bench and the guide's marks.
        private static readonly CoreVector2Int BoilerCell = new CoreVector2Int(4, 4);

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
                Fits("ClockTime", HudClock.LongestTime);
                Fits("ClockTime", ClockReadout.Describe(ClockState.Paused, 0, 10f));
                foreach (SteamGaugeReading reading in new[]
                {
                    // 160 golems, the most measured (performance-report-endless.md), on far more Coke than their boilers hold.
                    SteamGaugeUtility.Compute(99_999, 160, 99_999), SteamGaugeUtility.Compute(99_999, 1, 99_999),
                    SteamGaugeUtility.Compute(99_999, 0, 99_999), SteamGaugeUtility.Compute(0, 0, 99_999),
                })
                {
                    Fits("SteamHeadline", SteamGaugeUtility.Headline(reading));
                    Fits("SteamDetail", SteamGaugeUtility.Detail(reading));
                }
                foreach (ClockTowerStageDefinition stage in Stages)
                {
                    Fits("BannerText", Player.TowerBanner.Text(stage.stageNumber, stage.stageName));
                }
                return cut.Count == 0 ? null : string.Join("; ", cut);
            });
            Do("so does the tower's card, whichever stage it's on and whatever ran out", () =>
            {
                string problem = null;
                List<TowerCard> cards = LongestCards().ToList();
                foreach (TowerCard card in cards)
                {
                    Panel plate = Hud.City.Tower.Plate;
                    plate.OffsetBottom = plate.OffsetTop + Hud.City.Tower.Show(card);
                    problem ??= Hud.City.Tower.SentenceText == card.Sentence
                        ? HudCheck.CutOff(Tree) ?? HudCheck.WrittenOver(Tree) : $"drawn '{Hud.City.Tower.SentenceText}'";
                }
                Hud.City.Show(Sandbox);
                Log($"{cards.Count} tower cards whole at their longest numbers");
                return problem;
            });
        }

        /// <summary>
        /// Every card the tower and the works can show, its numbers as long as they get: built, at
        /// three times the speed, with far more of each good than it wants; then each good in turn
        /// run out, and every one of it still to come.
        /// </summary>
        private IEnumerable<TowerCard> LongestCards() =>
            Stages.SelectMany(s => LongestReadings(s.stageNumber, s.stageName, s.demands).Select(r => TowerCard.ForTower(r, Tower.StageCount)))
                .Concat(Sandbox.Civic.Works.SelectMany(work =>
                    work.stages.SelectMany((s, i) => LongestReadings(i + 1, s.stageName, s.demands).Select(r => TowerCard.ForWork(work, r)))));

        private static IEnumerable<ClockTowerReading> LongestReadings(int number, string name, List<StageDemand> demands)
        {
            // A line that makes ten a minute can be a line that makes hundreds; nobody makes a
            // hundred Chronometer Cores in one.
            List<ClockTowerDemandReading> Goods(string ranOut) => demands
                .Select(d => d.itemType == ranOut
                    ? new ClockTowerDemandReading(d.itemType, d.ratePerMinute, 0, 0, 0, true)
                    : new ClockTowerDemandReading(d.itemType, d.ratePerMinute, d.ratePerMinute < 10 ? 99 : 999, 3000, 12, false))
                .ToList();

            yield return ClockTowerReading.Running(number, name, 100, 3000, demands[0].itemType, null, 0, Goods(null));
            foreach (StageDemand good in demands)
            {
                yield return ClockTowerReading.Running(number, name, 99, 0, good.itemType, good.itemType, good.ratePerMinute, Goods(good.itemType));
            }
        }

        // --- The Docks' sign ------------------------------------------------------------------------

        private void PlanDocks()
        {
            Do("the player at the Docks' gate", () =>
            {
                Sandbox.Interactor.Teleport(new CoreVector3(Docks.GateCell.x - 1, Docks.GateCell.y, 0f));
                return null;
            });
            Wait(Refresh);
            Do("the sign says why they're shut, whole and clear of the rest", () =>
                Hud.RegionLine == Docks.ShutLine ? SignFits() ?? HudCheck.Problem(Tree) : $"the plate says '{Hud.RegionLine}'");
        }

        // The sign is as wide as the name on it, which is on the board and not over its chains.
        private string SignFits()
        {
            Shot("hud-sign");
            Rect2 sign = (Hud.FindChild("RegionSign", true, false) as Control).GetGlobalRect();
            Rect2 name = Line("RegionText").GetGlobalRect();
            float room = sign.Size.X - HudCheck.Width(Line("RegionText"), Hud.RegionLine);
            return name.Position.Y < sign.Position.Y + HudStyle.SignChains ? $"the name {name} is over the chains of {sign}"
                : room is < 40f or > 50f ? $"the sign has {room} px beside its name" : null;
        }

        // --- The fullest column ---------------------------------------------------------------------

        private void PlanFullestColumn()
        {
            Do("the tower on the stage that wants the most goods, starved, and the tool with the widest plate in hand", () =>
            {
                Sandbox.Build.SetActivePrefab(Menu.Rows.OrderBy(r => r.prefab.Cost.Count).Last().prefab);
                Sandbox.TechTree.Ledger.RecordChassis(SandboxWorld.ZeppelinChassis);
                List<ClockTowerStageDefinition> stages = Stages;
                Starve(Tower, stages.FindIndex(s => s.demands.Count == stages.Max(m => m.demands.Count)));
                return null;
            });
            Do("every contract shows whole, posted and taken", () =>
            {
                ContractBoard board = Sandbox.Contracts;
                // Every authored one, and a round of every good with every requester after them.
                List<Save.ContractsEntry> all = board.Sequence.Concat(Enumerable.Range(0, 50).Select(board.Generator.Generate))
                    .SelectMany(c => new[] { ContractState.Posted, ContractState.Accepted }.Select(state => new Save.ContractsEntry
                    {
                        current = c.name,
                        state = (int)state,
                        deliveredItems = c.asks.Select(a => a.itemType).ToList(),
                        deliveredCounts = c.asks.Select(a => a.quantity - 1).ToList(),
                    })).ToList();
                return Fullest(Hud.City.Contract, all, board.Restore, () =>
                    Hud.City.Contract.HeadingText != ContractText.HudHeading(board) ? $"'{Hud.City.Contract.HeadingText}'"
                    : Hud.City.Contract.GoodsText != string.Join(" · ", ContractText.HudGoods(board)) ? $"goods '{Hud.City.Contract.GoodsText}'"
                    : null);
            });
            Do("every golem order shows whole", () =>
            {
                GolemOrderBoard board = Sandbox.GolemOrders;
                List<Save.GolemOrdersEntry> all = Sandbox.Definitions.Chassis.Keys
                    .Select(chassis => new Save.GolemOrdersEntry { chassis = chassis, count = board.Setup.maxCount, delivered = board.Setup.maxCount - 1 }).ToList();
                return Fullest(Hud.City.Order, all, board.Restore, () =>
                    Hud.City.Order.LineText != GolemOrderText.HudLine(board) || Hud.City.Order.CountText != GolemOrderText.HudCount(board)
                        ? $"'{Hud.City.Order.LineText}', '{Hud.City.Order.CountText}'" : null);
            });
            Wait(Refresh);
            Do("the column is whole", () => HudCheck.Problem(Tree));
            PlanSteps("under the fullest column", _ => true, () => HudCheck.Problem(Tree));
        }

        /// <summary>
        /// Shows each of <paramref name="all"/> on <paramref name="piece"/>, checks every text is
        /// whole, and leaves the fullest up: the tallest, and of those the one that says the most.
        /// </summary>
        private string Fullest<T>(IHudPiece piece, List<T> all, Action<T> restore, Func<string> wrong)
        {
            T fullest = all[0];
            (float height, int letters) most = default;
            foreach (T entry in all)
            {
                restore(entry);
                Hud.City.Show(Sandbox);
                if ((wrong() ?? HudCheck.CutOff(Tree) ?? HudCheck.WrittenOver(Tree)) is string problem)
                {
                    return problem;
                }
                int letters = piece.Plate.FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.IsVisibleInTree()).Sum(l => l.Text.Length);
                if ((piece.Plate.Size.Y, letters).CompareTo(most) > 0)
                {
                    (fullest, most) = (entry, (piece.Plate.Size.Y, letters));
                }
            }
            restore(fullest);
            Hud.City.Show(Sandbox);
            Log($"{all.Count} {piece.Plate.Name}s whole, the tallest {most.height:0} px");
            return null;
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
            Rect2 most = default;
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
                    if (Guide.Plate.Size.Y > most.Size.Y && Sandbox.Tutorial.CurrentStepId == steps[at].Id)
                    {
                        most = Guide.Plate.GetGlobalRect();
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
                Log($"{steps.Count} guide steps whole {where}, '{tallest}' the tallest: {most.Size.Y:0} px, down to {most.End.Y:0}");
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
            float built = 0f;
            for (int i = 0; i < Tower.StageCount; i++)
            {
                int stage = i;
                Do($"stage {stage + 1} starved", () => { Starve(Tower, stage); return null; });
                Wait(Refresh);
                Do($"stage {stage + 1} shows whole", () => Starved(Stages[stage].stageName, $"{stage + 1} of {Tower.StageCount}", ref built));
            }
            Do("the second stage, 42% built; two Great Cogs of the three it wants a minute, and five Frame Sections", () =>
            {
                Tower.RestoreProgress(1, Stages[1].RequiredProgressUnits() * 42 / 100, false);
                return Give(TownSquare.TowerCentre, Economy.ItemType.GreatCog, 2) ?? Give(TownSquare.TowerCentre, Economy.ItemType.FrameSection, 5);
            });
            Wait(Refresh);
            Do("the card says how far, how fast, and that the cogs hold it back", () =>
            {
                HudTowerCard card = Hud.City.Tower;
                if (card.TitleText != Stages[1].stageName || card.StageText != "2 of 4" || card.SentenceText != "42% built · 66% speed")
                {
                    return $"'{card.TitleText}', '{card.StageText}', '{card.SentenceText}'";
                }
                string rows = string.Join(", ", card.Goods.Select(g => $"{g.Name.Text} {g.Rate.Text} {g.Bar.Share:0.00}"));
                if (rows != $"Great Cog 2 of 3 a min {2f / 3f:0.00}, Frame Section 5 of 3 a min {1f:0.00}")
                {
                    return rows;
                }
                Shot("hud-stage");
                return Drawn(card.Goods[0], HudColours.Pace) ?? Drawn(card.Goods[1], HudColours.Bar)
                    ?? (Mathf.IsEqualApprox(card.Progress.Share, 0.42f) ? HudCheck.Problem(Tree) : $"the bar is at {card.Progress.Share}");
            });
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
                        return null;
                    });
                    Wait(Refresh);
                    Do($"{work.workName}, stage {stage + 1}, shows whole", () =>
                    {
                        Shot($"hud-{work.blueprint.Substring("hud_blueprint_".Length)}-{stage + 1}");
                        return Starved(work.workName, $"{stage + 1} of {work.stages.Count}", ref built);
                    });
                }
            }
            Do("every civic work built", () =>
            {
                Sandbox.Civic.Restore(new Save.CivicEntry { worksBuilt = Sandbox.Civic.Works.Count });
                return null;
            });
            Wait(Refresh);
            Do("the tower stands, and where the game goes on", () =>
            {
                HudTowerCard card = Hud.City.Tower;
                if (card.Kind != TowerCardKind.Note || card.TitleText != TowerCard.TowerStands || card.SentenceText != ContractText.EndlessInvitation)
                {
                    return $"a {card.Kind}, '{card.TitleText}' / '{card.SentenceText}'";
                }
                Log($"a stage that moves, {Tower.StageCount} tower stages and {Sandbox.Civic.Works.Sum(w => w.stages.Count)} civic ones starved, and the finished tower, whole");
                Shot("hud-tower-stands");
                return HudCheck.Problem(Tree);
            });
        }

        // As a golem pushes it there: the cell's endpoint takes it.
        private string Give(CoreVector2Int cell, string good, int count)
        {
            if (!Sandbox.Endpoints.TryGetEndpoint(cell, out IItemEndpoint endpoint))
            {
                return "no endpoint at " + cell;
            }
            return Enumerable.Range(0, count).All(_ => endpoint.TryGive(new Belts.ItemStack { ItemType = good })) ? null : good + " refused";
        }

        private static string Drawn(HudTowerCard.GoodRow row, Compat.Color bar) =>
            row.Bar.Fill.IsEqualApprox(Ugui.ToGodot(bar)) ? null : $"{row.Name.Text}'s bar is {row.Bar.Fill}, not {Ugui.ToGodot(bar)}";

        /// <summary>The card on a stopped stage, every good of it in red, and its blueprint built as far as the stages before it.</summary>
        private string Starved(string title, string stage, ref float built)
        {
            HudTowerCard card = Hud.City.Tower;
            if (card.TitleText != title || card.StageText != stage || !card.SentenceText.StartsWith("Stopped: needs "))
            {
                return $"the card says '{card.TitleText}', '{card.StageText}', '{card.SentenceText}'";
            }
            float before = stage.StartsWith("1 of") ? -1f : built;
            built = card.Blueprint.RowsBuilt;
            if (built <= before || built >= card.Blueprint.Rows || !card.Blueprint.Fits)
            {
                return $"the blueprint stands {built} rows high of {card.Blueprint.Rows}, after {before}; fits its frame: {card.Blueprint.Fits}";
            }
            return card.Goods.Select(g => Drawn(g, HudColours.Alarm)).FirstOrDefault(d => d != null) ?? HudCheck.Problem(Tree);
        }

        private void PlanBanner()
        {
            Do("the last stage completes, as it does in play", () =>
            {
                EventBus.Publish(new ClockTowerStageCompletedEvent(Tower.StageCount, Stages.Last().stageName, true, Sandbox.Clock.CurrentTick));
                return null;
            });
            Until("its banner", 5, () => Hud.BannerText.Length > 0 ? null : "no banner");
            Do("it shows whole, clear of everything", () =>
            {
                Shot("hud-banner");
                return HudCheck.Problem(Tree);
            });
            Until("the finale's card", 25, () => Sandbox.Finale.CardReady ? null : "no card");
            Do("it shows whole, clear of everything", () =>
            {
                Shot("hud-card");
                return HudCheck.Problem(Tree);
            });
            Do("Enter closes it", () => { Tap(Key.Enter); return null; });
            Until("the finale is over", 2, () => Sandbox.Finale.Playing ? "still playing" : null);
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
                Sandbox.Build.CancelPlacement();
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
