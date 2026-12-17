using Godot;
using GolemFactory.Supply;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// One supply-cart spot on the street, drawn (docs/supply-design.md §1): the roped-off spot,
    /// or the cart standing on it in its good's market-cart art. It stands like a stall, its feet
    /// on its node's origin, so the stalls' y-sort and pivots hold. It only reads Core's spot and
    /// swaps the picture when the cart comes, goes or changes its good. A cart hangs a lantern, lit with the
    /// street's lamps (docs/day-night-design.md §7).
    /// </summary>
    public partial class CartSpotView : Node2D
    {
        private readonly CartSpot _spot;
        private Sprite2D _sprite;
        private Sprite2D _lantern;
        private Sprite2D _pool;
        private int _skyVersion = -1;
        private static CanvasItemMaterial _added;

        /// <summary>The sprite name showing, for scenarios.</summary>
        public string Shown { get; private set; }

        public CartSpot Spot => _spot;

        public CartSpotView() { } // Godot needs a parameterless constructor for every node type.

        public CartSpotView(CartSpot spot) => _spot = spot;

        /// <summary>Whether the spot can take a cart now: a quay spot is hidden until the Docks open (region-design §2).</summary>
        public System.Func<CartSpot, bool> IsOpen { get; set; }

        /// <summary>The hour, for the lantern.</summary>
        public World.WorldSky Sky { get; set; }

        /// <summary>The lantern's picture and how much of its light is on the ground, for scenarios.</summary>
        public string LanternShown { get; private set; }
        public float Spill => _pool != null && _pool.Visible ? _pool.SelfModulate.A : 0f;

        public override void _Ready()
        {
            Shown = SupplyArt.SpriteFor(_spot);
            _sprite = SpritePivots.Make(Shown);
            AddChild(_sprite);
            ShowLantern();
        }

        // Made with the spot's first cart: most spots are rope for most of a game.
        private void ShowLantern()
        {
            bool hangs = SupplyArt.HangsLantern(_spot);
            if (_lantern == null && hangs)
            {
                _added ??= new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
                _pool = new Sprite2D
                {
                    Name = "LanternSpill", Texture = LightTexture.Banded(), Material = _added, LightMask = 0,
                    TextureFilter = TextureFilterEnum.Nearest,
                    ZIndex = -1, // on the ground, under whoever walks there
                    Position = new Vector2(LanternColumn + 12f, 0f),
                    Scale = new Vector2(1f, 0.6f) * LightTexture.ScaleFor(World.LightingRules.LanternRadiusCells),
                };
                AddChild(_pool);
                _lantern = new Sprite2D { Name = "Lantern", TextureFilter = TextureFilterEnum.Nearest };
                AddChild(_lantern);
            }
            if (_lantern == null)
            {
                return;
            }
            _lantern.Visible = hangs;
            _pool.Visible = hangs && Sky.LampsLit;
            _pool.SelfModulate = Ugui.ToGodot(Sky.LanternSpill);
            string name = !hangs ? null : Sky.LampsLit ? SupplyArt.LanternSprite : SupplyArt.UnlitLanternSprite;
            if (name != LanternShown && name != null)
            {
                _lantern.Texture = GD.Load<Texture2D>("res://art/" + name + ".png");
                SpritePivots.Apply(_lantern, name); // on a cart's canvas
            }
            LanternShown = name;
        }

        // The lantern's column on the carts' canvas, from its middle.
        private const float LanternColumn = -42f;

        public override void _Process(double delta)
        {
            // Set only on a change: assigning Visible every frame on every spot cost a 20 ms
            // hitch in the `perf` scenario's first phase.
            bool open = IsOpen == null || IsOpen(_spot);
            if (Visible != open)
            {
                Visible = open;
            }
            string name = SupplyArt.SpriteFor(_spot);
            if (name == Shown)
            {
                if (_lantern != null && Sky.Version != _skyVersion)
                {
                    _skyVersion = Sky.Version;
                    ShowLantern();
                }
                return;
            }
            Shown = name;
            ShowLantern();
            _sprite.Texture = GD.Load<Texture2D>("res://art/" + name + ".png");
            SpritePivots.Apply(_sprite, name); // every cart shares the spot's 96x120 canvas and pivot
        }
    }
}
