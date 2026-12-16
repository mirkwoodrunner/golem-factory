using System.Collections.Generic;
using Godot;
using Stop = GolemFactory.Nodes.PadFocus.Stop;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// "Dress the city" by pad (docs/steam-deck-design.md D6): the ring walks the plots, and the
    /// camera goes with it; A on a plot, or right, goes to its pieces; A on a piece puts it up.
    /// Left goes back to the plots, B or Y closes.
    /// </summary>
    public partial class DressingScreen
    {
        public const string StopPlot = "Plot";
        public const string StopPiece = "Piece";

        private const string KeyboardLine = "Up, Down: a plot  ·  Enter: put up, or change, its piece";
        private const string PadLine = "A: choose  ·  B: close";

        private PadFocus _pad;
        private ulong _padOpenedFrame;

        // --- For scenarios ----------------------------------------------------------------------
        public bool PadRingVisible => _pad != null && _pad.RingVisible;
        public string PadFocusKind => _pad?.Kind;
        public int PadFocusIndex => _pad?.Index ?? -1;

        private void PadOpened()
        {
            _pad ??= new PadFocus(_root)
            {
                Default = stops => PadFocus.Find(stops, StopPlot, _rows.FindIndex(r => r.Site == Panel.Selected)),
            };
            _pad.Reset();
            _padOpenedFrame = Engine.GetProcessFrames();
        }

        /// <summary>While the panel is open every pad event is its own, read by polling in <see cref="PadProcess"/>.</summary>
        public override void _Input(InputEvent e)
        {
            if (IsOpen && PadFocus.IsPadEvent(e))
            {
                GetViewport().SetInputAsHandled();
            }
        }

        private void PadProcess(double delta)
        {
            _keys.Text = InputDevices.PadInUse ? PadLine : KeyboardLine;
            if (!InputDevices.PadInUse)
            {
                _pad.Hide();
                return;
            }
            // The A that opened the panel is still "just pressed" in the frame it opens.
            bool opening = Engine.GetProcessFrames() <= _padOpenedFrame + 1;
            if (!opening && (Input.IsActionJustPressed(BuildCursorNode.CancelAction) || Input.IsActionJustPressed(PlayerNode.Inventory)))
            {
                Close();
                return;
            }
            List<Stop> stops = PadStops();
            if (!opening && Input.IsActionJustPressed(PlayerNode.Interact) && _pad.Current(stops) is Stop at)
            {
                if (at.Kind == StopPiece)
                {
                    PadFocus.Press(at.Control);
                }
                else if (PadFocus.Find(stops, StopPiece, 0) is Stop first)
                {
                    _pad.Focus(first);
                }
            }
            _pad.Update(stops, delta);
            if (_pad.Moved && _pad.Kind == StopPiece && _lastKind == StopPlot && PadFocus.Find(stops, StopPiece, 0) is Stop top)
            {
                _pad.Focus(top); // from a plot, always its first piece
            }
            else if (_pad.Moved && _pad.Kind == StopPlot && _lastKind == StopPiece)
            {
                // Back to the plot these pieces are for, not whichever row is level with the card.
                if (PadFocus.Find(stops, StopPlot, _rows.FindIndex(r => r.Site == Panel.Selected)) is Stop plot)
                {
                    _pad.Focus(plot);
                }
            }
            if (_pad.HasFocus && _pad.Kind == StopPlot)
            {
                Select(_rows[_pad.Index].Site);
            }
            _lastKind = _pad.Kind;
        }

        private string _lastKind;

        private List<Stop> PadStops()
        {
            var stops = new List<Stop>();
            for (int i = 0; i < _rows.Count; i++)
            {
                stops.Add(new Stop(StopPlot, i, _rows[i].Button, _scroll));
            }
            for (int i = 0; i < _cards.Count; i++)
            {
                stops.Add(new Stop(StopPiece, i, _cards[i].Button));
            }
            return stops;
        }
    }
}
