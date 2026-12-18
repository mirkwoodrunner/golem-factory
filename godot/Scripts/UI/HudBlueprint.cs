using Godot;
using GolemFactory.UI;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// What the factory is building for the city, as a small framed blueprint (docs/hud-design.md
    /// §2.4): the plan, and the building itself over it from the ground up to as much as stands, with
    /// a line where the work has reached. The pictures come in pairs of one size, the building's and
    /// the plan's (<see cref="TowerCard.PlanSuffix"/>). Its frame is the Workbench's.
    /// </summary>
    public sealed partial class HudBlueprint : Control
    {
        /// <summary>The grid's squares: a size that isn't a whole number of them cuts one at the edge.</summary>
        public const float Square = 8f;

        // Inside the frame's brass edge, and the ground a building stands on.
        private const float Border = 8f;
        private const float Foot = 9f;

        private static readonly Color Reached = new Color(0.369f, 0.839f, 0.784f); // the palette's aether, #5ed6c8

        private readonly StyleBoxTexture _frame = Ugui.NineSlice("res://art/UI/Workbench/wb_panel_blueprint.png", 12, tiled: true);
        private string _name;
        private Texture2D _building;
        private Texture2D _plan;
        private float _rows;

        /// <summary>How many of the picture's rows stand, and how many it has; for scenarios.</summary>
        public float RowsBuilt => _rows;
        public float Rows => _building?.GetHeight() ?? 0f;

        /// <summary>Whether the pictures are a pair, and fit between the frame's edges; for scenarios.</summary>
        public bool Fits =>
            _building != null && _building.GetSize() == _plan.GetSize()
            && _building.GetWidth() <= Size.X - 2f * Border && Rows <= Size.Y - Border - Foot;

        public HudBlueprint()
        {
            MouseFilter = MouseFilterEnum.Ignore;
        }

        /// <summary>Shows the pictures called <paramref name="name"/>, built to <paramref name="height"/> of the way up.</summary>
        public void Show(string name, float height)
        {
            if (name != _name)
            {
                _name = name;
                _building = GD.Load<Texture2D>($"res://art/UI/Hud/{name}.png");
                _plan = GD.Load<Texture2D>($"res://art/UI/Hud/{name}{TowerCard.PlanSuffix}.png");
                _rows = -1f;
            }
            float rows = Mathf.Round(Rows * height);
            if (rows != _rows)
            {
                _rows = rows;
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            DrawStyleBox(_frame, new Rect2(Vector2.Zero, Size));
            if (_building == null)
            {
                return;
            }
            Vector2 size = _building.GetSize();
            Vector2 at = new Vector2(Mathf.Floor((Size.X - size.X) / 2f), Size.Y - Foot - size.Y);
            DrawTexture(_plan, at);
            float above = size.Y - _rows;
            if (_rows > 0f)
            {
                DrawTextureRectRegion(_building, new Rect2(at.X, at.Y + above, size.X, _rows), new Rect2(0f, above, size.X, _rows));
            }
            if (above > 0f)
            {
                DrawRect(new Rect2(Border, at.Y + above - 1f, Size.X - 2f * Border, 1f), Reached);
            }
        }
    }
}
