using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.Layouts;
using GolemFactory.UI;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The Patents tab's second list: the layouts the player kept (docs/layouts-design.md §5), each with
    /// its drawing, its name, what it costs, and Use, Rename and Delete.
    ///
    /// <para>
    /// The name is the game's one text field. Enter keeps what's typed, and so does anything else the
    /// player goes on to do; Escape lets it go. By pad, A keeps it and B lets it go.
    /// </para>
    /// </summary>
    public partial class ManagementScreen
    {
        private static readonly Vector2 DrawingSize = new Vector2(120f, 84f);
        private static readonly Color DeleteTint = new Color(0.55f, 0.22f, 0.18f);
        private static readonly Color PlainTint = new Color(0.80f, 0.62f, 0.32f);

        /// <summary>A kept layout's row, for scenarios too.</summary>
        public sealed class LayoutRow
        {
            public SavedLayout Saved { get; init; }
            public Label Name { get; init; }
            public Label About { get; init; }
            public LineEdit Field { get; init; }
            public Button Use { get; init; }
            public Button Rename { get; init; }
            public Button Delete { get; init; }
            public string DeleteText => Delete.GetNode<Label>("Label").Text;
        }

        private readonly List<LayoutRow> _layoutRows = new List<LayoutRow>();
        private VBoxContainer _layouts;
        private LayoutPictures _pictures;
        private int _renderedLayouts = -1;
        private LayoutRow _armedRow;
        private LayoutRow _typingRow;
        private bool _openingKeyDown;

        private SavedLayouts SavedLayouts => _world.Sandbox.SavedLayouts;

        public IReadOnlyList<LayoutRow> LayoutRows => _layoutRows;
        public Control LayoutList => _layouts;

        /// <summary>The row whose name is being typed, or null.</summary>
        public LayoutRow TypingRow => _typingRow;

        /// <summary>Opens on <paramref name="saved"/>'s row with its name ready to type over.</summary>
        public void OpenToName(SavedLayout saved)
        {
            Open();
            SelectTab(ManagementTab.Patents);
            RefreshPatents();
            RefreshLayouts();
            LayoutRow row = _layoutRows.FirstOrDefault(r => r.Saved == saved);
            if (row != null)
            {
                StartTyping(row);
            }
        }

        private void RefreshLayouts()
        {
            if (_renderedLayouts == SavedLayouts.Version)
            {
                return;
            }
            _renderedLayouts = SavedLayouts.Version;
            // A new name is written in place: the button pressed next is still there to press.
            if (_layoutRows.Count > 0 && _layoutRows.Select(r => r.Saved).SequenceEqual(SavedLayouts.All))
            {
                _layoutRows.ForEach(r => r.Name.Text = r.Saved.Name);
                return;
            }
            StopTyping(keep: false);
            _armedRow = null;
            _layoutRows.Clear();
            foreach (Node child in _layouts.GetChildren())
            {
                child.QueueFree();
            }
            _layouts.AddChild(ListHeading(LayoutBrowser.Heading));
            if (SavedLayouts.All.Count == 0)
            {
                _layouts.AddChild(ListMessage(LayoutBrowser.NoLayoutsMessage));
                return;
            }
            _pictures ??= new LayoutPictures(_world.Sandbox);
            foreach (SavedLayout saved in SavedLayouts.All)
            {
                _layouts.AddChild(MakeRow(saved));
            }
        }

        private Control MakeRow(SavedLayout saved)
        {
            Panel plate = Row(DrawingSize.Y + 8f, new StyleBoxFlat { BgColor = RowTint });
            plate.Name = "Layout";
            plate.MouseFilter = Control.MouseFilterEnum.Pass;
            HBoxContainer line = RowLine(plate);
            line.AddThemeConstantOverride("separation", 12);
            var drawing = new LayoutThumbnail(saved.Layout, _pictures, DrawingSize) { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            line.AddChild(drawing);

            var text = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Pass };
            text.AddThemeConstantOverride("separation", 4);
            Label name = Ugui.Text("Name", saved.Name, 16, ItemNameInk, bold: true);
            name.CustomMinimumSize = new Vector2(0f, 26f);
            text.AddChild(name);
            LineEdit field = NameField();
            text.AddChild(field);
            Label about = Ugui.Text("About", LayoutBrowser.Describe(saved.Layout, _world.Sandbox.Wallet.CostsWaived), 13, DimInk);
            about.CustomMinimumSize = new Vector2(0f, 20f);
            text.AddChild(about);
            line.AddChild(text);

            var row = new LayoutRow
            {
                Saved = saved,
                Name = name,
                About = about,
                Field = field,
                Use = RowButton(line, LayoutBrowser.Use, "hud_button_accept.png", PlainTint, SelectedTabLabel),
                Rename = RowButton(line, LayoutBrowser.Rename, "hud_button.png", PlainTint, SelectedTabLabel),
                Delete = RowButton(line, LayoutBrowser.Delete, "hud_button_close.png", DeleteTint, Colors.White),
            };
            row.Use.Pressed += () => Use(saved);
            row.Rename.Pressed += () => StartTyping(row);
            row.Delete.Pressed += () => Delete(row);
            field.TextSubmitted += _ => StopTyping(keep: true);
            _layoutRows.Add(row);
            return plate;
        }

        private static Button RowButton(Control line, string label, string sprite, Color tint, Color ink)
        {
            Button button = PlateButton(label + "Button", Ui + "Hud/" + sprite, tint, label, 13, ink, bold: true);
            button.CustomMinimumSize = new Vector2(84f, 30f);
            button.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            button.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
            line.AddChild(button);
            return button;
        }

        private static LineEdit NameField()
        {
            var field = new LineEdit
            {
                Name = "Field",
                Visible = false,
                MaxLength = SavedLayouts.NameLength,
                CustomMinimumSize = new Vector2(300f, 26f),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
                ContextMenuEnabled = false,
                SelectAllOnFocus = true,
            };
            field.AddThemeFontSizeOverride("font_size", 16);
            field.AddThemeColorOverride("font_color", QuantityInk);
            var box = new StyleBoxFlat { BgColor = new Color(0.05f, 0.04f, 0.03f, 1f), BorderColor = SelectedTab, ContentMarginLeft = 8f, ContentMarginRight = 8f };
            box.SetBorderWidthAll(1);
            field.AddThemeStyleboxOverride("normal", box);
            field.AddThemeStyleboxOverride("focus", box);
            return field;
        }

        private void Use(SavedLayout saved)
        {
            Close();
            _world.Sandbox.Build.Layouts.Hold(saved.Layout);
        }

        // The first press asks, as a save slot's does: a layout is an evening's work, and undo doesn't cover it.
        private void Delete(LayoutRow row)
        {
            if (_armedRow == row)
            {
                SavedLayouts.Delete(row.Saved);
                return;
            }
            DisarmLayout();
            _armedRow = row;
            Arm(row, true);
        }

        private void DisarmLayout()
        {
            if (_armedRow != null)
            {
                Arm(_armedRow, false);
                _armedRow = null;
            }
        }

        private static void Arm(LayoutRow row, bool armed)
        {
            Label label = row.Delete.GetNode<Label>("Label");
            label.Text = armed ? LayoutBrowser.DeleteArmed : LayoutBrowser.Delete;
            label.AddThemeColorOverride("font_color", armed ? SelectedTabLabel : Colors.White);
            row.Delete.SelfModulate = armed ? NearFullFill with { A = 1f } : DeleteTint;
        }

        // --- The name -------------------------------------------------------------------------------

        private void StartTyping(LayoutRow row)
        {
            StopTyping(keep: true);
            DisarmLayout();
            _typingRow = row;
            row.Name.Visible = false;
            row.Field.Visible = true;
            row.Field.Text = row.Saved.Name;
            row.Field.GrabFocus();
            row.Field.SelectAll();
            _openingKeyDown = true;
            ShowRow(row);
        }

        // A row built this frame has no place yet, so the list scrolls to it on the next.
        private async void ShowRow(LayoutRow row)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (_typingRow == row && _tabContent[ManagementTab.Patents].GetNodeOrNull<ScrollContainer>("Scroll") is ScrollContainer scroll)
            {
                scroll.EnsureControlVisible(row.Use.GetParent<Control>());
            }
        }

        private void StopTyping(bool keep)
        {
            if (_typingRow == null)
            {
                return;
            }
            LayoutRow row = _typingRow;
            _typingRow = null;
            if (keep)
            {
                SavedLayouts.Rename(row.Saved, row.Field.Text);
            }
            row.Name.Text = row.Saved.Name;
            row.Field.ReleaseFocus();
            row.Field.Visible = false;
            row.Name.Visible = true;
        }

        /// <summary>Before the field and the screen's own keys: what ends the typing. Returns whether it took the event.</summary>
        private bool TypingInput(InputEvent e)
        {
            if (_typingRow == null)
            {
                return false;
            }
            if (e is InputEventKey key)
            {
                // The key that opened the screen, still held, repeats into the field.
                if (key.Echo && _openingKeyDown)
                {
                    return true;
                }
                _openingKeyDown = false;
                if (key.Pressed && (key.Keycode == Key.Escape || key.Keycode == Key.Tab))
                {
                    StopTyping(keep: key.Keycode == Key.Tab);
                    return true;
                }
            }
            else if (e is InputEventMouseButton { Pressed: true } click && !_typingRow.Field.GetGlobalRect().HasPoint(click.Position))
            {
                StopTyping(keep: true); // and the click goes on to what it's on
            }
            return false;
        }

        // --- Small builders ---------------------------------------------------------------------------

        private static Label ListHeading(string text)
        {
            Label heading = Ugui.Text("Heading", text, 15, HeaderInk, bold: true);
            heading.CustomMinimumSize = new Vector2(0f, 30f);
            return heading;
        }

        private static Label ListMessage(string text)
        {
            Label message = Ugui.Text("Message", text, 13, DimInk);
            message.CustomMinimumSize = new Vector2(0f, 40f);
            message.VerticalAlignment = VerticalAlignment.Top;
            return message;
        }
    }
}
