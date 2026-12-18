using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Civic;
using GolemFactory.ClockTower;
using GolemFactory.Compat;
using GolemFactory.Tests.EditMode;
using GolemFactory.World;

namespace GolemFactory.Tests.World
{
    /// <summary>docs/city-backdrop-design.md §4: the civic works' lots, the tram and the barge.</summary>
    public class CityExtrasTests
    {
        private static bool Covered(CityLandmark lot, int x, int y) =>
            x >= lot.X && x < lot.X + lot.Width && y >= lot.Y && y < lot.Y + lot.Depth;

        private static bool UnderAHouse(int x, int y) =>
            CityBackdrop.Houses.Any(h => x >= h.X && x < h.X + h.Width && y >= h.Y && y < h.Y + h.Depth);

        [Test]
        public void TheLots_StandOnTheirOwn_ClearOfKeptGround_AndRiseToTheStreet()
        {
            foreach (CityLandmark lot in CityBackdrop.CivicLots)
            {
                for (int x = lot.X; x < lot.X + lot.Width; x++)
                {
                    for (int y = lot.Y; y < lot.Y + lot.Depth; y++)
                    {
                        Assert.IsTrue(CityBackdrop.InExtent(x, y), lot.Name);
                        Assert.IsFalse(CityBackdrop.IsKept(x, y), $"{lot.Name} on kept ground at {x},{y}");
                        Assert.IsFalse(UnderAHouse(x, y), $"{lot.Name} under a house at {x},{y}");
                        Assert.IsFalse(CityBackdrop.Landmarks.Any(l => Covered(l, x, y)), $"{lot.Name} on a landmark at {x},{y}");
                    }
                }
                // Its top row is the row south of the street's pavement, so its picture's top is in view from the street.
                Assert.AreEqual(FloorLayout.WorldMinY - 2, lot.Y + lot.Depth - 1, lot.Name);
            }
            Assert.IsFalse(Covered(CityBackdrop.CivicLots[0], CityBackdrop.CivicLots[1].X, CityBackdrop.CivicLots[1].Y));
        }

        [Test]
        public void TheTramsLane_IsClear_FromTheCitysWestEdge_ToItsBuffer_AndMeetsTheStreet()
        {
            for (int x = CityBackdrop.West; x <= CityTraffic.BufferCell; x++)
            {
                Assert.IsFalse(UnderAHouse(x, CityTraffic.TramLane), $"a house on the lane at {x}");
                Assert.IsFalse(CityBackdrop.Landmarks.Concat(CityBackdrop.CivicLots).Any(l => Covered(l, x, CityTraffic.TramLane)), $"a lot on the lane at {x}");
                Assert.IsFalse(CityBackdrop.IsKept(x, CityTraffic.TramLane), $"the lane at {x} is the player's");
            }
            Assert.IsTrue(CityBackdrop.IsKept(CityTraffic.BufferCell + 1, CityTraffic.TramLane), "the next cell is the street's pavement");
            // At its stop the tram is short of the buffer and wholly on the lane; gone, it's wholly past the west edge.
            Assert.LessOrEqual(CityTraffic.TramStop + CityTraffic.TramLength / 2f, CityTraffic.BufferCell - 0.5f + 4f / 64f,
                "short of the buffer's brass tips, 4 px into its cell");
            Assert.Less(CityTraffic.TramGone + CityTraffic.TramLength / 2f, CityBackdrop.West - 0.5f);
            Assert.That(CityTraffic.TramFoot, Is.InRange(CityTraffic.TramLane - 0.5f, CityTraffic.TramLane + 0.5f));
        }

        [Test]
        public void TheSpur_FromTheShedsMiddleDoor_CrossesOnlyOpenGround()
        {
            CityLandmark shed = CityBackdrop.Landmarks.Single(l => l.Name == "tram_shed");
            for (int y = CityTraffic.TramLane + 1; y < shed.Y; y++)
            {
                for (int x = shed.X + 3; x <= shed.X + 6; x++)
                {
                    Assert.IsFalse(UnderAHouse(x, y), $"a house on the spur at {x},{y}");
                }
            }
        }

