using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Compat;
using GolemFactory.Player;
using GolemFactory.World;

namespace GolemFactory.Tests.World
{
    /// <summary>docs/city-backdrop-design.md §6: the city drawn around the workshop.</summary>
    public class CityBackdropTests
    {
        /// <summary>Every cell the player has or can ever buy, with the Docks open.</summary>
        private static IEnumerable<Vector2Int> Ground()
        {
            var bounds = new FloorBounds { DocksGate = () => true };
            bounds.Expand(100);
            bounds.RestoreDocks(100);
            for (int x = CityBackdrop.West; x <= CityBackdrop.East; x++)
            {
                for (int y = CityBackdrop.South; y <= CityBackdrop.North; y++)
                {
                    if (bounds.IsGround(new Vector2Int(x, y)))
                    {
                        yield return new Vector2Int(x, y);
                    }
                }
            }
        }

        private static IEnumerable<Vector2Int> CellsOf(CityHouse house) =>
            from x in Enumerable.Range(house.X, house.Width)
            from y in Enumerable.Range(house.Y, house.Depth)
            select new Vector2Int(x, y);

        private static IEnumerable<Vector2Int> CellsOf(CityLandmark landmark) =>
            from x in Enumerable.Range(landmark.X, landmark.Width)
            from y in Enumerable.Range(landmark.Y, landmark.Depth)
            select new Vector2Int(x, y);

        [Test]
        public void Shops_LineTheStreetsNorthSide_NoFrontLikeItsNeighbours()
        {
            List<CityHouse> shops = CityBackdrop.Houses.Where(h => h.Shop >= 0).OrderBy(h => h.X).ToList();
            Assert.That(shops.Count, Is.EqualTo(8), "four on each side of the workshop");
            Assert.That(shops.Select(s => s.Shop).Distinct().Count(), Is.EqualTo(CityBackdrop.ShopFronts));
            foreach (CityHouse shop in shops)
            {
                Assert.That((shop.Width, shop.Depth, shop.Storeys), Is.EqualTo((CityBackdrop.ShopWidth, CityBackdrop.ShopDepth, 3)), "its front's size");
                Assert.That(shop.Y, Is.EqualTo(-FloorLayout.HalfExtent + 2), "just behind the street's wall");
                Assert.That(Mathf.Max(Mathf.Abs(shop.X), Mathf.Abs(shop.X + shop.Width - 1)), Is.LessThanOrEqualTo(FloorLayout.StreetHalfExtent));
                Assert.That(CityBackdrop.WindowsOf(shop).Count(), Is.EqualTo(2 * shop.Width), "the two floors over the shop; its own is always lit");
            }
            Assert.That(shops.Zip(shops.Skip(1), (a, b) => a.Shop != b.Shop).All(unlike => unlike));
        }

        [Test]
        public void EachLandmark_IsTheOnlyOne_InViewFromOutdoors()
        {
            Assert.That(CityBackdrop.Landmarks.Select(l => l.Name), Is.Unique);
            Assert.That(CityBackdrop.Landmarks.Count, Is.EqualTo(4));
            const float up = CameraRigRules.DefaultOrthographicSize, across = up * 16f / 9f;
            foreach (CityLandmark landmark in CityBackdrop.Landmarks)
            {
                float x = landmark.X + (landmark.Width - 1) / 2f, y = landmark.Y + (landmark.Depth - 1) / 2f;
                // The street and the square, open from the first minute: indoors the city is dimmed.
                Assert.That(Ground().Any(c => c.y < -FloorLayout.HalfExtent && Mathf.Abs(c.x) <= FloorLayout.StreetHalfExtent
                    && Mathf.Abs(c.x - x) < across && Mathf.Abs(c.y - y) < up), $"the middle of the {landmark.Name} at the usual zoom");
            }
        }

        [Test]
        public void NoHouse_StandsOnGroundThePlayerHasOrCanBuy()
        {
            var ground = new HashSet<Vector2Int>(Ground());
            Assert.That(ground, Does.Contain(new Vector2Int(0, FloorLayout.MaxNorthExtent)), "the last floor row");
            Assert.That(ground, Does.Contain(new Vector2Int(Docks.East, Docks.MaxNorth)), "the Docks' last row");
            Assert.That(ground, Does.Contain(new Vector2Int(0, TownSquare.Bottom)), "the square");
            Assert.That(ground.All(c => CityBackdrop.IsKept(c.x, c.y)), "every cell of it is kept");
            foreach (CityHouse house in CityBackdrop.Houses)
            {
                Assert.That(CellsOf(house).Any(ground.Contains), Is.False, $"the house at {house.X}, {house.Y}");
            }
        }

