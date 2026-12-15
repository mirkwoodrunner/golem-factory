using GolemFactory.Settings;
using Godot;
using GolemFactory.Economy;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The Pack screen ([I] away from a crate, docs/inventory-screens-design.md): what the player
    /// carries, one row a good against the pack's cap. Goods move at a crate, on the Crate screen;
    /// from here they can only be thrown away (Discard, 2026-11-26), and put back with Undo until
    /// the screen closes (2026-12-15).
    /// </summary>
    public partial class PackScreen : CanvasLayer, IPackScreen, IClosableScreen
    {
        private Label _hint;

        /// <summary>The hint as drawn.</summary>
        public string HintText => _hint?.Text ?? "";

        public static string Hint => $"Stand at a crate and press {KeyNames.Inventory} to fill it from here.";

        /// <summary>The hint with the pad in use: Y opens a crate as I does.</summary>
        public const string PadHint = "Stand at a crate and press Y to fill it from here.";

        /// <summary>The hint while discarding.</summary>
        public const string DiscardHint = "Click throws one away · Right-click ten · Shift-click all";

        /// <summary>The hint while discarding, with the pad in use.</summary>
        public const string DiscardPadHint = "A throws one away · R1 ten · X all of it";

        private Button _discard;
        private Button _discardAll;
        private Button _undo;
        private bool _threwAway; // something went since the screen opened: Undo stays up till it closes
        private bool _discarding;
        private bool _discardAllArmed;
        private double _sinceDiscardAll; // seconds since Discard all was last pressed
        private readonly System.Collections.Generic.HashSet<string> _discarded = new System.Collections.Generic.HashSet<string>(); // goods clicked since Discard went on
        private string _status;

        /// <summary>Whether a row's click throws goods away.</summary>
        public bool Discarding => _discarding;

        public Button DiscardToggle => _discard;
        public Button DiscardAllButton => _discardAll;
        public Button UndoButton => _undo;

        private SandboxWorld _world;
        private Control _root;
        private InventoryPanel _panel;
        private Label _summary;

        public bool IsOpen { get; private set; }

        // --- For scenarios ------------------------------------------------------------------
        public System.Collections.Generic.IReadOnlyDictionary<string, Button> Rows => _panel.Rows;
        public System.Collections.Generic.IReadOnlyDictionary<string, Button> PostRows => _panel.PostRows;
        public string CapText => _panel.Cap.Text;

        public override void _EnterTree() => AddToGroup(ModalScreens.GroupName);

        public override void _Ready()
        {
            Layer = 30;
            _world = WorldNode.Find(this).Sandbox;
            Build();
            _root.Visible = false;
            // The rows built now, while the scene loads: a first open then only adds the goods
            // gathered since (InventoryPanel keeps a good's row), not a row for every good (D8).
            Refresh();
            _world.Screens.Register(this);
            _world.ConfigureInventoryScreens(this, null);
        }

        public void Open()
        {
            _world.Screens.Opening(this);
            IsOpen = true;
            // No forced rebuild: the panel redraws only what changed, in place where it can (D8).
            _root.Visible = true;
            Refresh();
            _pad.Reset();
            _padOpenedFrame = Engine.GetProcessFrames();
        }

        public void Close()
        {
            SetDiscarding(false);
            _world.Inventory.ForgetDiscards();
            _threwAway = false;
            IsOpen = false;
            _root.Visible = false;
        }

        // The pad's events never reach here while the screen is open (PadProcess reads them).
        public override void _UnhandledInput(InputEvent e)
        {
            if (IsOpen && (e.IsActionPressed(BuildCursorNode.CancelAction) || e.IsActionPressed(PlayerNode.Inventory) || e.IsActionPressed(PlayerNode.Interact)))
            {
                Close();
                GetViewport().SetInputAsHandled();
            }
        }

        public override void _Process(double delta)
        {
            if (IsOpen)
            {
                _sinceDiscardAll += delta;
                Refresh();
                PadProcess(delta);
            }
        }

        // --- The pad (docs/steam-deck-design.md D6) --------------------------------------------
        // The ring walks Discard, Discard all (while discarding), Undo (once something went) and the
        // rows, scrolling a long pack. A presses a button; on a row, A throws one away, R1 ten and X
        // all of it while discarding, and
        // otherwise A closes, as E does. B or Y closes, as Escape or I does.

        public const string StopRow = "Row";
        public const string StopDiscard = "Discard";
        public const string StopDiscardAll = "DiscardAll";
        public const string StopUndo = "Undo";

        private PadFocus _pad;
        private ulong _padOpenedFrame;

        public bool PadRingVisible => _pad.RingVisible;
        public Rect2 PadRingRect => _pad.RingRect;
        public string PadFocusKind => _pad.Kind;
        public int PadFocusIndex => _pad.Index;
        public System.Collections.Generic.IReadOnlyList<(string good, Button row)> RowsInOrder => _panel.OrderedRows;
        public ScrollContainer RowsView => _panel.Scroll;

        /// <summary>While the screen is open every pad event is its own, read by polling in <see cref="PadProcess"/>.</summary>
        public override void _Input(InputEvent e)
        {
            if (IsOpen && (e is InputEventJoypadButton || e is InputEventJoypadMotion))
            {
                GetViewport().SetInputAsHandled();
            }
        }

        private void PadProcess(double delta)
        {
            if (!InputDevices.PadInUse)
            {
                _pad.Hide();
                return;
            }
            // The Y that opened the pack is still "just pressed" in the frame it opens.
            bool opening = Engine.GetProcessFrames() <= _padOpenedFrame + 1;
            if (!opening && (Input.IsActionJustPressed(BuildCursorNode.CancelAction) || Input.IsActionJustPressed(PlayerNode.Inventory)))
            {
                Close();
                return;
            }
            if (!opening && PadButtons())
            {
                return;
            }
            var stops = new System.Collections.Generic.List<PadFocus.Stop>();
            stops.Add(new PadFocus.Stop(StopDiscard, 0, _discard));
            if (_discarding)
            {
                stops.Add(new PadFocus.Stop(StopDiscardAll, 0, _discardAll));
            }
            if (_undo.Visible)
            {
                stops.Add(new PadFocus.Stop(StopUndo, 0, _undo));
            }
            for (int i = 0; i < _panel.OrderedRows.Count; i++)
            {
                Button row = _panel.OrderedRows[i].row;
                if (IsInstanceValid(row) && !row.IsQueuedForDeletion())
                {
                    stops.Add(new PadFocus.Stop(StopRow, i, row, _panel.Scroll));
                }
            }
            _pad.Update(stops, delta);
        }

        // A and X at the ring's stop. Returns true when the screen closed.
        private bool PadButtons()
        {
            bool one = Input.IsActionJustPressed(PlayerNode.Interact);
            bool ten = Input.IsActionJustPressed(BuildCursorNode.RotateAction);
            bool all = Input.IsActionJustPressed(PlayerNode.Carry);
            if (!_pad.HasFocus)
            {
                if (one)
                {
                    Close();
                }
                return one;
            }
            switch (_pad.Kind)
            {
                case StopDiscard when one:
                    _discard.EmitSignal(BaseButton.SignalName.Pressed);
                    break;
                case StopDiscardAll when one:
                    _discardAll.EmitSignal(BaseButton.SignalName.Pressed);
                    break;
                case StopUndo when one:
                    UndoPressed();
                    break;
                case StopRow when _discarding && (one || ten || all) && _pad.Index < _panel.OrderedRows.Count:
                    RowClicked(_panel.OrderedRows[_pad.Index].good, one ? MoveAmount.One : ten ? MoveAmount.Ten : MoveAmount.All);
                    break;
                case StopRow when one:
                    Close();
                    return true;
            }
            return false;
        }

        private void Refresh()
        {
            _panel.Render(_discarding ? _world.Inventory.DiscardRows(_discarded) : _world.Inventory.PackRows(null), _world.Inventory.PostRows());
            _panel.Cap.Text = _world.Inventory.PackCapLine; // live: a pack upgrade raises it
            _summary.Text = _world.Inventory.PackSummary;
            _hint.Text = _status
                ?? (_discarding ? (InputDevices.PadInUse ? DiscardPadHint : DiscardHint)
                    : InputDevices.PadInUse ? PadHint : Hint); // the Pack key can be rebound (Settings)
            _discardAll.Visible = _discarding;
            // Greyed, not gone, with nothing left to put back: the pad's ring would fall from it onto a
            // row, where the next press throws a good away.
            _undo.Visible = _threwAway;
            _undo.Modulate = _world.Inventory.CanUndoDiscard ? Colors.White : new Color(1f, 1f, 1f, 0.45f);
            SetButtonText(_discardAll, _discardAllArmed ? CrateScreenReadout.DiscardAllAgain : CrateScreenReadout.DiscardAllButton);
        }

        private static void SetButtonText(Button button, string text)
        {
            if (button?.GetNodeOrNull<Label>("Label") is Label label && label.Text != text)
            {
                label.Text = text;
            }
        }

        // A row's click: nothing unless discarding (goods move at a crate), then one, ten or all of it away.
        private void RowClicked(string good, MoveAmount amount)
        {
            if (!_discarding)
            {
                return;
            }
            _discardAllArmed = false;
            _discarded.Add(good); // its row stays if this was the last of it
            _status = _world.Inventory.Discard(good, amount);
            _threwAway |= _world.Inventory.CanUndoDiscard;
        }

        // Two presses: the first asks, the second empties the pack. A press too soon after the last
        // changes nothing, so a double-click only asks.
        private void DiscardAllPressed()
        {
            bool tooSoon = _sinceDiscardAll < CrateScreenReadout.DiscardAllPause;
            _sinceDiscardAll = 0;
            if (_discardAllArmed && tooSoon)
            {
                return;
            }
            _status = _world.Inventory.DiscardAll(_discardAllArmed);
            _discardAllArmed = _status == CrateScreenReadout.DiscardAllConfirm;
            _threwAway |= _world.Inventory.CanUndoDiscard;
        }

        // The last throw back into the pack; another press, the one before it.
        private void UndoPressed()
        {
            _discardAllArmed = false;
            _status = _world.Inventory.UndoDiscard();
        }

        private void SetDiscarding(bool on)
        {
            _discarding = on;
            if (_panel != null)
            {
                _panel.Clickable = on;
            }
            _discardAllArmed = false;
            _discarded.Clear();
            _status = null;
            SetButtonText(_discard, on ? CrateScreenReadout.DiscardDone : CrateScreenReadout.DiscardButton);
            if (_discardAll != null)
            {
                _discardAll.Visible = on;
            }
        }

        private void Build()
        {
            _root = Ugui.Fill(new Control { Name = "PackScreen", MouseFilter = Control.MouseFilterEnum.Stop });
            AddChild(_root);
            _root.AddChild(Ugui.Fill(Ugui.Rect("Backdrop", new Color(0.055f, 0.045f, 0.038f, 0.80f))));

            _panel = new InventoryPanel("PackPanel", 64f, Close, RowClicked) { Clickable = false };
            _root.AddChild(Ugui.Place(_panel.Root, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 380f, 520f, 0.5f, 0.5f));
            _panel.Title.Text = CrateScreenReadout.PackTitle;
            _summary = Ugui.Place(Ugui.Text("Summary", "", 12, ManagementScreen.DimInk), 0f, 0f, 1f, 0f, 0f, 12f, -24f, 30f, 0.5f, 0f);
            _panel.Root.AddChild(_summary);

            // Discard sits at the right of the cap line, under Close; Discard all, at the right of the
            // summary, shows only while discarding.
            _discard = Ugui.Place(ManagementScreen.PlateButton("DiscardButton", ManagementScreen.Ui + "Hud/hud_button.png", Colors.White,
                CrateScreenReadout.DiscardButton, 12, Colors.Black, bold: false), 1f, 1f, 1f, 1f, -10f, -36f, 70f, 22f, 1f, 1f);
            _discard.Pressed += () => SetDiscarding(!_discarding);
            _panel.Root.AddChild(_discard);
            _discardAll = Ugui.Place(ManagementScreen.PlateButton("DiscardAllButton", ManagementScreen.Ui + "Hud/hud_button_close.png", new Color(0.35f, 0.10f, 0.10f),
                CrateScreenReadout.DiscardAllButton, 12, Colors.White, bold: false), 1f, 0f, 1f, 0f, -10f, 12f, 90f, 24f, 1f, 0f);
            _discardAll.Pressed += DiscardAllPressed;
            _discardAll.Visible = false;
            _panel.Root.AddChild(_discardAll);
            _undo = Ugui.Place(ManagementScreen.PlateButton("UndoButton", ManagementScreen.Ui + "Hud/hud_button.png", Colors.White,
                CrateScreenReadout.UndoButton, 12, Colors.Black, bold: false), 1f, 0f, 1f, 0f, -106f, 12f, 60f, 24f, 1f, 0f);
            _undo.Pressed += UndoPressed;
            _undo.Visible = false;
            _panel.Root.AddChild(_undo);

            _root.AddChild(Ugui.Place(_hint = Ugui.Text("Hint", Hint, 12, ManagementScreen.DimInk, align: 2), 0.5f, 0.5f, 0.5f, 0.5f, 0f, -272f, 380f, 18f, 0.5f, 1f));
            _pad = new PadFocus(_root);
            // The ring opens on the first good, not on Discard above it.
            _pad.Default = stops => PadFocus.Find(stops, StopRow, 0) ?? PadFocus.Find(stops, StopDiscard, 0);
        }
    }
}
