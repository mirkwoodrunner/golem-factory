using System.Collections.Generic;
using NUnit.Framework;
using GolemFactory.Economy;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>
    /// The label cycle a depot's <c>[E]</c> walks (docs/cozy-automation-design.md §1). Short and
    /// live, built from what the stockpile has actually handled rather than from all 24 goods.
    /// </summary>
    public class DepotFilterOptionsTests
    {
        [Test]
        public void AnEmptyStockpileOffersOnlyAnyGoods()
        {
            IReadOnlyList<string> cycle = DepotFilterOptions.BuildCycle(null, null);

            Assert.AreEqual(1, cycle.Count);
            Assert.IsTrue(DepotFilterOptions.Same(DepotFilterOptions.AnyGoods, cycle[0]));
        }

        [Test]
        public void AnyGoodsAlwaysLeads_SoOneMorePressGetsBackToTheDefault()
        {
            IReadOnlyList<string> cycle = DepotFilterOptions.BuildCycle(
                new[] { ItemType.ChronometerCore, ItemType.Scrap }, null);

            Assert.IsTrue(DepotFilterOptions.Same(DepotFilterOptions.AnyGoods, cycle[0]));
        }

        [Test]
        public void KnownTypesAreOrderedByTier_NotByArrivalOrder()
        {
            // Handed deepest-first on purpose: dictionary key order is not contractual, and two
            // depots that reached the same contents by different routes must cycle identically.
            IReadOnlyList<string> cycle = DepotFilterOptions.BuildCycle(
                new[] { ItemType.Gear, ItemType.Coke, ItemType.Scrap }, null);

            CollectionAssert.AreEqual(
                new[] { DepotFilterOptions.AnyGoods, ItemType.Scrap, ItemType.Coke, ItemType.Gear },
                cycle);
        }

        [Test]
        public void DuplicatesCollapse()
        {
            IReadOnlyList<string> cycle = DepotFilterOptions.BuildCycle(
                new[] { ItemType.Scrap, ItemType.Scrap, null, "" }, null);

            CollectionAssert.AreEqual(new[] { DepotFilterOptions.AnyGoods, ItemType.Scrap }, cycle);
        }

        [Test]
        public void TheCurrentLabelSurvivesItsGoodRunningOut()
        {
            // THE RULE THAT MATTERS. A crate labelled for Iron Plate whose last Plate has just
            // been consumed must still find its own setting in its own cycle -- otherwise the
            // next press would silently retune it to something else.
            IReadOnlyList<string> cycle = DepotFilterOptions.BuildCycle(
                new[] { ItemType.Scrap }, ItemType.IronPlate);

            CollectionAssert.Contains(cycle, ItemType.IronPlate);
            // And it still sorts by tier rather than being appended at the end.
            CollectionAssert.AreEqual(
                new[] { DepotFilterOptions.AnyGoods, ItemType.Scrap, ItemType.IronPlate }, cycle);
        }

        [Test]
        public void NullAndEmptyBothMeanAnyGoods()
        {
            // A serialized field comes back as "" where code writes null. Comparing them with ==
            // would make a freshly loaded depot disagree with an identical freshly placed one.
            Assert.IsTrue(DepotFilterOptions.Same(null, ""));
            Assert.IsTrue(DepotFilterOptions.Same("", null));
            Assert.IsFalse(DepotFilterOptions.Same("", ItemType.Scrap));
            Assert.IsFalse(DepotFilterOptions.Same(ItemType.Scrap, null));
            Assert.IsTrue(DepotFilterOptions.Same(ItemType.Scrap, ItemType.Scrap));
        }

        [Test]
        public void SeveralLabels_AreKeptInTierOrder_AndReadShort()
        {
            string[] labels = { ItemType.Gear, "", ItemType.Coke, ItemType.Scrap, ItemType.Coke, null };
            CollectionAssert.AreEqual(new[] { ItemType.Scrap, ItemType.Coke, ItemType.Gear }, DepotFilterOptions.Normalise(labels));
            Assert.IsEmpty(DepotFilterOptions.Normalise(null));

            Assert.AreEqual("any goods", DepotFilterOptions.DescribeAll(DepotFilterOptions.Normalise(null)));
            Assert.AreEqual("Scrap, Coke, Gear", DepotFilterOptions.DescribeAll(DepotFilterOptions.Normalise(labels)));
            Assert.AreEqual("Scrap, Coke and 2 more",
                DepotFilterOptions.DescribeAll(new[] { ItemType.Scrap, ItemType.Coke, ItemType.Gear, ItemType.IronPlate }));
        }

        [Test]
        public void DescribeNamesTheGoodReadably()
        {
            Assert.AreEqual(DepotFilterOptions.AnyGoodsLabel, DepotFilterOptions.Describe(null));
            Assert.AreEqual(DepotFilterOptions.AnyGoodsLabel, DepotFilterOptions.Describe(""));
            Assert.AreEqual("Iron Plate", DepotFilterOptions.Describe(ItemType.IronPlate));
        }
    }
}
