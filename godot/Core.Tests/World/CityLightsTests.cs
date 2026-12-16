using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Contracts;
using GolemFactory.Player;
using GolemFactory.Save;
using GolemFactory.Tests.Data;
using GolemFactory.Tests.EditMode;
using GolemFactory.World;

namespace GolemFactory.Tests.World
{
    /// <summary>docs/city-backdrop-design.md §3: the city's windows follow the contracts and the Clock Tower.</summary>
    public class CityLightsTests
    {
        private const float Frame = 1f / 60f;

        private SandboxWorld _world;

        [SetUp]
        public void SetUp()
        {
            _world = CrateWorld.Compose();
            _world.Advance(Frame);
        }

        [TearDown]
        public void TearDown() => _world.Dispose();

        private static int City => CityLights.All.Count;

        private static float Share(SandboxWorld world) => world.CityLights.LitCount() / (float)City;

        private static HashSet<CityLight> Lit(SandboxWorld world) => CityLights.All.Where(world.CityLights.IsLit).ToHashSet();

        private void Fill(params string[] contracts) =>
            _world.Contracts.Restore(new ContractsEntry { done = _world.Contracts.Done.Concat(contracts).ToList() });

        private void Stages(int built) =>
            _world.ClockTower.Site.RestoreProgress(built, 0L, built == _world.ClockTower.Site.StageCount);

