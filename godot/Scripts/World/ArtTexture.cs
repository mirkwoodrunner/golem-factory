using System.Collections.Generic;
using Godot;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// Loads a world sprite. Most are 3D models rendered at twice the art's size, two of their pixels to
    /// one of the world's (docs/art-style-bible.md, invariant 2), and nothing else in the game needs to
    /// know it: the texture says its size in the world's pixels, so pivots, sheet cuts and shaders
    /// measure as they always did, and the camera shows the extra pixels when it comes close.
    ///
    /// <para>
    /// The interface's own art, under <c>art/UI/</c>, and the few overlays in <see cref="Single"/> are
    /// drawn at one to one and load as they are. A sprite's <c>scale</c> in Tools/Art/art_manifest.json
    /// says the same, and the <c>art</c> scenario holds the two together.
    /// </para>
    /// </summary>
    public static class ArtTexture
    {
        /// <summary>A pre-rendered sprite's pixels to one of the world's.</summary>
        public const int Scale = 2;

        /// <summary>
        /// How such a sprite is drawn: at the usual zoom it is smaller than its picture, and the nearest
        /// pixel alone would shimmer as the camera moves.
        /// </summary>
        public const CanvasItem.TextureFilterEnum Filter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;

        private const string Folder = "res://art/";
        private const string Interface = "res://art/UI/";

        private static readonly HashSet<string> Single = new HashSet<string>
        {
            Folder + "build_ghost_tile.png", Folder + "dressing_plot.png", Folder + "facing_arrow.png",
            Folder + "fx_build_dust.png", Folder + "fx_pop_glint.png", Folder + "fx_spark.png", Folder + "fx_steam_puff.png",
            Folder + "ghost_placeholder.png", Folder + "ground_shadow.png", Folder + "interaction_ring.png",
        };

        // Kept: a texture is made from its file's pixels, so making it again would cost that again.
        private static readonly Dictionary<string, Texture2D> Loaded = new Dictionary<string, Texture2D>();

        /// <summary>Whether the file at <paramref name="path"/> has <see cref="Scale"/> pixels to one of the world's.</summary>
        public static bool IsDouble(string path) =>
            path.StartsWith(Folder, System.StringComparison.Ordinal) && !path.StartsWith(Interface, System.StringComparison.Ordinal) && !Single.Contains(path);

        /// <summary>The sprite at <paramref name="path"/>, whose size is in the world's pixels.</summary>
        public static Texture2D Load(string path)
        {
            if (!IsDouble(path))
            {
                return GD.Load<Texture2D>(path);
            }
            if (Loaded.TryGetValue(path, out Texture2D known))
            {
                return known;
            }
            var file = GD.Load<Texture2D>(path);
            if (file == null)
            {
                return null; // the engine has said so
            }
            var size = new Vector2I(file.GetWidth() / Scale, file.GetHeight() / Scale);
            Image pixels = file.GetImage();
            if (pixels == null || pixels.IsEmpty())
            {
                pixels = Image.CreateEmpty(size.X, size.Y, false, Image.Format.Rgba8); // a headless run has none
            }
            else if (!pixels.HasMipmaps())
            {
                pixels.GenerateMipmaps();
            }
            ImageTexture texture = ImageTexture.CreateFromImage(pixels);
            texture.SetSizeOverride(size);
            texture.TakeOverPath(path); // so it still says which sprite it is
            Loaded[path] = texture;
            return texture;
        }

        /// <summary>The part of <paramref name="texture"/> that is drawn on, in the world's pixels.</summary>
        public static Rect2I UsedRect(Texture2D texture)
        {
            Image pixels = texture.GetImage();
            Rect2I used = pixels.GetUsedRect();
            int scale = System.Math.Max(1, pixels.GetWidth() / texture.GetWidth());
            Vector2I from = used.Position / scale;
            return new Rect2I(from, (used.End + Vector2I.One * (scale - 1)) / scale - from);
        }
    }
}
