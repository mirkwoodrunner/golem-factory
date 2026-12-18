using System;
using System.Collections.Generic;
using GolemFactory.Compat;
using GolemFactory.Golems;
using GolemFactory.Player;
using GolemFactory.UI;

namespace GolemFactory.Layouts
{
    /// <summary>
    /// The copy tool, and the layout it puts in the player's hands (docs/layouts-design.md §2): drag a
    /// box over a line that works, then click where another should stand.
    ///
    /// <para>
    /// The third of build mode's tools. <see cref="BuildModeController"/> keeps the three apart, since
    /// there is one cursor, and hands this one its presses; what a stamp does goes back through the
    /// doors a click uses, so it can't cost less, or more.
    /// </para>
    /// </summary>
    public sealed class LayoutTool
    {
        /// <summary>The most cells a box spans either way.</summary>
        public const int MaxSide = 16;

        public const string Closed = "Copying opens with your first patent";

        // A plan is made again this often with the pointer still: goods arrive, and golems move.
        private const float PlanSeconds = 0.25f;

        private readonly BuildModeController _build;
        private Vector2Int? _anchor;
        private Vector2Int _pointer;
        private float _untilPlan;

        internal LayoutTool(BuildModeController build) => _build = build;

        /// <summary>Whether the player may copy yet; unwired, always.</summary>
        public Func<bool> OpenWhen { get; set; }
        public bool IsOpen => OpenWhen?.Invoke() != false;

        /// <summary>Whether the tool is out: with a box to drag, or a layout in hand.</summary>
        public bool IsActive => IsCopying || Held != null;

        /// <summary>The tool is out and waits for a box.</summary>
        public bool IsCopying { get; private set; }

        /// <summary>The layout in hand, or null.</summary>
        public FactoryLayout Held { get; private set; }

        /// <summary>A box is being dragged, between these two corners.</summary>
        public bool IsBoxing => _anchor != null;
        public Vector2Int BoxMin { get; private set; }
        public Vector2Int BoxMax { get; private set; }

        /// <summary>What the box holds now, or null with no box.</summary>
        public FactoryLayout InBox { get; private set; }

        /// <summary>The layout in hand over the pointer, as last planned; null with none. A new one each time it's planned.</summary>
        public LayoutStamp Stamp { get; private set; }

        /// <summary>
        /// The copy key: the tool out, for a new box. Again before a box is drawn, it's put down.
        /// Returns false, with nothing changed, before copying opens.
        /// </summary>
        public bool Take()
        {
            if (!IsOpen)
            {
                return false;
            }
            bool again = IsCopying;
            _build.CancelPlacement();
            IsCopying = !again;
            return true;
        }

        /// <summary>Puts <paramref name="layout"/> in the player's hands, for whatever was there.</summary>
        public void Hold(FactoryLayout layout)
        {
            _build.CancelPlacement();
            Held = layout;
            Plan();
        }

        internal void PutAway()
        {
            IsCopying = false;
            Held = null;
            Stamp = null;
            EndBox();
        }

        internal void Turn()
        {
            Held = Held.Turned();
            Plan();
        }

        internal void Press(Vector2Int cell)
        {
            _pointer = cell;
            if (Held != null)
            {
                Plan();
                _build.Stamp(Stamp, cell);
                Plan();
                return;
            }
            _anchor = cell;
            Box();
        }

        internal void Hover(Vector2Int cell)
        {
            if (cell == _pointer)
            {
                return;
            }
            _pointer = cell;
            if (Held != null)
            {
                Plan();
            }
            else if (IsBoxing)
            {
                Box();
            }
        }

        /// <summary>The button came up: what the box holds is in hand. An empty box leaves the tool out, to try again.</summary>
        internal void Release()
        {
            if (!IsBoxing)
            {
                return;
            }
            Box();
            FactoryLayout copy = InBox;
            Vector2Int at = _pointer;
            EndBox();
            if (copy.Count == 0)
            {
                _build.Say(at, copy.LeftOut.Count > 0 ? LeftOutLine(copy) : "nothing to copy");
                return;
            }
            Hold(copy);
            if (copy.LeftOut.Count > 0)
            {
                _build.Say(at, LeftOutLine(copy));
            }
        }

        /// <summary>The host's frame: the plan is kept current while the pointer rests.</summary>
        public void Advance(float seconds)
        {
            _untilPlan -= seconds;
            if (_untilPlan <= 0f && Held != null)
            {
                Plan();
            }
        }

        /// <summary>"can't copy Golem Station, Clock Tower"; "" when everything came along.</summary>
        public static string LeftOutLine(FactoryLayout layout) =>
            layout.LeftOut.Count == 0 ? "" : "can't copy " + string.Join(", ", layout.LeftOut);

        private void Plan()
        {
            _untilPlan = PlanSeconds;
            Stamp = LayoutStamp.Plan(_build, Held, Held.CornerAt(_pointer), _build.Golems(), _build.GolemRoom);
        }

        private void Box()
        {
            Vector2Int from = _anchor.Value;
            int Reach(int start, int end) => Mathf.Clamp(end, start - MaxSide + 1, start + MaxSide - 1);
            var to = new Vector2Int(Reach(from.x, _pointer.x), Reach(from.y, _pointer.y));
            BoxMin = new Vector2Int(Math.Min(from.x, to.x), Math.Min(from.y, to.y));
            BoxMax = new Vector2Int(Math.Max(from.x, to.x), Math.Max(from.y, to.y));
            InBox = FactoryLayout.Copy(_build, _build.Golems(), BoxMin, BoxMax);
        }

        private void EndBox()
        {
            _anchor = null;
            InBox = null;
        }
    }
}
