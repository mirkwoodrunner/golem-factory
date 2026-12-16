using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Civic;
using GolemFactory.Compat;
using GolemFactory.Contracts;
using GolemFactory.Economy;
using GolemFactory.Player;
using GolemFactory.Save;
using GolemFactory.Tests.EditMode;
using GolemFactory.Tests.World;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Tests.Civic
{
    /// <summary>docs/city-dressing-design.md: vouchers dress the square and the street, for looks only.</summary>
    public class CityDressingTests
    {
        private SandboxWorld _world;
        private readonly List<string> _warnings = new List<string>();

        [SetUp]
        public void SetUp()
        {
            _world = CrateWorld.Compose();
            _warnings.Clear();
            Debug.Warned += _warnings.Add;
        }

        [TearDown]
        public void TearDown()
        {
            Debug.Warned -= _warnings.Add;
            _world.Dispose();
        }

        private CityDressing City => _world.Dressing;

        private static void CompleteTheTower(SandboxWorld world) =>
            world.ClockTower.Site.RestoreProgress(world.ClockTower.Site.StageCount, 0L, true);

        private static DressingSite Plot(SandboxWorld world, string name) => world.Dressing.Sites.Single(s => s.Plot.name == name);

        private DressingSite Lamp => Plot(_world, "Street_LampWest1");
        private DressingSite Centre => Plot(_world, "Square_Centre");

        // --- The data ---------------------------------------------------------------------------

        [Test]
        public void EveryPlot_StandsOnClearGround_AndNoTwoShareACell()
        {
            var taken = new HashSet<Vector2Int>(SandboxLayout.Props().Select(p => new Vector2Int((int)Math.Round(p.Anchor.x), (int)Math.Round(p.Anchor.y))));
            foreach (Vector2Int cell in TownSquare.OfficeCells()) { taken.Add(cell); }
            foreach (GolemFactory.Supply.CartSpot spot in _world.Supply.Spots) { taken.Add(spot.Cell); }
            foreach (DressingSite site in City.Sites)
            {
                foreach (Vector2Int cell in site.Cells)
                {
                    Assert.IsTrue(_world.Build.IsCellBuildable(cell), $"{site.Plot.name} {cell} is not floor the player can build on");
                    Assert.IsFalse(_world.Grid.IsOccupied(cell), $"{site.Plot.name} {cell} is under a fixture");
                    Assert.IsTrue(taken.Add(cell), $"{site.Plot.name} {cell} is taken by a prop, a cart or another plot");
                }
            }
        }

        [Test]
        public void ThePlots_AreNineteen_ForTwentyThreeVouchers()
        {
            Assert.AreEqual(19, City.Sites.Count);
            Assert.AreEqual(23, City.Sites.Sum(s => s.Kind.vouchers));
            Assert.AreEqual(City.Sites.Count, City.Sites.Select(s => s.Plot.name).Distinct().Count(), "a save names a plot once");
            Assert.AreEqual(City.Sites.Count, City.Sites.Select(s => s.Plot.plotName).Distinct().Count(), "and so does the panel");
            foreach (DressingSite site in City.Sites)
            {
                Assert.GreaterOrEqual(site.Kind.pieces.Count, 2, site.Kind.name + " gives a choice");
                Assert.AreEqual(site.Kind.size * site.Kind.size, site.Cells.Count);
            }
            // The square's plots first, then the street's west to east.
            CollectionAssert.AreEqual(new[] { "The square", "The street" }, City.Sites.Select(s => s.Plot.place).Distinct());
            List<int> street = City.Sites.Where(s => s.Plot.place == "The street").Select(s => s.Cell.x).ToList();
            CollectionAssert.IsOrdered(street);
        }

        // --- Buying -----------------------------------------------------------------------------

        [Test]
        public void NothingIsOffered_BeforeTheTower()
        {
            _world.Vouchers.Give(5);
            Assert.IsFalse(City.IsOffered);
            Assert.IsFalse(City.TryDress(Lamp, Lamp.Kind.pieces[0]));
            Assert.AreEqual(5, _world.Vouchers.Count);
            Assert.IsFalse(_world.ContractPanel.Rows().Any(r => r.Action == ContractAction.DressCity));
            StringAssert.DoesNotContain("plots", _world.RunTotalsLine);

            CompleteTheTower(_world);
            Assert.IsTrue(City.IsOffered);
            ContractRow row = _world.ContractPanel.Rows().Single(r => r.Action == ContractAction.DressCity);
            Assert.AreEqual("0 of 19 plots", row.Price);
            StringAssert.EndsWith(" · 0 of 19 plots", _world.RunTotalsLine);
        }

        [Test]
        public void APlot_CostsItsVouchers_OnceAndSwapsFree()
        {
            CompleteTheTower(_world);
            _world.Vouchers.Give(4);
            int raised = 0;
            City.Dressed += _ => raised++;
            Assert.IsTrue(City.TryDress(Centre, Centre.Kind.pieces[0]));
            Assert.AreEqual(1, _world.Vouchers.Count, "the centrepiece is three");
            Assert.IsTrue(City.TryDress(Lamp, Lamp.Kind.pieces[0]));
            Assert.AreEqual(0, _world.Vouchers.Count);
            Assert.IsTrue(City.TryDress(Centre, Centre.Kind.pieces[2]), "a swap is free");
            Assert.AreEqual("Bandstand", Centre.Piece.name);
            Assert.AreEqual(3, raised);
            Assert.AreEqual(2, City.DressedCount);
        }

        [Test]
        public void ARefusal_SpendsNothing_AndChangesNothing()
        {
            CompleteTheTower(_world);
            _world.Vouchers.Give(2);
            int version = City.Version;
            Assert.IsFalse(City.TryDress(Centre, Centre.Kind.pieces[0]), "three, and there are two");
            Assert.IsFalse(City.TryDress(Lamp, Centre.Kind.pieces[0]), "a fountain is no lamp");
            Assert.IsFalse(City.TryDress(Lamp, null));
            Assert.AreEqual(2, _world.Vouchers.Count);
            Assert.AreEqual(version, City.Version);

            Assert.IsTrue(City.TryDress(Lamp, Lamp.Kind.pieces[0]));
            Assert.IsFalse(City.TryDress(Lamp, Lamp.Kind.pieces[0]), "already there");
            Assert.AreEqual(1, _world.Vouchers.Count);
        }

        // --- Never in the factory's way ---------------------------------------------------------

        [Test]
        public void ADressedPlot_IsStillBuildable_AndItsPieceStepsAside()
        {
            CompleteTheTower(_world);
            _world.Vouchers.Give(1);
            City.TryDress(Lamp, Lamp.Kind.pieces[0]);
            Assert.IsFalse(_world.Grid.IsOccupied(Lamp.Cell), "a piece is not in the grid");
            Assert.IsFalse(_world.Endpoints.TryGetEndpoint(Lamp.Cell, out _), "nor an endpoint");
            Assert.IsFalse(City.IsCovered(Lamp));

            CrateWorld.PlaceDepot(_world, Lamp.Cell);
            Assert.IsTrue(City.IsCovered(Lamp));
            Assert.IsNotNull(Lamp.Piece, "still the player's");

            _world.Build.EnterDemolishMode();
            _world.Build.PlaceOrRemove(Lamp.Cell);
            _world.Build.CancelPlacement();
            Assert.IsFalse(City.IsCovered(Lamp), "back once the depot is gone");
        }

        [Test]
        public void TheCentrepiece_StepsAside_ForABuildingOnAnyOfItsCells()
        {
            CrateWorld.PlaceDepot(_world, new Vector2Int(1, -30));
            Assert.IsTrue(City.IsCovered(Centre));
        }

        [Test]
        public void AGolemOnAPlot_CoversIt_AlthoughNotInTheGrid()
        {
            GolemFactory.Golems.GolemEntity golem = AGolem();
            DressingSite clear = City.Sites.First(s => !City.IsCovered(s));
            golem.SetPlacement(clear.Cell, golem.Facing);
            Assert.IsFalse(_world.Grid.IsOccupied(clear.Cell));
            Assert.IsTrue(City.IsCovered(clear));
        }

        private GolemFactory.Golems.GolemEntity AGolem()
        {
            GolemFactory.Diagnostics.EndgameLoad.Build(_world, GolemFactory.Diagnostics.EndgameLoadSpec.ForGolems(16));
            return _world.Golems.First(g => g != null && !g.IsRemoved);
        }

        [Test]
        public void TheFactory_MakesTheSame_WithEveryPlotDressed()
        {
            Assert.AreEqual(Made(dressed: false), Made(dressed: true));
        }

        // What a busy factory holds and has made after a minute, good by good.
        private static string Made(bool dressed)
        {
            SandboxWorld world = CrateWorld.Compose();
            try
            {
                CompleteTheTower(world);
                var load = GolemFactory.Diagnostics.EndgameLoad.Build(world, GolemFactory.Diagnostics.EndgameLoadSpec.ForGolems(32));
                if (dressed)
                {
                    world.Vouchers.Give(23);
                    foreach (DressingSite site in world.Dressing.Sites)
                    {
                        Assert.IsTrue(world.Dressing.TryDress(site, site.Kind.pieces[0]));
                    }
                }
                for (int i = 0; i < 600; i++)
                {
                    world.Advance(0.1f);
                }
                Assert.Greater(world.GoodsMadeEver, 0);
                return world.GoodsMadeEver + " made, " + load.BeltItems + " on belts, "
                    + string.Join(", ", world.Golems.Select(g => g.Program.State + " " + g.Mood));
            }
            finally
            {
                world.Dispose();
            }
        }

        // --- The panel --------------------------------------------------------------------------

        [Test]
        public void ThePanel_SaysWhatEachPlotIs_AndWhatAChoiceCosts()
        {
            CompleteTheTower(_world);
            _world.Vouchers.Give(2);
            DressingPanel panel = _world.DressingPanel;
            panel.Open();
            Assert.AreSame(Centre, panel.Selected);
            Assert.AreEqual("0 of 19 plots dressed · 2 vouchers to spend", panel.CountLine);
            DressingChoice fountain = panel.Choices()[0];
            Assert.IsFalse(fountain.Enabled);
            Assert.AreEqual("3 vouchers, and you have 2", fountain.Price);
            StringAssert.StartsWith("Not enough vouchers", panel.Choose(fountain.Piece));

            panel.Select(Lamp);
            Assert.AreEqual("1 voucher", panel.Choices()[0].Price);
            Assert.AreEqual("Near west lamp: gas lamp up. 18 plots to go.", panel.Choose(panel.Choices()[0].Piece));
            Assert.AreEqual("Here now", panel.Choices()[0].Price);
            Assert.AreEqual("Swap for free", panel.Choices()[1].Price);
            Assert.IsTrue(panel.Choices()[1].Enabled);
            DressingRow row = panel.Rows().Single(r => r.Site == Lamp);
            Assert.AreEqual("Gas lamp", row.Detail);
            Assert.AreEqual("", row.Price);
            CrateWorld.PlaceDepot(_world, Lamp.Cell);
            Assert.AreEqual("Gas lamp · hidden", panel.Rows().Single(r => r.Site == Lamp).Detail);
            StringAssert.StartsWith("Hidden while something stands here", panel.SelectedNote);
        }

        [Test]
        public void TheKeyboard_StepsThePlots_AndEnterGoesRoundThePieces()
        {
            CompleteTheTower(_world);
            _world.Vouchers.Give(3);
            DressingPanel panel = _world.DressingPanel;
            panel.Open();
            panel.Step(-1);
            Assert.AreSame(City.Sites[0], panel.Selected, "the top is the end");
            foreach (string expected in new[] { "Fountain", "GolemStatue", "Bandstand", "Fountain" })
            {
                panel.ChooseNext();
                Assert.AreEqual(expected, Centre.Piece.name);
            }
            Assert.AreEqual(0, _world.Vouchers.Count);
            panel.Step(+1);
            Assert.AreSame(City.Sites[1], panel.Selected);
            panel.ChooseNext();
            Assert.IsNull(City.Sites[1].Piece, "no vouchers left");
            panel.Step(+100);
            Assert.AreSame(City.Sites[City.Sites.Count - 1], panel.Selected);
        }

        [Test]
        public void ThePanelsText_HasNoIds()
        {
            CompleteTheTower(_world);
            DressingPanel panel = _world.DressingPanel;
            panel.Open();
            foreach (DressingSite site in City.Sites)
            {
                panel.Select(site);
                foreach (string text in panel.Rows().SelectMany(r => new[] { r.Label, r.Detail, r.Price })
                    .Concat(panel.Choices().SelectMany(c => new[] { c.Label, c.Price })).Append(panel.CountLine).Append(site.Plot.place))
                {
                    Assert.IsNull(PlayerText.RawIdIn(text), text);
                }
            }
        }

        [Test]
        public void TheRewardLine_MentionsThePlots_OnceTheyAreSold()
        {
            StringAssert.DoesNotContain("plot", ContractText.SpendNote(false));
            StringAssert.EndsWith("a cart or a plot in the city", ContractText.SpendNote(true));
        }

        // --- Saves ------------------------------------------------------------------------------

        [Test]
        public void ASave_BringsEveryPieceBack_AndAnOlderOneLeavesTheCityBare()
        {
            string folder = Path.Combine(Path.GetTempPath(), "golem-factory-dressing-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "save.json");
            SandboxWorld loaded = CrateWorld.Compose();
            try
            {
                CompleteTheTower(_world);
                _world.Vouchers.Give(5);
                City.TryDress(Centre, Centre.Kind.pieces[1]);
                City.TryDress(Lamp, Lamp.Kind.pieces[1]);
                _world.SaveTo(path);

                int chimes = 0;
                loaded.Dressing.Dressed += _ => chimes++;
                loaded.LoadFrom(path);
                Assert.AreEqual("GolemStatue", Plot(loaded, "Square_Centre").Piece.name);
                Assert.AreEqual("TwinLantern", Plot(loaded, "Street_LampWest1").Piece.name);
                Assert.AreEqual(2, loaded.Dressing.DressedCount);
                Assert.AreEqual(1, loaded.Vouchers.Count);
                Assert.AreEqual(0, chimes, "a load is not a purchase");

                loaded.Dressing.Restore(null);
                Assert.AreEqual(0, loaded.Dressing.DressedCount, "an older save has no plots");
            }
            finally
            {
                loaded.Dispose();
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public void AnUnknownPlotOrPiece_IsSkippedWithAWarning_AndTheRestComeBack()
        {
            City.Restore(new[]
            {
                new DressingEntry { plot = "Roof_Garden", piece = "GasLamp" },
                new DressingEntry { plot = "Street_LampWest1", piece = "LaserLamp" },
                new DressingEntry { plot = "Street_LampEast1", piece = "GasLamp" },
            });
            Assert.AreEqual(1, City.DressedCount);
            Assert.AreEqual(2, _warnings.Count(w => w.Contains("This save dresses")));
        }

        // --- Creative ---------------------------------------------------------------------------

        [Test]
        public void Creative_DressesForFree_FromTheOfficeItself()
        {
            SandboxWorld creative = CreativeTests.Compose(creative: true);
            try
            {
                Assert.IsTrue(creative.OfficeOpen);
                foreach (DressingSite site in creative.Dressing.Sites)
                {
                    Assert.IsTrue(creative.Dressing.TryDress(site, site.Kind.pieces[0]), site.Plot.name);
                }
                Assert.AreEqual(0, creative.Vouchers.Count);
                Assert.AreEqual("19 of 19 plots dressed · free in Creative", creative.DressingPanel.CountLine);

                var screen = new Screen();
                creative.ConfigureDressingScreen(screen);
                Vector2Int front = TownSquare.OfficeCell + new Vector2Int(0, -1);
                creative.Interactor.Position = new Vector3(front.x, front.y, 0f);
                creative.Interactor.RefreshInteractables();
                creative.Interactor.RefreshAffordance();
                Assert.AreEqual(InteractionKind.Office, creative.Interactor.CurrentPick.Kind);
                Assert.AreEqual(InteractionAffordance.Ready, creative.Interactor.CurrentAffordance);
                StringAssert.Contains("dress the city", creative.Interactor.CurrentPrompt);
                Assert.IsTrue(creative.Interactor.Interact());
                Assert.IsTrue(screen.IsOpen);
            }
            finally
            {
                creative.Dispose();
            }
        }

        private sealed class Screen : IDressingScreen
        {
            public bool IsOpen { get; private set; }
            public void Open() => IsOpen = true;
            public void Close() => IsOpen = false;
        }

        // --- The camera -------------------------------------------------------------------------

        [Test]
        public void TheCamera_GoesToAPlot_AndBackWhenThePanelCloses()
        {
            var camera = new CameraDirector();
            Assert.IsTrue(camera.LookAtPlace(new Vector2(30f, -20f)));
            Assert.AreEqual(CameraFocus.Place, camera.Focus);
            Assert.AreEqual(30f, camera.Place.x);
            camera.LeavePlace();
            Assert.AreEqual(CameraFocus.Player, camera.Focus);

            camera.BeginShowcase(new Vector2(0f, 0f));
            Assert.IsFalse(camera.LookAtPlace(new Vector2(1f, 1f)), "the title keeps its view");
            camera.LeavePlace();
            Assert.AreEqual(CameraFocus.Showcase, camera.Focus);
        }
    }
}
