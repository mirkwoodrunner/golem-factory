using GolemFactory.Settings;
using System.Linq;
using Godot;
using GolemFactory.Tutorial;
using GolemFactory.UI;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// Draws Core's <see cref="TutorialGuide"/> (G10): the current step in a plate under the
    /// HUD's top-right column, a bobbing arrow over the thing to use next, and a pulsing outline
    /// on the build-menu row a step needs. Skip guide puts it away; F1 brings it back.
    ///
    /// <para>
    /// Layer 40 -- above every full screen -- because one step happens INSIDE the Workbench and
    /// a guide that vanished the moment the Workbench opened would drop the player at the one
    /// step with the most to explain. Over any other screen, or on any other step, it steps
    /// aside, and the world arrow always hides under a screen (the world is behind it).
    /// </para>
    /// </summary>
    public partial class TutorialPanel : CanvasLayer
    {
        private static readonly Color Amber = new Color(0.95f, 0.72f, 0.33f, 1f);
        private static readonly Color TitleInk = Ugui.ToGodot(HudColours.Title);
        private static readonly Color Ink = Ugui.ToGodot(HudColours.Text);
        private static readonly Color Dim = Ugui.ToGodot(HudColours.Quiet);

        // The plate, as wide as the column it hangs under, and the room in it.
        private const float PlateWidth = HudColumn.Width;
        private const float PlateTop = 10f;
        private const float PlateFoot = 10f;
        private const float RowGap = 3f;
        private const float FooterTop = 5f; // more, over the step's count
        private const float ButtonGap = 8f;
        private const float ButtonHeight = 18f;

        private WorldNode _world;
        private Panel _plate;
        private Label _counter;
        private Label _title;
        private Label _body;
        private Label _progress;
        private HudGoods _goods;
        private StepProgress _renderedProgress;
        private bool _fitted;
        private Panel _noticePlate;
        private Label _notice;
        private Button _skip;
        private Button _finish;
        private TextureRect _arrow;
        private Panel _rowHighlight;
        private Panel _spot;
        private TextureRect _spotFacing;
        private HudOverlay _hud;
        private BuildMenuNode _menu;
        private HandCrankPanelNode _bench;
        private WorkbenchScreen _workbench;
        private CrateScreen _crateScreen;
        private int _renderedVersion = -1;
        private int _renderedKeys = -1;
        private TutorialStep _renderedStep;
        private bool _docked;
        private float _dockTop;
        private float _time;

        private TutorialGuide Guide => _world?.Sandbox?.Tutorial;

        /// <summary>For scenarios.</summary>
        public Control Plate => _plate;
        public string TitleText => _title?.Text ?? "";
        public string CounterText => _counter?.Text ?? "";
        public string BodyText => _body?.Text ?? "";

        /// <summary>The step's words and goods as drawn, "Scrap 1 of 2 · Coke 1 of 1".</summary>
        public string ProgressText => string.Join(" · ", new[] { _progress.Text, _goods.Text }.Where(t => t.Length > 0));

        /// <summary>The note under the guide (what is in the way of a marked tile), as drawn.</summary>
        public bool NoticeVisible => _noticePlate != null && _noticePlate.IsVisibleInTree();
        public string NoticeText => _notice?.Text ?? "";
        public Control NoticePlate => _noticePlate;
        public Button SkipButton => _skip;
        public Button FinishButton => _finish;
        public TextureRect Arrow => _arrow;
        public Control RowHighlight => _rowHighlight;
        public Control SpotMarker => _spot;

        public override void _Ready()
        {
            Layer = 40;
            // After every other node's frame: a screen opened this frame, by whatever opened it, is
            // already up when the plate docks, or the plate sat over the Workbench's vault for a frame.
            ProcessPriority = 1;
            _world = WorldNode.Find(this);
            _hud = GetTree().Root.FindChild("Hud", true, false) as HudOverlay;

            var root = Ugui.Fill(new Control { Name = "Root", MouseFilter = Control.MouseFilterEnum.Ignore });
            AddChild(root);

            _arrow = new TextureRect
            {
                Name = "Arrow",
                Texture = GD.Load<Texture2D>("res://art/facing_arrow.png"),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Modulate = Amber,
                Visible = false,
                PivotOffset = Vector2.Zero,
            };
            root.AddChild(_arrow);

            var outline = new StyleBoxFlat { DrawCenter = false, BorderColor = Amber };
            outline.SetBorderWidthAll(3);
            outline.SetCornerRadiusAll(3);
            _rowHighlight = new Panel { Name = "RowHighlight", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
            _rowHighlight.AddThemeStyleboxOverride("panel", outline);
            root.AddChild(_rowHighlight);

            // "Place it here": a pulsing outline on the floor tile a step wants, with an arrow
            // inside when the step also cares which way it faces. Drawn first, under the arrow.
            var spotStyle = new StyleBoxFlat { BgColor = new Color(Amber, 0.18f), BorderColor = Amber };
            spotStyle.SetBorderWidthAll(3);
            _spot = new Panel { Name = "Spot", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
            _spot.AddThemeStyleboxOverride("panel", spotStyle);
            _spotFacing = new TextureRect
            {
                Name = "Facing",
                Texture = GD.Load<Texture2D>("res://art/facing_arrow.png"),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Modulate = Amber,
            };
            _spot.AddChild(_spotFacing);
            root.AddChild(_spot);
            root.MoveChild(_spot, 0);

            _plate = HudStyle.Plate("GuidePlate"); // only its buttons take clicks
            root.AddChild(_plate);

            // One under another, placed by FitPlate.
            _counter = HudStyle.Sentence("Counter", Dim); // the rack's narrower dock wraps it
            _title = HudStyle.Title("Title", "", TitleInk);
            _body = HudStyle.Sentence("Body", Ink);
            _progress = HudStyle.Wrapped(HudStyle.Title("Progress", "", TitleInk));
            _progress.AddThemeConstantOverride("line_spacing", -4); // Jersey's lines are tall: a recipe's read as separate rows
            _goods = new HudGoods { Name = "Goods" };
            _skip = FooterButton("Skip", "Skip guide");
            _skip.Pressed += () => Guide?.Dismiss();
            _finish = FooterButton("Finish", "Finish");
            _finish.Pressed += () => Guide?.Finish();
            foreach (Control child in new Control[] { _counter, _title, _body, _progress, _goods, _finish, _skip })
            {
                _plate.AddChild(child);
            }

            // The note: its own small plate hanging under the guide's, so a sentence about what
            // is in the way never squeezes the step text in a fixed-height plate. It grows to
            // its lines. Only build and golem-tile steps raise one, and none of those is shown
            // over the Workbench, so it never hangs over the lever.
            // Red, since something is in the way and the player has to clear it.
            _noticePlate = HudStyle.Plate("GuideNotice");
            _noticePlate.SelfModulate *= Ugui.ToGodot(HudColours.Alarm);
            _noticePlate.Visible = false;
            _plate.AddChild(_noticePlate);
            _notice = HudStyle.Sentence("Notice", Ink);
            _notice.Position = new Vector2(HudStyle.Inset, 8f);
            _noticePlate.AddChild(_notice);

            Dock(false);
        }

        /// <summary>
        /// Puts the step's words, its goods and the button one under another, and makes the plate as
        /// tall as they come to. The button shares the last row when there's room beside it.
        /// </summary>
        private void FitPlate()
        {
            float inner = _plateWidth - 2f * HudStyle.Inset;
            Button button = _finish.Visible ? _finish : _skip;
            float beside = inner - button.Size.X - ButtonGap;
            float y = PlateTop;

            void Row(Control row, float height)
            {
                row.Position = new Vector2(HudStyle.Inset, y);
                y += height + RowGap;
            }

            Row(_counter, HudStyle.HeightAt(_counter, inner));
            _title.Size = new Vector2(inner, 0f);
            Row(_title, _title.Size.Y);
            Row(_body, HudStyle.HeightAt(_body, inner) + FooterTop);

            _progress.Visible = _renderedProgress.Words.Length > 0;
            _goods.Visible = _renderedProgress.Goods.Count > 0;
            bool room = false;
            if (_progress.Visible)
            {
                // Words that need a second line get the plate's whole width: squeezed beside the
                // button, a recipe took five in the chassis rack.
                room = HudStyle.WidthOf(_progress, _progress.Text) <= beside;
                Row(_progress, HudStyle.HeightAt(_progress, room ? beside : inner));
            }
            if (_goods.Visible)
            {
                Row(_goods, _goods.Show(_renderedProgress.Goods, inner));
                room = _goods.LastRowWidth <= beside;
            }
            float foot = room ? y - RowGap : y + ButtonHeight;
            button.Position = new Vector2(_plateWidth - HudStyle.Inset - button.Size.X, foot - ButtonHeight);
            _plate.OffsetBottom = _plate.OffsetTop + foot + PlateFoot;
        }

        private static Button FooterButton(string name, string text)
        {
            var button = new Button { Name = name, Flat = true, FocusMode = Control.FocusModeEnum.None };
            button.AddChild(Ugui.Fill(Ugui.Text("Label", text, HudStyle.SentenceSize, Dim, align: 4)));
            button.Size = new Vector2(text.Length * 7f + 8f, ButtonHeight);
            return button;
        }

        /// <summary>
        /// Top right under the HUD's column or, during a step that happens in the Workbench, in its
        /// chassis rack, clear of the sockets, the lever, the vault and the tape.
        /// </summary>
        private void Dock(bool inWorkbench)
        {
            _docked = inWorkbench;
            _dockTop = _hud.City.Bottom;
            Rect2 rack = inWorkbench && _workbench?.RackArea != null ? _workbench.RackArea.GetGlobalRect() : default;
            if (rack.Size.X > 0f)
            {
                // In the chassis rack, empty while the Workbench is on a golem (every guide program
                // step's case). The viewport's lower half, where it sat, holds an Aether-Hauler's
                // STEP 4: the glow there went under the plate (frames, 2026-11-08).
                _plateWidth = rack.Size.X;
                Ugui.Place(_plate, 0f, 1f, 0f, 1f, rack.Position.X, -rack.Position.Y, _plateWidth, 0f, 0f, 1f);
            }
            else
            {
                _plateWidth = PlateWidth;
                Ugui.Place(_plate, 1f, 1f, 1f, 1f, -HudColumn.FromTheRight, -_dockTop, PlateWidth, 0f, 1f, 1f);
            }
        }

        private float _plateWidth = PlateWidth;
        private float _noticeWidth;

        public override void _UnhandledInput(InputEvent e)
        {
            // F1, or the pad's L3 (docs/steam-deck-design.md D7: the guide's text names whichever).
            if ((e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F1 } || e.IsActionPressed(PadBindings.GuideToggle)) && Guide != null)
            {
                if (Guide.IsShowing)
                {
                    Guide.Dismiss();
                }
                else
                {
                    Guide.Reopen();
                }
                GetViewport().SetInputAsHandled();
            }

            // The playtest kit: playtest mode only, never in a normal game.
            if ((e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F9 } || e.IsActionPressed(PadBindings.KitSkip)) && Guide?.Playtest != null)
            {
                Guide.StartKit();
                GetViewport().SetInputAsHandled();
            }
        }

        public override void _Process(double delta)
        {
            using var perf = NodePerf.Measure("node.tutorial");
            _time += (float)delta;
            TutorialGuide guide = Guide;
            bool screenOpen = ModalScreens.AnyOpen(GetTree());
            _workbench ??= GetTree().Root.FindChild("Workbench", true, false) as WorkbenchScreen;
            bool benchOpen = screenOpen && _workbench != null && _workbench.IsOpen;
            // The station opens the Workbench on a new golem at once, often steps before the step
            // that programs it: show that step's words then, until the golem runs its program.
            TutorialStep ahead = AheadStep(guide, benchOpen);
            bool inWorkbench = benchOpen && (guide?.Current?.Workbench == true || ahead != null);
            // The Crate screen leaves the usual dock clear (inventory-screens-design §4.1), so a
            // step done in it keeps the plate where it always is.
            _crateScreen ??= GetTree().Root.FindChild("CrateScreen", true, false) as CrateScreen;
            bool inCrate = screenOpen && _crateScreen != null && _crateScreen.IsOpen && guide?.Current?.Crate == true;

            // Over a full screen the guide shows only for the step that happens there; every other
            // step is about the world behind the screen, and the screens have no room to spare.
            bool showing = guide != null && guide.IsShowing && (!screenOpen || inWorkbench || inCrate);
            _plate.Visible = showing;
            if (!showing)
            {
                _arrow.Visible = false;
                _rowHighlight.Visible = false;
                _spot.Visible = false;
                HideExtraSpots(0);
                return;
            }

            // The HUD's column is this frame's already (ProcessPriority): the plate moves as a
            // contract's or a golem order's line comes or goes, never over one.
            if (inWorkbench != _docked || _hud.City.Bottom != _dockTop)
            {
                Dock(inWorkbench);
                _fitted = false;
            }

            TutorialStep step = ahead ?? guide.Current;
            if (guide.Version != _renderedVersion || TextTokens.Version != _renderedKeys || step != _renderedStep)
            {
                _renderedVersion = guide.Version;
                _renderedKeys = TextTokens.Version; // a rebind or the marks setting redraws the step's words
                _renderedStep = step;
                int index = guide.IndexOf(step);
                int chapter = guide.ChapterOf(index);
                _counter.Text = guide.KitRunning
                    ? $"PLAYTEST KIT  ·  fast-forwarding chapter {chapter}..."
                    : ahead != null
                        ? $"CHAPTER {chapter}  ·  {index + 1}/{guide.StepCount}  ·  coming up"
                        : $"CHAPTER {chapter}  ·  {index + 1}/{guide.StepCount}  ·  {Settings.KeyNames.Guide} hides"
                          + (guide.Playtest != null ? $"  ·  {Settings.KeyNames.Kit} skips" : "");
                _title.Text = step.Title;
                _body.Text = step.Body + MenuKeyHint(step) + ReportHint(step, guide);
                bool last = index == guide.StepCount - 1;
                _finish.Visible = last;
                _skip.Visible = !last;
                _fitted = false;
            }
            // The current step's goods and notice are about the world behind the Workbench, not
            // the program shown ahead of it.
            StepProgress progress = ahead != null ? StepProgress.None : guide.Progress;
            if (!progress.Says(_renderedProgress))
            {
                _renderedProgress = progress;
                _progress.Text = progress.Words;
                _fitted = false;
            }
            if (!_fitted)
            {
                FitPlate();
                _fitted = true;
            }
            ShowNotice(ahead != null ? null : guide.Notice);

            PointArrow(guide, screenOpen);
            HighlightRow(guide, screenOpen);
            MarkSpot(guide, screenOpen);
        }

        /// <summary>
        /// A later step of this chapter that programs the golem on the open Workbench, while the
        /// current step isn't a Workbench step and the golem doesn't yet run that program; else null.
        /// </summary>
        private TutorialStep AheadStep(TutorialGuide guide, bool benchOpen)
        {
            if (!benchOpen || guide == null || guide.Current == null || guide.Current.Workbench)
            {
                return null;
            }
            Golems.GolemEntity golem = _world?.Sandbox?.Workbench?.TargetGolem;
            TutorialStep step = guide.ProgramStepFor(golem);
            return step != null && step != guide.Current && !step.Program.Matches(golem.Program) ? step : null;
        }

        /// <summary>The step whose words the plate shows: a program step ahead of the guide, over the Workbench.</summary>
        public string ShownStepId => _renderedStep?.Id ?? "";

        private void ShowNotice(string notice)
        {
            bool show = !string.IsNullOrEmpty(notice);
            _noticePlate.Visible = show;
            if (!show)
            {
                return;
            }
            if (_notice.Text != notice || _noticeWidth != _plateWidth)
            {
                // As wide as the guide: in the chassis rack, at the column's width, it hid the vault's cards.
                _noticeWidth = _plateWidth;
                _notice.Text = notice;
                _noticePlate.Size = new Vector2(_plateWidth, HudStyle.HeightAt(_notice, _plateWidth - 2f * HudStyle.Inset) + 16f);
            }
            _noticePlate.Position = new Vector2(0f, _plate.Size.Y + 4f);
        }

        private void PointArrow(TutorialGuide guide, bool screenOpen)
        {
            Compat.Vector2Int? cell = guide.TargetCell;
            if (cell == null || screenOpen)
            {
                _arrow.Visible = false;
                return;
            }

            _arrow.Size = _arrow.Texture.GetSize();
            _arrow.Scale = Vector2.One * 1.5f;
            _arrow.PivotOffset = _arrow.Size / 2f;

            // The target's own screen point (the middle of its cell, where a standing sprite's
            // body is), and the screen we have to show it on.
            Vector2 target = GetViewport().GetCanvasTransform() *
                (GridConversions.CellToWorld(cell.Value) - new Vector2(0f, GridConversions.CellPixels * 0.5f));
            Rect2 screen = GetViewport().GetVisibleRect();
            float bob = Mathf.Sin(_time * 4f) * 6f;

            // Where the arrow may stand: inside the screen, clear of the HUD's top strip and of what
            // stands along the bottom (an edge-pinned arrow pointing at the street once sat on PAUSE):
            // the tool rack, the plate of the tool in hand, and the bench's panel.
            _bench ??= GetTree().Root.FindChild("HandCrankPanel", true, false) as HandCrankPanelNode;
            Rect2 field = new Rect2(
                screen.Position + new Vector2(EdgeMargin, TopMargin),
                new Vector2(screen.Size.X - EdgeMargin * 2f, _bench.Top - FootMargin - TopMargin));

            if (field.HasPoint(target))
            {
                // On screen: above the target, pointing down at it, bobbing so it reads as a
                // pointer, not a prop.
                _arrow.Rotation = GridConversions.FacingToRotation(World.Facing.South);
                _arrow.Position = target - new Vector2(0f, GridConversions.CellPixels * 0.8f + bob) - _arrow.Size / 2f;
                OffScreen = false;
            }
            else
            {
                // Off screen -- the market street from the workshop, usually: pinned to the edge
                // of the screen on the line toward the target, pointing at it, bobbing along
                // that line. An arrow over a stall sixteen cells away is no arrow at all.
                Vector2 centre = field.GetCenter();
                Vector2 toward = (target - centre).Normalized();
                Vector2 half = field.Size / 2f;
                float reach = Mathf.Min(
                    Mathf.Abs(toward.X) > 1e-4f ? half.X / Mathf.Abs(toward.X) : float.MaxValue,
                    Mathf.Abs(toward.Y) > 1e-4f ? half.Y / Mathf.Abs(toward.Y) : float.MaxValue);
                _arrow.Rotation = toward.Angle();
                _arrow.Position = centre + toward * (reach + bob) - _arrow.Size / 2f;
                OffScreen = true;
            }
            _arrow.Visible = true;
        }

        private const float EdgeMargin = 40f;
        private const float FootMargin = 34f; // the arrow's half, and its bob
        private const float TopMargin = HudAlerts.Bottom + FootMargin;

        /// <summary>Whether the arrow is pinned to the screen edge (target off screen). For scenarios.</summary>
        public bool OffScreen { get; private set; }

        private readonly System.Collections.Generic.List<Panel> _extraSpots = new System.Collections.Generic.List<Panel>();

        /// <summary>For scenarios: every visible marker, the primary first.</summary>
        public System.Collections.Generic.IEnumerable<Control> SpotMarkers =>
            new Control[] { _spot }.Concat(_extraSpots).Where(c => c.Visible);

        private void HideExtraSpots(int fromIndex)
        {
            for (int i = System.Math.Max(0, fromIndex); i < _extraSpots.Count; i++)
            {
                _extraSpots[i].Visible = false;
            }
        }

        /// <summary>
        /// Lays <paramref name="marker"/> over a floor tile: its two corners through the canvas
        /// transform, so it follows the camera's zoom as well as its position. Returns its size.
        /// </summary>
        private Vector2 PlaceOnTile(Control marker, Compat.Vector2Int cell)
        {
            Transform2D canvas = GetViewport().GetCanvasTransform();
            Vector2 centre = GridConversions.CellToWorld(cell); // a floor tile's centre
            Vector2 half = new Vector2(GridConversions.CellPixels, GridConversions.CellPixels) * 0.5f;
            Vector2 topLeft = canvas * (centre - half);
            Vector2 size = canvas * (centre + half) - topLeft;
            marker.Position = topLeft;
            marker.Size = size;
            marker.Modulate = new Color(1f, 1f, 1f, 0.6f + 0.4f * Mathf.Sin(_time * 5f));
            return size;
        }

        private void MarkSpot(TutorialGuide guide, bool screenOpen)
        {
            TutorialStep step = guide.Current;
            if (step?.Spot == null || screenOpen)
            {
                _spot.Visible = false;
                HideExtraSpots(0);
                return;
            }

            Vector2 size = PlaceOnTile(_spot, step.Spot.Value);

            // A step can mark more than one tile (a pipe run): the rest get plain outlines.
            for (int i = 1; i < step.Spots.Count; i++)
            {
                if (_extraSpots.Count < i)
                {
                    var extra = new Panel { Name = "Spot" + i, MouseFilter = Control.MouseFilterEnum.Ignore };
                    extra.AddThemeStyleboxOverride("panel", _spot.GetThemeStylebox("panel"));
                    _spot.GetParent().AddChild(extra);
                    _spot.GetParent().MoveChild(extra, 0);
                    _extraSpots.Add(extra);
                }
                PlaceOnTile(_extraSpots[i - 1], step.Spots[i]);
                _extraSpots[i - 1].Visible = true;
            }
            HideExtraSpots(step.Spots.Count - 1);

            _spotFacing.Visible = step.SpotFacing != null;
            if (step.SpotFacing != null)
            {
                _spotFacing.Size = _spotFacing.Texture.GetSize();
                _spotFacing.PivotOffset = _spotFacing.Size / 2f;
                _spotFacing.Rotation = GridConversions.FacingToRotation(step.SpotFacing.Value);
                _spotFacing.Position = size / 2f - _spotFacing.Size / 2f;
            }
            _spot.Visible = true;
        }

        /// <summary>
        /// " Shortcut: 5." for a step that needs a build-menu row -- read from the menu's own row
        /// order, so the hint cannot drift from the key when the menu changes.
        /// </summary>
        private string MenuKeyHint(TutorialStep step)
        {
            // The pad steps the build menu with L1, which the step's own text names: no digit to show.
            if (InputDevices.PadInUse || step?.MenuKey == null || _world?.Sandbox == null)
            {
                return "";
            }
            var placeables = _world.Sandbox.Placeables;
            for (int i = 0; i < placeables.Count; i++)
            {
                if (placeables[i].Key == step.MenuKey)
                {
                    string key = UI.BuildMenuLabels.KeyFor(i);
                    return key.Length > 0 ? $" Shortcut: {key}." : "";
                }
            }
            return "";
        }

        /// <summary>On the last step of a playtest, where the report is: the thing to send back.</summary>
        private static string ReportHint(TutorialStep step, TutorialGuide guide) =>
            guide.Playtest != null && step.Id == "done"
                ? "\n\nPlaytest report (updates as you play): " + PlaytestNode.ReportFile
                : "";

        private void HighlightRow(TutorialGuide guide, bool screenOpen)
        {
            string key = guide.Current?.MenuKey;
            _menu ??= GetTree().Root.FindChild("BuildMenu", true, false) as BuildMenuNode;
            Button row = key == null || _menu == null || screenOpen || !_menu.IsBodyVisible
                ? null
                : _menu.Rows.FirstOrDefault(r => r.prefab.name == key).row;
            if (row == null)
            {
                _rowHighlight.Visible = false;
                return;
            }

            Rect2 rect = row.GetGlobalRect().Grow(3f);
            _rowHighlight.Position = rect.Position;
            _rowHighlight.Size = rect.Size;
            _rowHighlight.Modulate = new Color(1f, 1f, 1f, 0.55f + 0.45f * Mathf.Sin(_time * 5f));
            _rowHighlight.Visible = true;
        }
    }
}
