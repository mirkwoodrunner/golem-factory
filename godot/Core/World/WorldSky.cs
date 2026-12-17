using GolemFactory.Compat;

namespace GolemFactory.World
{
    /// <summary>
    /// The light of one hour (docs/day-night-design.md §3). Each colour multiplies the art under it, and the
    /// city's are on top of <see cref="Outdoors"/>. The hours' own are <see cref="LightingRules"/>'s.
    /// </summary>
    public readonly struct SkyLight
    {
        /// <summary>On everything the player can walk on, while the view is outside the workshop.</summary>
        public readonly Color Outdoors;

        /// <summary>The same, while the view is inside it: the room's own lamps.</summary>
        public readonly Color Indoors;

        public readonly Color Houses;
        public readonly Color Ground;
        public readonly Color Windows;
        public readonly Color WorkshopRoof;

        /// <summary>What the houses, the lanes and the harbour are darkened by again, seen from inside the workshop.</summary>
        public readonly Color CityFromIndoors;

        public SkyLight(Color outdoors, Color indoors, Color houses, Color ground, Color windows, Color workshopRoof, Color cityFromIndoors)
        {
            Outdoors = outdoors;
            Indoors = indoors;
            Houses = houses;
            Ground = ground;
            Windows = windows;
            WorkshopRoof = workshopRoof;
            CityFromIndoors = cityFromIndoors;
        }

        public static SkyLight Lerp(SkyLight a, SkyLight b, float t) => new SkyLight(
            Color.Lerp(a.Outdoors, b.Outdoors, t), Color.Lerp(a.Indoors, b.Indoors, t), Color.Lerp(a.Houses, b.Houses, t),
            Color.Lerp(a.Ground, b.Ground, t), Color.Lerp(a.Windows, b.Windows, t),
            Color.Lerp(a.WorkshopRoof, b.WorkshopRoof, t), Color.Lerp(a.CityFromIndoors, b.CityFromIndoors, t));
    }

    /// <summary>
    /// The day on the factory's clock (docs/day-night-design.md §1): 24 minutes at 1x, so a minute is an hour.
    /// Looks only: nothing in the simulation may read the hour.
    /// </summary>
    public static class DayCycle
    {
        public const int TicksPerHour = 600;
        public const int HoursPerDay = 24;

        /// <summary>When a new game starts.</summary>
        public const int FirstHour = 8;

        /// <summary>The light moves on once in this many ticks, a minute of the city's day: too small a step to see.</summary>
        public const int TicksPerStep = TicksPerHour / 60;

        /// <summary>The hour the light is at its brightest, for the setting that keeps it day.</summary>
        public const float Noon = 12f;

        /// <summary>The hour, 0 up to 24, so many ticks after a new game's start.</summary>
        public static float HourAt(long ticks)
        {
            const long day = TicksPerHour * HoursPerDay;
            long into = ((ticks + FirstHour * TicksPerHour) % day + day) % day;
            return into / TicksPerStep * TicksPerStep / (float)TicksPerHour;
        }

        // Between two of these the light goes evenly from the one to the other.
        private static readonly (float Hour, SkyLight Light)[] Keys =
        {
            (0f, LightingRules.Night),
            (5f, LightingRules.Night),
            (6.5f, LightingRules.Dawn),
            (8f, LightingRules.Day),
            (17f, LightingRules.Day),
            (18.5f, LightingRules.Dusk),
            (20f, LightingRules.Night),
            (24f, LightingRules.Night),
        };

        public static SkyLight LightAt(float hour)
        {
            hour = Mathf.Clamp(hour, 0f, HoursPerDay);
            int next = 1;
            while (next < Keys.Length - 1 && Keys[next].Hour < hour)
            {
                next++;
            }
            (float from, SkyLight before) = Keys[next - 1];
            (float to, SkyLight after) = Keys[next];
            return SkyLight.Lerp(before, after, (hour - from) / (to - from));
        }
    }

    /// <summary>
    /// What the node layer tints the world with now: the hour's light, by whether the view is indoors or out
    /// (<see cref="WorkshopView"/>). The whole world takes one tint, <see cref="World"/>, so what the room's lamps
    /// don't light has that divided out of its own: the city looks the same whatever the room's light is.
    /// </summary>
    public sealed class WorldSky
    {
        private long _offset;
        private long _tick;
        private float _indoors = -1f;
        private float _hour = -1f;

        /// <summary>The Day and night setting, off: the light of noon at any hour (§5).</summary>
        public bool AlwaysDay { get; set; }

        /// <summary>Ticks since the first morning. Saved, because the clock's own count starts again at a load.</summary>
        public long Ticks => _tick + _offset;

        /// <summary>The city's hour, 0 up to 24, whatever the setting says of the light.</summary>
        public float Hour => DayCycle.HourAt(Ticks);

        /// <summary>The light now.</summary>
        public SkyLight Light { get; private set; } = LightingRules.Day;

        /// <summary>The tint of the whole world.</summary>
        public Color World { get; private set; } = LightingRules.Ambient;

        // The city's own tints, for its canvases.
        public Color Houses { get; private set; } = Color.white;
        public Color Ground { get; private set; } = Color.white;

        /// <summary>The harbour, and the smoke over the houses: the sky's light alone.</summary>
        public Color Open { get; private set; } = Color.white;
        public Color Windows { get; private set; } = Color.white;
        public Color WorkshopRoof { get; private set; } = Color.white;

        /// <summary>Rises when a tint changes, so a node sets its own only then.</summary>
        public int Version { get; private set; }

        /// <summary>One frame.</summary>
        /// <param name="tick">The factory's clock.</param>
        /// <param name="indoors">How far the view is inside the workshop, 0 to 1: <see cref="WorkshopView.CityDim"/>.</param>
        public void Advance(long tick, float indoors)
        {
            _tick = tick;
            float hour = AlwaysDay ? DayCycle.Noon : Hour;
            if (hour == _hour && indoors == _indoors)
            {
                return;
            }
            _hour = hour;
            _indoors = indoors;
            Version++;

            SkyLight light = DayCycle.LightAt(hour);
            Light = light;
            World = Color.Lerp(light.Outdoors, light.Indoors, indoors);
            var sky = new Color(light.Outdoors.r / World.r, light.Outdoors.g / World.g, light.Outdoors.b / World.b);
            Color dim = Color.Lerp(Color.white, light.CityFromIndoors, indoors);
            Open = sky * dim;
            Houses = Open * light.Houses;
            Ground = Open * light.Ground;
            Windows = sky * light.Windows; // never dimmed: a contract filled from inside is seen
            WorkshopRoof = sky * light.WorkshopRoof;
        }

        /// <summary>A save's hour. One from before day and night has 0: the first morning.</summary>
        public void Restore(long ticks, long clock)
        {
            _tick = clock;
            _offset = (ticks < 0 ? 0 : ticks) - clock;
        }
    }
}
