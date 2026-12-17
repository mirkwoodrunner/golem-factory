using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Player;
using GolemFactory.Steam;
using GolemFactory.World;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>A steam pipe under a belt (docs/crossings-design.md), on the world the game composes.</summary>
    public class PipeCrossingTests
    {
        private const string Belt = "BeltPrefab";
        private const string Pipe = "SteamPipePrefab";
        private const string Splitter = "BeltSplitterPrefab";
        private const string Boiler = "BoilerPrefab";
        private static readonly Vector2Int Here = new Vector2Int(-4, 4);

        private SandboxWorld _world;
        private BuildModeController Build => _world.Build;
        private SteamNetwork Steam => _world.Steam;

        [SetUp]
        public void SetUp()
        {
            _world = CrateWorld.Compose();
            _world.Wallet.Pack.SetCapacityPerType(100000);
            CrateWorld.Give(_world, ItemType.Scrap, 1000);
            CrateWorld.Give(_world, ItemType.IronPlate, 1000);
            Build.History.Clear();
        }

        private int Scrap => CrateWorld.Pack(_world, ItemType.Scrap);
        private int Iron => CrateWorld.Pack(_world, ItemType.IronPlate);

        private static Vector2Int By(int x, int y) => Here + new Vector2Int(x, y);

        private string[] On(Vector2Int cell) =>
            Build.Buildings.Where(b => !b.IsRemoved && b.Cell == cell).Select(b => b.PrefabKey).OrderBy(k => k, StringComparer.Ordinal).ToArray();

        private PlaceableBuilding Get(Vector2Int cell, string key) =>
            Build.Buildings.SingleOrDefault(b => !b.IsRemoved && b.Cell == cell && b.PrefabKey == key);

        private void Hold(string key, Facing facing = Facing.North)
        {
            Build.SetActivePrefab(_world.AllPlaceables.Single(p => p.Key == key).Prefab);
            while (Build.PlacementFacing != facing)
            {
                Build.RotatePlacement();
            }
        }

        private void Drag(params Vector2Int[] cells)
        {
            Build.Click(cells[0], false);
            foreach (Vector2Int cell in cells.Skip(1))
            {
                Build.Hover(cell);
            }
            Build.Release();
        }

        private void Run(string key, Vector2Int from, Vector2Int to)
        {
            Hold(key);
            Drag(from, to);
        }

        private void Sweep(params Vector2Int[] cells)
        {
            Build.EnterDemolishMode();
            Drag(cells);
        }

        // A belt running east through Here, five long, and a pipe column crossing it at Here.
        private void Crossed()
        {
            Run(Belt, By(-2, 0), By(2, 0));
            Run(Pipe, By(0, 2), By(0, -2));
        }

        private bool Reaches(Vector2Int cell) => Steam.Reaches(cell, _world.Clock.CurrentTick);

        private void Stoke(Vector2Int cell)
        {
            Hold(Boiler);
            Drag(cell);
            Assert.IsNotNull(Get(cell, Boiler), Build.LastStatusMessage);
        }

        [Test]
        public void APipeDraggedOverABelt_GoesUnder_ForOnePipesPrice()
        {
            Run(Belt, By(-2, 0), By(2, 0));
            int iron = Iron, scrap = Scrap;
            Run(Pipe, By(0, 2), By(0, -2));

            CollectionAssert.AreEqual(new[] { Belt, Pipe }, On(Here));
            Assert.AreEqual(iron - 5, Iron);
            Assert.AreEqual(scrap, Scrap);
            PlaceableSteamPipe under = Get(Here, Pipe).GetPart<PlaceableSteamPipe>();
            Assert.AreEqual(PipeShape.Crossing, under.Shape);
            Assert.AreEqual(Facing.North, under.ShapeOrientation);
            Assert.AreEqual(Facing.East, Get(Here, Belt).Facing, "the belt isn't turned");
        }

        [Test]
        public void ABeltDraggedOverAPipe_GoesOver_AndGoodsRunThrough()
        {
            Run(Pipe, By(0, 2), By(0, -2));
            Run(Belt, By(-2, 0), By(2, 0));

            CollectionAssert.AreEqual(new[] { Belt, Pipe }, On(Here));
            for (int x = -2; x < 2; x++)
            {
                Assert.AreSame(Get(By(x + 1, 0), Belt).GetPart<PlaceableBelt>().Segment, Get(By(x, 0), Belt).GetPart<PlaceableBelt>().Segment.Next);
            }
            Assert.AreEqual(PipeShape.Crossing, Get(Here, Pipe).GetPart<PlaceableSteamPipe>().Shape);
        }

        [Test]
        public void SteamGoesAcross_AndNeverAlongTheBelt()
        {
            Crossed();
            Stoke(By(0, 3));
            Assert.IsTrue(Reaches(By(0, -3)), "past the far end");
            Assert.IsTrue(Reaches(By(1, -1)), "beside the far half");

            // A pipe at the side of the crossing, on the belt's own row, isn't joined to it.
            Sweep(By(1, 0));
            Run(Pipe, By(1, 0), By(1, 0));
            Assert.IsTrue(Steam.HasPipe(By(1, 0)));
            Assert.IsFalse(Steam.JoinsToward(Here, Facing.East));
            Assert.IsFalse(Steam.JoinsToward(By(1, 0), Facing.West));
        }

        [Test]
        public void ACrossingPowersOnlyWhatIsAtItsEnds()
        {
            Run(Belt, By(-2, 0), By(2, 0));
            Hold(Pipe);
            Drag(Here);
            Stoke(By(0, 1));
            Assert.IsTrue(Reaches(By(0, -1)));
            Assert.IsFalse(Reaches(By(1, 0)));
            Assert.IsFalse(Reaches(By(-1, 0)));
        }

        [Test]
        public void SeveralBeltsInARow_AreCrossedInOneDrag()
        {
            foreach (int y in new[] { 1, 0, -1 })
            {
                Run(Belt, By(-2, y), By(2, y));
            }
            Run(Pipe, By(0, 3), By(0, -3));
            Stoke(By(0, 4));
            Assert.AreEqual(2, On(By(0, 1)).Length);
            Assert.AreEqual(2, On(By(0, -1)).Length);
            Assert.IsTrue(Reaches(By(0, -4)));
        }

        [Test]
        public void APipeDraggedAlongABelt_Stops()
        {
            Run(Belt, By(-2, 0), By(2, 0));
            int iron = Iron;
            Run(Pipe, By(-3, 0), By(2, 0));
            Assert.AreEqual(iron - 1, Iron);
            Assert.AreEqual(1, On(By(-2, 0)).Length);
        }

        [Test]
        public void ARunCantTurnOnACrossing_ButWaitsThere()
        {
            Run(Belt, By(-2, 0), By(2, 0));
            Hold(Pipe);
            Drag(By(0, 2), Here, By(1, 0), By(0, 0), By(0, -2)); // a wobble east, then on across
            Assert.AreEqual(1, On(By(1, 0)).Length, "no pipe under the next belt along");
            Assert.AreEqual(1, On(By(0, -2)).Length, "and the run went on");
        }

        [Test]
        public void ABeltRunCantTurnOverAPipe()
        {
            Run(Pipe, By(0, 2), By(0, -2));
            Hold(Belt);
            Drag(By(-2, 0), Here, By(0, 1));
            Assert.AreEqual(Facing.East, Get(Here, Belt).Facing);
            CollectionAssert.AreEqual(new[] { Pipe }, On(By(0, 1)));
        }

        [TestCase(Pipe, Splitter, "splitter")]
        [TestCase(Splitter, Pipe, "splitter")]
        public void ASplitterIsNeverCrossed(string held, string there, string why)
        {
            Hold(there);
            Drag(Here);
            AssertRefused(held, Facing.East, there, why);
        }

        [Test]
        public void ACornerIsNotCrossed()
        {
            Hold(Belt);
            Drag(By(-2, 0), Here, By(0, -2));
            AssertRefused(Pipe, Facing.North, Belt, "corner");
        }

        [Test]
        public void ABeltAlongAPipeRun_IsRefused_AndThePipeStays()
        {
            Run(Pipe, By(0, 2), By(0, -2));
            AssertRefused(Belt, Facing.South, Pipe, "straight across");
        }

        [Test]
        public void ABeltThatWouldTurnOverAPipe_IsRefused()
        {
            Hold(Pipe);
            Drag(Here);
            Hold(Belt, Facing.South);
            Drag(By(0, 1));
            AssertRefused(Belt, Facing.East, Pipe, "turn");
        }

        // Nothing built, nothing taken, nothing charged, the ghost red, and the player told why.
        private void AssertRefused(string held, Facing facing, string there, string why)
        {
            int iron = Iron, scrap = Scrap;
            string said = null;
            Build.PopupRaised += p => said = p.Text;
            Facing stood = Get(Here, there).Facing;
            Hold(held, facing);
            Assert.AreEqual(BuildGhostState.Blocked, Build.GhostStateFor(Here));
            Drag(Here, By(1, 0));
            CollectionAssert.AreEqual(new[] { there }, On(Here));
            Assert.AreEqual(stood, Get(Here, there).Facing, "nor turned by the drag");
            Assert.AreEqual((iron, scrap), (Iron, Scrap));
            StringAssert.Contains(why, said);
        }

        [Test]
        public void TheGhostIsGoldWhereItCanCross()
        {
            Run(Belt, By(-2, 0), By(2, 0));
            Hold(Pipe);
            Assert.AreEqual(BuildGhostState.Valid, Build.GhostStateFor(Here));
        }

        [Test]
        public void AClickTakesThePipeFirst_ThenTheBelt_EachForItsPrice()
        {
            Crossed();
            int iron = Iron, scrap = Scrap;
            Sweep(Here);
            CollectionAssert.AreEqual(new[] { Belt }, On(Here));
            Assert.AreEqual((iron + 1, scrap), (Iron, Scrap));
            Assert.IsFalse(Steam.HasPipe(Here));
            Sweep(Here);
            Assert.IsEmpty(On(Here));
            Assert.AreEqual((iron + 1, scrap + 1), (Iron, Scrap));
            Assert.IsFalse(_world.Grid.IsOccupied(Here));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void ASweepTakesBoth_WhereverItStarts(int startX)
        {
            Crossed();
            int iron = Iron, scrap = Scrap;
            Sweep(By(startX, 0), By(1, 0));
            Assert.IsEmpty(On(Here));
            Assert.AreEqual((iron + 1, scrap + 2 - startX), (Iron, Scrap));
            StringAssert.StartsWith("Put back ", _world.Undo().Text);
            CollectionAssert.AreEqual(new[] { Belt, Pipe }, On(Here));
            Assert.AreEqual((iron, scrap), (Iron, Scrap));
            Assert.AreEqual(Facing.North, Steam.Crossings[Here]);
        }

        [Test]
        public void ThePipeIsWholeAgain_OnceItsBeltGoes()
        {
            Run(Pipe, By(0, 2), By(0, -2));
            Run(Belt, By(-2, 0), By(2, 0));
            StringAssert.StartsWith("Took back 5 Belts", _world.Undo().Text);
            CollectionAssert.AreEqual(new[] { Pipe }, On(Here));
            Assert.AreEqual(PipeShape.Straight, Get(Here, Pipe).GetPart<PlaceableSteamPipe>().Shape);
            Assert.IsEmpty(Steam.Crossings);
            Assert.IsTrue(_world.Grid.IsOccupied(Here));
        }

        [Test]
        public void UndoTakesBackTheLastLaid()
        {
            Crossed();
            StringAssert.StartsWith("Took back 5 Steam Pipes", _world.Undo().Text);
            CollectionAssert.AreEqual(new[] { Belt }, On(Here));
            Assert.AreEqual(Facing.East, Get(Here, Belt).Facing);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ASaveBringsACrossingBack_WhicheverWasLaidFirst(bool beltFirst)
        {
            if (beltFirst)
            {
                Crossed();
            }
            else
            {
                Run(Pipe, By(0, 2), By(0, -2));
                Run(Belt, By(-2, 0), By(2, 0));
            }
            // A pipe beyond the belt's end, on its row: beside the crossing's neighbours, not joined.
            Run(Pipe, By(3, 0), By(3, 0));
            Stoke(By(0, 3));
            string before = Picture();
            string path = Path.Combine(Path.GetTempPath(), "golem-crossing-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                _world.SaveTo(path);
                Sweep(Here, By(1, 0));
                _world.LoadFrom(path);
            }
            finally
            {
                File.Delete(path);
            }
            Assert.AreEqual(before, Picture());
            Assert.IsTrue(Reaches(By(0, -3)));
        }

        private string Picture() => string.Join("\n", Build.Buildings.Where(b => !b.IsRemoved)
            .Select(b => $"{b.Cell} {b.PrefabKey} {b.Facing} {b.GetPart<PlaceableSteamPipe>()?.Shape}").OrderBy(s => s, StringComparer.Ordinal));

        // Belts and pipes laid, swept, clicked and undone at random. Whatever happens: the pack and what
        // stands add up to what there was, a tile holds one building or a belt over a pipe, steam's idea
        // of the crossings is the floor's, and undoing nothing but this never throws.
        [Test]
        public void LaidSweptAndUndoneInAnyOrder_TheFloorTheSteamAndTheGoodsAgree()
        {
            var random = new System.Random(20261216);
            Vector2Int Any() => By(random.Next(-3, 4), random.Next(-3, 4));
            int crossed = 0;
            for (int i = 0; i < 1500; i++)
            {
                int what = random.Next(10);
                Vector2Int from = Any(), to = random.Next(2) == 0 ? new Vector2Int(from.x, Any().y) : new Vector2Int(Any().x, from.y);
                if (what < 6)
                {
                    Hold(what < 3 ? Belt : Pipe, (Facing)random.Next(4));
                    Drag(from, to, Any());
                }
                else if (what < 8)
                {
                    Sweep(from, to);
                }
                else
                {
                    _world.Undo();
                }

                List<PlaceableBuilding> standing = Build.Buildings.Where(b => !b.IsRemoved).ToList();
                int belts = standing.Count(b => b.PrefabKey == Belt), pipes = standing.Count(b => b.PrefabKey == Pipe);
                Assert.AreEqual((1000, 1000), (Scrap + belts, Iron + pipes), "step " + i);
                Assert.AreEqual((belts, pipes), (_world.Belts.Count, Steam.PipeCount), "step " + i);
                foreach (IGrouping<Vector2Int, PlaceableBuilding> tile in standing.GroupBy(b => b.Cell))
                {
                    string[] keys = On(tile.Key);
                    bool both = keys.Length == 2;
                    Assert.IsTrue(keys.Length == 1 || keys.SequenceEqual(new[] { Belt, Pipe }), $"step {i}: {string.Join(",", keys)}");
                    Assert.AreEqual(both, Steam.Crossings.ContainsKey(tile.Key), "step " + i);
                    Assert.IsTrue(_world.Grid.TryGetOccupant(tile.Key, out object on) && (!both || on == Get(tile.Key, Belt)), "step " + i);
                    if (both)
                    {
                        crossed++;
                        Assert.AreEqual(PipeCrossingRules.AxisUnder(Get(tile.Key, Belt).Facing), Steam.Crossings[tile.Key], "step " + i);
                    }
                }
            }
            Assert.Greater(crossed, 200, "the run hardly made any crossings");
        }
    }
}
