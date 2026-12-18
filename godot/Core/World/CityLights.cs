using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Compat;
using GolemFactory.Contracts;

namespace GolemFactory.World
{
    /// <summary>A part of the city. Each body that posts contracts has one, where its work lights windows.</summary>
    public enum CityWard
    {
        /// <summary>South and east of the square: in view from the City Office, for the first contract.</summary>
        Watch,

        /// <summary>The street's west end, and south of it.</summary>
        Tramway,

        /// <summary>West of the workshop.</summary>
        Observatory,

        /// <summary>North and east of the workshop: Brass Row.</summary>
        Lamplighters,

        /// <summary>Between the workshop and the Docks, and on past the Docks.</summary>
        Bellfounders,
    }

    /// <summary>A window of the city and what lights it.</summary>
    public readonly struct CityLight
    {
        /// <summary>The house it's in, as an index into <see cref="CityBackdrop.Houses"/>.</summary>
        public readonly int House;
        public readonly CityWindow Window;
        public readonly CityWard Ward;

        /// <summary>
        /// The place in its ward's line of windows that contracts light, or -1 if no contract does: the
        /// ward's first contract lights the first <see cref="CityLights.PerContract"/> of them, and so on.
        /// </summary>
        public readonly int Order;

        public CityLight(int house, CityWindow window, CityWard ward, int order)
        {
            House = house;
            Window = window;
            Ward = ward;
            Order = order;
        }
    }

    /// <summary>
    /// Which of the city's windows are lit (docs/city-backdrop-design.md §3): a few in a new game, some all
    /// over the city with each Clock Tower stage, and some in the ward of whoever asked with each contract
    /// filled. Worked out from the contracts and the tower, so no save keeps it. Looks only.
    ///
    /// <para>
    /// A window has one cause, fixed with the city: it was lit from the start, or one stage lights it,
    /// or it stands in its ward's line for contracts, or it stays dark. So the order in which the player does
    /// things never changes what they end up with, and no window ever goes out in play.
    /// </para>
    /// </summary>
    public sealed class CityLights
    {
        public const int WardCount = 5;

        /// <summary>The share of the city's windows a tower stage and a contract light, in thousandths.</summary>
        public const int LitByStage = 35;
        public const int LitByContract = 20;

        public const int Stages = 4;

        /// <summary>The first rank of the windows that contracts light, and the first of those nothing lights.</summary>
        private const int ContractRanks = CityBackdrop.LitAtFirst + Stages * LitByStage;
        private const int DarkRanks = 800;

        /// <summary>The most windows of one house that one contract lights before the next contract has a turn.</summary>
        private const int Neighbours = 4;

        /// <summary>How long one event's windows take to come on, a few at a time.</summary>
        public const float WakeSeconds = 2f;

        /// <summary>How often a few more come on: each time costs the node a redraw.</summary>
        public const float StepSeconds = 0.125f;

        private static List<CityLight> _all;

        /// <summary>Every window, house by house.</summary>
        public static IReadOnlyList<CityLight> All => _all ??= Build();

        /// <summary>How many windows one contract lights.</summary>
        public static int PerContract => Mathf.RoundToInt(All.Count * LitByContract / 1000f);

        private readonly ContractBoard _contracts;
        private readonly Func<int> _stagesBuilt;
        private readonly bool _everything;
        private readonly Dictionary<string, int> _wardOfContract = new Dictionary<string, int>(StringComparer.Ordinal);

        private readonly float[] _targetByWard = new float[WardCount];
        private readonly float[] _shownByWard = new float[WardCount];
        private float _targetRank, _shownRank;
        private float _untilStep;
        private bool _settled;

        /// <param name="contracts">The office's board, or null in a world without one.</param>
        /// <param name="stagesBuilt">How many of the Clock Tower's stages stand.</param>
        /// <param name="allLit">Creative: no contracts and no tower, so every window is lit.</param>
        public CityLights(ContractBoard contracts, Func<int> stagesBuilt, bool allLit)
        {
            _contracts = contracts;
            _stagesBuilt = stagesBuilt;
            _everything = allLit;
            if (contracts != null)
            {
                foreach (ContractDefinition contract in contracts.Sequence)
                {
                    if (WardOf(contract.requester) is CityWard ward)
                    {
                        _wardOfContract[contract.name] = (int)ward;
                    }
                }
            }
        }

        /// <summary>Bumped whenever the windows lit change, so the node redraws only then.</summary>
        public int Version { get; private set; }

        /// <summary>Whether more windows are still to come on.</summary>
        public bool Waking { get; private set; }

        /// <summary>How many of <c>data/contracts.json</c>'s contracts a ward's body posts: its line is dealt out between them.</summary>
        public static int ContractsOf(CityWard ward) => ward == CityWard.Lamplighters || ward == CityWard.Bellfounders ? 3 : 4;