        [Test]
        public void AboutOneChimneyInThree_Smokes_AndNoPlumeReachesThePlayersGround()
        {
            List<CityHouse> chimneys = CityBackdrop.Houses.Where(h => h.ChimneyColumn >= 0).ToList();
            List<CityHouse> smoking = CityBackdrop.Houses.Where(h => h.Smokes).ToList();
            Assert.That(smoking.All(chimneys.Contains), "only from a chimney");
            Assert.That(smoking.Count / (float)chimneys.Count, Is.InRange(0.25f, 0.4f), $"{smoking.Count} of {chimneys.Count}");
            foreach (CityHouse house in smoking)
            {
                for (int y = 0; y <= CityHouse.PlumeRows; y++)
                {
                    Assert.That(CityBackdrop.IsKept(house.X + house.ChimneyColumn, house.Y + house.Depth - 1 + y), Is.False,
                        $"the plume of the house at {house.X}, {house.Y}");
                }
            }
        }

        [Test]
        public void EveryHouse_StandsInTheCity_OnCellsOfItsOwn()
        {
            var taken = new HashSet<Vector2Int>();
            foreach (CityHouse house in CityBackdrop.Houses)
            {
                Assert.That(house.Depth, Is.InRange(2, 6));
                Assert.That(house.Roof, Is.InRange(0, CityBackdrop.RoofColours - 1));
                Assert.That(house.Wall, Is.InRange(0, CityBackdrop.WallColours - 1));
                foreach (Vector2Int cell in CellsOf(house))
                {
                    Assert.That(CityBackdrop.InExtent(cell.x, cell.y), $"{cell} is in the city");
                    Assert.That(CityBackdrop.IsKept(cell.x, cell.y), Is.False, $"{cell} is kept clear");
                    Assert.That(taken.Add(cell), $"{cell} has two houses");
                }
            }
            foreach (CityLandmark landmark in CityBackdrop.Landmarks)
            {
                foreach (Vector2Int cell in CellsOf(landmark))
                {
                    Assert.That(CityBackdrop.InExtent(cell.x, cell.y) && !CityBackdrop.IsKept(cell.x, cell.y), $"{cell} of the {landmark.Name}");
                    Assert.That(taken.Add(cell), $"{cell} has the {landmark.Name} and a house");
                }
            }
            foreach (CityLandmark landmark in CityBackdrop.Landmarks)
            {
                Assert.That(Enumerable.Range(landmark.X, landmark.Width).Any(x => taken.Contains(new Vector2Int(x, landmark.Y - 1))), Is.False,
                    $"the {landmark.Name} opens onto a lane");
            }
            foreach (CityHouse house in CityBackdrop.Houses)
            {
                Assert.That(Enumerable.Range(house.X, house.Width).Any(x => taken.Contains(new Vector2Int(x, house.Y - 1))), Is.False,
                    $"the door of the house at {house.X}, {house.Y} opens onto a lane");
            }
        }

        [Test]
        public void TheCity_LeavesNoWasteGround()
        {
            var built = new HashSet<Vector2Int>(CityBackdrop.Houses.SelectMany(CellsOf)
                .Concat(CityBackdrop.Landmarks.SelectMany(CellsOf)).Concat(CityBackdrop.CivicLots.SelectMany(CellsOf)));
            const int wide = 2, deep = 4; // a lane and room for the smallest house, door and all
            for (int x = CityBackdrop.West; x <= CityBackdrop.East - wide; x++)
            {
                for (int y = CityBackdrop.South; y <= CityBackdrop.North - deep; y++)
                {
                    bool bare = (from cx in Enumerable.Range(x, wide) from cy in Enumerable.Range(y, deep) select new Vector2Int(cx, cy))
                        .All(c => !built.Contains(c) && !CityBackdrop.IsKept(c.x, c.y));
                    Assert.That(bare, Is.False, $"{wide} x {deep} cells with no house at {x}, {y}");
                }
            }
        }

        [Test]
        public void TheCity_ReachesPastTheWidestView_FromAnywhereThePlayerStands()
        {
            const float half = CameraRigRules.MaxOrthographicSize;
            const float wide = half * CityBackdrop.WidestAspect;
            foreach (Vector2Int cell in Ground())
            {
                Assert.That(cell.x - wide, Is.GreaterThanOrEqualTo(CityBackdrop.West - 0.5f), $"west of {cell}");
                Assert.That(cell.x + wide, Is.LessThanOrEqualTo(CityBackdrop.East + 0.5f), $"east of {cell}");
                Assert.That(cell.y - half, Is.GreaterThanOrEqualTo(CityBackdrop.South - 0.5f), $"south of {cell}");
                Assert.That(cell.y + half, Is.LessThanOrEqualTo(CityBackdrop.North + 0.5f), $"north of {cell}");
            }
        }

