using Godot;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// Smoke from the city's chimneys and from the workshop's two stacks (docs/city-backdrop-design.md §4). Each
    /// is one <see cref="TileBatch"/>, so one draw however many chimneys, and nothing is done for it in a frame:
    /// the shader moves it on the factory's clock.
    /// </summary>
    public static class ChimneySmoke
    {
        public const string ShaderPath = "res://shaders/chimney_smoke.gdshader";

        /// <summary>How the plumes' starts are spread: in this many steps of a puff's life.</summary>
        private const int Starts = 1000;

        // The mouth's place in the quad, from its centre: at the foot and to the west, as the plume leans east.
        private static readonly Vector2 HouseMouth = new Vector2(-40f, 84f);
        private static readonly Vector2 StackMouth = new Vector2(-90f, 200f);

        public static TileBatch Houses(int z) => Batch(z, 192f, HouseMouth, rise: 146f, lean: 50f, small: 8f, large: 24f, thickness: 0.7f);

        public static TileBatch Stacks(int z) => Batch(z, 448f, StackMouth, rise: 350f, lean: 150f, small: 24f, large: 60f, thickness: 0.65f);

        /// <summary>A plume from a mouth, in world pixels.</summary>
        public static void Add(TileBatch smoke, Vector2 mouth, int seed)
        {
            var place = (Vector2)smoke.Material.GetShaderParameter("mouth");
            smoke.Add((mouth - place).Round(), 0f, new Color(seed % Starts / (float)Starts, 0f, 0f, 0f));
        }

        private static TileBatch Batch(int z, float quad, Vector2 mouth, float rise, float lean, float small, float large, float thickness)
        {
            var smoke = new TileBatch("Smoke", GD.Load<Shader>(ShaderPath), quad, z);
            smoke.Node.LightMask = 0;
            smoke.Material.SetShaderParameter("rise_ticks", (float)TickVisuals.SmokeRiseTicks);
            smoke.Material.SetShaderParameter("mouth", mouth);
            smoke.Material.SetShaderParameter("rise_px", rise);
            smoke.Material.SetShaderParameter("lean_px", lean);
            smoke.Material.SetShaderParameter("small_px", small);
            smoke.Material.SetShaderParameter("large_px", large);
            smoke.Material.SetShaderParameter("thickness", thickness);
            return smoke;
        }
    }
}
