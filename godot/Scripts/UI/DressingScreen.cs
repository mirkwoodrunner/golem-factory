using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.Civic;
using GolemFactory.Compat;
using GolemFactory.Contracts;
using GolemFactory.UI;
using GolemFactory.World;
using Color = Godot.Color;
using Vector2 = Godot.Vector2;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// "Dress the city" (docs/city-dressing-design.md §3): from the City Office's notice, or, in
    /// Creative, [E] at the office itself. The plots by place on the left of the panel, the
    /// selected one's pieces on the right, and the city undimmed beside it with the camera on the
    /// plot. Every rule is Core's <see cref="DressingPanel"/>; this node draws it and forwards
    /// clicks. The plots never change, so their rows are built once and rewritten in place.
    /// </summary>
    public partial class DressingScreen : CanvasLayer, IDressingScreen, IClosableScreen
    {
        private const string Hud = ManagementScreen.Ui + "Hud/";
        private const float PanelLeft = 140f, PanelWidth = 520f;
        private const float DimAlpha = 0.5f;
        private static readonly Color RowHover = new Color(1f, 1f, 1f, 0.09f);
        private static readonly Color RowSelected = new Color(0.85f, 0.66f, 0.32f, 0.25f);
        private static readonly Color CardStanding = new Color(0.85f, 0.66f, 0.32f, 0.18f);

        private sealed class PlotRow
        {
            public DressingSite Site;
            public Button Button;
            public Label Detail;
            public Label Price;
        }

        private sealed class Card
        {
            public DressingPiece Piece;
            public Button Button;
            public TextureRect Picture;
            public Label Price;
        }

        private SandboxWorld _world;
        private Control _root;
        private Control _panel;
        private Label _count;
        private Label _plotName;
        private Label _note;
        private Label _status;
        private VBoxContainer _content;
        private VBoxContainer _pieces;
        private ScrollContainer _scroll;
        private readonly List<PlotRow> _rows = new List<PlotRow>();
        private readonly List<Card> _cards = new List<Card>();
        private DressingSite _shown;
        private bool _scrollToSelected;

        public bool IsOpen { get; private set; }

        private DressingPanel Panel => _world.DressingPanel;

        // --- For scenarios ------------------------------------------------------------------
        public Control PanelControl => _panel;
        public string CountLine => _count.Text;
        public string Status => _status.Text;
        public string Note => _note.Text;
        public DressingSite Selected => Panel.Selected;
        public Button PlotButton(DressingSite site) => _rows.Find(r => r.Site == site)?.Button;
        public Button PieceButton(int index) => index < _cards.Count ? _cards[index].Button : null;
        public string PieceLine(int index) => index < _cards.Count ? _cards[index].Price.Text : null;
        public string PlotLine(DressingSite site) => _rows.Find(r => r.Site == site)?.Detail.Text;

        /// <summary>Every label the panel draws, for the scenario's id and glyph checks.</summary>
        public IEnumerable<string> DrawnText =>
            _root.FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.IsVisibleInTree()).Select(l => l.Text);

        public static DressingScreen Find(Node from) => from.GetTree().Root.FindChild("DressingScreen", true, false) as DressingScreen;

        public override void _EnterTree() => AddToGroup(ModalScreens.GroupName);

        public override void _Ready()
        {
            Layer = 30;
            _world = WorldNode.Find(this).Sandbox;
            Build();
            _root.Visible = false;
            _world.Screens.Register(this);
            _world.ConfigureDressingScreen(this);
        }

        public void Open()
        {
            _world.Screens.Opening(this);
            IsOpen = true;
            _status.Text = "";
            _root.Visible = true;
            Panel.Open();
            _scrollToSelected = true;
            if (GetViewport().GetCamera2D() is CameraRigNode rig)
            {
                // The middle of what the panel leaves clear.
                rig.PlaceScreenOffset = (PanelLeft + PanelWidth) / 2f;
            }
            Look();
            Refresh();
            PadOpened();
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            IsOpen = false;
            _root.Visible = false;
            _world.Camera.LeavePlace();
            CityDressingView.Find(this)?.ShowPlots(null, show: false);
        }

        public override void _UnhandledInput(InputEvent e)
        {
            if (!IsOpen)
            {
                return;
            }
            if (e.IsActionPressed(BuildCursorNode.CancelAction) || e.IsActionPressed(PlayerNode.Inventory) || e.IsActionPressed(PlayerNode.Interact))
            {
                Close();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (e is not InputEventKey { Pressed: true } key)
            {
                return;
            }
            if (key.IsActionPressed(PlayerNode.MoveUp, allowEcho: true) || key.IsActionPressed(PlayerNode.MoveDown, allowEcho: true))
            {
                Panel.Step(key.IsActionPressed(PlayerNode.MoveUp, allowEcho: true) ? -1 : 1);
                _scrollToSelected = true;
                _status.Text = "";
                Look();
                GetViewport().SetInputAsHandled();
            }
            else if (!key.Echo && (key.PhysicalKeycode == Key.Enter || key.PhysicalKeycode == Key.KpEnter))
            {
                _status.Text = Panel.ChooseNext();
                GetViewport().SetInputAsHandled();
            }
        }

        public override void _Process(double delta)
        {
            if (IsOpen)
            {
                Refresh();
                PadProcess(delta);
            }
        }

        private void Select(DressingSite site)
        {
            if (site == null || site == Panel.Selected)
            {
                return;
            }
            Panel.Select(site);
            _status.Text = "";
            Look();
        }

        private void Choose(DressingPiece piece) => _status.Text = Panel.Choose(piece);

        // The camera to the selected plot, a little above its feet, where its piece stands.
        private void Look()
        {
            if (Panel.Selected is DressingSite site)
            {
                _world.Camera.LookAtPlace(new Compat.Vector2(site.Cell.x, site.Cell.y + 0.5f));
            }
        }

        // A click on the ground picks the plot there, as its row does.
        private void OnGroundInput(InputEvent e)
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
            {
                return;
            }
            Vector2 world = GetViewport().GetCanvasTransform().AffineInverse() * click.GlobalPosition;
            Vector2Int cell = GridConversions.WorldToCell(world);
            DressingSite site = _world.Dressing.Sites.FirstOrDefault(s => s.Cells.Contains(cell));
            if (site != null)
            {
                Select(site);
                _scrollToSelected = true;
            }
        }

        private void Refresh()
        {
            _count.Text = Panel.CountLine;
            IReadOnlyList<DressingRow> rows = Panel.Rows();
            for (int i = 0; i < _rows.Count; i++)
            {
                PlotRow row = _rows[i];
                row.Detail.Text = rows[i].Detail;
                row.Price.Text = rows[i].Price;
                row.Detail.AddThemeColorOverride("font_color", rows[i].Site.Piece != null ? ManagementScreen.ItemNameInk : ManagementScreen.DimInk);
                Style(row.Button, row.Site == Panel.Selected ? RowSelected : ManagementScreen.RowTint, RowHover);
                if (_scrollToSelected && row.Site == Panel.Selected && row.Button.Size.Y > 0f)
                {
                    if (i == 0)
                    {
                        _scroll.ScrollVertical = 0; // with its heading
                    }
                    else
                    {
                        _scroll.EnsureControlVisible(row.Button);
                    }
                    _scrollToSelected = false;
                }
            }
            if (_shown != Panel.Selected)
            {
                _shown = Panel.Selected;
                BuildCards();
            }
            _plotName.Text = _shown?.Plot.plotName ?? "";
            _note.Text = Panel.SelectedNote;
            IReadOnlyList<DressingChoice> choices = Panel.Choices();
            for (int i = 0; i < _cards.Count; i++)
            {
                DressingChoice choice = choices[i];
                Card card = _cards[i];
                card.Price.Text = choice.Price;
                bool live = choice.Enabled || choice.Standing;
                card.Picture.Modulate = new Color(1f, 1f, 1f, live ? 1f : DimAlpha);
                card.Price.AddThemeColorOverride("font_color",
                    choice.Standing ? ManagementScreen.HeaderInk : live ? ManagementScreen.QuantityInk : ManagementScreen.DimInk);
                Style(card.Button, choice.Standing ? CardStanding : ManagementScreen.RowTint, RowHover);
            }
            CityDressingView.Find(this)?.ShowPlots(Panel.Selected, show: true);
        }

        // --- Construction ---------------------------------------------------------------------

        private static readonly Dictionary<Color, StyleBoxFlat> Plates = new Dictionary<Color, StyleBoxFlat>();

        private static StyleBoxFlat Plate(Color tint)
        {
            if (!Plates.TryGetValue(tint, out StyleBoxFlat plate))
            {
                plate = Plates[tint] = new StyleBoxFlat { BgColor = tint };
            }
            return plate;
        }

        private static void Style(Button button, Color normal, Color hover)
        {
            StyleBoxFlat plate = Plate(normal);
            if (button.GetThemeStylebox("normal") != plate)
            {
                button.AddThemeStyleboxOverride("normal", plate);
                button.AddThemeStyleboxOverride("hover", Plate(normal == ManagementScreen.RowTint ? hover : normal));
                button.AddThemeStyleboxOverride("pressed", Plate(RowSelected));
                button.AddThemeStyleboxOverride("focus", Plate(Colors.Transparent));
            }
        }

        private static Button FlatButton(string name, float height)
        {
            var button = new Button { Name = name, CustomMinimumSize = new Vector2(0f, height), FocusMode = Control.FocusModeEnum.None };
            Style(button, ManagementScreen.RowTint, RowHover);
            return button;
        }

        private static TextureRect Picture(string sprite, Vector2 size) => new TextureRect
        {
            Name = "Picture",
            CustomMinimumSize = size,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Texture = GD.Load<Texture2D>("res://art/" + sprite + ".png"),
        };

        private void BuildCards()
        {
            foreach (Card old in _cards)
            {
                _pieces.RemoveChild(old.Button);
                old.Button.QueueFree();
            }
            _cards.Clear();
            foreach (DressingPiece piece in _shown?.Kind.pieces ?? new List<DressingPiece>())
            {
                Button button = FlatButton("Piece", 142f);
                button.Pressed += () => Choose(piece);
                var card = new Card { Piece = piece, Button = button, Picture = Picture(piece.sprite, new Vector2(0f, 96f)) };
                VBoxContainer column = Ugui.Fill(new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center });
                column.AddThemeConstantOverride("separation", 0);
                column.AddChild(card.Picture);
                column.AddChild(Ugui.Text("Label", piece.pieceName, 14, ManagementScreen.ItemNameInk, align: 2, bold: true));
                card.Price = Ugui.Text("Price", "", 12, ManagementScreen.QuantityInk, align: 2);
                column.AddChild(card.Price);
                button.AddChild(column);
                _pieces.AddChild(button);
                _cards.Add(card);
            }
        }

        private void BuildRows()
        {
            string place = null;
            foreach (DressingRow data in Panel.Rows())
            {
                DressingSite site = data.Site;
                if (site.Plot.place != place)
                {
                    place = site.Plot.place;
                    Label heading = Ugui.Text("Place", place, 13, ManagementScreen.HeaderInk, bold: true);
                    heading.CustomMinimumSize = new Vector2(0f, 24f);
                    _content.AddChild(heading);
                }
                Button button = FlatButton("Plot", 38f);
                button.Pressed += () => Select(site);
                HBoxContainer line = ManagementScreen.RowLine(button);
                line.MouseFilter = Control.MouseFilterEnum.Ignore;
                var words = new VBoxContainer { Name = "Words", MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
                words.AddThemeConstantOverride("separation", -2);
                words.AddChild(Ugui.Text("Label", data.Label, 13, ManagementScreen.ItemNameInk, bold: true));
                var row = new PlotRow
                {
                    Site = site,
                    Button = button,
                    Detail = Ugui.Text("Detail", "", 12, ManagementScreen.DimInk),
                    Price = Ugui.Text("Price", "", 12, ManagementScreen.QuantityInk, align: 4),
                };
                words.AddChild(row.Detail);
                line.AddChild(ManagementScreen.Flex(words));
                line.AddChild(ManagementScreen.Fixed(row.Price, 76f));
                _content.AddChild(button);
                _rows.Add(row);
            }
        }

        private void Build()
        {
            // No backdrop: the city is what the panel is about. The root still takes the clicks.
            _root = Ugui.Fill(new Control { Name = "DressingScreen", MouseFilter = Control.MouseFilterEnum.Stop });
            _root.GuiInput += OnGroundInput;
            AddChild(_root);

            _panel = new Control { Name = "DressingPanel", MouseFilter = Control.MouseFilterEnum.Stop };
            _root.AddChild(Ugui.Place(_panel, 0f, 0.5f, 0f, 0.5f, PanelLeft, 0f, PanelWidth, 640f, 0f, 0.5f));
            _panel.AddChild(Ugui.Fill(Ugui.Image("Plate", Ugui.NineSlice(Hud + "hud_panel_plain.png", 8), new Color(0.13f, 0.11f, 0.09f))));

            _panel.AddChild(Ugui.Place(Ugui.Text("Kicker", ContractText.OfficeName, 12, ManagementScreen.DimInk), 0f, 1f, 1f, 1f, 16f, -12f, -100f, 18f, 0f, 1f));
            _panel.AddChild(Ugui.Place(Ugui.Text("Title", DressingPanel.Title, 18, ManagementScreen.HeaderInk, bold: true), 0f, 1f, 1f, 1f, 16f, -30f, -100f, 26f, 0f, 1f));
            _count = Ugui.Place(Ugui.Text("Count", "", 13, ManagementScreen.QuantityInk), 0f, 1f, 1f, 1f, 16f, -56f, -32f, 20f, 0f, 1f);
            _panel.AddChild(_count);

            Button closeButton = Ugui.Place(ManagementScreen.PlateButton("CloseButton", Hud + "hud_button_close.png", new Color(0.35f, 0.10f, 0.10f), "Close", 12, Colors.White, bold: false),
                1f, 1f, 1f, 1f, -10f, -8f, 60f, 24f, 1f, 1f);
            closeButton.Pressed += Close;
            _panel.AddChild(closeButton);

            // The plots, left: 84 from the top to 62 from the bottom, over the status and the keys.
            _scroll = Ugui.Place(new ScrollContainer { Name = "Scroll", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled },
                0f, 0f, 0f, 1f, 12f, -11f, 280f, -146f, 0f, 0.5f);
            _panel.AddChild(_scroll);
            _content = new VBoxContainer { Name = "Content", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            _content.AddThemeConstantOverride("separation", 3);
            _scroll.AddChild(_content);
            BuildRows();

            // The selected plot's pieces, right: three at most, one above the other.
            _plotName = Ugui.Place(Ugui.Text("PlotName", "", 14, ManagementScreen.HeaderInk, align: 2, bold: true), 1f, 1f, 1f, 1f, -12f, -84f, 204f, 22f, 1f, 1f);
            _panel.AddChild(_plotName);
            _pieces = Ugui.Place(new VBoxContainer { Name = "Pieces" }, 1f, 1f, 1f, 1f, -12f, -108f, 204f, 432f, 1f, 1f);
            _pieces.AddThemeConstantOverride("separation", 3);
            _panel.AddChild(_pieces);
            _note = Ugui.Place(Ugui.Text("Note", "", 12, ManagementScreen.DimInk, align: 2), 1f, 1f, 1f, 1f, -12f, -542f, 204f, 36f, 1f, 1f);
            _note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _panel.AddChild(_note);

            _status = Ugui.Place(Ugui.Text("Status", "", 13, ManagementScreen.HeaderInk), 0f, 0f, 1f, 0f, 0f, 32f, -32f, 22f, 0.5f, 0f);
            _panel.AddChild(_status);
            _keys = Ugui.Place(Ugui.Text("Keys", "", 12, ManagementScreen.DimInk), 0f, 0f, 1f, 0f, 0f, 10f, -32f, 20f, 0.5f, 0f);
            _panel.AddChild(_keys);
        }

        private Label _keys;
    }
}
