using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.Buildings;
using GolemFactory.Data;
using GolemFactory.Layouts;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// How a piece that isn't standing is drawn, for the layout in hand (<see cref="LayoutGhost"/>) and
    /// for the outlines on the floor (<see cref="LayoutOutlineLayer"/>): its own picture, for
    /// <c>layout_ghost.gdshader</c> to colour. Drawn on a node, not built of nodes, because a layout
    /// can be 256 pieces.
    /// </summary>
    public sealed class LayoutPictures
    {
        private readonly Dictionary<string, (Texture2D texture, Vector2 offset)> _pictures = new Dictionary<string, (Texture2D, Vector2)>();
        private readonly Dictionary<string, PlaceableEntry> _entries;
        private readonly Texture2D _arrow = GD.Load<Texture2D>("res://art/facing_arrow.png");

        public LayoutPictures(SandboxWorld world) => _entries = world.AllPlaceables.ToDictionary(p => p.Key);

        /// <summary>Whether it lies on the floor, under everything that stands: a belt or a pipe.</summary>
        public bool IsFloor(BuildingCopy building) => building != null && (Part<PlaceableBelt>(building) != null || Part<PlaceableSteamPipe>(building) != null);

        private T Part<T>(BuildingCopy building) where T : class => _entries[building.PrefabKey].Prefab.GetPart<T>();

        /// <summary>A belt or a pipe, in the shape <paramref name="layout"/> gives it.</summary>
        public void DrawFloor(Node2D on, FactoryLayout layout, BuildingCopy piece, Vector2 at, Color tint)
        {
            string role;
            Facing facing;
            if (Part<PlaceableSteamPipe>(piece) != null)
            {
                role = BuildingView.RoleOf(layout.PipeShapeOf(piece, out facing));
            }
            else if (Part<PlaceableBeltSplitter>(piece) != null)
            {
                (role, facing) = ("splitter", Facing.East); // its one picture isn't turned
            }
            else
            {
                (role, facing) = (BuildingView.RoleOf(layout.BeltShapeOf(piece)), piece.Facing);
            }
            Texture2D texture = Picture(_entries[piece.PrefabKey].ShapeSprites[role]).texture;
            on.DrawSetTransform(at, GridConversions.FacingToRotation(facing));
            on.DrawTexture(texture, -texture.GetSize() / 2f, tint);
        }

        /// <summary>A golem, or a building that stands. One of the two is null.</summary>
        public void DrawStanding(Node2D on, BuildingCopy building, GolemCopy golem, Vector2 at, Color tint)
        {
            (Texture2D texture, Vector2 offset) = golem != null
                ? Standing(GolemNode.PictureOf(golem.Chassis, golem.Facing))
                : Picture(_entries[building.PrefabKey].Sprite);
            on.DrawSetTransform(Vector2.Zero);
            on.DrawTexture(texture, at + offset, tint);
        }

        /// <summary>Which way a golem works, or a station builds. Nothing for anything else.</summary>
        public void DrawArrow(Node2D on, BuildingCopy building, GolemCopy golem, Vector2 at, Color tint)
        {
            if (golem == null && building.PrefabKey != "GolemConstructionStationPrefab")
            {
                return;
            }
            Facing facing = golem?.Facing ?? building.Facing;
            on.DrawSetTransform(at + GridConversions.FacingStep(facing) * 0.5f, GridConversions.FacingToRotation(facing));
            on.DrawTexture(_arrow, -_arrow.GetSize() / 2f, tint);
        }

        private static (Texture2D, Vector2) Standing(Texture2D texture) =>
            (texture, new Vector2(-texture.GetWidth() / 2f, -texture.GetHeight()));

        private (Texture2D texture, Vector2 offset) Picture(string name)
        {
            if (!_pictures.TryGetValue(name, out (Texture2D, Vector2) picture))
            {
                Sprite2D sprite = SpritePivots.Make(name);
                picture = (sprite.Texture, sprite.Offset);
                sprite.Free();
                _pictures[name] = picture;
            }
            return picture;
        }
    }
}
