using System.Collections.Generic;
using Godot;
using GolemFactory.Buildings;
using GolemFactory.Economy;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The Crate screen ([I] at a crate, docs/inventory-screens-design.md): the crate and the pack
    /// side by side, a click moving a good across (one; right, ten; Shift, all that fits), Take all
    /// and Fill, whose golems the crate feeds, and its label picker, a checklist that stays open until it is done with. Left of centre, so the guide's plate stays readable over it. Every
    /// rule is Core's <see cref="CrateScreenReadout"/>; this node draws and forwards clicks.
    /// </summary>
    public partial class CrateScreen : CanvasLayer, ICrateScreen, IClosableScreen
    {
        private const string Hud = ManagementScreen.Ui + "Hud/";
        public const string Hint = "Click moves one · Right-click ten · Shift-click what fits";

        private SandboxWorld _world;
        private Control _root;
        private InventoryPanel _cratePanel;
        private InventoryPanel _packPanel;
        private Button _labelButton;
        private Label _labelText;
        private ScrollContainer _picker;
        private GridContainer _pickerGrid;
        private Label _status;
        private Label _feeds;
        private Label _summary;
        private Label _hint;
        private readonly List<(string good, CheckBox button)> _options = new List<(string, CheckBox)>();

        public bool IsOpen { get; private set; }
        public ICrate Crate { get; private set; }
        public bool PickerOpen => _picker.Visible;

        // --- For scenarios ------------------------------------------------------------------
        public Control CratePanel => _cratePanel.Root;
        public Control PackPanel => _packPanel.Root;
        public IReadOnlyDictionary<string, Button> CrateRows => _cratePanel.Rows;
        public IReadOnlyDictionary<string, Button> PackRows => _packPanel.Rows;
        public Button LabelButton => _labelButton;
        public string LabelButtonText => _labelText.Text;
        public Button TakeAllButton { get; private set; }
        public Button FillButton { get; private set; }
        public string FeedsText => _feeds.Text;

        /// <summary>Whether the pack's row for <paramref name="good"/> is marked "needed".</summary>
        public bool MarkedNeeded(string good) =>
            PackRows.TryGetValue(good, out Button row) && row.FindChild("Needed", true, false) is Label { Visible: true };
        public Button CloseButton => _packPanel.CloseButton;
        public Control HintLabel => _hint;
        public ScrollContainer PackView => _packPanel.Scroll;
        public IReadOnlyList<(string good, CheckBox button)> PickerOptions => _options;
        public string Status => _status.Text;
        public string CrateTitle => _cratePanel.Title.Text;

        public override void _EnterTree() => AddToGroup(ModalScreens.GroupName);

        public override void _Ready()
        {
            Layer = 30;
            _world = WorldNode.Find(this).Sandbox;
            Build();
            _root.Visible = false;
            // The pack's rows built now, while the scene loads (any crate's pack column lists the
            // same goods; what a crate changes is updated in place): a first open then builds only
            // the crate's own rows and goods gathered since (D8).
            _packPanel.Render(_world.Inventory.PackRows(null));
            _world.Screens.Register(this);
            _world.ConfigureInventoryScreens(null, this);
        }

        public void Open(ICrate crate)
        {
            if (crate?.Buffer == null)
            {
                return;
            }
            _world.Screens.Opening(this);
            Crate = crate;
            IsOpen = true;
            _status.Text = "";
            ShowPicker(false);
            // No forced rebuild: the panels redraw only what changed, in place where they can (D8).
            _root.Visible = true;
            Refresh();
            PadOpened();
        }

        public void Close()
        {
            IsOpen = false;
            Crate = null;
            _root.Visible = false;
        }

        // The pad's events never reach here while the screen is open (PadProcess reads them).
        public override void _UnhandledInput(InputEvent e)
        {
            if (!IsOpen)
            {
                return;
            }
            if (e.IsActionPressed(BuildCursorNode.CancelAction) && PickerOpen)
            {
                ShowPicker(false);
                GetViewport().SetInputAsHandled();
            }
            else if (e.IsActionPressed(BuildCursorNode.CancelAction) || e.IsActionPressed(PlayerNode.Inventory) || e.IsActionPressed(PlayerNode.Interact))
            {
                Close();
                GetViewport().SetInputAsHandled();
            }
        }

        public override void _Process(double delta)
        {
            if (!IsOpen)
            {
                return;
            }
            // Demolished under the screen: its buffer went with it.
            if (Crate.Buffer == null)
            {
                Close();
                return;
            }
            Refresh();
            PadProcess(delta);
        }

        private void Refresh()
        {
            CrateScreenReadout readout = _world.Inventory;
            _cratePanel.Title.Text = CrateScreenReadout.Title(Crate);
            _cratePanel.Cap.Text = CrateScreenReadout.CapLine(Crate);
            _feeds.Text = readout.FeedsLine(Crate);
            _feeds.AddThemeColorOverride("font_color", _feeds.Text == CrateScreenReadout.FeedsNobody || _feeds.Text == CrateScreenReadout.FeedsNobodyOnLabel ? ManagementScreen.DimInk : ManagementScreen.HeaderInk);
            _labelText.Text = CrateScreenReadout.LabelText(Crate, PickerOpen);
            _labelButton.Disabled = !Crate.CanLabel;
            _labelButton.SelfModulate = Crate.CanLabel ? ManagementScreen.SelectedTab : new Color(0.34f, 0.30f, 0.26f, 1f);
            _labelText.AddThemeColorOverride("font_color", Crate.CanLabel ? ManagementScreen.SelectedTabLabel : ManagementScreen.DimInk);
            _cratePanel.Render(readout.CrateRows(Crate));
            _packPanel.Render(readout.PackRows(Crate));
            _packPanel.Cap.Text = readout.PackCapLine; // live: a pack upgrade raises it
            _summary.Text = readout.PackSummary;
        }

        // --- Clicks ---------------------------------------------------------------------------

        private void TakeClicked(string good, MoveAmount amount) => _status.Text = _world.Inventory.Take(Crate, good, amount);

        private void PutClicked(string good, MoveAmount amount) => _status.Text = _world.Inventory.Put(Crate, good, amount);

        private void ShowPicker(bool show)
        {
            _picker.Visible = show;
            _cratePanel.Scroll.Visible = !show;
            if (show)
            {
                BuildOptions();
                _status.Text = CrateScreenReadout.TickGoods;
            }
            else if (_status.Text == CrateScreenReadout.TickGoods)
            {
                _status.Text = "";
            }
            PadPickerShown(show);
            if (Crate != null)
            {
                _labelText.Text = CrateScreenReadout.LabelText(Crate, show);
            }
        }

        // An unticked box with an outline: the engine's own is near black, lost on this panel.
        private static Texture2D _emptyBox;
        private static Texture2D EmptyBox => _emptyBox ??= DrawEmptyBox();

        private static Texture2D DrawEmptyBox()
        {
            Image box = Image.CreateEmpty(16, 16, false, Image.Format.Rgba8);
            box.FillRect(new Rect2I(1, 1, 14, 14), ManagementScreen.DimInk);
            box.FillRect(new Rect2I(2, 2, 12, 12), Colors.Transparent);
            return ImageTexture.CreateFromImage(box);
        }

        private void BuildOptions()
        {
            _options.Clear();
            foreach (Node child in _pickerGrid.GetChildren())
            {
                _pickerGrid.RemoveChild(child);
                child.QueueFree();
            }
            foreach (string good in _world.Inventory.LabelOptions(Crate))
            {
                // The style of the Settings tab's boxes; the icon beside the tick, then the name.
                var option = new CheckBox
                {
                    Name = "Option",
                    Text = CrateScreenReadout.OptionName(good),
                    TooltipText = CrateScreenReadout.OptionName(good),
                    Icon = good == null ? null : ItemIcons.Load(good),
                    ClipText = true,
                    CustomMinimumSize = new Vector2(172f, 30f),
                    FocusMode = Control.FocusModeEnum.None,
                };
                option.AddThemeConstantOverride("icon_max_width", 22);
                option.AddThemeIconOverride("unchecked", EmptyBox);
                option.AddThemeFontSizeOverride("font_size", 12);
                foreach (string state in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color" })
                {
                    option.AddThemeColorOverride(state, ManagementScreen.ItemNameInk);
                }
                string captured = good;
                option.Pressed += () =>
                {
                    _status.Text = _world.Inventory.ToggleLabel(Crate, captured);
                    ShowTicks();
                };
                _pickerGrid.AddChild(option);
                _options.Add((good, option));
            }
            ShowTicks();
        }

        /// <summary>The ticks as the crate's label has them: one press can change several (Any takes the rest off).</summary>
        private void ShowTicks()
        {
            foreach ((string good, CheckBox box) in _options)
            {
                box.SetPressedNoSignal(CrateScreenReadout.IsLabelled(Crate, good));
            }
        }

        // --- Construction ---------------------------------------------------------------------

        private void Build()
        {
            _root = Ugui.Fill(new Control { Name = "CrateScreen", MouseFilter = Control.MouseFilterEnum.Stop });
            AddChild(_root);
            _root.AddChild(Ugui.Fill(Ugui.Rect("Backdrop", new Color(0.055f, 0.045f, 0.038f, 0.80f))));

            _cratePanel = new InventoryPanel("CratePanel", 114f, null, TakeClicked, 72f); // the pack's Close, at the pair's corner, closes both
            _root.AddChild(Ugui.Place(_cratePanel.Root, 0f, 0.5f, 0f, 0.5f, 140f, 0f, 380f, 520f, 0f, 0.5f));

            _feeds = Ugui.Place(Ugui.Text("Feeds", "", 12, ManagementScreen.HeaderInk), 0f, 1f, 1f, 1f, 0f, -56f, -24f, 18f, 0.5f, 1f);
            _cratePanel.Root.AddChild(_feeds);

            _labelButton = Ugui.Place(ManagementScreen.PlateButton("LabelButton", Hud + "hud_button.png", ManagementScreen.SelectedTab, "", 13, ManagementScreen.SelectedTabLabel, bold: false),
                0f, 1f, 1f, 1f, 0f, -78f, -24f, 28f, 0.5f, 1f);
            _labelText = _labelButton.GetNode<Label>("Label");
            _labelButton.Pressed += () => ShowPicker(!PickerOpen);
            _cratePanel.Root.AddChild(_labelButton);

            _picker = Ugui.Place(new ScrollContainer { Name = "LabelPicker", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, Visible = false },
                0f, 0f, 1f, 1f, 0f, -21f, -16f, -186f, 0.5f, 0.5f);
            // 2 x 172 + 4 = 348 of the rect's 364: centred, and level with the rows' margin.
            var pickerMargin = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            pickerMargin.AddThemeConstantOverride("margin_left", 8);
            pickerMargin.AddThemeConstantOverride("margin_top", 4);
            _picker.AddChild(pickerMargin);
            _pickerGrid = new GridContainer { Name = "Options", Columns = PickerColumns };
            _pickerGrid.AddThemeConstantOverride("h_separation", 4);
            _pickerGrid.AddThemeConstantOverride("v_separation", 2);
            pickerMargin.AddChild(_pickerGrid);
            _cratePanel.Root.AddChild(_picker);

            // The blank plate, not the spec's accept sprite: 9-sliced, the accept's tick stretched
            // into a stroke through "Take all" (seen in the frames).
            TakeAllButton = Ugui.Place(ManagementScreen.PlateButton("TakeAllButton", Hud + "hud_button.png", new Color(0.80f, 0.62f, 0.32f), "Take all", 13, ManagementScreen.SelectedTabLabel, bold: true),
                0f, 0f, 0f, 0f, 12f, 12f, 110f, 30f, 0f, 0f);
            TakeAllButton.Pressed += () => _status.Text = _world.Inventory.TakeAll(Crate);
            _cratePanel.Root.AddChild(TakeAllButton);

            _status = Ugui.Place(Ugui.Text("Status", "", 12, ManagementScreen.HeaderInk), 0f, 0f, 1f, 0f, 0f, 48f, -24f, 18f, 0.5f, 0f);
            _cratePanel.Root.AddChild(_status);

            _packPanel = new InventoryPanel("PackPanel", 64f, Close, PutClicked, 72f);
            _root.AddChild(Ugui.Place(_packPanel.Root, 0f, 0.5f, 0f, 0.5f, 536f, 0f, 380f, 520f, 0f, 0.5f));
            _packPanel.Title.Text = CrateScreenReadout.PackTitle;
            _summary = Ugui.Place(Ugui.Text("Summary", "", 12, ManagementScreen.DimInk), 0f, 0f, 1f, 0f, -61f, 12f, -146f, 30f, 0.5f, 0f);
            _packPanel.Root.AddChild(_summary);
            _hint = Ugui.Place(Ugui.Text("Hint", Hint, 12, ManagementScreen.DimInk), 0f, 0f, 1f, 0f, 0f, 48f, -24f, 18f, 0.5f, 0f);
            _packPanel.Root.AddChild(_hint);

            // Take all's opposite, at the pack's far corner as Take all is at the crate's.
            FillButton = Ugui.Place(ManagementScreen.PlateButton("FillButton", Hud + "hud_button.png", new Color(0.80f, 0.62f, 0.32f), CrateScreenReadout.FillButton, 13, ManagementScreen.SelectedTabLabel, bold: true),
                1f, 0f, 1f, 0f, -12f, 12f, 110f, 30f, 1f, 0f);
            FillButton.Pressed += () => _status.Text = _world.Inventory.Fill(Crate);
            _packPanel.Root.AddChild(FillButton);

            _pad = new PadFocus(_root) { Default = DefaultStop };
        }
    }
}
