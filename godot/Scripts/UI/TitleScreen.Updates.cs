using Godot;
using GolemFactory.Menus;
using GolemFactory.Updates;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The title's update plate (docs/updates-design.md §3): over the version in the bottom right corner, shown only when
    /// there's something to act on or to know, never while the first look is under way. Pressed by the mouse, by U, or by
    /// the pad's Y: it updates when it can and stops a download under way. A bar under the text fills as it downloads.
    /// </summary>
    public partial class TitleScreen
    {
        public const int UpdateTextSize = 15;

        private Control _updatePlate;
        private Label _updateText;
        private ColorRect _updateBar;
        private int _updateShown = -1;
        private bool _updatePad;
        private GameUpdater _updateFor;

        // --- For scenarios ----------------------------------------------------------------------
        public Control UpdatePlate => _updatePlate;
        public string UpdatePlateText => _updatePlate != null && _updatePlate.IsVisibleInTree() ? _updateText.Text : null;

        /// <summary>How full the plate's bar is, 0 to 1, or -1 when it isn't shown.</summary>
        public float UpdateBarFill => _updateBar != null && _updateBar.Visible ? _updateBar.AnchorRight : -1f;

        private void BuildUpdatePlate()
        {
            _updatePlate = new Control { Name = "UpdatePlate", MouseFilter = Control.MouseFilterEnum.Stop, Visible = false };
            _updatePlate.AnchorLeft = _updatePlate.AnchorRight = 1f;
            _updatePlate.AnchorTop = _updatePlate.AnchorBottom = 1f;
            _updatePlate.OffsetRight = -18f;
            _updatePlate.OffsetTop = -76f;
            _updatePlate.OffsetBottom = -40f;
            _updatePlate.AddChild(Ugui.Fill(Ugui.Rect("Back", PlateBack)));
            ColorRect edge = Ugui.Rect("Edge", new Color(ManagementScreen.HeaderInk, 0.75f));
            edge.AnchorRight = 1f;
            edge.OffsetBottom = 1f;
            _updatePlate.AddChild(edge);
            _updateText = Ugui.Text("Text", "", UpdateTextSize, ManagementScreen.HeaderInk);
            Ugui.Fill(_updateText);
            _updateText.OffsetLeft = 12f;
            _updateText.OffsetRight = -12f;
            _updateText.OffsetBottom = -3f;
            _updatePlate.AddChild(_updateText);
            _updateBar = Ugui.Rect("Bar", ManagementScreen.HeaderInk);
            _updateBar.AnchorTop = _updateBar.AnchorBottom = 1f;
            _updateBar.OffsetTop = -3f;
            _updatePlate.AddChild(_updateBar);
            _updatePlate.GuiInput += e =>
            {
                if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                {
                    GameUpdates.Act();
                    _updatePlate.AcceptEvent();
                }
            };
            _main.AddChild(_updatePlate);
            GameUpdates.Start();
        }

        /// <summary>Redraws the plate when the updater or the device changed: once a frame, cheap when nothing did.</summary>
        private void ShowUpdate()
        {
            if (_updatePlate == null)
            {
                return;
            }
            GameUpdater updater = GameUpdates.Current;
            if (_menu.OfferUpdate(UpdateText.HasAction(updater)))
            {
                ShowSelection();
            }
            bool pad = InputDevices.PadInUse;
            if (updater == _updateFor && (updater == null || updater.Version == _updateShown) && pad == _updatePad)
            {
                return;
            }
            _updateFor = updater;
            _updateShown = updater?.Version ?? -1;
            _updatePad = pad;
            string text = updater == null ? null : UpdateText.Plate(updater, pad);
            _updatePlate.Visible = text != null;
            if (text == null)
            {
                return;
            }
            _updateText.Text = text;
            float width = _updateText.GetThemeFont("font").GetStringSize(text, HorizontalAlignment.Left, -1, UpdateTextSize).X;
            _updatePlate.OffsetLeft = _updatePlate.OffsetRight - Mathf.Ceil(width) - 26f;
            bool downloading = updater.State == UpdateState.Downloading && updater.DownloadSize > 0;
            _updateBar.Visible = downloading;
            _updateBar.AnchorRight = downloading ? Mathf.Clamp(updater.Downloaded / (float)updater.DownloadSize, 0f, 1f) : 0f;
            _updatePlate.MouseDefaultCursorShape = updater.CanUpdate || updater.State == UpdateState.Downloading
                ? Control.CursorShape.PointingHand : Control.CursorShape.Arrow;
        }

        /// <summary>
        /// Lights the plate as the menu lights an entry while Up and Down have it (<see cref="TitleChoice.Update"/>), so a pad
        /// or the arrows show where A or Enter will act.
        /// </summary>
        private void ShowPlateSelection()
        {
            if (_updatePlate == null)
            {
                return;
            }
            bool lit = _menu.Selected == TitleChoice.Update && _menu.UpdateOffered;
            _updatePlate.GetNode<ColorRect>("Back").Color = lit ? ManagementScreen.SelectedTab : PlateBack;
            _updateText.AddThemeColorOverride("font_color", lit ? ManagementScreen.SelectedTabLabel : ManagementScreen.HeaderInk);
            _updateBar.Color = lit ? ManagementScreen.SelectedTabLabel : ManagementScreen.HeaderInk;
        }

        /// <summary>Whether the plate is drawn lit, as the menu's highlighted stop.</summary>
        public bool UpdatePlateLit => _updatePlate != null && _updatePlate.IsVisibleInTree()
            && _updatePlate.GetNode<ColorRect>("Back").Color == ManagementScreen.SelectedTab;

        private static readonly Color PlateBack = new Color(0.07f, 0.05f, 0.035f, 0.9f);

        /// <summary>U on the title's own view, as the plate says.</summary>
        private static bool IsUpdateKey(InputEvent e) =>
            e is InputEventKey { Pressed: true, Echo: false } key && (key.PhysicalKeycode == Key.U || key.Keycode == Key.U);
    }
}
