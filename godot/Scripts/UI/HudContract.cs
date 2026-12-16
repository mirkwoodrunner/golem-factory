using System.Collections.Generic;
using Godot;
using GolemFactory.Contracts;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The city's contract in the column (docs/contracts-design.md §5): that there is one to take, on
    /// one line, then who asked and each good it wants. In plain ink: a contract is never an alarm.
    /// </summary>
    public sealed class HudContract : IHudPiece
    {
        private const float HeadingTop = 9f;
        private const float GoodsTop = 29f;
        private const float Foot = 9f;
        private const float Inner = HudColumn.Width - 2f * HudStyle.Inset;

        private readonly Label _heading = HudStyle.Sentence("Heading", Ugui.ToGodot(HudColours.Text));
        private readonly HudGoods _goods = new HudGoods { Name = "Goods", Columns = Inner / 2f };
        private bool _riveted;

        public HudContract()
        {
            Plate = HudStyle.SlimPlate("Contract");
            Plate.AddChild(_heading);
            Plate.AddChild(_goods);
            _goods.Position = new Vector2(HudStyle.Inset, GoodsTop);
        }

        public Panel Plate { get; }

        /// <summary>Who has work, or whose contract it is, and the goods, as drawn; empty while none is up. For scenarios.</summary>
        public string HeadingText => Plate.Visible ? _heading.Text : "";
        public string GoodsText => Plate.Visible ? _goods.Text : "";

        public float Show(SandboxWorld world)
        {
            string heading = ContractText.HudHeading(world.Contracts);
            if (heading.Length == 0)
            {
                return 0f;
            }
            IReadOnlyList<GoodCount> goods = ContractText.HudGoods(world.Contracts);
            _heading.Text = heading;
            _goods.Visible = goods.Count > 0;
            if (_riveted != _goods.Visible)
            {
                _riveted = _goods.Visible;
                HudStyle.SetRiveted(Plate, _riveted);
            }
            if (!_goods.Visible)
            {
                return HudColumn.PlaceLine(_heading, HudStyle.Inset, Inner);
            }
            HudStyle.HeightAt(_heading, Inner);
            _heading.Position = new Vector2(HudStyle.Inset, HeadingTop);
            return GoodsTop + _goods.Show(goods, Inner) + Foot;
        }
    }
}
