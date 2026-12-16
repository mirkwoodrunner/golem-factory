using System;
using Godot;
using GolemFactory.UI;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The alerts strip, under the clock (docs/hud-design.md §2.3): does anything need the player?
    /// While nothing does it's a quiet line on a dark wash, not a plate. A stopped golem gives it a plate and a "!",
    /// red, or steel blue when all that's missing is steam. What it says, and how loudly, is Core's
    /// <see cref="AlertsStrip"/>.
    /// </summary>
    public sealed class HudAlerts
    {
        private const float Height = 26f;
        private const float QuietHeight = 20f; // its wash close round the one line
        private const float QuietInset = 8f;
        private const float FromTheTop = HudClock.Bottom + 4f;
        private const float MarkRoom = 14f;

        /// <summary>The strip is as wide as its sentence, up to this: clear of the city's column.</summary>
        private const float MaxWidth = 600f;

        /// <summary>Where the strip ends, from the top of the screen.</summary>
        public const float Bottom = FromTheTop + Height;

        private static readonly Color TextInk = Ugui.ToGodot(HudColours.Text);
        private static readonly Color QuietInk = Ugui.ToGodot(HudColours.Quiet);

        private readonly Label _mark = HudStyle.Title("Mark", "!", TextInk);
        private readonly Label _text = Ugui.Text("Text", "", HudStyle.SentenceSize, QuietInk, align: 2);

        public HudAlerts(Control hud, Action look)
        {
            Ugui.Fill(_mark).OffsetLeft = HudStyle.Inset;
            Ugui.Fill(_text);
            Plate.AddChild(_mark);
            Plate.AddChild(_text);
            // A click glides the camera to the next stopped golem (docs/game-feel-design.md §2).
            Plate.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
            Plate.GuiInput += e =>
            {
                if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
                {
                    look();
                }
            };
            hud.AddChild(Plate);
            Draw(AlertTone.None);
        }

        public Panel Plate { get; } = HudStyle.SlimPlate("AlertsStrip");
        public string Text => _text.Text;
        public AlertTone Tone { get; private set; }

        /// <summary>Whether <paramref name="sentence"/> shows whole on its plate at its widest; for a scenario.</summary>
        public bool Fits(string sentence) => WidthFor(sentence, alarmed: true) <= MaxWidth;

        private float WidthFor(string sentence, bool alarmed) =>
            HudStyle.WidthOf(_text, sentence) + 2f * (alarmed ? HudStyle.Inset : QuietInset) + (alarmed ? MarkRoom : 0f);

        public void Show(AlertsStrip alerts)
        {
            AlertTone tone = alerts?.Tone ?? AlertTone.None;
            string sentence = alerts?.Text ?? "";
            if (tone == Tone && sentence == _text.Text)
            {
                return;
            }
            if (tone != Tone)
            {
                Draw(tone);
            }
            _text.Text = sentence;
            bool alarm = IsAlarm(tone);
            float wide = Mathf.Min(WidthFor(sentence, alarm), MaxWidth);
            Ugui.Place(Plate, 0.5f, 1f, 0.5f, 1f, 0f, -FromTheTop, Mathf.Ceil(wide / 2f) * 2f, alarm ? Height : QuietHeight, 0.5f, 1f);
        }

        private static bool IsAlarm(AlertTone tone) => tone is AlertTone.NoSteam or AlertTone.Stopped;

        private void Draw(AlertTone tone)
        {
            Tone = tone;
            bool alarm = IsAlarm(tone);
            Plate.Visible = tone != AlertTone.None;
            HudStyle.SetAlert(Plate, tone);
            // Quiet, there's nothing to look at, so a click there is one on the floor.
            Plate.MouseFilter = alarm ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
            _mark.Visible = alarm;
            _text.OffsetLeft = alarm ? HudStyle.Inset + MarkRoom : QuietInset;
            _text.OffsetRight = alarm ? -HudStyle.Inset : -QuietInset;
            HudStyle.SetInk(_text, alarm ? TextInk : QuietInk);
        }
    }
}
