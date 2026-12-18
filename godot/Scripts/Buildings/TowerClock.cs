using Godot;
using GolemFactory.ClockTower;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The finished Clock Tower's clock (docs/finale-design.md §6): its hands tell the city's hour, as the HUD's
    /// clock does, and at night its face and the lantern in its arch are lit. A child of the tower's sprite, so it
    /// swells with it, with its origin at the tower's feet. It only draws: the hour is Core's <see cref="WorldSky"/>.
    /// </summary>
    public partial class TowerClock : Node2D
    {
        public const string GlowSprite = "res://art/clock_tower_glow.png";

        private const float HandsSize = 48f;

        private static readonly StringName LongTurnKey = "long_turn";
        private static readonly StringName ShortTurnKey = "short_turn";

        private readonly WorldSky _sky;
        private Sprite2D _glow;
        private ShaderMaterial _hands;
        private float _hour = -1f;
        private int _skyVersion = -1;

        public TowerClock(WorldSky sky)
        {
            _sky = sky;
            Name = "TowerClock";
        }

        /// <summary>The hands as their shader draws them, in turns from 12; for scenarios.</summary>
        public float LongTurn => _hands.GetShaderParameter(LongTurnKey).AsSingle();
        public float ShortTurn => _hands.GetShaderParameter(ShortTurnKey).AsSingle();

        /// <summary>The lit glass as drawn, its alpha how far it's lit; for scenarios.</summary>
        public Color GlowTint => _glow.SelfModulate;

        public override void _Ready()
        {
            var canvas = new Vector2(-ClockTowerArt.CanvasWidth / 2f, -ClockTowerArt.CanvasHeight);
            _glow = new Sprite2D
            {
                Name = "Glow", Centered = false, Offset = canvas, TextureFilter = TextureFilterEnum.Nearest,
                Texture = GD.Load<Texture2D>(GlowSprite), LightMask = 0,
            };
            AddChild(_glow);
            ColorRect hands = ShaderRect.Hands("Hands", HandsSize, 16f, 10f, 3f, 3f, out _hands);
            hands.Position = canvas + new Vector2(ClockTowerArt.FaceColumn - HandsSize / 2f, ClockTowerArt.FaceRow - HandsSize / 2f);
            AddChild(hands);
            Refresh();
        }

        public override void _Process(double delta) => Refresh();

        private void Refresh()
        {
            if (!IsVisibleInTree())
            {
                return;
            }
            long told = _sky.HandsTicks;
            if (DayCycle.HourAt(told) != _hour)
            {
                _hour = DayCycle.HourAt(told);
                _hands.SetShaderParameter(LongTurnKey, DayCycle.LongHandTurn(told));
                _hands.SetShaderParameter(ShortTurnKey, DayCycle.ShortHandTurn(told));
            }
            if (_sky.Version != _skyVersion)
            {
                _skyVersion = _sky.Version;
                _glow.SelfModulate = new Color(Ugui.ToGodot(_sky.Windows), _sky.Light.Spill);
            }
        }
    }
}
