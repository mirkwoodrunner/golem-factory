using System.Linq;
using NUnit.Framework;
using GolemFactory.Economy;
using GolemFactory.PunchCards;
using GolemFactory.UI;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>docs/hud-design.md §2.6: which goods of the pack the HUD shows, and that each stays put.</summary>
    public class PackGlanceTests
    {
        // Eight goods, two more than there are places.
        private static readonly string[] Eight =
        {
            ItemType.Scrap, ItemType.Coal, ItemType.Coke, ItemType.IronPlate, ItemType.Slag, ItemType.Gear, ItemType.Glass, ItemType.CopperOre,
        };

        private StorageBuffer _pack;
        private PackGlance _glance;

        [SetUp]
        public void SetUp()
        {
            _pack = new StorageBuffer("pack");
            _glance = new PackGlance();
        }

        private static RecipeIngredient[] Price(params string[] goods) =>
            goods.Select(g => new RecipeIngredient { itemType = g, quantity = 5 }).ToArray();

        private void Gain(string good, int quantity = 1)
        {
            _pack.Deposit(good, quantity);
            _glance.Look(_pack, null);
        }

        [Test]
        public void AnEmptyPack_IsNotShown_EvenWithAToolInHand()
        {
            _glance.Look(_pack, Price(ItemType.Scrap));
            Assert.IsFalse(_glance.IsShown);
            Assert.That(_glance.Goods, Is.All.Null);
        }

        [Test]
        public void GoodsTakePlacesInTheOrderTheyCome()
        {
            Gain(ItemType.Scrap, 3);
            Gain(ItemType.Coal, 40);
            Gain(ItemType.Scrap, 2);

            Assert.IsTrue(_glance.IsShown);
            CollectionAssert.AreEqual(new[] { ItemType.Scrap, ItemType.Coal, null, null, null, null }, _glance.Goods);
            Assert.AreEqual(5, _glance.CountAt(0));
            Assert.AreEqual(40, _glance.CountAt(1));
        }

        [Test]
        public void ASeventhGood_TakesThePlaceOfTheOneUnchangedLongest_AndNoOtherMoves()
        {
            foreach (string good in Eight.Take(6))
            {
                Gain(good);
            }
            Gain(Eight[0]); // the first is the freshest now, so the second goes
            Gain(Eight[6]);

            CollectionAssert.AreEqual(new[] { Eight[0], Eight[6], Eight[2], Eight[3], Eight[4], Eight[5] }, _glance.Goods);
        }

        [Test]
        public void TheToolInHand_BringsItsPrice_AndNoOtherGoodMoves()
        {
            foreach (string good in Eight)
            {
                Gain(good);
            }
            string[] before = _glance.Goods.ToArray(); // the last six; the first two have no place
            CollectionAssert.DoesNotContain(before, Eight[0]);

            _glance.Look(_pack, Price(Eight[0], Eight[7]));

            CollectionAssert.Contains(_glance.Goods, Eight[0]);
            int gone = System.Array.IndexOf(before, Eight[2]); // the one unchanged longest
            Assert.AreEqual(Eight[0], _glance.Goods[gone]);
            for (int i = 0; i < PackGlance.Places; i++)
            {
                if (i != gone)
                {
                    Assert.AreEqual(before[i], _glance.Goods[i]);
                }
            }

            _glance.Look(_pack, null);
            CollectionAssert.AreEqual(before, _glance.Goods, "the tool put down, the good it pushed out is back");
        }

        [Test]
        public void AGoodOfThePriceThePlayerHasNoneOf_ShowsAs0()
        {
            Gain(ItemType.Scrap, 30);
            _glance.Look(_pack, Price(ItemType.Scrap, ItemType.IronPlate));

            CollectionAssert.AreEqual(new[] { ItemType.Scrap, ItemType.IronPlate }, _glance.Goods.Take(2));
            Assert.AreEqual(0, _glance.CountAt(1));

            _glance.Look(_pack, null);
            Assert.IsNull(_glance.Goods[1], "nobody ever had any, so it goes with the tool");
        }

        [Test]
        public void AGoodUsedUp_StaysAt0_UntilAnotherNeedsItsPlace()
        {
            foreach (string good in Eight.Take(6))
            {
                Gain(good);
            }
            _pack.TryWithdraw(Eight[5], 1);
            _glance.Look(_pack, null);
            Assert.AreEqual(Eight[5], _glance.Goods[5]);
            Assert.AreEqual(0, _glance.CountAt(5));

            Gain(Eight[6]);
            Assert.AreEqual(Eight[6], _glance.Goods[5], "it was the last to change, but there's none of it");
        }

        [Test]
        public void ThePackEmptied_HidesIt_AndTheNextGoodComesFirst()
        {
            Gain(ItemType.Scrap);
            Gain(ItemType.Coal);
            _pack.TryWithdraw(ItemType.Scrap, 1);
            _pack.TryWithdraw(ItemType.Coal, 1);
            _glance.Look(_pack, null);
            Assert.IsFalse(_glance.IsShown);

            Gain(ItemType.Coke);
            CollectionAssert.AreEqual(new[] { ItemType.Coke, null, null, null, null, null }, _glance.Goods);
        }

        [Test]
        public void AFullPackSeenAllAtOnce_ShowsWhatThereIsMostOf()
        {
            for (int i = 0; i < Eight.Length; i++)
            {
                _pack.Deposit(Eight[i], 10 + i);
            }
            _glance.Look(_pack, null);
            CollectionAssert.AreEqual(Eight.Reverse().Take(6), _glance.Goods);
        }

        [Test]
        public void AnotherGamesPack_StartsAfresh()
        {
            Gain(ItemType.Scrap);
            Gain(ItemType.Coal);
            _pack.ClearContents();
            _pack.RestoreQuantity(ItemType.Glass, 7);
            _glance.Forget();
            _glance.Look(_pack, null);
            CollectionAssert.AreEqual(new[] { ItemType.Glass, null, null, null, null, null }, _glance.Goods);
        }

        [Test]
        public void ACount_IsNeverWiderThanAPlace()
        {
            Assert.AreEqual("0", PackGlance.Describe(0));
            Assert.AreEqual("250", PackGlance.Describe(250));
            Assert.AreEqual("999", PackGlance.Describe(999));
            Assert.AreEqual("1k", PackGlance.Describe(1999));
            Assert.AreEqual("12k", PackGlance.Describe(12_400));
            Assert.AreEqual("99k", PackGlance.Describe(250_000));
        }
    }
}
