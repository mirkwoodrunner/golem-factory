using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Civic;
using GolemFactory.ClockTower;
using GolemFactory.Contracts;
using GolemFactory.Economy;
using GolemFactory.Tests.World;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>
    /// docs/hud-design.md §2.4: the top of the city's column. A stage that crawls for no stated
    /// reason is the worst thing the tower can show, so what it says is pinned like a rule.
    /// </summary>
    public class TowerCardTests
    {
        private static ClockTowerDemandReading Good(string item, int required, int delivered, bool empty = false) =>
            new ClockTowerDemandReading(
                item, required, delivered, empty ? 0 : System.Math.Min(3000, delivered * 1000 / required), empty ? 0 : 12, empty);

        /// <summary>The Movement, 42% built. The good that limits it is the first.</summary>
        private static TowerCard Movement(int speedMilli, string ranOut, int deficit, params ClockTowerDemandReading[] goods) =>
            TowerCard.ForTower(
                ClockTowerReading.Running(2, "The Movement", 42, speedMilli, goods[0].ItemType, ranOut, deficit, new List<ClockTowerDemandReading>(goods)),
                stageCount: 4);

        [Test]
        public void AStage_SaysItsName_ItsPlace_HowFarAndHowFast_AndEachGood()
        {
            TowerCard card = Movement(666, null, 0, Good(ItemType.GreatCog, 3, 2), Good(ItemType.FrameSection, 3, 5));

            Assert.AreEqual(TowerCardKind.Stage, card.Kind);
            Assert.AreEqual("The Movement", card.Title);
            Assert.AreEqual("2 of 4", card.Stage);
            Assert.AreEqual(0.42f, card.Progress, 1e-4f);
            Assert.AreEqual("42% built · 66% speed", card.Sentence);
            CollectionAssert.AreEqual(new[] { "Great Cog", "Frame Section" }, card.Goods.Select(g => g.Name));
            CollectionAssert.AreEqual(new[] { "2 of 3 a min", "5 of 3 a min" }, card.Goods.Select(g => g.Rate));
            Assert.AreEqual(2f / 3f, card.Goods[0].Share, 1e-4f);
            Assert.AreEqual(1f, card.Goods[1].Share, "full at what the stage wants, however much more arrives");
        }

        [TestCase(1000, "100% speed")]
        [TestCase(3000, "300% speed")]
        [TestCase(999, "99% speed", TestName = "Speed_IsTruncated_SoItNeverClaimsMoreThanTheTowerCredits")]
        public void Speed_IsAPercentage(int milli, string expected)
        {
            StringAssert.EndsWith(expected, Movement(milli, null, 0, Good(ItemType.Lens, 3, 3)).Sentence);
        }

        [Test]
        public void TheShortestGood_SetsThePace_AndNoneDoesWhenEnoughArrives()
        {
            TowerCard shortOfCogs = Movement(666, null, 0, Good(ItemType.GreatCog, 3, 2), Good(ItemType.FrameSection, 3, 5));
            CollectionAssert.AreEqual(new[] { TowerGoodTone.Pace, TowerGoodTone.Plain }, shortOfCogs.Goods.Select(g => g.Tone));

            TowerCard enough = Movement(1000, null, 0, Good(ItemType.GreatCog, 3, 3), Good(ItemType.FrameSection, 3, 5));
            Assert.That(enough.Goods.Select(g => g.Tone), Is.All.EqualTo(TowerGoodTone.Plain), "a good that is all there needs no pointing at");
        }

        [Test]
        public void AGoodThatRanOut_StopsTheStage_AndTheSentenceNamesItAndHowManyMore()
        {
            TowerCard card = Movement(0, ItemType.GreatCog, 3, Good(ItemType.GreatCog, 3, 0, empty: true), Good(ItemType.FrameSection, 3, 2));

            Assert.IsTrue(card.IsStopped);
            Assert.AreEqual("Stopped: needs 3 more Great Cog a minute", card.Sentence);
            CollectionAssert.AreEqual(new[] { TowerGoodTone.Stopped, TowerGoodTone.Plain }, card.Goods.Select(g => g.Tone),
                "only the good that ran out is red, not every one that is short");
        }

        [Test]
        public void WithNoShortfallToQuote_ItNeverAsksForNoneMore()
        {
            // Enough arrives again and the meter hasn't filled: "needs 0 more" reads as a contradiction.
            TowerCard card = Movement(0, ItemType.Lens, 0, Good(ItemType.Lens, 3, 3, empty: true));

            Assert.AreEqual("Stopped: ran out of Lens", card.Sentence);
        }

        [Test]
        public void BeforeItsFirstDelivery_AStageWaits_InPlainInk()
        {
            // The site's alarm isn't armed yet (ClockTowerSite), so nothing is red, and at a standstill
            // no good is slower than another.
            TowerCard card = Movement(0, null, 0, Good(ItemType.GreatCog, 3, 0, empty: true), Good(ItemType.FrameSection, 3, 0, empty: true));

            Assert.IsFalse(card.IsStopped);
            Assert.AreEqual("42% built · waiting for goods", card.Sentence);
            Assert.That(card.Goods.Select(g => g.Tone), Is.All.EqualTo(TowerGoodTone.Plain));
        }

        // --- In the composed world --------------------------------------------------------------

        [Test]
        public void TheTower_IsOneLine_UntilTheFirstZeppelin_ThenItsFirstStage()
        {
            SandboxWorld world = CreativeTests.Compose(creative: false);
            try
            {
                TowerCard closed = TowerCard.For(world);
                Assert.AreEqual(TowerCardKind.Line, closed.Kind);
                Assert.AreEqual("Clock Tower · opens with your first Zeppelin", closed.Title);
                Assert.IsEmpty(closed.Goods);

                world.TechTree.Ledger.RecordChassis(SandboxWorld.ZeppelinChassis);
                ClockTowerStageDefinition first = world.ClockTower.Site.ActiveStage;
                TowerCard open = TowerCard.For(world);
                Assert.AreEqual(TowerCardKind.Stage, open.Kind);
                Assert.AreEqual(first.stageName, open.Title);
                Assert.AreEqual("1 of " + world.ClockTower.Site.StageCount, open.Stage);
                Assert.AreEqual(TowerCard.TowerBlueprint, open.Blueprint);
                Assert.AreEqual(0f, open.BuiltHeight);
                CollectionAssert.AreEqual(first.demands.Select(d => d.itemType), open.Goods.Select(g => g.ItemType));
            }
            finally
            {
                world.Dispose();
            }
        }

        [Test]
        public void OnceTheTowerStands_ItFollowsTheCivicWorks_ThenSaysWhereTheGameGoesOn()
        {
            SandboxWorld world = CreativeTests.Compose(creative: false);
            try
            {
                ClockTowerSite tower = world.ClockTower.Site;
                tower.RestoreProgress(tower.StageCount, 0L, true);
                foreach (CivicWorkDefinition work in world.Civic.Works)
                {
                    for (int stage = 0; stage < work.stages.Count; stage++)
                    {
                        world.Civic.Restore(new Save.CivicEntry { work = work.name, stageIndex = stage });
                        TowerCard card = TowerCard.For(world);
                        Assert.AreEqual(work.workName, card.Title);
                        Assert.AreEqual($"{stage + 1} of {work.stages.Count}", card.Stage);
                        Assert.AreEqual(work.blueprint, card.Blueprint);
                        Assert.AreEqual(stage / (float)work.stages.Count, card.BuiltHeight, 1e-4f);
                        CollectionAssert.AreEqual(work.stages[stage].demands.Select(d => d.itemType), card.Goods.Select(g => g.ItemType));
                    }
                }

                world.Civic.Restore(new Save.CivicEntry { worksBuilt = world.Civic.Works.Count });
                TowerCard done = TowerCard.For(world);
                Assert.AreEqual(TowerCardKind.Note, done.Kind);
                Assert.IsTrue(done.IsDone);
                Assert.AreEqual("Clock Tower complete", done.Title, "a win, not an ending: the save runs on");
                Assert.AreEqual(ContractText.EndlessInvitation, done.Sentence);
            }
            finally
            {
                world.Dispose();
            }
        }

        [Test]
        public void ACreativeWorld_SaysWhatItIs()
        {
            SandboxWorld world = CreativeTests.Compose(creative: true);
            try
            {
                TowerCard card = TowerCard.For(world);
                Assert.AreEqual(TowerCardKind.Note, card.Kind);
                Assert.AreEqual(TowerCard.CreativeTitle, card.Title);
                Assert.AreEqual(TowerCard.CreativeNote, card.Sentence);
                Assert.IsFalse(card.IsDone);
            }
            finally
            {
                world.Dispose();
            }
        }

        [Test]
        public void NoGood_IsEverCalledByItsId()
        {
            foreach (string item in ItemTiers.CanonicalOrder)
            {
                foreach (TowerCard card in new[]
                {
                    Movement(666, null, 0, Good(item, 3, 2)),
                    Movement(0, item, 3, Good(item, 3, 0, empty: true)),
                    Movement(0, item, 0, Good(item, 3, 3, empty: true)),
                })
                {
                    string said = string.Join(" ", new[] { card.Title, card.Stage, card.Sentence, card.Goods[0].Name, card.Goods[0].Rate });
                    Assert.IsNull(PlayerText.RawIdIn(said), said);
                }
            }
        }

        // --- The blueprints ---------------------------------------------------------------------

        [Test]
        public void EveryBuilding_HasItsBlueprint_AndItsPlan()
        {
            string art = Path.Combine(AuthoredData.DataDirectory, "..", "art", "UI", "Hud");
            List<string> blueprints = AuthoredData.All<CivicWorkDefinition>().Select(w => w.blueprint).Append(TowerCard.TowerBlueprint).ToList();
            CollectionAssert.AllItemsAreUnique(blueprints, "each work has a picture of its own");
            foreach (string blueprint in blueprints)
            {
                FileAssert.Exists(Path.Combine(art, blueprint + ".png"));
                FileAssert.Exists(Path.Combine(art, blueprint + TowerCard.PlanSuffix + ".png"));
            }
        }

        [Test]
        public void TheBlueprint_RisesWithEachStage_FromTheGroundToTheSpire()
        {
            Assert.AreEqual(0f, ClockTowerArt.BuiltHeight(0, 0f));
            Assert.AreEqual(1f, ClockTowerArt.BuiltHeight(3, 1f), 1e-4f);
            float last = -1f;
            for (int built = 0; built < ClockTowerArt.FinalPicture; built++)
            {
                for (int percent = 0; percent < 100; percent++)
                {
                    float height = ClockTowerArt.BuiltHeight(built, percent / 100f);
                    Assert.Greater(height, last, $"{built} stages and {percent}%");
                    last = height;
                }
                Assert.AreEqual(ClockTowerArt.BuiltHeight(built, 1f), ClockTowerArt.BuiltHeight(built + 1, 0f), 1e-4f,
                    "a stage starts where the last one ended");
            }
        }
    }
}