        /// <summary>The ward of a body that posts contracts, by its name in the data, or null for one with none.</summary>
        public static CityWard? WardOf(string requester) => requester switch
        {
            "City Watch" => CityWard.Watch,
            "Tramway Company" => CityWard.Tramway,
            "Observatory" => CityWard.Observatory,
            "Lamplighters' Guild" => CityWard.Lamplighters,
            "Bellfounders" => CityWard.Bellfounders,
            _ => null,
        };

        // --- The whole city, for the finale's one night (docs/finale-design.md §3) ------------------------

        /// <summary>The rings round the Clock Tower that its strokes light, one a stroke.</summary>
        public const int Rings = 8;

        // Rings in the shape of the screen, round the middle of the finale's view.
        private const float ScreenShape = 16f / 9f;

        private static int[] _ringOfHouse;

        /// <summary>How many rings are lit whatever the player has done: none but on the finale's night.</summary>
        public int RingsLit { get; private set; }

        public void LightRings(int rings)
        {
            if (rings != RingsLit)
            {
                RingsLit = rings;
                Version++;
            }
        }

        /// <summary>
        /// The ring a window is in, from 0 at the square. The windows in the finale's view are shared out evenly, a whole
        /// house at a time, so every stroke lights as many. Those past its edge come with the last.
        /// </summary>
        public static int RingOf(CityLight light)
        {
            _ringOfHouse ??= BuildRings();
            return _ringOfHouse[light.House];
        }

        private static int[] BuildRings()
        {
            var windows = new int[CityBackdrop.Houses.Count];
            foreach (CityLight light in All)
            {
                windows[light.House]++;
            }
            var away = new double[windows.Length];
            var inView = new List<int>();
            for (int i = 0; i < windows.Length; i++)
            {
                CityHouse house = CityBackdrop.Houses[i];
                float across = Math.Abs(house.X + house.Width / 2f - TownSquare.TowerCentre.x) / ScreenShape;
                float up = Math.Abs(house.Y + house.Depth / 2f - TownSquare.TowerCentre.y);
                away[i] = Math.Sqrt(across * across + up * up);
                if (Math.Max(across, up) < ClockTower.Finale.FarSize)
                {
                    inView.Add(i);
                }
            }
            inView.Sort((a, b) => away[a] != away[b] ? away[a].CompareTo(away[b]) : a.CompareTo(b));

            int[] rings = Enumerable.Repeat(Rings - 1, windows.Length).ToArray();
            int total = inView.Sum(i => windows[i]), before = 0;
            foreach (int i in inView)
            {
                rings[i] = Math.Min(before * Rings / total, Rings - 1);
                before += windows[i];
            }
            return rings;
        }

        public bool IsLit(CityLight light) => (RingsLit > 0 && RingOf(light) < RingsLit) || IsThePlayers(light);

        // Lit by what the player has done, whatever the finale's night lights besides.
        private bool IsThePlayers(CityLight light) =>
            _everything || light.Window.Rank < Mathf.RoundToInt(_shownRank)
            || (light.Order >= 0 && light.Order < Mathf.RoundToInt(_shownByWard[(int)light.Ward]));

        /// <summary>The windows the player has lit, without the finale's night.</summary>
        public int LitByThePlayer()
        {
            int lit = 0;
            foreach (CityLight light in All)
            {
                lit += IsThePlayers(light) ? 1 : 0;
            }
            return lit;
        }

        public int LitCount()
        {
            int lit = 0;
            foreach (CityLight light in All)
            {
                lit += IsLit(light) ? 1 : 0;
            }
            return lit;
        }

        /// <summary>
        /// One frame, in the player's seconds: more windows come on, a few at a time. Nothing moves while
        /// <paramref name="held"/> (the player can't see the city yet), and all of them come on together
        /// when <paramref name="atOnce"/> (Reduced motion).
        /// </summary>
        public void Advance(float seconds, bool held, bool atOnce)
        {
            if (!_settled)
            {
                Settle();
                return;
            }
            if (held || _everything)
            {
                return;
            }
            _untilStep -= seconds;
            if (_untilStep > 0f)
            {
                return;
            }
            _untilStep = StepSeconds;
            ReadTargets();
            float share = atOnce ? float.PositiveInfinity : StepSeconds / WakeSeconds;
            bool changed = Step(ref _shownRank, _targetRank, share * LitByStage);
            bool waking = _shownRank != _targetRank;
            for (int ward = 0; ward < WardCount; ward++)
            {
                changed |= Step(ref _shownByWard[ward], _targetByWard[ward], share * PerContract);
                waking |= _shownByWard[ward] != _targetByWard[ward];
            }
            Waking = waking;
            Version += changed ? 1 : 0;
        }

        /// <summary>The windows as they should be, with nothing to watch: a load, and a game's first frame.</summary>
        public void Settle()
        {
            ReadTargets();
            _shownRank = _targetRank;
            Array.Copy(_targetByWard, _shownByWard, WardCount);
            _settled = true;
            Waking = false;
            Version++;
        }

