using Godot;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The workshop seen from the street (docs/city-backdrop-design.md §2a): a saw-tooth roof with glass that faces
    /// the street, two stacks, and a brick front over the open rows. Core's <see cref="WorkshopView"/> says how much
    /// of it shows. Drawn once, and again only when Floor Expansion moves the back wall.
    ///
    /// <para>
    /// Over everything in the world and under every label and screen. No lamp lights it, so it costs a few draws
    /// and nothing for what is under it.
    /// </para>
    /// </summary>
    public partial class WorkshopRoofLayer : Node2D
    {
        public static readonly StringName GroupName = "workshop_roof";

        public const string SheetPath = "res://art/workshop_roof.png";

        /// <summary>Above the world's effects (<see cref="FxLayer"/>, 1).</summary>
        private const int Z = 10;

        private const int Cell = GridConversions.CellPixels;

        // Where each piece sits on the sheet: the same table as Tools/Art/generate_city_art.py's ROOF_PIECES.
        private const int BayWidth = 2 * Cell, BayHeight = 3 * Cell, BayKinds = 4, FrontHeight = 190;
        private static readonly Rect2 Front = new Rect2(0, BayHeight, BayWidth, FrontHeight);
        private static readonly Rect2 Gear = new Rect2(BayWidth, BayHeight, BayWidth, FrontHeight);
        private static readonly Rect2 Stack = new Rect2(BayKinds * BayWidth, 0, 148, 280);
        public static readonly Vector2 SheetSize = new Vector2(BayKinds * BayWidth + 148, BayHeight + FrontHeight);

        // Thirteen bays: the room and its side walls, with the gear in the middle.
        private const int Bays = FloorLayout.HalfExtent + 1;

        /// <summary>The columns the stacks stand over, in cells.</summary>
        private static readonly float[] StackColumns = { -7.5f, 8.5f };

        private const int ShadeHeight = 56;
        private static readonly Color Shade = new Color(0.08f, 0.05f, 0.06f, 0.6f);

        // The front wall's foot, and the top of it, in world pixels.
        private const float Foot = (-WorkshopView.RoofFront + 0.5f) * Cell;
        private const float WallTop = Foot - FrontHeight;

        /// <summary>The smoke from the two stacks, over the roof. Hidden with it.</summary>
        public TileBatch Smoke { get; private set; }

        private Texture2D _sheet;
        private WorldNode _world;
        private int _drawnNorth = int.MinValue;
        private int _skyVersion = -1;

        /// <summary>The floor's north row the roof was last drawn for, for a scenario.</summary>
        public int DrawnNorth => _drawnNorth;

        public Vector2 DrawnSheetSize => _sheet.GetSize();

        public override void _EnterTree() => AddToGroup(GroupName);

        public override void _Ready()
        {
            ZIndex = Z;
            LightMask = 0;
            Visible = false;
            _sheet = GD.Load<Texture2D>(SheetPath);
            _world = WorldNode.Find(this);

            Smoke = ChimneySmoke.Stacks(Z);
            for (int i = 0; i < StackColumns.Length; i++)
            {
                ChimneySmoke.Add(Smoke, StackAt(StackColumns[i]) + new Vector2(Stack.Size.X / 2f, 6f), 400 * i);
            }
            Smoke.Commit();
            AddChild(Smoke.Node);
        }

        public override void _Process(double delta)
        {
            WorkshopView view = _world.Sandbox.WorkshopView;
            float shown = view?.Roof ?? 0f;
            Visible = shown > 0f;
            if (!Visible)
            {
                return;
            }
            if (Modulate.A != shown)
            {
                Modulate = new Color(1f, 1f, 1f, shown);
            }
            if (_world.Sandbox.Sky.Version != _skyVersion)
            {
                _skyVersion = _world.Sandbox.Sky.Version;
                SelfModulate = Ugui.ToGodot(_world.Sandbox.Sky.WorkshopRoof); // its own: the smoke is a child
                Smoke.Node.SelfModulate = Ugui.ToGodot(_world.Sandbox.Sky.Open);
            }
            if (_world.Bounds.NorthExtent != _drawnNorth)
            {
                _drawnNorth = _world.Bounds.NorthExtent;
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            Color tint = Colors.White; // the hour's is the node's
            const float left = -Bays * BayWidth / 2f;
            const float right = -left;
            const float foot = Foot, wallTop = WallTop;
            float top = (-_drawnNorth - 2) * Cell; // over the back wall's face, two cells tall

            // The shade under the girder, on whatever stands in the open rows.
            var clear = new Color(Shade, 0f);
            const float inside = Cell / 2f; // the side walls are out in the light
            DrawPolygon(
                new[] { new Vector2(left + inside, foot), new Vector2(right - inside, foot), new Vector2(right - inside, foot + ShadeHeight), new Vector2(left + inside, foot + ShadeHeight) },
                new[] { Shade, Shade, clear, clear });

            for (int bay = 0; bay < Bays; bay++)
            {
                float x = left + bay * BayWidth;
                int row = 0;
                for (float y = wallTop; y > top; y -= BayHeight, row++)
                {
                    // The bay at the back is cut at the wall, its glass and the last of its slates left.
                    float height = Mathf.Min(BayHeight, y - top);
                    int kind = CityBackdrop.Hash(bay, row, 30) % BayKinds;
                    Piece(new Vector2(x, y - height), new Rect2(kind * BayWidth, BayHeight - height, BayWidth, height), tint);
                }
                Piece(new Vector2(x, wallTop), bay == Bays / 2 ? Gear : Front, tint);
            }

            foreach (float column in StackColumns)
            {
                Piece(StackAt(column), Stack, tint);
            }
        }

        private static Vector2 StackAt(float column) => new Vector2(column * Cell - Stack.Size.X / 2f, WallTop - 12 - Stack.Size.Y);

        private void Piece(Vector2 at, Rect2 region, Color tint) =>
            DrawTextureRectRegion(_sheet, new Rect2(at, region.Size), region, tint);
    }
}
