using System;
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

        /// <summary>How much of a shop's window or a cart's lantern shows on the ground in front of it, 0 to 1: none by day.</summary>
        public readonly float Spill;

        /// <summary>What the houses, the lanes and the harbour are darkened by again, seen from inside the workshop.</summary>
        public readonly Color CityFromIndoors;

        public SkyLight(Color outdoors, Color indoors, Color houses, Color ground, Color windows, Color workshopRoof, Color cityFromIndoors, float spill)
        {
            Outdoors = outdoors;
            Indoors = indoors;
            Houses = houses;
            Ground = ground;
            Windows = windows;
            WorkshopRoof = workshopRoof;
            CityFromIndoors = cityFromIndoors;
            Spill = spill;
        }

        public static SkyLight Lerp(SkyLight a, SkyLight b, float t) => new SkyLight(
            Color.Lerp(a.Outdoors, b.Outdoors, t), Color.Lerp(a.Indoors, b.Indoors, t), Color.Lerp(a.Houses, b.Houses, t),
            Color.Lerp(a.Ground, b.Ground, t), Color.Lerp(a.Windows, b.Windows, t),
            Color.Lerp(a.WorkshopRoof, b.WorkshopRoof, t), Color.Lerp(a.CityFromIndoors, b.CityFromIndoors, t),
            a.Spill + (b.Spill - a.Spill) * t);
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

        /// <summary>The street's lamps are lit from this hour, as the dusk turns orange, to <see cref="LampsOutHour"/>.</summary>
        public const int LampsLitHour = 18;
        public const int LampsOutHour = 6;

        /// <summary>The finished Clock Tower strikes at 8 in the morning, when a game starts, and at 8 in the evening.</summary>
        public const int StrikeHour = 8;

        /// <summary>How many times it has come to <see cref="StrikeHour"/>, morning or evening, since the first midnight.</summary>
        public static long StrikesBy(long ticks) => (MinutesAt(ticks) - StrikeHour * 60) / (MinutesPerDay / 2) + 1;

        private const int MinutesPerDay = 60 * HoursPerDay;

        /// <summary>The first time at or after <paramref name="ticks"/> that it's <paramref name="hour"/> o'clock.</summary>
        public static long NextAt(long ticks, int hour)
        {
            const long day = TicksPerHour * HoursPerDay;
            long first = (hour - FirstHour + HoursPerDay) % HoursPerDay * TicksPerHour;
            return first + Math.Max(0, (ticks - first + day - 1) / day) * day;
        }

        // Minutes of the city's time since the midnight before a new game's first morning.
        private static long MinutesAt(long ticks) => (ticks < 0 ? 0 : ticks) / TicksPerStep + FirstHour * 60;

        /// <summary>The hour, 0 up to 24, so many ticks after a new game's start.</summary>
        public static float HourAt(long ticks) => MinutesAt(ticks) % MinutesPerDay / 60f;

        public static bool LampsLitAt(float hour) => hour >= LampsLitHour || hour < LampsOutHour;

        /// <summary>The day it is, from 1.</summary>
        public static long DayOf(long ticks) => MinutesAt(ticks) / MinutesPerDay + 1;

        /// <summary>"Day 1 · 8:40 PM". A new day starts at midnight.</summary>
        public static string Describe(long ticks)
        {
            long minutes = MinutesAt(ticks);
            long ofDay = minutes % MinutesPerDay;
            long hour = ofDay / 60;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "Day {0:N0} · {1}:{2:00} {3}",
                DayOf(ticks), (hour + 11) % 12 + 1, ofDay % 60, hour < 12 ? "AM" : "PM");
        }

        /// <summary>The clock's long hand, in turns clockwise from 12: once round an hour, which is a minute at 1x.</summary>
        public static float LongHandTurn(long ticks) => MinutesAt(ticks) % 60 / 60f;

        /// <summary>The short hand, as on any clock: twice round a day.</summary>
        public static float ShortHandTurn(long ticks) => MinutesAt(ticks) % (MinutesPerDay / 2) / (MinutesPerDay / 2f);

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

        /// <summary>The finale's own hour for the light alone (docs/finale-design.md §2), over the setting that keeps it day. Null without.</summary>
        public float? LookHour { get; set; }

        /// <summary>The finished tower's hands point at <see cref="LookHour"/> rather than the hour it is, as the finale is watched again.</summary>
        public bool HandsFollowLook { get; set; }

        /// <summary>The time the tower's hands tell, in the city's ticks.</summary>
        public long HandsTicks => HandsFollowLook && LookHour is float look
            ? (long)((look - DayCycle.FirstHour + DayCycle.HoursPerDay) % DayCycle.HoursPerDay * DayCycle.TicksPerHour) : Ticks;

        /// <summary>The hour the light shows: the finale's or photo mode's own, else noon while the setting keeps it day, else the city's.</summary>
        public float ShownHour => LookHour ?? (AlwaysDay ? DayCycle.Noon : Hour);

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

        /// <summary>A shop window's light on the lane in front of it, its alpha how much: the lane is dimmed from indoors, so this is.</summary>
        public Color ShopSpill { get; private set; } = Color.clear;

        /// <summary>A lantern's light on the street, its alpha how much.</summary>
        public Color LanternSpill { get; private set; } = Color.clear;

        /// <summary>Whether the street's lamps are lit. Never while the setting keeps it day.</summary>
        public bool LampsLit { get; private set; }

        /// <summary>Rises when a tint changes, so a node sets its own only then.</summary>
        public int Version { get; private set; }

        /// <summary>One frame.</summary>
        /// <param name="tick">The factory's clock.</param>
        /// <param name="indoors">How far the view is inside the workshop, 0 to 1: <see cref="WorkshopView.CityDim"/>.</param>
        public void Advance(long tick, float indoors)
        {
            _tick = tick;
            float hour = ShownHour;
            if (hour == _hour && indoors == _indoors)
            {
                return;
            }
            _hour = hour;
            _indoors = indoors;
            Version++;
            LampsLit = DayCycle.LampsLitAt(hour);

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
            Color shop = LightingRules.ShopSpill * dim, lantern = LightingRules.LanternSpill;
            ShopSpill = new Color(shop.r, shop.g, shop.b, light.Spill);
            LanternSpill = new Color(lantern.r, lantern.g, lantern.b, LampsLit ? light.Spill : 0f);
        }

        /// <summary>A save's hour. One from before day and night has 0: the first morning.</summary>
        public void Restore(long ticks, long clock)
        {
            _tick = clock;
            _offset = (ticks < 0 ? 0 : ticks) - clock;
        }
    }
}
