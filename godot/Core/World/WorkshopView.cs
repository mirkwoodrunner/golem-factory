using GolemFactory.Compat;

namespace GolemFactory.World
{
    /// <summary>
    /// Indoors or out (docs/city-backdrop-design.md §2a). The world stays one piece: only what is drawn changes
    /// with where the view is. From inside the workshop the city past the walls is dimmed. From the street the
    /// workshop has its roof on, all but the open rows behind the shop front. Looks only: no rule reads it but
    /// the pointer's, which can't point at what the roof hides.
    /// </summary>
    public sealed class WorkshopView
    {
        /// <summary>The rows behind the shop front that the roof never covers, so the goods can be seen going in.</summary>
        public const int OpenRows = 4;

        /// <summary>The southernmost row under the roof.</summary>
        public const int RoofFront = -FloorLayout.HalfExtent + OpenRows;

        /// <summary>How long the roof and the city take to come or go.</summary>
        public const float FadeSeconds = 0.35f;

        /// <summary>The kerb between the planks and the cobbles, and how far past it the view goes before it counts as through.</summary>
        private const float Kerb = -FloorLayout.HalfExtent - 0.5f;
        private const float Threshold = 0.25f;

        private readonly FloorBounds _bounds;
        private bool _settled;

        public WorkshopView(FloorBounds bounds)
        {
            _bounds = bounds;
        }

        /// <summary>The view is on the workshop's floor.</summary>
        public bool Indoors { get; private set; } = true;

        /// <summary>How much of the roof shows, 0 to 1.</summary>
        public float Roof { get; private set; }

        /// <summary>How far the city is dimmed, 0 to 1. Its lit windows never are.</summary>
        public float CityDim { get; private set; } = 1f;

        /// <summary>Whether the roof stands over a cell, shown or not.</summary>
        public bool Covers(Vector2Int cell) =>
            cell.x >= -FloorLayout.HalfExtent && cell.x <= FloorLayout.HalfExtent && cell.y >= RoofFront && cell.y <= _bounds.NorthExtent;

        /// <summary>Whether the roof hides what stands on a cell.</summary>
        public bool Hides(Vector2Int cell) => Roof > 0.5f && Covers(cell);

        /// <summary>The next <see cref="Advance"/> shows what it finds at once: a new game, or a load.</summary>
        public void Settle() => _settled = false;

        /// <summary>One frame, in real seconds.</summary>
        /// <param name="at">What the view is on, in cells: the player, or what the camera was sent to.</param>
        /// <param name="building">A build tool is out: the roof comes off, so every cell can be seen.</param>
        /// <param name="atOnce">Reduced motion: no fade.</param>
        public void Advance(float seconds, Vector2 at, bool building, bool atOnce)
        {
            if (at.x < -FloorLayout.HalfExtent - 1f || at.x > FloorLayout.HalfExtent + 1f)
            {
                Indoors = false;
            }
            else if (!_settled)
            {
                Indoors = at.y > Kerb;
            }
            else
            {
                // Standing on the kerb never flickers: the way out is a little south of the way in.
                Indoors = Indoors ? at.y > Kerb - Threshold : at.y > Kerb + Threshold;
            }

            float step = atOnce || !_settled ? 1f : seconds / FadeSeconds;
            _settled = true;
            Roof = Toward(Roof, Indoors || building ? 0f : 1f, step);
            CityDim = Toward(CityDim, Indoors ? 1f : 0f, step);
        }

        private static float Toward(float value, float target, float step) =>
            value < target ? Mathf.Min(value + step, target) : Mathf.Max(value - step, target);
    }
}
