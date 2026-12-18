using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Blueprints;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Layouts;
using GolemFactory.Player;
using GolemFactory.PunchCards;
using GolemFactory.Save;
using GolemFactory.Settings;
using GolemFactory.Tests.World;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>docs/layouts-design.md §5: layouts kept under a name, listed, used again and saved.</summary>
    public class SavedLayoutTests
    {
        private const string Depot = "DepotPrefab";
        private const string Belt = "BeltPrefab";
        private static readonly Vector2Int Here = new Vector2Int(-6, 4);

        private SandboxWorld _world;
        private BuildModeController Build => _world.Build;
        private LayoutTool Tool => _world.Build.Layouts;
        private SavedLayouts Saved => _world.SavedLayouts;

        [SetUp]
        public void SetUp() => _world = Compose();

        private static SandboxWorld Compose()
        {
            SandboxWorld world = CrateWorld.Compose();
            world.Wallet.Pack.SetCapacityPerType(10000);
            foreach (string good in new[] { ItemType.Scrap, ItemType.IronPlate, ItemType.Gear })
            {
                CrateWorld.Give(world, good, 2000);
            }
            world.Patents.TryPatent(new Blueprint("a patent", "LocalPlayer", world.Definitions.Chassis["ClockworkScavenger"], null,
                new List<AppendageActionDefinition>()));
            return world;
        }

        private static Vector2Int By(int x, int y) => Here + new Vector2Int(x, y);

        private PlaceableBuilding Place(string key, Vector2Int cell, Facing facing = Facing.North)
        {
            Build.SetActivePrefab(_world.AllPlaceables.Single(p => p.Key == key).Prefab);
            while (Build.PlacementFacing != facing)
            {
                Build.RotatePlacement();
            }
            Build.Click(cell, false);
            Build.Release();
            Build.CancelPlacement();
            return Build.Buildings.Single(b => !b.IsRemoved && b.Cell == cell && b.PrefabKey == key);
        }

        // A labelled depot, a Presser over it and a belt beside: something of each kind a copy keeps.
        private void Line(Vector2Int corner, int batch = 7, string label = ItemType.Gear)
        {
            Place(Depot, corner).GetPart<ICrate>().SetLabels(new[] { label });
            Place(Belt, corner + new Vector2Int(1, 0), Facing.East);
            Assert.IsTrue(_world.StarterStation.TryConstructGolem(_world.Definitions.Chassis["BrassPresser"], out GolemEntity golem), _world.StarterStation.LastRefusalReason);
            AppendageActionDefinition haul = _world.Definitions.Appendages.Values.First(a => a.actionType == AppendageActionType.Haul);
            AppendageActionDefinition push = _world.Definitions.Appendages.Values.First(a => a.actionType == AppendageActionType.Push);
            LogicCoreDefinition always = _world.Definitions.LogicCores.Values.First(c => c.triggerType == TriggerType.AlwaysOn);
            Assert.IsTrue(GolemProgramWriter.TryWrite(golem.Program, golem.Program.chassis, always, new[] { haul, push }, new[] { ItemType.Gear, "" }, new[] { batch, 1 }));
            golem.SetPlacement(corner + new Vector2Int(0, 1), Facing.North);
        }

        private FactoryLayout Copy(Vector2Int from, Vector2Int to)
        {
            Tool.Take();
            Build.Click(from, false);
            Build.Hover(to);
            Build.Release();
            Assert.IsNotNull(Tool.Held);
            return Tool.Held;
        }

        private FactoryLayout CopyLine() => Copy(Here, By(1, 1));

        // --- Keeping one -----------------------------------------------------------------------------

        [Test]
        public void TheKey_KeepsTheLayoutInHand_ThenAsksForItsName()
        {
            var naming = new List<SavedLayout>();
            var said = new List<string>();
            _world.NamingLayout += naming.Add;
            _world.Interactor.PopupRaised += p => said.Add(p.Text);
            Assert.IsFalse(_world.KeepLayout(), "nothing in hand");
            Line(Here);
            CopyLine();

            Assert.IsTrue(_world.KeepLayout());
            Assert.AreEqual("Layout 1", Saved.All.Single().Name);
            Assert.AreEqual("Saved as Layout 1", said.Last());
            Assert.AreEqual(0, naming.Count);
            Assert.IsNotNull(Tool.Held, "it stays in hand");

            Assert.IsTrue(_world.KeepLayout());
            Assert.AreSame(Saved.All.Single(), naming.Single());
        }

        [Test]
        public void ItIsKeptOnce_WhicheverWayItsTurned_AndWhicheverLineItCameFrom()
        {
            Line(Here);
            FactoryLayout layout = CopyLine();
            SavedLayout kept = Saved.Save(layout);
            for (int i = 0; i < 4; i++)
            {
                Build.RotateKey();
                Assert.AreSame(kept, Saved.Save(Tool.Held), "turned " + (i + 1));
            }
            Build.CancelPlacement();
            Line(By(5, 0));
            Assert.AreSame(kept, Saved.Find(Copy(By(5, 0), By(6, 1))), "another golem with the same program");
            Assert.AreEqual(1, Saved.All.Count);
        }

        [Test]
        public void ADifferentBatchOrLabelOrPiece_IsAnotherLayout()
        {
            Line(Here);
            Saved.Save(CopyLine());
            Build.CancelPlacement();
            Line(By(5, 0), batch: 3);
            Saved.Save(Copy(By(5, 0), By(6, 1)));
            Build.CancelPlacement();
            Line(By(10, 0), label: ItemType.Scrap);
            Saved.Save(Copy(By(10, 0), By(11, 1)));
            Build.CancelPlacement();
            Saved.Save(Copy(Here, By(0, 1)));
            CollectionAssert.AreEqual(new[] { "Layout 1", "Layout 2", "Layout 3", "Layout 4" }, Saved.All.Select(s => s.Name));
        }

        // --- Names -------------------------------------------------------------------------------------

        private SavedLayout[] Two()
        {
            Line(Here);
            SavedLayout one = Saved.Save(CopyLine());
            Build.CancelPlacement();
            return new[] { one, Saved.Save(Copy(Here, Here)) };
        }

        [TestCase("Coke line", "Coke line")]
        [TestCase("  Coke \t  line ", "Coke line")]
        [TestCase("", "Layout 1", Description = "nothing typed")]
        [TestCase("   ", "Layout 1")]
        [TestCase("日本", "Layout 1", Description = "nothing the font has")]
        [TestCase("Façade → №5", "Façade 5", Description = "only what the font has")]
        [TestCase("ABCDEFGHIJKLMNOPQRSTUVWXYZ", "ABCDEFGHIJKLMNOPQRSTUVWX")]
        public void ANameIsWhatWasTyped_AsFarAsItCanBeDrawn(string typed, string name)
        {
            SavedLayout one = Two()[0];
            Saved.Rename(one, typed);
            Assert.AreEqual(name, one.Name);
        }

        [Test]
        public void TwoLayouts_NeverShareAName()
        {
            SavedLayout[] two = Two();
            Saved.Rename(two[0], "Gears");
            Saved.Rename(two[1], "gears");
            Assert.AreEqual("gears 2", two[1].Name);
            Saved.Rename(two[1], "Gears 2");
            Assert.AreEqual("Gears 2", two[1].Name, "its own name in other letters");
            Saved.Rename(two[0], "ABCDEFGHIJKLMNOPQRSTUVWX");
            Saved.Rename(two[1], "ABCDEFGHIJKLMNOPQRSTUVWX");
            Assert.AreEqual("ABCDEFGHIJKLMNOPQRSTUV 2", two[1].Name);
            Saved.Rename(two[0], "Layout 1");
            Build.CancelPlacement();
            Line(By(5, 0), batch: 3);
            Assert.AreEqual("Layout 2", Saved.Save(Copy(By(5, 0), By(6, 1))).Name);
        }

        [Test]
        public void ADeletedOne_IsGone_AndItsCopyInHandCanBeKeptAgain()
        {
            SavedLayout[] two = Two();
            int version = Saved.Version;
            Saved.Delete(two[1]);
            Assert.Greater(Saved.Version, version);
            Assert.AreSame(two[0], Saved.All.Single());
            Assert.IsNull(Saved.Find(Tool.Held));
            Assert.AreEqual("Layout 2", Saved.Save(Tool.Held).Name);
        }

        // --- The plate and the list ------------------------------------------------------------------

        [Test]
        public void ThePlate_OffersToKeepIt_ThenSaysItsName()
        {
            Line(Here);
            Tool.Take();
            Assert.AreEqual("", HeldTool.For(_world).Action, "no layout yet");
            Build.CancelPlacement();
            CopyLine();
            HeldTool held = HeldTool.For(_world);
            Assert.AreEqual(("Layout", "[G] Save layout"), (held.Name, held.Action));
            Saved.Rename(Saved.Save(Tool.Held), "Gears");
            held = HeldTool.For(_world);
            Assert.AreEqual(("Gears", "[G] Rename"), (held.Name, held.Action));
            KeyNames.Pad = true;
            try
            {
                Assert.AreEqual("[X] Rename", HeldTool.For(_world).Action);
            }
            finally
            {
                KeyNames.Pad = false;
            }
        }

        [Test]
        public void WithAGolemInTheArms_TheKeyIsNotNamed()
        {
            Line(Here);
            CopyLine();
            _world.Interactor.Teleport(new Vector3(Here.x, Here.y + 1, 0f));
            Assert.IsTrue(_world.Interactor.ToggleCarryGolem());
            Assert.AreEqual("Save layout", HeldTool.For(_world).Action);
        }

        [Test]
        public void ARowSaysWhatsInIt_AndWhatItCosts()
        {
            Line(Here);
            FactoryLayout layout = CopyLine();
            string price = string.Join(", ", Build.Buildings.SelectMany(b => b.Cost).Concat(_world.Definitions.Chassis["BrassPresser"].cost)
                .GroupBy(c => c.itemType).Select(g => g.Sum(c => c.quantity) + " " + ItemTiers.DisplayName(g.Key)));
            Assert.AreEqual("1 golem, 2 buildings · " + price, LayoutBrowser.Describe(layout, free: false));
            Assert.AreEqual("1 golem, 2 buildings · Free", LayoutBrowser.Describe(layout, free: true));
        }

        // --- The save ------------------------------------------------------------------------------------

        private static void SaveAndLoad(SandboxWorld from, SandboxWorld to, System.Action<SaveData> change = null)
        {
            string path = Path.Combine(Path.GetTempPath(), "golem-saved-layouts-" + System.Guid.NewGuid() + ".json");
            try
            {
                from.SaveTo(path);
                if (change != null)
                {
                    SaveData data = SaveFileIO.ReadFromFile(path);
                    change(data);
                    SaveFileIO.WriteToFile(data, path);
                }
                to.LoadFrom(path);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void ASave_KeepsThem_AndAnotherGameDoesntSeeThem()
        {
            SavedLayout[] two = Two();
            Saved.Rename(two[1], "One crate");
            SandboxWorld other = Compose();
            Assert.AreEqual(0, other.SavedLayouts.All.Count);
            SaveAndLoad(_world, other);

            CollectionAssert.AreEqual(new[] { "Layout 1", "One crate" }, other.SavedLayouts.All.Select(s => s.Name));
            other.Build.Layouts.Hold(other.SavedLayouts.All[0].Layout);
            other.Build.Click(By(8, 0), false);
            other.Build.Release();
            GolemEntity built = other.Golems.Single(g => !g.IsRemoved && g.Cell.x > Here.x + 3);
            Assert.AreEqual(7, built.Program.GetQuantityAt(0), "it stamps with its program");
        }

        [Test]
        public void ALoadedOne_IsStillTheLineItWasCopiedFrom()
        {
            Two();
            Build.CancelPlacement();
            SaveAndLoad(_world, _world);
            Assert.AreEqual("Layout 1", Saved.Find(CopyLine())?.Name);
            Build.RotateKey();
            Assert.AreEqual("Layout 1", Saved.Find(Tool.Held)?.Name);
        }

        [Test]
        public void ASaveFromBeforeThem_OrWithNone_HasNone()
        {
            SaveAndLoad(_world, _world, data => Assert.IsNull(data.savedLayouts));
            Two();
            SaveAndLoad(_world, _world, data => data.savedLayouts = null);
            Assert.AreEqual(0, Saved.All.Count);
        }

        [Test]
        public void WhatThisBuildCantName_IsLeftOut_AndAnEmptyLayoutGoes()
        {
            Two();
            SaveAndLoad(_world, _world, data =>
            {
                data.savedLayouts[0].layout.buildings[0].prefabKey = "GonePrefab";
                data.savedLayouts[1].layout.buildings[0].prefabKey = "GonePrefab";
            });
            Assert.AreEqual((1, 1), (Saved.All.Single().Layout.Buildings.Count, Saved.All.Single().Layout.Golems.Count));
        }
    }
}