        private void Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += Frame)
            {
                _world.Advance(Frame);
            }
        }

        // --- The wards ----------------------------------------------------------------------------

        [Test]
        public void EveryBodyThatPostsAContract_HasAWard_DealtForAsManyAsItPosts()
        {
            Dictionary<CityWard, int> posted = _world.Contracts.Sequence
                .GroupBy(c => CityLights.WardOf(c.requester) ?? throw new AssertionException($"{c.requester} has no ward"))
                .ToDictionary(g => g.Key, g => g.Count());
            Assert.AreEqual(CityLights.WardCount, Enum.GetValues(typeof(CityWard)).Length);
            foreach (CityWard ward in Enum.GetValues(typeof(CityWard)))
            {
                Assert.AreEqual(posted[ward], CityLights.ContractsOf(ward), ward + "'s contracts");
                List<int> line = CityLights.All.Where(l => l.Ward == ward && l.Order >= 0).Select(l => l.Order).OrderBy(o => o).ToList();
                Assert.AreEqual(Enumerable.Range(0, posted[ward] * CityLights.PerContract), line, ward + "'s line has a window for each place");
            }
            Assert.AreEqual(CityLights.Stages, _world.ClockTower.Site.StageCount);
        }

        [Test]
        public void EveryContract_LightsSomeWindows_ThePlayerCanSee()
        {
            foreach (var contract in CityLights.All.Where(l => l.Order >= 0).GroupBy(l => (l.Ward, l.Order / CityLights.PerContract)))
            {
                List<CityHouse> houses = contract.Select(l => CityBackdrop.Houses[l.House]).ToList();
                int best = 0;
                for (int x = -FloorLayout.StreetHalfExtent; x <= FloorLayout.StreetHalfExtent; x++)
                {
                    for (int y = TownSquare.Bottom; y <= FloorLayout.HalfExtent; y++)
                    {
                        bool floor = Math.Abs(x) <= FloorLayout.HalfExtent && y >= -FloorLayout.HalfExtent
                            || y >= FloorLayout.WorldMinY && y < -FloorLayout.HalfExtent
                            || Math.Abs(x) <= TownSquare.HalfExtent && y < FloorLayout.WorldMinY;
                        best = !floor ? best : Math.Max(best, houses.Count(h => h.X >= x - 17 && h.X + h.Width - 1 <= x + 17 && Math.Abs(h.Y - y) <= 9));
                    }
                }
                Assert.That(best, Is.GreaterThanOrEqualTo(10), $"{contract.Key}: windows in one Normal view, from the workshop, street or square");
            }
        }

        // --- What lights them -----------------------------------------------------------------------

        [Test]
        public void ANewGame_HasAFewLit() => Assert.That(Share(_world), Is.EqualTo(0.12f).Within(0.012f));

        [Test]
        public void EachContract_LightsItsShare_InItsOwnWard_AndNothingGoesOut()
        {
            HashSet<CityLight> before = Lit(_world);
            foreach (ContractDefinition contract in _world.Contracts.Sequence.ToList())
            {
                Fill(contract.name);
                Run(CityLights.WakeSeconds + 0.5f);
                HashSet<CityLight> after = Lit(_world);
                Assert.That(before.IsSubsetOf(after), contract.name + " put a window out");
                after.ExceptWith(before);
                Assert.AreEqual(CityLights.PerContract, after.Count, contract.name);
                Assert.That(after.All(l => l.Ward == CityLights.WardOf(contract.requester)), contract.name + " lit another ward");
                before = Lit(_world);
            }
            Assert.AreEqual(0.02f, CityLights.PerContract / (float)City, 0.0005f);
        }

        [Test]
        public void EachTowerStage_LightsSome_InEveryWard()
        {
            HashSet<CityLight> before = Lit(_world);
            for (int stage = 1; stage <= CityLights.Stages; stage++)
            {
                Stages(stage);
                Run(CityLights.WakeSeconds + 0.5f);
                HashSet<CityLight> after = Lit(_world);
                Assert.That(before.IsSubsetOf(after));
                after.ExceptWith(before);
                Assert.That(after.Count / (float)City, Is.EqualTo(0.035f).Within(0.01f), "stage " + stage);
                Assert.AreEqual(CityLights.WardCount, after.Select(l => l.Ward).Distinct().Count(), "stage " + stage);
                before = Lit(_world);
            }
        }

        [Test]
        public void EverythingDone_LightsThreeInFive_AndEndlessContractsAddNone()
        {
            Stages(CityLights.Stages);
            Fill(_world.Contracts.Sequence.Select(c => c.name).ToArray());
            _world.CityLights.Settle();
            Assert.That(Share(_world), Is.EqualTo(0.62f).Within(0.015f));

            int lit = _world.CityLights.LitCount();
            string endless = _world.Contracts.Next.name;
            Assert.That(ContractGenerator.TryIndexOf(endless, out _), "a generated contract follows");
            Fill(endless);
            Assert.AreEqual(1, _world.Contracts.GeneratedDone);
            Run(1f);
            Assert.AreEqual(lit, _world.CityLights.LitCount());
        }

        [Test]
        public void TheOrderOfThings_MakesNoDifference()
        {
            string[] names = _world.Contracts.Sequence.Take(5).Select(c => c.name).ToArray();
            Fill(names);
            Run(8f);
            Stages(2);
            Run(5f);
            HashSet<CityLight> contractsFirst = Lit(_world);

            SandboxWorld other = CrateWorld.Compose();
            other.ClockTower.Site.RestoreProgress(2, 0L, false);
            other.Contracts.Restore(new ContractsEntry { done = names.Reverse().ToList() });
            other.Advance(Frame);
            HashSet<CityLight> stagesFirst = Lit(other);
            other.Dispose();
            Assert.That(stagesFirst.SetEquals(contractsFirst));
        }

        [Test]
        public void Creative_IsLitThroughout()
        {
            _world.Dispose();
            _world = null;
            _world = ComposeCreative();
            _world.Advance(Frame);
            Assert.AreEqual(City, _world.CityLights.LitCount());
            Run(1f);
            Assert.AreEqual(City, _world.CityLights.LitCount());
        }

        private static SandboxWorld ComposeCreative()
        {
            var definitions = AuthoredData.Load();
            SandboxSetup setup = SandboxSetupTests.LoadReal();
            setup.creativeMode = true;
            return SandboxWorld.Compose(definitions, setup, PlaceableCatalogTests.LoadReal(definitions));
        }

        // --- How they come on -------------------------------------------------------------------------

        [Test]
        public void AContractsWindows_ComeOnAFewAtATime_OverTwoSeconds()
        {
            int start = _world.CityLights.LitCount(), redraws = _world.CityLights.Version;
            Fill(_world.Contracts.Sequence[0].name);
            Run(1f);
            Assert.That(_world.CityLights.LitCount() - start, Is.InRange(CityLights.PerContract / 4, CityLights.PerContract * 3 / 4), "half way");
            Assert.That(_world.CityLights.Waking);
            Run(1.3f);
            Assert.AreEqual(CityLights.PerContract, _world.CityLights.LitCount() - start);
            Assert.That(_world.CityLights.Version - redraws, Is.InRange(8, 20), "a redraw for each few, not for each frame");

            redraws = _world.CityLights.Version;
            Run(2f);
            Assert.AreEqual(redraws, _world.CityLights.Version, "and none once they're on");
            Assert.That(_world.CityLights.Waking, Is.False);
        }

        [Test]
        public void ReducedMotion_LightsThemTogether()
        {
            _world.Motion.Reduced = true;
            int start = _world.CityLights.LitCount(), redraws = _world.CityLights.Version;
            Fill(_world.Contracts.Sequence[0].name);
            Run(0.2f);
            Assert.AreEqual(CityLights.PerContract, _world.CityLights.LitCount() - start);
            Assert.AreEqual(redraws + 1, _world.CityLights.Version);
        }

        [Test]
        public void ATowerStagesWindows_WaitForTheBell()
        {
            int start = _world.CityLights.LitCount();
            Stages(1);
            _world.Camera.BeginTowerEvent(1, "Foundation");
            Run(3f);
            Assert.AreEqual(start, _world.CityLights.LitCount(), "the camera is still on its way");
            while (_world.Camera.TowerPhase == TowerEventPhase.GlideIn) { _world.Camera.UpdateTowerEvent(Frame); }
            Run(3f);
            Assert.AreEqual(start, _world.CityLights.LitCount(), "the camera is there, and the bell hasn't struck");
            while (!_world.Camera.UpdateTowerEvent(Frame)) { }
            Run(CityLights.WakeSeconds + 0.5f);
            Assert.That(_world.CityLights.LitCount(), Is.GreaterThan(start + City / 50));
        }

        [Test]
        public void ALoad_BringsThemBackAtOnce_AndAnOlderSavePutsThemOut()
        {
            string folder = Path.Combine(Path.GetTempPath(), "golem-city-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string early = Path.Combine(folder, "early.json"), late = Path.Combine(folder, "late.json");
                HashSet<CityLight> first = Lit(_world);
                _world.SaveTo(early);
                Fill(_world.Contracts.Sequence.Take(3).Select(c => c.name).ToArray());
                Stages(1);
                Run(8f);
                HashSet<CityLight> then = Lit(_world);
                _world.SaveTo(late);

                _world.LoadFrom(early);
                Assert.That(Lit(_world).SetEquals(first));
                _world.LoadFrom(late);
                Assert.That(Lit(_world).SetEquals(then));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