        [Test]
        public void TheBargesWater_IsHarbour_AndNoMooredBargeInFrontOfItOverlapsIt()
        {
            float west = CityTraffic.BargeMoored - CityTraffic.BargeLength / 2f, east = CityTraffic.BargeGone + CityTraffic.BargeLength / 2f;
            for (int x = Mathf.RoundToInt(west + 0.5f); x <= CityBackdrop.East; x++)
            {
                for (int y = Mathf.RoundToInt(CityTraffic.BargeFoot); y <= Mathf.RoundToInt(CityTraffic.BargeFoot + CityTraffic.BargeHeight) - 1; y++)
                {
                    Assert.IsTrue(CityBackdrop.IsHarbour(x, y), $"{x},{y} isn't water");
                }
            }
            // Its top stays below the quay's edge, so the Docks' floor never cuts it off.
            Assert.Less(CityTraffic.BargeFoot + CityTraffic.BargeHeight, Docks.Bottom - 1.5f + 0.01f);
            // Drawn after the city, it's in front of whatever it overlaps: so nothing it overlaps may stand in front of it.
            foreach (CityPiece barge in CityBackdrop.Pieces.Where(p => p.Name == "barge"))
            {
                bool acrossTheRoute = barge.Foot.x + CityTraffic.BargeLength / 2f > west && barge.Foot.x - CityTraffic.BargeLength / 2f < east;
                bool overlapsInHeight = barge.Foot.y < CityTraffic.BargeFoot + CityTraffic.BargeHeight
                                        && barge.Foot.y + CityTraffic.BargeHeight > CityTraffic.BargeFoot + 0.05f;
                if (acrossTheRoute && overlapsInHeight)
                {
                    Assert.GreaterOrEqual(barge.Foot.y, CityTraffic.BargeFoot, $"the moored barge at {barge.Foot} stands in front of the route");
                }
            }
            Assert.AreEqual(Docks.West + 3.5f, CityTraffic.BargeMoored);
        }

        // --- What shows, by stage ----------------------------------------------------------------

        private SandboxWorld _world;

        [SetUp]
        public void SetUp() => _world = CrateWorld.Compose();

        [TearDown]
        public void TearDown() => _world.Dispose();

        private void Restore(int worksBuilt, int stage)
        {
            _world.Civic.Restore(new Save.CivicEntry { worksBuilt = worksBuilt, stageIndex = stage });
        }

        [Test]
        public void ANewGame_ShowsFencedLots_NoRails_NoTram()
        {
            CityExtras extras = _world.CityExtras;
            Assert.IsFalse(extras.Rails);
            Assert.IsFalse(extras.Trams);
            Assert.AreEqual(CityExtras.Site, extras.ObservatoryLook);
            Assert.AreEqual(CityExtras.Site, extras.BelfryLook);
        }

        [Test]
        public void EachExtra_FollowsTheStageOfItsName()
        {
            CityExtras extras = _world.CityExtras;
            var seen = new List<(bool, bool, int, int)>();
            foreach ((int works, int stage) in new[] { (0, 1), (1, 0), (1, 1), (1, 2), (2, 0), (2, 1), (2, 2), (3, 0) })
            {
                Restore(works, stage);
                seen.Add((extras.Rails, extras.Trams, extras.ObservatoryLook, extras.BelfryLook));
            }
            CollectionAssert.AreEqual(new[]
            {
                (true, false, 0, 0), // The Rails
                (true, true, 0, 0),  // The Trams: the Tramway done
                (true, true, 1, 0),  // The Dome
                (true, true, 2, 0),  // The Great Lens
                (true, true, 2, 0),  // The Star Engine: nothing more to see
                (true, true, 2, 1),  // The Belfry
                (true, true, 2, 2),  // The Bell
                (true, true, 2, 2),  // every work built
            }, seen);
            CollectionAssert.AreEqual(new[] { "The Rails", "The Trams" }, _world.Civic.Works[0].stages.Select(s => s.stageName));
            CollectionAssert.AreEqual(new[] { "The Dome", "The Great Lens" }, _world.Civic.Works[1].stages.Take(2).Select(s => s.stageName));
            CollectionAssert.AreEqual(new[] { "The Belfry", "The Bell" }, _world.Civic.Works[2].stages.Take(2).Select(s => s.stageName));
            CollectionAssert.AreEqual(new[] { CityExtras.Tramway, CityExtras.Observatory, CityExtras.GreatBell }, _world.Civic.Works.Select(w => w.name));
        }

        [Test]
        public void Shown_ChangesWithEveryLook_AndOnlyThen()
        {
            CityExtras extras = _world.CityExtras;
            int before = extras.Shown;
            Assert.AreEqual(before, extras.Shown);
            Restore(0, 1);
            Assert.AreNotEqual(before, extras.Shown);
            var all = new HashSet<int>();
            foreach ((int works, int stage) in new[] { (0, 0), (0, 1), (1, 0), (1, 1), (1, 2), (2, 1), (2, 2) })
            {
                Restore(works, stage);
                all.Add(extras.Shown);
            }
            Assert.AreEqual(7, all.Count, "every step looks different");
        }

