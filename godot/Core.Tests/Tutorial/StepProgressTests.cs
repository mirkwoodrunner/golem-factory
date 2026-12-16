using NUnit.Framework;
using GolemFactory.Economy;
using GolemFactory.Tutorial;
using GolemFactory.UI;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>What a guide step counts (docs/hud-design.md §2.4): goods the guide draws with icons, and words.</summary>
    public class StepProgressTests
    {
        private static StepProgress Goods(params GoodCount[] goods) => new StepProgress("", goods);

        [Test]
        public void AGood_IsNamedForThePlayer_AndNeverCountsPastWhatIsWanted()
        {
            var plates = new GoodCount(ItemType.IronPlate, 57, 40);
            Assert.AreEqual("Iron Plate", plates.Name);
            Assert.AreEqual("40 of 40", plates.Count);
            Assert.IsTrue(plates.IsMet);
            Assert.IsFalse(new GoodCount(ItemType.IronPlate, 39, 40).IsMet);
        }

        [Test]
        public void WordsAndGoods_JoinInOrder()
        {
            StepProgress both = "Boilers dry: load Coke" + Goods(new GoodCount(ItemType.Coke, 0, 1));
            Assert.AreEqual("Boilers dry: load Coke", both.Words);
            Assert.AreEqual(1, both.Goods.Count);
            Assert.AreEqual("Boilers dry: load Coke · Coke 0 of 1", both.ToString());

            StepProgress two = Goods(new GoodCount(ItemType.Scrap, 1, 2)) + Goods(new GoodCount(ItemType.Coke, 1, 1));
            Assert.AreEqual("Scrap 1 of 2 · Coke 1 of 1", two.ToString());
        }

        [Test]
        public void NoWords_IsNothingToShow()
        {
            StepProgress none = "";
            Assert.AreSame(StepProgress.None, none);
            Assert.AreEqual("", none.ToString());
        }

        [Test]
        public void ItSaysTheSame_OnlyWhenNothingOnItDiffers()
        {
            StepProgress at3 = Goods(new GoodCount(ItemType.Coal, 3, 5));
            Assert.IsTrue(at3.Says(Goods(new GoodCount(ItemType.Coal, 3, 5))));
            Assert.IsFalse(at3.Says(Goods(new GoodCount(ItemType.Coal, 4, 5))));
            Assert.IsFalse(at3.Says(Goods(new GoodCount(ItemType.Coke, 3, 5))));
            Assert.IsFalse(at3.Says("Add the Coal cart"));
            Assert.IsFalse(at3.Says(null));
        }
    }
}
