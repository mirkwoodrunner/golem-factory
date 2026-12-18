using NUnit.Framework;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Player;
using GolemFactory.Tests.EditMode;
using GolemFactory.World;

namespace GolemFactory.Tests.World
{
    /// <summary>docs/city-backdrop-design.md §2a: the roof from the street, the dimmed city from inside.</summary>
    public class WorkshopViewTests
    {
        private const float Frame = 1f / 60f;

        private SandboxWorld _world;

        [SetUp]
        public void SetUp()
        {
            _world = CrateWorld.Compose();
            Stand(0f, 0f);
            _world.Advance(Frame);
        }

        [TearDown]
        public void TearDown() => _world.Dispose();

        private WorkshopView View => _world.WorkshopView;

        private void Stand(float x, float y) => _world.Interactor.Position = new Vector3(x, y, 0f);

        private void Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += Frame)
            {
                _world.Advance(Frame);
            }
        }

        private void AssertView(bool indoors, string where)
        {
            Assert.AreEqual(indoors, View.Indoors, where);
            Assert.AreEqual(indoors ? 0f : 1f, View.Roof, where + ": the roof");
            Assert.AreEqual(indoors ? 1f : 0f, View.CityDim, where + ": the city");
        }

        [Test]
        public void ANewGame_IsIndoors_FromItsFirstFrame() => AssertView(true, "the first frame");

        [TestCase(0f, 12f, true)]
        [TestCase(-12f, -11f, true)]
        [TestCase(0f, -14f, false)]
        [TestCase(-34f, -16f, false)]
        [TestCase(0f, -28f, false)]
        [TestCase(50f, 4f, false)]
        public void WhereThePlayerStands_DecidesIt(float x, float y, bool indoors)
        {
            Stand(x, y);
            Run(WorkshopView.FadeSeconds + 0.1f);
            AssertView(indoors, $"{x}, {y}");
        }

        [Test]
        public void ItFades_OverAThirdOfASecond_AndAtOnceWithReducedMotion()
        {
            Stand(0f, -14f);
            Run(WorkshopView.FadeSeconds / 2f);
            Assert.That(View.Roof, Is.InRange(0.3f, 0.7f));
            Assert.That(View.CityDim, Is.InRange(0.3f, 0.7f));

            _world.Motion.Reduced = true;
            _world.Advance(Frame);
            AssertView(false, "reduced motion");
        }

        [Test]
        public void StandingOnTheKerb_NeverFlickers()
        {
            float kerb = -FloorLayout.HalfExtent - 0.5f;
            Stand(0f, kerb - 0.1f);
            Run(0.5f);
            AssertView(true, "a step over the kerb, from inside");
            Stand(0f, kerb - 0.5f);
            Run(0.5f);
            AssertView(false, "past it");
            Stand(0f, kerb + 0.1f);
            Run(0.5f);
            AssertView(false, "a step back over it");
            Stand(0f, kerb + 0.5f);
            Run(0.5f);
            AssertView(true, "inside again");
        }

        [Test]
        public void ABuildTool_TakesTheRoofOff_AndLeavesTheCityAlone()
        {
            Stand(0f, -14f);
            Run(0.5f);
            _world.Build.EnterDemolishMode();
            Run(0.5f);
            Assert.AreEqual(0f, View.Roof);
            Assert.AreEqual(0f, View.CityDim, "still out on the street");
            _world.Build.CancelPlacement();
            Run(0.5f);
            AssertView(false, "the tool put away");
        }

        [Test]
        public void TheCamera_TakesTheViewWithIt()
        {
            Stand(0f, -14f);
            Run(0.5f);
            Assert.That(_world.Camera.LookAtPlace(new Vector2(0f, 5f)));
            Run(0.5f);
            AssertView(true, "looking inside from the street");
            _world.Camera.LeavePlace();

            Stand(0f, 5f);
            _world.Camera.BeginTowerEvent(1, "Foundation");
            Run(0.5f);
            AssertView(false, "at the tower from inside");
        }

        [Test]
        public void TheRoof_LeavesTheFrontOpen_AndGrowsWithTheFloor()
        {
            var front = new Vector2Int(0, -FloorLayout.HalfExtent + WorkshopView.OpenRows - 1);
            var under = new Vector2Int(0, front.y + 1);
            var back = new Vector2Int(0, FloorLayout.HalfExtent);
            Assert.That(View.Hides(under), Is.False, "the roof is off");

            Stand(0f, -14f);
            Run(0.5f);
            Assert.That(View.Hides(front), Is.False, "the last open row");
            Assert.That(View.Hides(under) && View.Hides(back) && View.Hides(new Vector2Int(-FloorLayout.HalfExtent, 0)));
            Assert.That(View.Hides(new Vector2Int(FloorLayout.HalfExtent + 1, 0)), Is.False, "past the wall");

            var bought = new Vector2Int(0, FloorLayout.HalfExtent + 1);
            Assert.That(View.Hides(bought), Is.False);
            Assert.That(_world.FloorExpansion.TryPurchaseExpansion(free: true));
            Assert.That(View.Hides(bought), "a bought row is under it");
        }

        [Test]
        public void TheCityOffice_IsSeeThrough_OnlyForWhatIsBehindIt()
        {
            Vector2Int office = TownSquare.OfficeCell;
            Stand(office.x, office.y - 1f);
            Assert.That(_world.OfficeSeeThrough, Is.False, "in front of it");
            Stand(office.x, office.y + TownSquare.OfficeDepth);
            Assert.That(_world.OfficeSeeThrough, "on the cell behind it");
            Stand(office.x, office.y + 5f);
            Assert.That(_world.OfficeSeeThrough, Is.False, "past its roof");
            Stand(office.x - 3f, office.y + TownSquare.OfficeDepth);
            Assert.That(_world.OfficeSeeThrough, Is.False, "to one side");

            Assert.That(_world.Camera.LookAtPlace(new Vector2(office.x, office.y + 3f)));
            Assert.That(_world.OfficeSeeThrough, "the camera is on something behind it");
            _world.Camera.LeavePlace();
            _world.Build.EnterDemolishMode();
            Assert.That(_world.OfficeSeeThrough, "a build tool is out");
        }
    }
}