        [Test]
        public void Creative_ShowsTheFinishedCity_AndNoWorks_ShowsNone()
        {
            var creative = new CityExtras(null, creative: true);
            Assert.IsTrue(creative.Trams);
            Assert.AreEqual(CityExtras.Fitted, creative.ObservatoryLook);
            Assert.AreEqual(CityExtras.Fitted, creative.BelfryLook);
            var none = new CityExtras(null, creative: false);
            Assert.IsFalse(none.Rails);
            Assert.AreEqual(CityExtras.Site, none.BelfryLook);
        }

        // --- The traffic ---------------------------------------------------------------------------

        [Test]
        public void TheTram_WaitsAtItsStop_GoesWest_OutOfTheCity_AndComesBack()
        {
            Assert.AreEqual(CityTraffic.TramStop, CityTraffic.Tram(0, 0f, false).Foot.x);
            Assert.AreEqual(CityTraffic.TramStop, CityTraffic.Tram(CityTraffic.TramDwell - 1, 0.99f, false).Foot.x);
            float leaving = CityTraffic.Tram(CityTraffic.TramDwell + CityTraffic.TramRun / 2, 0f, false).Foot.x;
            Assert.That(leaving, Is.InRange(CityTraffic.TramGone, CityTraffic.TramStop - 1f));
            Assert.AreEqual(CityTraffic.TramGone, CityTraffic.Tram(CityTraffic.TramDwell + CityTraffic.TramRun + 1, 0f, false).Foot.x);
            Assert.AreEqual(CityTraffic.TramStop, CityTraffic.Tram(CityTraffic.TramCycle, 0f, false).Foot.x, 1e-4f, "a cycle later, back at the stop");
            Assert.AreEqual(CityTraffic.TramFoot, CityTraffic.Tram(777, 0.3f, false).Foot.y);
        }

        [Test]
        public void TheBarge_IsMooredAtFirst_SailsEastAndAway_AndBackFacingWest()
        {
            CityMover moored = CityTraffic.Barge(0, 0f, false);
            Assert.AreEqual(CityTraffic.BargeMoored, moored.Foot.x);
            Assert.IsFalse(moored.FacesEast);
            CityMover outbound = CityTraffic.Barge(CityTraffic.BargeDwell + 100, 0f, false);
            Assert.IsTrue(outbound.FacesEast);
            Assert.Greater(outbound.Foot.x, CityTraffic.BargeMoored);
            CityMover inbound = CityTraffic.Barge(CityTraffic.BargeCycle - 100, 0f, false);
            Assert.IsFalse(inbound.FacesEast);
            Assert.Less(inbound.Foot.x, CityTraffic.BargeGone);
        }

        [Test]
        public void Traffic_NeverJumps_ATickMovesItLessThanACell()
        {
            for (long tick = -3; tick < 2L * CityTraffic.BargeCycle; tick++)
            {
                Assert.Less(Mathf.Abs(CityTraffic.Tram(tick + 1, 0f, false).Foot.x - CityTraffic.Tram(tick, 0f, false).Foot.x), 0.25f, $"the tram at {tick}");
                Assert.Less(Mathf.Abs(CityTraffic.Barge(tick + 1, 0f, false).Foot.x - CityTraffic.Barge(tick, 0f, false).Foot.x), 0.1f, $"the barge at {tick}");
            }
            // Millions of ticks in, it still has its fraction of a tick.
            long late = 9_000_000_123L * CityTraffic.TramCycle + CityTraffic.TramDwell + 100;
            Assert.AreNotEqual(CityTraffic.Tram(late, 0f, false).Foot.x, CityTraffic.Tram(late, 0.5f, false).Foot.x);
        }

        [Test]
        public void WithReducedMotion_EachHoldsStillWhereItWaits()
        {
            foreach (long tick in new long[] { 0, 401, 1000, 3333, 123456 })
            {
                Assert.AreEqual(CityTraffic.TramStop, CityTraffic.Tram(tick, 0.4f, true).Foot.x);
                CityMover barge = CityTraffic.Barge(tick, 0.4f, true);
                Assert.AreEqual(CityTraffic.BargeMoored, barge.Foot.x);
                Assert.IsFalse(barge.FacesEast);
            }
        }
    }
}
