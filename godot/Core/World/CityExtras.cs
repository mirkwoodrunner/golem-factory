using System;
using System.Collections.Generic;
using GolemFactory.Civic;
using GolemFactory.Compat;

namespace GolemFactory.World
{
    /// <summary>
    /// What the civic works of endless play have put in the city (docs/city-backdrop-design.md §4): rails, then
    /// trams; the Observatory's dome, then its lens; the Great Bell's belfry, then its bell. Each follows the stage
    /// of the same name, so the city tells the truth (invariant 6). Looks only, read off the works, which a save
    /// already keeps (invariant 7).
    /// </summary>
    public sealed class CityExtras
    {
        public const string Tramway = "Civic1_Tramway";
        public const string Observatory = "Civic2_Observatory";
        public const string GreatBell = "Civic3_GreatBell";

        /// <summary>A lot's three looks: a fenced site, the building, the building with what its second stage adds.</summary>
        public const int Site = 0;
        public const int Built = 1;
        public const int Fitted = 2;

        private readonly CivicWorks _civic;
        private readonly bool _all;

        /// <param name="creative">Creative has no civic works, and its city is finished, as its windows are all lit.</param>
        public CityExtras(CivicWorks civic, bool creative)
        {
            _civic = civic;
            _all = creative;
        }

        /// <summary>How many stages of a work stand: every one once the works have moved past it.</summary>
        public int StagesOf(string work)
        {
            if (_all)
            {
                return int.MaxValue;
            }
            if (_civic == null)
            {
                return 0;
            }
            IReadOnlyList<CivicWorkDefinition> works = _civic.Works;
            for (int i = 0; i < works.Count; i++)
            {
                if (works[i].name == work)
                {
                    return i < _civic.WorkIndex ? works[i].stages.Count : i == _civic.WorkIndex ? _civic.Site.StageIndex : 0;
                }
            }
            return 0;
        }

        /// <summary>After the Tramway's first stage, The Rails.</summary>
        public bool Rails => StagesOf(Tramway) >= 1;

        /// <summary>After its second, The Trams.</summary>
        public bool Trams => StagesOf(Tramway) >= 2;

        /// <summary>The Observatory's lot: after The Dome, then after The Great Lens.</summary>
        public int ObservatoryLook => Math.Min(Fitted, StagesOf(Observatory));

        /// <summary>The Great Bell's lot: after The Belfry, then after The Bell.</summary>
        public int BelfryLook => Math.Min(Fitted, StagesOf(GreatBell));

        /// <summary>Changes whenever anything above does: a node redraws only then.</summary>
        public int Shown => (Rails ? 1 : 0) | (Trams ? 2 : 0) | (ObservatoryLook << 2) | (BelfryLook << 4);
    }

    /// <summary>Where a moving thing of the city is: its foot in cell coordinates, and which way it faces.</summary>
    public readonly struct CityMover
    {
        public readonly Vector2 Foot;
        public readonly bool FacesEast;

        public CityMover(float x, float y, bool facesEast)
        {
            Foot = new Vector2(x, y);
            FacesEast = facesEast;
        }
    }

    /// <summary>
    /// The tram and the barge (docs/city-backdrop-design.md §4): where each is at a tick of the factory's clock, so
    /// both stop while it's paused and run at its speed (invariant 8). With Reduced motion each holds still where
    /// it waits: the tram at its stop, the barge moored by the gasworks. No rule reads either.
    /// </summary>
    public static class CityTraffic
    {
        /// <summary>The lane south of the tram shed, which meets the market street's west end.</summary>
        public const int TramLane = FloorLayout.WorldMinY - 1;

        /// <summary>The tram's foot, a little up from its lane's south edge, on the nearer rail.</summary>
        public const float TramFoot = TramLane - 0.25f;

        /// <summary>The tram, in cells: its length, and its height over its foot.</summary>
        public const float TramLength = 208f / 64f;
        public const float TramHeight = 2f;

        /// <summary>The buffer stop at the lane's east end, the cell before the street's pavement.</summary>
        public const int BufferCell = -FloorLayout.StreetHalfExtent - 2;

        /// <summary>The tram's middle at its stop, just short of the buffer, and once it's past the city's west edge.</summary>
        public const float TramStop = BufferCell - 0.45f - TramLength / 2f;
        public const float TramGone = CityBackdrop.West - 0.5f - TramLength;

        /// <summary>At its stop, then going west and out of the city, away, and back. In ticks.</summary>
        public const int TramDwell = 300;
        public const int TramRun = 360;
        public const int TramAway = 240;
        public const int TramCycle = TramDwell + TramRun + TramAway + TramRun;

        /// <summary>The barge's row in the harbour: clear of the quay, and of every moored barge in front of it.</summary>
        public const float BargeFoot = -26f;

        /// <summary>The barge's size, in cells: the moored ones' picture.</summary>
        public const float BargeLength = 7f;
        public const float BargeHeight = 3f;

        /// <summary>Moored off the gasworks, its bow by the harbour's west bank; and past the city's east edge.</summary>
        public const float BargeMoored = Docks.West + BargeLength / 2f;
        public const float BargeGone = CityBackdrop.East + 0.5f + BargeLength / 2f;

        /// <summary>Moored, then out to the east, away, and back. In ticks.</summary>
        public const int BargeDwell = 600;
        public const int BargeRun = 1500;
        public const int BargeAway = 900;
        public const int BargeCycle = BargeDwell + BargeRun + BargeAway + BargeRun;

        public static CityMover Tram(long tick, float fraction, bool reduced)
        {
            double at = reduced ? 0 : Phase(tick, fraction, TramCycle);
            if (at < TramDwell)
            {
                return new CityMover(TramStop, TramFoot, false);
            }
            at -= TramDwell;
            if (at < TramRun)
            {
                return new CityMover(Between(TramStop, TramGone, at / TramRun), TramFoot, false);
            }
            at -= TramRun;
            if (at < TramAway)
            {
                return new CityMover(TramGone, TramFoot, true);
            }
            at -= TramAway;
            return new CityMover(Between(TramGone, TramStop, at / TramRun), TramFoot, true);
        }

        public static CityMover Barge(long tick, float fraction, bool reduced)
        {
            double at = reduced ? 0 : Phase(tick, fraction, BargeCycle);
            if (at < BargeDwell)
            {
                return new CityMover(BargeMoored, BargeFoot, false);
            }
            at -= BargeDwell;
            if (at < BargeRun)
            {
                return new CityMover(Between(BargeMoored, BargeGone, at / BargeRun), BargeFoot, true);
            }
            at -= BargeRun;
            if (at < BargeAway)
            {
                return new CityMover(BargeGone, BargeFoot, false);
            }
            at -= BargeAway;
            return new CityMover(Between(BargeGone, BargeMoored, at / BargeRun), BargeFoot, false);
        }

        // In doubles, wrapped as a long first: a tick count in the millions has no fraction left in a float.
        private static double Phase(long tick, float fraction, int cycle)
        {
            long wrapped = tick % cycle;
            if (wrapped < 0)
            {
                wrapped += cycle;
            }
            return wrapped + Math.Min(1f, Math.Max(0f, fraction));
        }

        // Easing out of a stop and into the next, as a heavy thing does.
        private static float Between(float from, float to, double t)
        {
            double s = t * t * (3 - 2 * t);
            return (float)(from + (to - from) * s);
        }
    }
}