        [Test]
        public void TheGround_CoversEveryCell_AndTheHarbourOnlyDarkens()
        {
            List<CityPatch> patches = CityBackdrop.Grounds().ToList();
            CityPatch all = patches[0];
            Assert.That((all.West, all.East, all.South, all.North),
                Is.EqualTo((CityBackdrop.West, CityBackdrop.East, CityBackdrop.South, CityBackdrop.North)));
            List<CityPatch> water = patches.Where(p => p.Ground == CityGround.Harbour).ToList();
            Assert.That(water.Count, Is.EqualTo(Docks.Bottom - CityBackdrop.South), "a row each, from the quay down");
            Assert.That(water[0].Brightness, Is.EqualTo(1f), "as the open Docks paint it");
            Assert.That(water[1].Brightness, Is.EqualTo(1f));
            Assert.That(water.Zip(water.Skip(1), (a, b) => b.Brightness <= a.Brightness).All(darker => darker));
            Assert.That(water.All(p => CityBackdrop.IsHarbour(p.West, p.South) && CityBackdrop.IsKept(p.West, p.South)));
        }

        [Test]
        public void Windows_AreSpreadOverEveryRank()
        {
            List<CityWindow> windows = CityBackdrop.Houses.SelectMany(CityBackdrop.WindowsOf).ToList();
            Assert.That(windows.All(w => w.Rank >= 0 && w.Rank < CityBackdrop.WindowRanks));
            foreach (int share in new[] { CityBackdrop.LitAtFirst, 300, 620 })
            {
                float lit = windows.Count(w => w.Rank < share) * 1000f / windows.Count;
                Assert.That(lit, Is.EqualTo(share).Within(25f), "a lit share lights about that share of the windows");
            }
            Assert.That(CityBackdrop.Houses.All(h => h.Shop >= 0 || h.WallAt(h.DoorColumn) == CityWall.DoorAndWindow));
        }

        [Test]
        public void Windows_AreOnTheStoreysAHouseHas_AndNeverOverItsDoor()
        {
            foreach (CityHouse house in CityBackdrop.Houses)
            {
                Assert.That(house.Storeys, Is.InRange(1, CityHouse.MostStoreys));
                Assert.That(house.Storeys, Is.LessThan(house.Depth), "a floor for every cell would leave no roof");
                List<CityWindow> windows = CityBackdrop.WindowsOf(house).ToList();
                Assert.That(windows.Select(w => (w.Column, w.Slot)).Distinct().Count(), Is.EqualTo(windows.Count));
                Assert.That(windows.Any(w => w.Column == house.DoorColumn && w.Slot == CityWindow.Lower), Is.False, "a window where the door is");
                Assert.AreEqual(house.Shop >= 0 ? 0 : house.Width - 1, windows.Count(w => w.Slot == CityWindow.Lower), "one in every other column, and none on a shop");
                Assert.AreEqual(house.Storeys > 1, windows.Any(w => w.Slot == CityWindow.Upper), "upstairs only with a floor there");
                Assert.AreEqual(house.Storeys > 2 ? windows.Count(w => w.Slot == CityWindow.Upper) : 0, windows.Count(w => w.Slot == CityWindow.Top));
            }
        }

        [Test]
        public void Neighbours_NeverShareARoof()
        {
            List<CityHouse> houses = CityBackdrop.Houses.ToList();
            int pairs = 0, same = 0;
            foreach ((CityHouse a, CityHouse b) in houses.Zip(houses.Skip(1)))
            {
                if (a.Y == b.Y && a.X + a.Width == b.X)
                {
                    pairs++;
                    same += a.Roof == b.Roof ? 1 : 0;
                }
            }
            Assert.That(pairs, Is.GreaterThan(100));
            Assert.That(same, Is.LessThan(pairs / 20));
        }

        /// <summary>The layout is worked out from hashes, so a change to one moves the whole city. Meant? Then change this.</summary>
        [Test]
        public void TheCity_IsTheSameCityEveryTime()
        {
            int sum = 17;
            foreach (CityHouse h in CityBackdrop.Houses)
            {
                sum = unchecked(sum * 31 + CityBackdrop.Hash(h.X * 1000 + h.Width, h.Y * 1000 + h.Depth, h.Roof * 10 + h.Wall));
            }
            Assert.That((CityBackdrop.Houses.Count, sum), Is.EqualTo((246, 2121832313)));
        }
    }
}
