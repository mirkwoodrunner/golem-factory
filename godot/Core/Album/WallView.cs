using System;
using System.Collections.Generic;
using GolemFactory.UI;

namespace GolemFactory.Album
{
    /// <summary>
    /// A picture from the wall, large over the dimmed world (docs/photo-milestones-design.md §3). The
    /// arrows or the d-pad go through the wall's frames, westmost first, and Escape or B closes it. A
    /// full screen to the rest of the game, so the HUD and the player's keys step aside.
    ///
    /// <para>
    /// It also asks which of the player's photos a new one takes the place of, when the wall has no
    /// room for it (§3): then it goes through the player's photos only, and E takes the one shown down.
    /// </para>
    /// </summary>
    public sealed class WallView : IClosableScreen
    {
        private readonly MilestoneAlbum _album;

        public WallView(MilestoneAlbum album)
        {
            _album = album;
        }

        public bool IsOpen { get; private set; }

        /// <summary>The frame shown; null when closed or with nothing on the wall.</summary>
        public WallFrame Current { get; private set; }

        /// <summary>The photo waiting to be hung while the player chooses one to take down; null when only looking.</summary>
        public PendingPhoto Pending { get; private set; }

        public bool ChoosingDown => Pending != null;

        /// <summary>Goes up when the frame shown changes, so the node loads its picture only then.</summary>
        public int Version { get; private set; }

        /// <summary>Opens on <paramref name="frame"/>. False for a frame not on the wall.</summary>
        public bool Open(WallFrame frame)
        {
            if (frame == null || !Contains(_album.Wall, frame))
            {
                return false;
            }
            IsOpen = true;
            Pending = null;
            Show(frame);
            return true;
        }

        /// <summary>
        /// Opens on the player's oldest photo, to choose which <paramref name="photo"/> takes the place of. False with
        /// no photo of theirs on the wall.
        /// </summary>
        public bool OpenToChoose(PendingPhoto photo)
        {
            WallFrame oldest = null;
            foreach (WallFrame frame in _album.Wall)
            {
                if (frame.IsPhoto && (oldest == null || frame.Number < oldest.Number))
                {
                    oldest = frame;
                }
            }
            if (photo == null || oldest == null)
            {
                return false;
            }
            IsOpen = true;
            Pending = photo;
            Show(oldest);
            return true;
        }

        /// <summary>The next frame east (1) or west (-1), round the wall: only the player's photos while choosing.</summary>
        public void Step(int direction)
        {
            if (!IsOpen || direction == 0)
            {
                return;
            }
            var frames = new List<WallFrame>();
            foreach (WallFrame frame in _album.Wall)
            {
                if (!ChoosingDown || frame.IsPhoto)
                {
                    frames.Add(frame);
                }
            }
            if (frames.Count == 0)
            {
                Close();
                return;
            }
            int at = Current == null ? -1 : frames.IndexOf(Current);
            int next = at < 0 ? 0 : ((at + Math.Sign(direction)) % frames.Count + frames.Count) % frames.Count;
            Show(frames[next]);
        }

        /// <summary>"3 of 14": where the frame shown is among those the arrows go through.</summary>
        public string Position
        {
            get
            {
                int count = 0, at = 0;
                foreach (WallFrame frame in _album.Wall)
                {
                    if (!ChoosingDown || frame.IsPhoto)
                    {
                        count++;
                        if (frame == Current)
                        {
                            at = count;
                        }
                    }
                }
                return at + " of " + count;
            }
        }

        public void Close()
        {
            IsOpen = false;
            Pending = null;
            Current = null;
            Version++;
        }

        private void Show(WallFrame frame)
        {
            Current = frame;
            Version++;
        }

        private static bool Contains(IReadOnlyList<WallFrame> wall, WallFrame frame)
        {
            for (int i = 0; i < wall.Count; i++)
            {
                if (wall[i] == frame)
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>What hanging the last photo does (<see cref="World.SandboxWorld.HangChoice"/>).</summary>
    public enum PhotoHang
    {
        /// <summary>It goes in the westmost free place.</summary>
        Hang,

        /// <summary>The wall is full: the player chooses which of their photos it takes the place of.</summary>
        Choose,

        /// <summary>The free places are kept for the milestones to come, and none of the player's photos is hung.</summary>
        NoRoom,
    }

    /// <summary>A photo the player asked to hang: the file photo mode saved, and the caption's detail from when it was taken.</summary>
    public sealed class PendingPhoto
    {
        public PendingPhoto(string source, string detail)
        {
            Source = source;
            Detail = detail;
        }

        public string Source { get; }
        public string Detail { get; }
    }
}