        private static bool Step(ref float shown, float target, float by)
        {
            if (shown == target)
            {
                return false;
            }
            shown = Math.Min(target, shown + by); // a target under it (only a scenario makes one) is taken at once
            return true;
        }

        // A plain loop over a handful of names, eight times a second.
        private void ReadTargets()
        {
            _targetRank = CityBackdrop.LitAtFirst + LitByStage * Mathf.Clamp(_stagesBuilt?.Invoke() ?? 0, 0, Stages);
            Array.Clear(_targetByWard, 0, WardCount);
            if (_contracts == null)
            {
                return;
            }
            for (int i = 0; i < _contracts.Done.Count; i++)
            {
                // Endless play's contracts have no ward here: the city the player finished stays as it was.
                if (_wardOfContract.TryGetValue(_contracts.Done[i], out int ward))
                {
                    _targetByWard[ward] += PerContract;
                }
            }
        }

        // --- Where the wards are, and which of their windows come first ---------------------------------

        /// <summary>
        /// The ward a cell is in, by its direction from the middle of the street: each ward starts at the
        /// ground the player walks on, so its first lights are in view, and runs out to the city's edge.
        /// </summary>
        public static CityWard WardAt(int x, int y)
        {
            double degrees = Math.Atan2(y - FloorLayout.WorldMinY - 2, x) * 180.0 / Math.PI;
            degrees = degrees < 0 ? degrees + 360.0 : degrees;
            return degrees < 45 ? CityWard.Bellfounders
                : degrees < 115 ? CityWard.Lamplighters
                : degrees < 150 ? CityWard.Observatory
                : degrees < 195 ? CityWard.Tramway
                : CityWard.Watch;
        }

        /// <summary>How far a cell is from where the player walks from the first minute: the workshop, the street, the square.</summary>
        private static int FromThePlayer(int x, int y)
        {
            static int To(int x, int y, int half, int south, int north) =>
                Math.Max(Math.Max(Math.Abs(x) - half, 0), Math.Max(south - y, y - north));
            return Math.Min(
                To(x, y, FloorLayout.HalfExtent, -FloorLayout.HalfExtent, FloorLayout.HalfExtent),
                Math.Min(To(x, y, FloorLayout.StreetHalfExtent, FloorLayout.WorldMinY, -FloorLayout.HalfExtent),
                    To(x, y, TownSquare.HalfExtent, TownSquare.Bottom, TownSquare.Top)));
        }

        /// <summary>Nearest the player's ground first, then nearest the City Office.</summary>
        private static int Remoteness(CityHouse house)
        {
            int x = house.X + house.Width / 2;
            return 4 * FromThePlayer(x, house.Y)
                + Math.Max(Math.Abs(x - TownSquare.OfficeOrigin.x), Math.Abs(house.Y - TownSquare.OfficeOrigin.y));
        }

        private static List<CityLight> Build()
        {
            var windows = new List<CityLight>();
            for (int i = 0; i < CityBackdrop.Houses.Count; i++)
            {
                CityHouse house = CityBackdrop.Houses[i];
                foreach (CityWindow window in CityBackdrop.WindowsOf(house))
                {
                    windows.Add(new CityLight(i, window, WardAt(house.X + house.Width / 2, house.Y), -1));
                }
            }

            int each = Mathf.RoundToInt(windows.Count * LitByContract / 1000f);
            for (int ward = 0; ward < WardCount; ward++)
            {
                var line = new List<int>();
                for (int i = 0; i < windows.Count; i++)
                {
                    int rank = windows[i].Window.Rank;
                    if ((int)windows[i].Ward == ward && rank >= ContractRanks && rank < DarkRanks)
                    {
                        line.Add(i);
                    }
                }
                line.Sort((a, b) =>
                {
                    int byPlace = Remoteness(CityBackdrop.Houses[windows[a].House])
                        .CompareTo(Remoteness(CityBackdrop.Houses[windows[b].House]));
                    return byPlace != 0 ? byPlace : a.CompareTo(b);
                });

                // A few windows of a house at a time, from the nearest house, each few to the contract with the
                // fewest so far: every contract lights neighbours, and has some close by.
                var dealt = new int[ContractsOf((CityWard)ward)];
                int contract = 0, house = -1, run = 0;
                foreach (int index in line)
                {
                    CityLight light = windows[index];
                    if (light.House != house || run == Neighbours || dealt[contract] == each)
                    {
                        house = light.House;
                        run = 0;
                        contract = Array.IndexOf(dealt, dealt.Min());
                        if (dealt[contract] == each)
                        {
                            break;
                        }
                    }
                    windows[index] = new CityLight(light.House, light.Window, light.Ward, contract * each + dealt[contract]++);
                    run++;
                }
            }
            return windows;
        }
    }
}
