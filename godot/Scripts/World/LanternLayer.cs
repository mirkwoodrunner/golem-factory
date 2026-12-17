using Godot;
using GolemFactory.ClockTower;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The finale's paper lanterns (docs/finale-design.md §1), over everything in the world: one <see cref="TileBatch"/>, so
    /// one draw however many golems there are. Where each is and how brightly it burns is Core's <see cref="LanternFlight"/>.
    /// It's hidden, and does nothing, while no lantern is up.
    /// </summary>
    public partial class LanternLayer : Node2D
    {
        public const string GroupName = "finale_lanterns";
        public const string ShaderPath = "res://shaders/paper_lantern.gdshader";
        public const string Picture = "paper_lantern";

        private const int OverTheRoof = 11;

        private WorldNode _world;
        private TileBatch _lanterns;

        /// <summary>The lanterns alight, for scenarios.</summary>
        public int Alight { get; private set; }

        /// <summary>The middle of the lanterns alight, in world pixels, for scenarios.</summary>
        public Vector2 Middle { get; private set; }

        /// <summary>So many lanterns with no finale, for the <c>perf</c> scenario.</summary>
        public int? Rehearsed { get; set; }

        private double _rehearsed;

        public override void _EnterTree() => AddToGroup(GroupName);

        public override void _Ready()
        {
            _world = WorldNode.Find(this);
            _lanterns = new TileBatch("Lanterns", GD.Load<Shader>(ShaderPath), 176f, OverTheRoof, capacity: 128);
            _lanterns.Node.LightMask = 0;
            var picture = GD.Load<Texture2D>("res://art/" + Picture + ".png");
            _lanterns.Material.SetShaderParameter("picture", picture);
            _lanterns.Material.SetShaderParameter("picture_px", picture.GetSize());
            _lanterns.Node.Visible = false;
            AddChild(_lanterns.Node);
        }

        public override void _Process(double delta)
        {
            Finale finale = _world?.Sandbox?.Finale;
            if (Rehearsed is int count)
            {
                _rehearsed += delta;
                Draw(count, LanternFlight.ReleaseSeconds + (float)_rehearsed, 1f, still: false);
            }
            else if (finale != null && finale.LanternLight > 0f)
            {
                Draw(finale.Lanterns, finale.LanternSeconds, finale.LanternLight, _world.Sandbox.Motion.Reduced);
            }
            else if (_lanterns.Node.Visible)
            {
                _lanterns.Node.Visible = false;
                Alight = 0;
            }
        }

        private void Draw(int count, float seconds, float burning, bool still)
        {
            _lanterns.Begin();
            Alight = 0;
            Vector2 sum = Vector2.Zero;
            for (int i = 0; i < count; i++)
            {
                LanternFlight.At(i, count, seconds, still, out Compat.Vector2 at, out float light);
                Vector2 place = GridConversions.PointToWorld(at);
                _lanterns.Add(place.Round(), 0f, new Color(light * burning, 0f, 0f, 0f));
                if (light > 0f)
                {
                    Alight++;
                    sum += place;
                }
            }
            Middle = Alight > 0 ? sum / Alight : Vector2.Zero;
            _lanterns.Node.Visible = Alight > 0;
            if (Alight > 0)
            {
                _lanterns.Commit();
            }
        }
    }
}
