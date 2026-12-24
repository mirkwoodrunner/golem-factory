using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// Draws Core's <see cref="CityBackdrop"/> in place of the grey past the walls
    /// (docs/city-backdrop-design.md §5): the ground, then the houses and what stands between them, all
    /// from one sheet.
    ///
    /// <para>
    /// It shares the floor's z (nothing goes below −10) and comes before the floor in the scene, so the
    /// floor is drawn over it and buying a row or opening the Docks needs nothing from here. The houses are
    /// split into chunks of <see cref="ChunkCells"/> cells: each is drawn once and kept by the renderer, which
    /// skips the ones off screen. The lit windows are Core's <see cref="CityLights"/>. No lamp
    /// lights the city, so it adds nothing to what a lamp costs.
    /// </para>
    /// </summary>
    public partial class CityLayer : Node2D
    {
        public static readonly StringName GroupName = "city_backdrop";

        public const int ChunkCells = 16;

        private const int Cell = GridConversions.CellPixels;

        private sealed class Chunk
        {
            public Node2D Node;

            /// <summary>The lit windows, over the houses: redrawn when one more comes on, where the houses never are.</summary>
            public Node2D Lit;
            public readonly List<CityLight> Windows = new List<CityLight>();

            /// <summary>Which of them were drawn: their places in the list, hashed. A load can light as many, but others.</summary>
            public int? Drawn;
            public readonly List<CityHouse> Houses = new List<CityHouse>();
            public readonly List<CityPiece> Pieces = new List<CityPiece>();
            public readonly List<CityLandmark> Landmarks = new List<CityLandmark>();
        }

        private readonly Dictionary<Vector2I, Chunk> _chunks = new Dictionary<Vector2I, Chunk>();
        private Texture2D _sheet, _places, _cobble, _yard, _water, _civicSheet;
        private Node2D _ground, _harbour, _spill;
        private List<(int From, int To)>[] _litRuns;

        /// <summary>The chimneys' smoke, over the houses and under the floor: filled once.</summary>
        public TileBatch Smoke { get; private set; }

        // The civic works' lots and the tram's line, redrawn only when what the works have built changes; the
        // tram and the barge, moved each frame on the factory's clock (docs/city-backdrop-design.md §4).
        private Node2D _civic, _civicLit, _tram, _tramLit, _barge;
        private int _extrasShown = -1;

        private WorldNode _world;
        private int _drawnVersion = -1;
        private int _skyVersion = -1;

        /// <summary>The houses' and the lit windows' tints as drawn, off a canvas of each, for a scenario.</summary>
        public Color HousesTint => _chunks.Values.First().Node.SelfModulate;
        public Color WindowsTint => _chunks.Values.First().Lit.SelfModulate;

        /// <summary>The shop windows' light on the lane, for a scenario: none of it drawn by day.</summary>
        public Color SpillTint => _spill.Visible ? _spill.SelfModulate : Colors.Transparent;

        /// <summary>The patches of light in front of each kind of shop, for a scenario.</summary>
        public IEnumerable<int> SpillPatches => _litRuns.Select(r => r.Count);

        public int ChunkCount => _chunks.Count;

        /// <summary>What the civic works' canvases were last drawn for (<see cref="CityExtras.Shown"/>), for a scenario.</summary>
        public int ExtrasDrawn => _extrasShown;

        /// <summary>The tram and the barge as drawn, for a scenario: their feet in world pixels, and which way the barge faces.</summary>
        public bool TramShown => _tram.Visible;
        public Vector2 TramFoot => _tram.Position;
        public Vector2 BargeFoot => _barge.Position;
        public bool BargeFacesEast => _barge.Scale.X < 0f;

        public Vector2 CivicSize => _civicSheet.GetSize();

        /// <summary>The windows drawn lit, for a scenario.</summary>
        public int LitWindows { get; private set; }

        /// <summary>The sheet's size, for a scenario to compare with <see cref="CityArt.SheetSize"/>.</summary>
        public Vector2 SheetSize => _sheet.GetSize();

        public Vector2 PlacesSize => _places.GetSize();

        /// <summary>The ground it covers, in world pixels.</summary>
        public static Rect2 Covers
        {
            get
            {
                Vector2 corner = CellCorner(CityBackdrop.West, CityBackdrop.North);
                return new Rect2(corner, CellCorner(CityBackdrop.East + 1, CityBackdrop.South - 1) - corner);
            }
        }

        public override void _EnterTree() => AddToGroup(GroupName);

        public override void _Ready()
        {
            ZIndex = FloorLayer.FloorZ;
            _sheet = ArtTexture.Load(CityArt.SheetPath);
            _places = ArtTexture.Load(CityArt.PlacesPath);
            _cobble = ArtTexture.Load(CityArt.CobblePath);
            _yard = ArtTexture.Load(CityArt.YardPath);
            _water = ArtTexture.Load(CityArt.WaterPath);

            _ground = Canvas("Ground");
            _ground.TextureRepeat = TextureRepeatEnum.Enabled;
            _ground.Draw += () => DrawGround(_ground, harbour: false);
            _harbour = Canvas("Harbour");
            _harbour.TextureRepeat = TextureRepeatEnum.Enabled;
            _harbour.Draw += () => DrawGround(_harbour, harbour: true);

            _world = WorldNode.Find(this);
            foreach (CityHouse house in CityBackdrop.Houses)
            {
                ChunkAt(house.X, house.Y).Houses.Add(house);
            }
            foreach (CityLight light in CityLights.All)
            {
                CityHouse house = CityBackdrop.Houses[light.House];
                ChunkAt(house.X, house.Y).Windows.Add(light);
            }
            foreach (CityPiece piece in CityBackdrop.Pieces)
            {
                ChunkAt(Mathf.FloorToInt(piece.Foot.x), Mathf.FloorToInt(piece.Foot.y)).Pieces.Add(piece);
            }
            foreach (CityLandmark landmark in CityBackdrop.Landmarks)
            {
                ChunkAt(landmark.X, landmark.Y).Landmarks.Add(landmark);
            }

            // After every chunk, so over the houses; nothing south of a lot reaches into it (CityExtrasTests).
            _civicSheet = ArtTexture.Load(CityArt.CivicPath);
            _civic = Canvas("Civic");
            _civic.Draw += DrawCivic;
            _civicLit = Canvas("Lit", _civic);
            _civicLit.Draw += DrawCivicLit;
            _tram = Canvas("Tram");
            _tram.Draw += () => DrawMover(_tram, _civicSheet, CityArt.CivicPiece("tram"));
            _tramLit = Canvas("Lit", _tram);
            _tramLit.Draw += () => DrawMover(_tramLit, _civicSheet, Glow(CityArt.CivicPiece("tram")));
            _tram.Visible = false;
            _barge = Canvas("Barge");
            _barge.Draw += () => DrawMover(_barge, _sheet, CityArt.Piece("barge"));

            // At load, not at the first dusk: it reads a picture's pixels.
            Image places = _places.GetImage();
            _litRuns = Enumerable.Range(0, CityBackdrop.ShopFronts).Select(shop => LitRuns(places, CityArt.ShopFront(shop))).ToArray();
            _spill = Canvas("ShopSpill");
            _spill.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
            _spill.Draw += DrawSpill;

            Smoke = ChimneySmoke.Houses(ZIndex);
            foreach (CityHouse house in CityBackdrop.Houses)
            {
                if (house.Smokes)
                {
                    ChimneySmoke.Add(Smoke, SmokeFrom(house), CityBackdrop.Hash(house.X, house.Y, 16));
                }
            }
            Smoke.Commit();
            AddChild(Smoke.Node); // after the houses, so over them all
        }

        public override void _Process(double delta)
        {
            Light(_world.Sandbox.Sky);
            Move();
            CityLights lights = _world.Sandbox.CityLights;
            if (lights == null || lights.Version == _drawnVersion)
            {
                return;
            }
            _drawnVersion = lights.Version;
            LitWindows = 0;
            foreach (Chunk chunk in _chunks.Values)
            {
                int which = 17;
                for (int i = 0; i < chunk.Windows.Count; i++)
                {
                    if (lights.IsLit(chunk.Windows[i]))
                    {
                        which = unchecked(which * 31 + i);
                        LitWindows++;
                    }
                }
                if (which != chunk.Drawn)
                {
                    chunk.Drawn = which;
                    chunk.Lit.QueueRedraw();
                }
            }
        }

        // The hour's tints go on the canvases, so no house is drawn again for them. Each canvas's own, not its
        // children's: the lit windows have theirs.
        private void Light(WorldSky sky)
        {
            if (sky.Version == _skyVersion)
            {
                return;
            }
            _skyVersion = sky.Version;
            _ground.SelfModulate = Ugui.ToGodot(sky.Ground);
            _harbour.SelfModulate = Ugui.ToGodot(sky.Open);
            Color houses = Ugui.ToGodot(sky.Houses);
            Color windows = Ugui.ToGodot(sky.Windows);
            foreach (Chunk chunk in _chunks.Values)
            {
                chunk.Node.SelfModulate = houses;
                chunk.Lit.SelfModulate = windows;
            }
            Smoke.Node.SelfModulate = Ugui.ToGodot(sky.Open);
            _civic.SelfModulate = _tram.SelfModulate = _barge.SelfModulate = houses;
            _civicLit.SelfModulate = _tramLit.SelfModulate = windows;
            _spill.SelfModulate = Ugui.ToGodot(sky.ShopSpill);
            _spill.Visible = sky.ShopSpill.a > 0f;
        }

        // --- The civic works, the tram and the barge (§4) ------------------------------------------

        private void Move()
        {
            SandboxWorld sandbox = _world.Sandbox;
            CityExtras extras = sandbox.CityExtras;
            if (extras != null && extras.Shown != _extrasShown)
            {
                _extrasShown = extras.Shown;
                _civic.QueueRedraw();
                _civicLit.QueueRedraw();
                _tram.Visible = extras.Trams;
            }
            long tick = sandbox.Clock.CurrentTick;
            float fraction = sandbox.Clock.TickFraction;
            bool reduced = sandbox.Motion.Reduced;
            if (_tram.Visible)
            {
                _tram.Position = Snapped(CityTraffic.Tram(tick, fraction, reduced).Foot);
            }
            CityMover barge = CityTraffic.Barge(tick, fraction, reduced);
            _barge.Position = Snapped(barge.Foot);
            _barge.Scale = new Vector2(barge.FacesEast ? -1f : 1f, 1f); // the picture's bow is to the west
        }

        private static Vector2 Snapped(Compat.Vector2 foot) => GridConversions.PointToWorld(foot).Round();

        private static Rect2 Glow(Rect2 picture) => new Rect2(picture.Position + new Vector2(0f, CityArt.CivicGlow), picture.Size);

        /// <summary>A picture whose foot's middle is its canvas's origin.</summary>
        private static void DrawMover(Node2D on, Texture2D sheet, Rect2 picture) =>
            on.DrawTextureRectRegion(sheet, new Rect2(new Vector2(-Mathf.Floor(picture.Size.X / 2f), -picture.Size.Y), picture.Size), picture, Colors.White);

        private static Rect2 LotRect(CityLandmark lot) =>
            new Rect2(CellCorner(lot.X, lot.Y + lot.Depth - 1), new Vector2(lot.Width, lot.Depth) * Cell);

        private int LookOf(CityLandmark lot)
        {
            CityExtras extras = _world.Sandbox.CityExtras;
            return extras == null ? CityExtras.Site : lot.Name == "observatory" ? extras.ObservatoryLook : extras.BelfryLook;
        }

        // The rails' pictures, and where each goes: along the lane to the buffer, and from the shed's middle door
        // down to the lane's far rail.
        private IEnumerable<(Rect2 At, Rect2 Picture)> Line()
        {
            Rect2 rail = CityArt.CivicPiece("rail");
            for (int x = CityBackdrop.West; x <= CityTraffic.BufferCell; x++)
            {
                yield return (new Rect2(CellCorner(x, CityTraffic.TramLane), rail.Size), rail);
            }
            CityLandmark shed = CityBackdrop.Landmarks.First(l => l.Name == "tram_shed");
            Rect2 spur = CityArt.CivicPiece("spur");
            float left = CellCorner(shed.X, shed.Y).X + CityArt.ShedRail - CityArt.SpurRail;
            for (int y = shed.Y - 1; y > CityTraffic.TramLane; y--)
            {
                yield return (new Rect2(new Vector2(left, CellCorner(shed.X, y).Y), spur.Size), spur);
            }
            var into = new Rect2(spur.Position, new Vector2(spur.Size.X, 36f)); // down to the far rail
            yield return (new Rect2(new Vector2(left, CellCorner(shed.X, CityTraffic.TramLane).Y), into.Size), into);
            float foot = GridConversions.PointToWorld(new Compat.Vector2(0f, CityTraffic.TramFoot)).Y;
            Rect2 buffer = CityArt.CivicPiece("buffer");
            yield return (new Rect2(new Vector2(CellCorner(CityTraffic.BufferCell, 0).X, foot - buffer.Size.Y), buffer.Size), buffer);
        }

        private Rect2 StopRect()
        {
            Rect2 stop = CityArt.CivicPiece("stop");
            Vector2 foot = GridConversions.PointToWorld(new Compat.Vector2(CityTraffic.BufferCell - 0.2f, CityTraffic.TramLane + 0.3f)).Round();
            return new Rect2(foot - new Vector2(stop.Size.X / 2f, stop.Size.Y), stop.Size);
        }

        private void DrawCivic()
        {
            var shadow = new Color(1f, 1f, 1f, 0.45f);
            foreach (CityLandmark lot in CityBackdrop.CivicLots)
            {
                Rect2 at = LotRect(lot);
                _civic.DrawTextureRectRegion(_civicSheet, at, CityArt.CivicLot(lot, LookOf(lot)), Colors.White);
                Piece(_civic, "ink", new Rect2(at.Position.X + 6, at.End.Y, at.Size.X, 8), shadow);
            }
            if (_world.Sandbox.CityExtras?.Rails != true)
            {
                return;
            }
            foreach ((Rect2 at, Rect2 picture) in Line())
            {
                _civic.DrawTextureRectRegion(_civicSheet, at, picture, Colors.White);
            }
            _civic.DrawTextureRectRegion(_civicSheet, StopRect(), CityArt.CivicPiece("stop"), Colors.White);
        }

        private void DrawCivicLit()
        {
            foreach (CityLandmark lot in CityBackdrop.CivicLots)
            {
                _civicLit.DrawTextureRectRegion(_civicSheet, LotRect(lot), Glow(CityArt.CivicLot(lot, LookOf(lot))), Colors.White);
            }
            if (_world.Sandbox.CityExtras?.Rails == true)
            {
                _civicLit.DrawTextureRectRegion(_civicSheet, StopRect(), Glow(CityArt.CivicPiece("stop")), Colors.White);
            }
        }

        private Node2D Canvas(string name, Node2D over = null)
        {
            var node = new Node2D { Name = name, LightMask = 0 };
            (over ?? this).AddChild(node);
            return node;
        }

        private Chunk ChunkAt(int x, int y)
        {
            var key = new Vector2I(Mathf.FloorToInt(x / (float)ChunkCells), Mathf.FloorToInt(y / (float)ChunkCells));
            if (!_chunks.TryGetValue(key, out Chunk chunk))
            {
                chunk = new Chunk { Node = Canvas($"Houses_{key.X}_{key.Y}") };
                Chunk drawn = chunk;
                chunk.Node.Draw += () => DrawChunk(drawn);
                chunk.Lit = Canvas("Lit", chunk.Node);
                chunk.Lit.Draw += () => DrawLit(drawn);
                _chunks.Add(key, chunk);
            }
            return chunk;
        }

        // --- Drawing (once a chunk, then kept) ------------------------------------------------------

        /// <summary>The top left corner of a cell, in world pixels.</summary>
        private static Vector2 CellCorner(int x, int y) => new Vector2((x - 0.5f) * Cell, (-y - 0.5f) * Cell);

        private void DrawGround(Node2D on, bool harbour)
        {
            foreach (CityPatch patch in CityBackdrop.Grounds())
            {
                if (patch.Ground == CityGround.Harbour != harbour)
                {
                    continue;
                }
                Vector2 corner = CellCorner(patch.West, patch.North);
                var rect = new Rect2(corner, CellCorner(patch.East + 1, patch.South - 1) - corner);
                Texture2D tile = patch.Ground switch { CityGround.Harbour => _water, CityGround.Yard => _yard, _ => _cobble };
                on.DrawTextureRect(tile, rect, true, new Color(patch.Brightness, patch.Brightness, patch.Brightness));
            }
        }

        private void DrawChunk(Chunk chunk)
        {
            Color tint = Colors.White; // the hour's is the canvas's
            foreach (CityHouse house in chunk.Houses)
            {
                DrawHouse(chunk.Node, house, tint);
            }
            foreach (CityLandmark landmark in chunk.Landmarks)
            {
                Rect2 lot = LotOf(landmark);
                chunk.Node.DrawTextureRectRegion(_places, lot, CityArt.Place(landmark), tint);
                var shadow = new Color(1f, 1f, 1f, 0.45f);
                Piece(chunk.Node, "ink", new Rect2(lot.Position.X + 6, lot.End.Y, lot.Size.X, 8), shadow);
            }
            foreach (CityPiece piece in chunk.Pieces)
            {
                Rect2 region = CityArt.Piece(piece.Name);
                Vector2 foot = GridConversions.PointToWorld(piece.Foot);
                var at = new Vector2(Mathf.Round(foot.X - region.Size.X / 2f), Mathf.Round(foot.Y - region.Size.Y));
                chunk.Node.DrawTextureRectRegion(_sheet, new Rect2(at, region.Size), region, tint);
            }
        }

        private void DrawHouse(Node2D on, CityHouse house, Color tint)
        {
            float left = (house.X - 0.5f) * Cell;
            float foot = (-house.Y + 0.5f) * Cell;
            int wall = CityArt.WallOf(house), back = CityArt.BackOf(house);
            float wallTop = foot - wall;
            float top = foot - house.Depth * Cell;
            float ridge = top + back;
            int front = (int)(wallTop - ridge) + CityArt.Eave;
            int slope = back + front;
            float right = left + house.Width * Cell;
            var shadow = new Color(1f, 1f, 1f, 0.45f);

            // The house's shadow, to the east and on the lane south of it: the light is from the upper left.
            Piece(on, "ink", new Rect2(right, top + 12, 12, foot - top - 12), shadow);
            Piece(on, "ink", new Rect2(left + 6, foot, house.Width * Cell + 6, 8), shadow);

            for (int column = 0; column < house.Width; column++)
            {
                float x = left + column * Cell;
                int slates = house.SlatesAt(column);
                on.DrawTextureRectRegion(_sheet, new Rect2(x, wallTop, Cell, wall),
                    CityArt.WallColumn(house.Wall, house.WallAt(column), wall), tint);
                on.DrawTextureRectRegion(_sheet, new Rect2(x, top, Cell, back), CityArt.RoofBack(house.Roof, slates, back), tint);
                on.DrawTextureRectRegion(_sheet, new Rect2(x, ridge, Cell, front), CityArt.RoofFront(house.Roof, slates, front), tint);
            }
            Piece(on, "ink", new Rect2(left, wallTop + CityArt.Eave, house.Width * Cell, 4), shadow); // the eave's
            on.DrawTextureRectRegion(_sheet, new Rect2(left - CityArt.CapOverhang, top, CityArt.Cap, slope),
                CityArt.RoofCap(house.Roof, false, slope), tint);
            on.DrawTextureRectRegion(_sheet, new Rect2(right - CityArt.Cap + CityArt.CapOverhang, top, CityArt.Cap, slope),
                CityArt.RoofCap(house.Roof, true, slope), tint);
            if (house.Shop >= 0)
            {
                on.DrawTextureRectRegion(_places, FrontOf(house), CityArt.ShopFront(house.Shop), tint);
            }

            if (house.ChimneyColumn >= 0)
            {
                Rect2 region = CityArt.Piece(house.StoneChimney ? "chimney_stone" : "chimney_brick");
                Vector2 mouth = SmokeFrom(house);
                on.DrawTextureRectRegion(_sheet, new Rect2(mouth - new Vector2(region.Size.X / 2f, 0f), region.Size), region, tint);
            }

            if (house.SkylightColumn >= 0)
            {
                Piece(on, "skylight", WindowAt(house, new CityWindow(house.SkylightColumn, CityWindow.Skylight, 0)), tint);
            }
        }

        /// <summary>The mouth of a house's chimney, in world pixels: its foot stands on the ridge.</summary>
        public static Vector2 SmokeFrom(CityHouse house)
        {
            float ridge = (-house.Y + 0.5f - house.Depth) * Cell + CityArt.BackOf(house);
            Rect2 chimney = CityArt.Piece(house.StoneChimney ? "chimney_stone" : "chimney_brick");
            return new Vector2((house.X - 0.5f + house.ChimneyColumn) * Cell + 15 + chimney.Size.X / 2f, ridge + 6 - chimney.Size.Y);
        }

        /// <summary>A window's top left corner, in world pixels.</summary>
        private static Vector2 WindowAt(CityHouse house, CityWindow window)
        {
            return window.Slot == CityWindow.Skylight
                ? CellCorner(house.X + window.Column, house.Y + house.Depth - 1) + new Vector2(14, CityArt.BackOf(house) + 18)
                : CellCorner(house.X + window.Column, house.Y - 1) + CityArt.WindowAt(window.Slot);
        }

        /// <summary>A lit window's rectangle, in world pixels, for a scenario.</summary>
        public static Rect2 PlaceOf(CityLight light) =>
            new Rect2(WindowAt(CityBackdrop.Houses[light.House], light.Window), CityArt.Piece(light.Window.Slot == CityWindow.Skylight ? "skylight_lit" : "window_lit").Size);

        private static Rect2 LotOf(CityLandmark landmark) =>
            new Rect2(CellCorner(landmark.X, landmark.Y + landmark.Depth - 1), CityArt.Place(landmark).Size);

        /// <summary>Where a shop's front goes, in world pixels: its foot is the house's.</summary>
        private static Rect2 FrontOf(CityHouse house)
        {
            Vector2 size = CityArt.ShopFront(house.Shop).Size;
            return new Rect2(CellCorner(house.X, house.Y - 1) - new Vector2(0f, size.Y), size);
        }

        // A shop's lit windows on the lane in front of it: a patch for each, wider and fainter away from the wall, in
        // flat steps as every light here is.
        private void DrawSpill()
        {
            const int bands = 3, depth = 14, spread = 4;
            foreach (CityHouse house in CityBackdrop.Houses)
            {
                if (house.Shop < 0)
                {
                    continue;
                }
                Vector2 foot = new Vector2(FrontOf(house).Position.X, FrontOf(house).End.Y);
                foreach ((int from, int to) in _litRuns[house.Shop])
                {
                    for (int band = 0; band < bands; band++)
                    {
                        _spill.DrawRect(new Rect2(foot.X + from - band * spread, foot.Y + band * depth, to - from + 2 * band * spread, depth),
                            new Color(1f, 1f, 1f, (bands - band) / (float)bands));
                    }
                }
            }
        }

        // The columns of a shop's ground floor with lit glass in them, off its picture. Glazing bars don't part two.
        private static List<(int From, int To)> LitRuns(Image sheet, Rect2 front)
        {
            const int bars = 12;
            int scale = sheet.GetWidth() / CityArt.PlacesSize.X; // its pixels to one of the world's
            var runs = new List<(int From, int To)>();
            int left = (int)front.Position.X, foot = (int)front.End.Y + CityArt.PlacesGlow;
            for (int x = 0; x < (int)front.Size.X; x++)
            {
                bool lit = false;
                for (int y = foot - CityArt.Ground; y < foot && !lit; y++)
                {
                    lit = sheet.GetPixel((left + x) * scale, y * scale).A > 0f;
                }
                if (!lit)
                {
                    continue;
                }
                if (runs.Count > 0 && x - runs[^1].To <= bars)
                {
                    runs[^1] = (runs[^1].From, x + 1);
                }
                else
                {
                    runs.Add((x, x + 1));
                }
            }
            return runs;
        }

        private void DrawGlow(Node2D on, Rect2 at, Rect2 picture, Color glow)
        {
            picture.Position += new Vector2(0f, CityArt.PlacesGlow);
            on.DrawTextureRectRegion(_places, at, picture, glow);
        }

        private void DrawLit(Chunk chunk)
        {
            Color glow = Colors.White; // the hour's is the canvas's
            // The shops and the landmarks are lit from the first evening.
            foreach (CityHouse house in chunk.Houses)
            {
                if (house.Shop >= 0)
                {
                    DrawGlow(chunk.Lit, FrontOf(house), CityArt.ShopFront(house.Shop), glow);
                }
            }
            foreach (CityLandmark landmark in chunk.Landmarks)
            {
                DrawGlow(chunk.Lit, LotOf(landmark), CityArt.Place(landmark), glow);
            }
            CityLights lights = _world.Sandbox.CityLights;
            if (lights == null)
            {
                return;
            }
            foreach (CityLight light in chunk.Windows)
            {
                if (lights.IsLit(light))
                {
                    Piece(chunk.Lit, light.Window.Slot == CityWindow.Skylight ? "skylight_lit" : "window_lit",
                        WindowAt(CityBackdrop.Houses[light.House], light.Window), glow);
                }
            }
        }

        private void Piece(Node2D on, string name, Vector2 at, Color tint) =>
            Piece(on, name, new Rect2(at, CityArt.Piece(name).Size), tint);

        private void Piece(Node2D on, string name, Rect2 at, Color tint) =>
            on.DrawTextureRectRegion(_sheet, at, CityArt.Piece(name), tint);
    }
}
