using System.Collections.Generic;
using Godot;
using GolemFactory.Civic;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// What vouchers put up in the city (docs/city-dressing-design.md): a picture on each dressed
    /// plot, standing among the buildings and golems, and, while the "Dress the city" panel is
    /// open, chalk corners on the plots. It only draws: the plots are Core's
    /// (<see cref="SandboxWorld.Dressing"/>), which also says when a piece steps aside.
    /// </summary>
    public partial class CityDressingView : Node2D
    {
        public const string RowIcon = "res://art/dressing_lamp_gas.png";
        private const string PlotArt = "res://art/dressing_plot.png";

        // The chalk's nine-patch: its corners' length, so the same picture marks one cell or nine.
        private const int PlotCorner = 20;
        private static readonly Color SelectedPlot = new Color(1.0f, 0.82f, 0.42f);
        private static readonly Color OtherPlot = new Color(1f, 1f, 1f, 0.75f);

        private readonly SandboxWorld _world;
        private readonly FxLayer _fx;
        private readonly Dictionary<DressingSite, PieceView> _pieces = new Dictionary<DressingSite, PieceView>();
        private readonly Dictionary<DressingSite, NinePatchRect> _marks = new Dictionary<DressingSite, NinePatchRect>();
        private int _version = -1;

        public CityDressingView(SandboxWorld world, FxLayer fx)
        {
            _world = world;
            _fx = fx;
            Name = "CityDressing";
            YSortEnabled = true;
        }

        // --- For scenarios ------------------------------------------------------------------
        public int PieceCount => _pieces.Count;
        public int MarksShown { get; private set; }
        public Node2D Piece(DressingSite site) => _pieces.TryGetValue(site, out PieceView view) ? view : null;
        public string PieceArt(DressingSite site) => _pieces.TryGetValue(site, out PieceView view) ? view.Art : null;

        /// <summary>Whether the plot's lamp throws its light.</summary>
        public bool IsLampLit(DressingSite site) => _pieces.TryGetValue(site, out PieceView view) && view.Throws;

        public static CityDressingView Find(Node from) =>
            (from.GetTree().GetFirstNodeInGroup(BuildingsLayer.GroupName) as BuildingsLayer)?.Dressing;

        public override void _Ready() => _world.Dressing.Dressed += OnDressed;

        public override void _ExitTree() => _world.Dressing.Dressed -= OnDressed;

        public override void _Process(double delta)
        {
            Sync();
            foreach (KeyValuePair<DressingSite, PieceView> piece in _pieces)
            {
                // Stepped aside for whatever is built, or standing, on its cells.
                piece.Value.Visible = !_world.Dressing.IsCovered(piece.Key);
                piece.Value.Light(_world.Sky.LampsLit);
            }
        }

        private void Sync()
        {
            if (_version == _world.Dressing.Version)
            {
                return;
            }
            _version = _world.Dressing.Version;
            foreach (DressingSite site in _world.Dressing.Sites)
            {
                _pieces.TryGetValue(site, out PieceView view);
                if (site.Piece == null)
                {
                    if (view != null)
                    {
                        _pieces.Remove(site);
                        view.QueueFree();
                    }
                    continue;
                }
                if (view == null)
                {
                    view = new PieceView(site, _world);
                    _pieces[site] = view;
                    AddChild(view);
                }
                view.Show(site.Piece);
            }
        }

        // Bought or swapped by the player: it lands as a building does, with dust and a glint.
        private void OnDressed(DressingSite site)
        {
            Sync();
            if (!_pieces.TryGetValue(site, out PieceView view) || _world.Dressing.IsCovered(site))
            {
                return;
            }
            view.Land();
            float half = site.Kind.size * GridConversions.CellPixels / 2f;
            _fx?.Spawn(FxKind.Dust, view.GlobalPosition + new Vector2(-half * 0.45f, 0f));
            _fx?.Spawn(FxKind.Dust, view.GlobalPosition + new Vector2(half * 0.45f, 0f));
            _fx?.Spawn(FxKind.Glint, view.GlobalPosition + new Vector2(0f, -0.8f * view.Height));
        }

        /// <summary>Marks every empty plot and the one selected; null clears them.</summary>
        public void ShowPlots(DressingSite selected, bool show)
        {
            MarksShown = 0;
            foreach (DressingSite site in _world.Dressing.Sites)
            {
                bool marked = show && (site.Piece == null || site == selected);
                if (!_marks.TryGetValue(site, out NinePatchRect mark))
                {
                    if (!marked)
                    {
                        continue;
                    }
                    mark = Mark(site);
                    _marks[site] = mark;
                    AddChild(mark);
                }
                mark.Visible = marked;
                mark.Modulate = site == selected ? SelectedPlot : OtherPlot;
                MarksShown += marked ? 1 : 0;
            }
        }

        private static NinePatchRect Mark(DressingSite site)
        {
            float side = site.Kind.size * GridConversions.CellPixels;
            return new NinePatchRect
            {
                Name = "Plot",
                Texture = GD.Load<Texture2D>(PlotArt),
                PatchMarginLeft = PlotCorner, PatchMarginRight = PlotCorner, PatchMarginTop = PlotCorner, PatchMarginBottom = PlotCorner,
                TextureFilter = TextureFilterEnum.Nearest,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                ZIndex = -1, // chalk on the ground
                Position = GridConversions.CellToWorld(site.Cell) - new Vector2(side, side) / 2f,
                Size = new Vector2(side, side),
            };
        }

        /// <summary>One plot's piece, its feet on the node's origin, so it y-sorts with everything standing.</summary>
        private sealed partial class PieceView : Node2D
        {
            private readonly SandboxWorld _world;
            private readonly Sprite2D _sprite = new Sprite2D { TextureFilter = TextureFilterEnum.Nearest };
            private readonly PointLight2D _light;
            private DressingPiece _piece;
            private bool _lit;
            private float _age = -1f;

            public PieceView(DressingSite site, SandboxWorld world)
            {
                _world = world;
                _lit = world.Sky.LampsLit;
                Name = "Piece";
                int size = site.Kind.size;
                Position = size > 1 ? GridConversions.FootprintFeet(site.Cell, size) : GridConversions.CellToWorld(site.Cell);
                if (size == 1)
                {
                    AddChild(SpritePivots.Make("ground_shadow"));
                }
                AddChild(_sprite);
                if (site.Kind.givesLight)
                {
                    _light = new PointLight2D
                    {
                        Name = "LampLight",
                        Texture = LightTexture.Banded(),
                        TextureScale = LightTexture.ScaleFor(LightingRules.StreetLampRadiusCells),
                        Color = Ugui.ToGodot(LightingRules.SconceColor),
                        Energy = LightingRules.StreetLampEnergy,
                        Position = new Vector2(0f, -LightingRules.StreetLampHeightCells * GridConversions.CellPixels),
                        Enabled = _lit,
                    };
                    AddChild(_light);
                }
            }

            public string Art { get; private set; }
            public float Height => _sprite.Texture.GetSize().Y;

            public bool Throws => _light != null && _light.Enabled;

            /// <summary>The street's lamps go on at dusk and out at dawn, flame and light together.</summary>
            public void Light(bool lit)
            {
                if (_light == null || _lit == lit)
                {
                    return;
                }
                _lit = lit;
                _light.Enabled = lit;
                Show(_piece);
            }

            public void Show(DressingPiece piece)
            {
                _piece = piece;
                string art = _lit ? piece.sprite : piece.unlitSprite ?? piece.sprite;
                if (Art == art)
                {
                    return;
                }
                Art = art;
                _sprite.Texture = GD.Load<Texture2D>("res://art/" + art + ".png");
                GridConversions.StandOnCell(_sprite);
            }

            public void Land()
            {
                if (_world.Motion.Squash)
                {
                    _age = 0f;
                    SetProcess(true);
                }
            }

            public override void _Ready() => SetProcess(_age >= 0f);

            public override void _Process(double delta)
            {
                _age += (float)delta;
                (float x, float y) = FeelRules.PlaceSquash(_age);
                _sprite.Scale = new Vector2(x, y);
                if (_age >= FeelRules.PlaceSeconds)
                {
                    _age = -1f;
                    SetProcess(false);
                }
            }
        }
    }
}
