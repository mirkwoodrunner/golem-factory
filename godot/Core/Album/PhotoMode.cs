using System;
using GolemFactory.Compat;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Album
{
    /// <summary>
    /// Photo mode (docs/photo-milestones-design.md §1): everything but the world goes, the camera
    /// moves freely where the player could stand, and the light can be turned to any hour for the
    /// picture alone. A full screen to the rest of the game, so the HUD, the guide, the prompts and
    /// the player's keys step aside as they do for any other (<see cref="ScreenCoordinator"/>).
    /// Looks only: nothing here changes what the factory does (§0).
    ///
    /// <para>
    /// <see cref="World.SandboxWorld.OpenPhoto"/> opens it, so the camera and the sky are told;
    /// <c>PhotoModeNode</c> feeds it the keys and takes the picture.
    /// </para>
    /// </summary>
    public sealed class PhotoMode : IClosableScreen
    {
        /// <summary>How far the view moves a second, in views: at Normal, 12 cells a second.</summary>
        public const float PanViewsPerSecond = 1.2f;

        /// <summary>How fast the hour turns while its key is held: the whole day in eight seconds.</summary>
        public const float HoursPerSecond = 3f;

        /// <summary>How long the note after a picture stays.</summary>
        public const float NoteSeconds = 4f;

        /// <summary>How long the flash after a picture takes to fade.</summary>
        public const float FlashSeconds = 0.3f;

        private readonly Func<Vector2, Vector2> _clamp;
        private readonly Action _closed;
        private float _noteLeft;
        private float _flashLeft;

        /// <param name="clamp">Where the view may go: anywhere the player could stand, so the city is drawn to every edge.</param>
        /// <param name="closed">Told after it closes, however it closes: the camera and the sky are given back.</param>
        public PhotoMode(Func<Vector2, Vector2> clamp = null, Action closed = null)
        {
            _clamp = clamp ?? (point => point);
            _closed = closed;
        }

        public bool IsOpen { get; private set; }

        /// <summary>What the view is on, in cells.</summary>
        public Vector2 Point { get; private set; }

        /// <summary>The picture's hour, once it's been turned; null shows the hour it is.</summary>
        public float? Hour { get; private set; }

        /// <summary>The golems' badges are shown: the player brought them back.</summary>
        public bool Badges { get; private set; }

        /// <summary>What the last picture said, while it shows; null without one.</summary>
        public string Note => _noteLeft > 0f ? _note : null;

        private string _note;

        /// <summary>How bright the flash is, 1 at the picture and 0 once faded.</summary>
        public float Flash => _flashLeft / FlashSeconds;

        /// <summary>The last photo, while it can still be hung on the wall (§3, decision 4); null once hung, or after closing.</summary>
        public PendingPhoto Hangable { get; private set; }

        public void Open(Vector2 at)
        {
            IsOpen = true;
            Point = _clamp(at);
            Hour = null;
            Badges = false;
            Hangable = null;
            _noteLeft = _flashLeft = 0f;
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            IsOpen = false;
            Hour = null;
            Hangable = null;
            _noteLeft = _flashLeft = 0f;
            _closed?.Invoke();
        }

        /// <summary>One frame of looking around: <paramref name="input"/> is the stick or the keys, each axis -1 to 1, +y north.</summary>
        /// <param name="viewSize">The view's half height in cells, so a step is the same share of the screen at any zoom.</param>
        public void Move(Vector2 input, float viewSize, float seconds)
        {
            if (!IsOpen || input == Vector2.zero)
            {
                return;
            }
            if (input.sqrMagnitude > 1f)
            {
                input = input.normalized;
            }
            Point = _clamp(Point + input * (viewSize * PanViewsPerSecond * seconds));
        }

        /// <summary>One frame of turning the hour: <paramref name="direction"/> 1 on, -1 back, from the hour shown.</summary>
        public void TurnHour(int direction, float seconds, float shownHour)
        {
            if (!IsOpen || direction == 0)
            {
                return;
            }
            float hour = (Hour ?? shownHour) + Math.Sign(direction) * HoursPerSecond * seconds;
            Hour = (hour % DayCycle.HoursPerDay + DayCycle.HoursPerDay) % DayCycle.HoursPerDay;
        }

        public void ToggleBadges()
        {
            if (IsOpen)
            {
                Badges = !Badges;
            }
        }

        /// <summary>A picture was saved, as <paramref name="number"/> in <paramref name="where"/>: the flash, and the note.</summary>
        public void Taken(int number, string where, bool flash, PendingPhoto hangable = null)
        {
            Hangable = hangable;
            _note = hangable != null ? PhotoText.TakenToHang(number, where) : PhotoText.Taken(number, where);
            _noteLeft = NoteSeconds;
            _flashLeft = flash ? FlashSeconds : 0f;
        }

        /// <summary>The last photo was hung on the wall (<see cref="PhotoText.Hung"/>), or couldn't be, with <paramref name="note"/> saying why.</summary>
        public void Hung(string note = PhotoText.Hung)
        {
            if (note == PhotoText.Hung || note == PhotoText.HangFailed)
            {
                Hangable = null;
            }
            _note = note;
            _noteLeft = NoteSeconds;
        }

        /// <summary>The picture couldn't be written: the note says so, and there's no flash.</summary>
        public void Failed()
        {
            Hangable = null;
            _note = PhotoText.Failed;
            _noteLeft = NoteSeconds;
            _flashLeft = 0f;
        }

        /// <summary>One frame, in real seconds.</summary>
        public void Advance(float seconds)
        {
            _noteLeft = Math.Max(0f, _noteLeft - seconds);
            _flashLeft = Math.Max(0f, _flashLeft - seconds);
        }
    }
}
