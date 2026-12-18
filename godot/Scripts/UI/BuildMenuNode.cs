using System.Collections.Generic;
using Godot;
using GolemFactory.Buildings;
using GolemFactory.Data;
using GolemFactory.Player;
using GolemFactory.UI;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The build menu: a tool rack along the bottom of the screen (docs/hud-design.md §2.5), one
    /// tile per placeable and the wrecking bar's Demolish tile last. Horizontal since G10 (from playtest: "Can you
    /// make the menu horizontal instead of vertical?"); the simulation bar that used to sit at the
    /// bottom centre moved to the top, above the alerts strip.
    ///
    /// <para>
    /// <b>Compact since G10</b> (from playtest: "the side bar for building is big. Could you make
    /// it smaller? Maybe have cost appear when hovering over? Also, add numbers as quick select?").
    /// A tile is its hotkey and the building's picture; the name (<see cref="BuildMenuLabels"/>), the
    /// cost, with any shortfall, and a line on what the building is for are in a hover card over the
    /// rack. The keys are 1-9, 0, - and = in row order, and X for Demolish. A key does exactly what
    /// clicking its row does, so it TOGGLES too.
    /// </para>
    ///
    /// <para>
    /// A building the player can't pay for yet is dimmed, and can still be picked up. The tool in
    /// hand has its name and price on a plate over the rack (<see cref="HudHeldTool"/>), which gives
    /// way to a hover card: the card says more, in the same place.
    /// </para>
    ///
    /// <para>
    /// A row toggles: clicking the one you hold puts it down. The highlight is POLLED from the
    /// controller every frame rather than set on click, because the tool can be put down several
    /// ways (a row, a key, Escape, right-click) -- the bug Unity's poll was added for was a row
    /// left lit after Escape.
    /// </para>
    /// </summary>
    public partial class BuildMenuNode : CanvasLayer
    {
        private const float TileSize = 60f;
        private const float TileSpacing = 4f;
        private const float BarPadding = 8f;
        internal const float BottomGap = 8f;
        internal const float PieceGap = 6f; // between the rack and what stands on it
        private const float CardWidth = 270f;

        // A picture stands on the tile's foot, or hangs in its middle if it's a small one. A tall
        // one keeps to the right of the key.
        private const float PictureFoot = 3f;
        private const float SmallPicture = 37f;
        private const float KeyRight = 14f;
        private const float KeyFoot = 14f;

        // The readouts of the HUD refresh this often.
        private const float RefreshSeconds = 0.25f;

        private static readonly Color LitInk = Ugui.ToGodot(HudColours.ButtonActiveText);
        private static readonly Color DimPicture = new Color(1f, 1f, 1f, HudColours.DimPicture);
        private static readonly Color TextInk = Ugui.ToGodot(HudColours.Text);
        private static readonly Color TitleInk = Ugui.ToGodot(HudColours.Title);
        private static readonly Color ShortInk = Ugui.ToGodot(HudColours.Alarm);

        private readonly List<(PlaceableBuilding prefab, Button row)> _rows = new List<(PlaceableBuilding, Button)>();
        private readonly Dictionary<Button, string> _rowKeys = new Dictionary<Button, string>();
        private Button _demolishRow;
        private Button _copyRow;
        private object _shownLayout;
        private int _shownSaved;
        private BuildModeController _build;
        private World.SandboxWorld _world;

        private Panel _card;
        private Label _cardName;
        private Label _cardText;
        private Label _cardCost;
        private Button _hovered;
        private VBoxContainer _cardColumn;
        private readonly HudHeldTool _held = new HudHeldTool();
        private readonly HashSet<Button> _tooDear = new HashSet<Button>();
        private PlaceableBuilding _shownTool;
        private bool _shownDemolish;
        private float _untilRefresh;

        /// <summary>The panel, for a scenario to find a row's screen position.</summary>
        public Control Panel { get; private set; }

        public IReadOnlyList<(PlaceableBuilding prefab, Button row)> Rows => _rows;
        public Button DemolishRow => _demolishRow;

        /// <summary>The copy tool's tile, on a plate of its own at the rack's end: what it takes isn't one building (docs/layouts-design.md §6).</summary>
        public Button CopyRow => _copyRow;
        public Control CopyPlate { get; private set; }

        /// <summary>The plate that names the tool in hand.</summary>
        public HudHeldTool Held => _held;

        /// <summary>The top of what stands at the foot of the screen: the rack, or the plate on it. A panel over them goes above.</summary>
        public float Top => _held.Plate.Visible ? _held.Plate.Position.Y : Panel.Position.Y;

        /// <summary>The hover card, and what it says, for scenarios.</summary>
        public Control HoverCard => _card;
        public string HoverCardName => _cardName?.Text ?? "";
        public string HoverCardCost => _cardCost?.Text ?? "";

        public override void _Ready()
        {
            WorldNode world = WorldNode.Find(this);
            _world = world.Sandbox;
            _build = world.Sandbox.Build;

            int tileCount = world.Sandbox.Placeables.Count + 1;
            float width = tileCount * TileSize + (tileCount - 1) * TileSpacing + 2 * BarPadding;
            float height = TileSize + 2 * BarPadding;

            Panel panel = HudStyle.Plate("BuildMenu");
            panel.Size = new Vector2(width, height);
            panel.MouseFilter = Control.MouseFilterEnum.Stop; // a click between two tiles isn't one on the floor
            AddChild(panel);
            Panel = panel;

            var list = new HBoxContainer
            {
                Position = new Vector2(BarPadding, BarPadding),
                Size = new Vector2(width - 2 * BarPadding, TileSize),
            };
            list.AddThemeConstantOverride("separation", (int)TileSpacing);
            panel.AddChild(list);

            for (int i = 0; i < world.Sandbox.Placeables.Count; i++)
            {
                PlaceableEntry entry = world.Sandbox.Placeables[i];
                PlaceableBuilding prefab = entry.Prefab;
                Button row = MakeRow(BuildMenuLabels.KeyFor(i), BuildMenuLabels.NameFor(entry.Key), entry.ToolPicture);
                row.Pressed += () => Toggle(prefab);
                list.AddChild(row);
                _rows.Add((prefab, row));
            }

            // Last, under the things it undoes: the one tool here that costs nothing.
            _demolishRow = MakeRow(BuildMenuLabels.DemolishKey, BuildMenuLabels.DemolishName, "hud_tool_wrecking_bar");
            _demolishRow.Pressed += ToggleDemolish;
            list.AddChild(_demolishRow);

            Panel copy = HudStyle.Plate("CopyTool");
            copy.Size = new Vector2(TileSize + 2f * BarPadding, height);
            copy.MouseFilter = Control.MouseFilterEnum.Stop;
            AddChild(copy);
            CopyPlate = copy;
            _copyRow = MakeRow("", BuildMenuLabels.CopyName, "hud_tool_copy");
            _copyRow.Position = new Vector2(BarPadding, BarPadding);
            _copyRow.Size = new Vector2(TileSize, TileSize);
            _copyRow.Pressed += () => _world.ToggleCopyTool();
            copy.AddChild(_copyRow);

            _held.Plate.Visible = false;
            _held.Button.Pressed += () => _world.KeepLayout();
            AddChild(_held.Plate);
            BuildHoverCard();
            PlaceBottomCentre();
            GetViewport().SizeChanged += PlaceBottomCentre;
        }

        // --- The pad's names (docs/steam-deck-design.md D7) ------------------------------------

        private readonly Dictionary<Button, (Label label, string hotkey)> _keyLabels = new Dictionary<Button, (Label, string)>();
        private bool _padKeys;

        /// <summary>What a tile's corner shows, for a scenario: its digit, or with the pad nothing (L1 steps the menu) and L2 on Demolish.</summary>
        public string KeyShownOn(Button row) => _keyLabels.TryGetValue(row, out var entry) ? entry.label.Text : "";

        /// <summary>The pad's button for a row on the card: L2 for Demolish, L1 (the menu's step) for the rest; null without the pad.</summary>
        private string PadKey(Button row) =>
            !Settings.KeyNames.Pad ? null : row == _demolishRow ? Settings.KeyNames.PadL2 : Settings.KeyNames.PadL1;

        /// <summary>The tiles' corners follow the device: digits for the keyboard, only Demolish's L2 for the pad.</summary>
        private void ShowKeysFor(bool pad)
        {
            _padKeys = pad;
            foreach (KeyValuePair<Button, (Label label, string hotkey)> entry in _keyLabels)
            {
                entry.Value.label.Text = !pad ? entry.Value.hotkey : entry.Key == _demolishRow ? Settings.KeyNames.PadL2 : "";
            }
        }

        /// <summary>A row click or its key: pick the placeable up, or put it down if held.</summary>
        private void Toggle(PlaceableBuilding prefab)
        {
            if (_build.ActivePrefab == prefab)
            {
                _build.CancelPlacement();
            }
            else
            {
                _build.SetActivePrefab(prefab);
            }
        }

        private void ToggleDemolish()
        {
            if (_build.IsDemolishActive)
            {
                _build.CancelPlacement();
            }
            else
            {
                _build.EnterDemolishMode();
            }
        }

        /// <summary>Whether the menu is drawn: hidden while any full screen is up, as Unity's was.</summary>
        public bool IsBodyVisible => Panel.Visible;

        public override void _UnhandledInput(InputEvent e)
        {
            // The keys belong to the world, not to a full screen (the Workbench and Management
            // have their own uses for a keyboard), so they do nothing while one is open.
            if (ModalScreens.AnyOpen(GetTree()))
            {
                return;
            }
            // The pad (docs/steam-deck-design.md D4): LB steps along the rows, as pressing each
            // row's key in turn would, and LT is X, the wrecking bar.
            if (e.IsActionPressed(PadBindings.BuildNext))
            {
                StepTool();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (e.IsActionPressed(PadBindings.BuildDemolish))
            {
                ToggleDemolish();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (e is not InputEventKey { Pressed: true, Echo: false } key)
            {
                return;
            }

            string pressed = KeyText(key.Keycode != Key.None ? key.Keycode : key.PhysicalKeycode);
            if (pressed == null)
            {
                return;
            }
            if (pressed == BuildMenuLabels.DemolishKey)
            {
                ToggleDemolish();
                GetViewport().SetInputAsHandled();
                return;
            }
            for (int i = 0; i < _rows.Count; i++)
            {
                if (BuildMenuLabels.KeyFor(i) == pressed)
                {
                    Toggle(_rows[i].prefab);
                    GetViewport().SetInputAsHandled();
                    return;
                }
            }
        }

        /// <summary>
        /// The next row's placeable: the first with nothing in hand (or the wrecking bar), the one
        /// after the held one, after the last row the copy tool once it's open, and then empty hands again.
        /// </summary>
        public void StepTool()
        {
            if (_build.Layouts.IsActive)
            {
                _build.CancelPlacement();
                return;
            }
            int held = -1;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_build.ActivePrefab == _rows[i].prefab)
                {
                    held = i;
                }
            }
            if (held + 1 < _rows.Count)
            {
                _build.SetActivePrefab(_rows[held + 1].prefab);
            }
            else if (_build.Layouts.IsOpen)
            {
                _build.Layouts.Take();
            }
            else
            {
                _build.CancelPlacement();
            }
        }

        private static string KeyText(Key key)
        {
            if (key >= Key.Key0 && key <= Key.Key9)
            {
                return ((int)(key - Key.Key0)).ToString();
            }
            switch (key)
            {
                case Key.Minus: return "-";
                case Key.Equal: return "=";
                case Key.X: return BuildMenuLabels.DemolishKey;
                default: return null;
            }
        }

        public override void _Process(double delta)
        {
            using var perf = NodePerf.Measure("node.menu");
            if (Settings.KeyNames.Pad != _padKeys)
            {
                ShowKeysFor(Settings.KeyNames.Pad);
            }
            // Unity's BuildMenuPanel asked HudScreenPolicy every frame: no world HUD over a
            // full screen. HudScreenExclusivityTests' last case is the `management` scenario's.
            Panel.Visible = CopyPlate.Visible = !ModalScreens.AnyOpen(GetTree());
            ShowCopyKey();
            // The row under the mouse, asked of the viewport each frame rather than tracked
            // through enter/exit signals, which a row can miss (headless runs never send them).
            Control under = Panel.Visible ? GetViewport().GuiGetHoveredControl() : null;
            _held.PointAt(under == _held.Button && !InputDevices.PadInUse);
            _hovered = under is Button button && _rowKeys.ContainsKey(button) ? button : null;
            if (InputDevices.PadInUse && Panel.Visible)
            {
                // No pointer with a pad: the card is the held tool's, so LB shows each price in turn.
                // A layout in hand has no card: its price is the plate's, and it changes as it moves.
                _hovered = _build.IsDemolishActive ? _demolishRow : _build.Layouts.IsCopying ? _copyRow : null;
                foreach ((PlaceableBuilding prefab, Button row) in _rows)
                {
                    if (_build.ActivePrefab == prefab)
                    {
                        _hovered = row;
                    }
                }
            }
            RefreshPrices((float)delta);
            foreach ((PlaceableBuilding prefab, Button row) in _rows)
            {
                Highlight(row, _build.ActivePrefab == prefab);
            }
            Highlight(_demolishRow, _build.IsDemolishActive);
            Highlight(_copyRow, _build.Layouts.IsActive);
            RefreshHoverCard();
            ShowHeldTool();
        }

        /// <summary>
        /// Which tiles the player can pay for, and what the plate says, as often as the HUD's other
        /// readouts; and at once when the tool in hand changes.
        /// </summary>
        private void RefreshPrices(float delta)
        {
            _untilRefresh -= delta;
            Layouts.LayoutTool layouts = _build.Layouts;
            object layout = (object)layouts.Stamp ?? (object)layouts.InBox ?? (layouts.IsCopying ? layouts : null);
            if (_untilRefresh > 0f && _shownTool == _build.ActivePrefab && _shownDemolish == _build.IsDemolishActive && _shownLayout == layout
                && _shownSaved == _world.SavedLayouts.Version)
            {
                return;
            }
            _untilRefresh = RefreshSeconds;
            _shownTool = _build.ActivePrefab;
            _shownDemolish = _build.IsDemolishActive;
            _shownLayout = layout;
            _shownSaved = _world.SavedLayouts.Version;
            SetDim(_copyRow, !layouts.IsOpen);
            foreach ((PlaceableBuilding prefab, Button row) in _rows)
            {
                SetDim(row, !_world.Wallet.CanAfford(prefab.Cost));
            }
            _held.Show(HeldTool.For(_world));
        }

        private void SetDim(Button row, bool dim)
        {
            if (dim)
            {
                _tooDear.Add(row);
            }
            else
            {
                _tooDear.Remove(row);
            }
        }

        // The player can put the copy tool on any key. One too wide for the tile's corner is on the card only.
        private void ShowCopyKey()
        {
            string key = Settings.KeyNames.Copy;
            if (_rowKeys[_copyRow] == key)
            {
                return;
            }
            _rowKeys[_copyRow] = key;
            Label corner = _keyLabels[_copyRow].label;
            _keyLabels[_copyRow] = (corner, HudStyle.WidthOf(corner, key) <= KeyRight - 2f ? key : "");
            ShowKeysFor(_padKeys);
        }

        private void ShowHeldTool()
        {
            _held.Plate.Visible = _held.HasTool && Panel.Visible && !_card.Visible;
            if (_held.Plate.Visible)
            {
                Vector2 size = _held.Plate.Size;
                _held.Plate.Position = new Vector2(Mathf.Floor(Panel.Position.X + (Panel.Size.X - size.X) / 2f), Panel.Position.Y - PieceGap - size.Y);
            }
        }

        private void PlaceBottomCentre()
        {
            Vector2 screen = GetViewport().GetVisibleRect().Size;
            Panel.Position = new Vector2((screen.X - Panel.Size.X) / 2f, screen.Y - BottomGap - Panel.Size.Y);
            CopyPlate.Position = new Vector2(Panel.Position.X + Panel.Size.X + PieceGap, Panel.Position.Y);
        }

        private Button MakeRow(string hotkey, string name, string picture)
        {
            var row = new Button
            {
                Name = name.Replace(" ", "").Replace("-", "") + "Row",
                CustomMinimumSize = new Vector2(TileSize, TileSize),
                FocusMode = Control.FocusModeEnum.None,
            };
            // The picture and the key are children: the row's brightness tint is SelfModulate,
            // which would darken them with the tile.
            var texture = GD.Load<Texture2D>("res://art/UI/Hud/" + picture + ".png");
            Vector2 size = texture.GetSize();
            float top = size.Y <= SmallPicture ? Mathf.Floor((TileSize - size.Y) / 2f) : TileSize - PictureFoot - size.Y;
            float left = Mathf.Floor((TileSize - size.X) / 2f);
            row.AddChild(new TextureRect
            {
                Name = "Picture",
                Texture = texture,
                Position = new Vector2(top < KeyFoot ? Mathf.Max(left, KeyRight) : left, top),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
            Label keyLabel = HudStyle.Title("Key", hotkey, TitleInk);
            keyLabel.Position = new Vector2(6f, -1f);
            keyLabel.Size = new Vector2(20f, 22f);
            row.AddChild(keyLabel);
            _keyLabels[row] = (keyLabel, hotkey);

            _rowKeys[row] = hotkey;
            Highlight(row, false);
            return row;
        }

        // What each row was last drawn as. Theme overrides notify and re-lay out the row even
        // when the value is the same, and doing that for every row every frame cost ~3 ms (the
        // perf scenario's node.menu, docs/performance-report-phase3.md); a row is restyled only
        // when its state changes.
        private readonly Dictionary<Button, (bool active, bool hovered, bool dim)> _drawnAs = new Dictionary<Button, (bool, bool, bool)>();

        /// <summary>Whether a tile is drawn as the tool in hand, for a scenario.</summary>
        public bool IsLit(Button row) => _drawnAs.TryGetValue(row, out (bool active, bool hovered, bool dim) drawn) && drawn.active;

        /// <summary>Whether a tile is dimmed, its price being more than the player has; for a scenario.</summary>
        public bool IsDim(Button row) => _drawnAs.TryGetValue(row, out (bool active, bool hovered, bool dim) drawn) && drawn.dim;

        private void Highlight(Button row, bool active)
        {
            bool dim = _tooDear.Contains(row);
            (bool, bool, bool) look = (active, row == _hovered, dim);
            if (_drawnAs.TryGetValue(row, out (bool, bool, bool) drawn) && drawn == look)
            {
                return;
            }
            _drawnAs[row] = look;
            // The two plates are near-identical brass, so brightness carries "which tool".
            // A hovered row lifts a little, so the card beside it is visibly ITS card.
            HudStyle.Face(row, lit: active, pointedAt: row == _hovered, dim);
            row.GetNode<Label>("Key").AddThemeColorOverride("font_color", active ? LitInk : TitleInk);
            // In hand, the plate says what is short, and a faded picture is lost on the lit tile.
            row.GetNode<TextureRect>("Picture").Modulate = dim && !active ? DimPicture : Colors.White;
        }

        // --- The hover card ---------------------------------------------------------------------

        private void BuildHoverCard()
        {
            _card = HudStyle.Plate("HoverCard");
            _card.Visible = false;
            // On a layer of its own above every other one: the guide's arrow and plate (40) and
            // the golem hover card (42) covered it (the user, 2026-11-01:
            // "the quick tip should take priority"). The bar stays on its own low layer.
            var cardLayer = new CanvasLayer { Name = "HoverCardLayer", Layer = 45 };
            AddChild(cardLayer);
            cardLayer.AddChild(_card);

            var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            _cardColumn = column;
            column.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            column.OffsetLeft = HudStyle.Inset;
            column.OffsetRight = -HudStyle.Inset;
            column.OffsetTop = 8f;
            column.OffsetBottom = -8f;
            column.AddThemeConstantOverride("separation", 2);
            _card.AddChild(column);

            _cardName = HudStyle.Title("Name", "", TitleInk);
            _cardText = new Label { Name = "Text", MouseFilter = Control.MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _cardText.AddThemeFontSizeOverride("font_size", HudStyle.SentenceSize);
            _cardText.AddThemeColorOverride("font_color", TextInk);
            _cardCost = new Label { Name = "Cost", MouseFilter = Control.MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _cardCost.AddThemeFontOverride("font", Ugui.Bold);
            _cardCost.AddThemeFontSizeOverride("font_size", HudStyle.SentenceSize);
            // Wrapped labels measure against a width they do not yet have when the card is first
            // laid out; with none they wrap every word and report a card taller than the screen.
            _cardText.CustomMinimumSize = new Vector2(CardWidth - 2f * HudStyle.Inset, 0f);
            _cardCost.CustomMinimumSize = new Vector2(CardWidth - 2f * HudStyle.Inset, 0f);
            column.AddChild(_cardName);
            column.AddChild(_cardText);
            column.AddChild(_cardCost);
        }

        /// <summary>
        /// Refreshed every frame while a row is hovered, so the cost turns from red to amber the
        /// moment the pack and the Post cover it -- not only when the mouse moves.
        /// </summary>
        private void RefreshHoverCard()
        {
            if (_hovered == null || !Panel.Visible || !GodotObject.IsInstanceValid(_hovered))
            {
                _card.Visible = false;
                return;
            }

            string key = PadKey(_hovered) ?? (_rowKeys.TryGetValue(_hovered, out string k) ? k : "");
            if (_hovered == _demolishRow)
            {
                _cardName.Text = $"{BuildMenuLabels.DemolishName}   [{key}]";
                _cardText.Text = BuildMenuLabels.DemolishDescription;
                _cardCost.Text = BuildMenuLabels.DemolishPrice;
                _cardCost.AddThemeColorOverride("font_color", TitleInk);
            }
            else if (_hovered == _copyRow)
            {
                _cardName.Text = $"{BuildMenuLabels.CopyName}   [{key}]";
                _cardText.Text = Settings.TextTokens.Fill(BuildMenuLabels.CopyDescription);
                _cardCost.Text = _build.Layouts.IsOpen ? BuildMenuLabels.CopyPrice : Layouts.LayoutTool.Closed;
                _cardCost.AddThemeColorOverride("font_color", TitleInk);
            }
            else
            {
                PlaceableEntry entry = null;
                for (int i = 0; i < _rows.Count; i++)
                {
                    if (_rows[i].row == _hovered)
                    {
                        entry = _world.Placeables[i];
                        break;
                    }
                }
                if (entry == null)
                {
                    _card.Visible = false;
                    return;
                }
                _cardName.Text = $"{BuildMenuLabels.NameFor(entry.Key)}   [{key}]";
                _cardText.Text = BuildMenuLabels.DescriptionFor(entry.Key);
                _cardCost.Text = BuildMenuLabels.CostLine(entry.Prefab.Cost, _world.Wallet, out bool affordable);
                _cardCost.AddThemeColorOverride("font_color", affordable ? TitleInk : ShortInk);
            }

            // Above the hovered tile, centred on it, kept on screen.
            // A Panel does not grow to its children: size it from the text column (whose wrapped
            // lines settle a frame after the text changes -- a one-frame lag nobody sees).
            _card.Size = new Vector2(CardWidth, Mathf.Max(_cardColumn.GetCombinedMinimumSize().Y + 16f, 56f));
            Rect2 tile = _hovered.GetGlobalRect();
            float right = Mathf.Max(8f, GetViewport().GetVisibleRect().Size.X - 8f - _card.Size.X);
            float x = Mathf.Clamp(tile.Position.X + tile.Size.X / 2f - _card.Size.X / 2f, 8f, right);
            _card.Position = new Vector2(x, Panel.Position.Y - PieceGap - _card.Size.Y);
            _card.Visible = true;
        }
    }
}
