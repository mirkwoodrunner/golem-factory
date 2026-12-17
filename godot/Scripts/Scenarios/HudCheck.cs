using System.Collections.Generic;
using System.Linq;
using Godot;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// What holds of the HUD, the guide's plate and the build bar in every state (docs/hud-design.md
    /// §0): no piece is over another or off the screen, whatever layer each is on; no text is cut
    /// off or written over another; and only the HUD's fonts are used, each at its size. Each check
    /// reads what is on screen now and says the first thing wrong, or null.
    /// </summary>
    internal static class HudCheck
    {
        public static string Problem(SceneTree tree) => Crowded(tree) ?? CutOff(tree) ?? WrittenOver(tree) ?? WrongType(tree);

        private static HudOverlay Hud(SceneTree tree) => tree.Root.FindChild("Hud", true, false) as HudOverlay;
        private static BuildMenuNode Menu(SceneTree tree) => tree.Root.FindChild("BuildMenu", true, false) as BuildMenuNode;
        private static HandCrankPanelNode Bench(SceneTree tree) => tree.Root.FindChild("HandCrankPanel", true, false) as HandCrankPanelNode;
        private static TutorialPanel Guide(SceneTree tree) => tree.Root.FindChild("Tutorial", true, false) as TutorialPanel;

        /// <summary>
        /// A piece off the screen, or over another. The build bar's hover card isn't one: it comes
        /// before the guide by the user's decision (<c>BuildMenuNode.BuildHoverCard</c>). The bench's
        /// panel is one: it stands on the rack, and on the held tool's plate.
        /// </summary>
        public static string Crowded(SceneTree tree)
        {
            List<Control> pieces = Hud(tree).Pieces.Concat(new[] { Menu(tree).Panel, Menu(tree).CopyPlate, Menu(tree).Held.Plate, Bench(tree).Body, Guide(tree).Plate, Guide(tree).NoticePlate })
                .Where(c => c.IsVisibleInTree()).ToList();
            if (pieces.Count == 0)
            {
                return "no HUD to check";
            }
            Rect2 screen = tree.Root.GetVisibleRect();
            foreach (Control piece in pieces)
            {
                Rect2 rect = piece.GetGlobalRect();
                if (!screen.Encloses(rect))
                {
                    return $"{piece.Name} {rect} is off the screen {screen}";
                }
                Control under = pieces.FirstOrDefault(p => p != piece && p.GetGlobalRect().Intersects(rect));
                if (under != null)
                {
                    return $"{piece.Name} {rect} is over {under.Name} {under.GetGlobalRect()}";
                }
            }
            return null;
        }

        /// <summary>A text that doesn't show whole: cut short, broken inside a word, or past its plate's edge.</summary>
        public static string CutOff(SceneTree tree)
        {
            foreach (Label label in Labels(tree))
            {
                bool wraps = label.AutowrapMode != TextServer.AutowrapMode.Off;
                // A line that wraps breaks between words, so only a word can be too wide for it, and
                // a file's path (the playtest report's) may break anywhere.
                string tooWide = (wraps ? label.Text.Split(' ', '\n').Where(word => !word.Contains('/')) : new[] { label.Text })
                    .FirstOrDefault(part => Width(label, part) > label.Size.X + 0.5f);
                if (tooWide != null)
                {
                    return $"'{tooWide}' is {Width(label, tooWide):0} px wide, in {label.Size.X:0} ({label.GetPath()})";
                }
                if (wraps && label.GetVisibleLineCount() < label.GetLineCount())
                {
                    return $"{label.GetVisibleLineCount()} of {label.GetLineCount()} lines show of '{label.Text}'";
                }
                // A button's text is on the button, so the button is checked too. Not further up: the
                // guide's note is a child of the plate it hangs under.
                Control plate = PlateOf(label);
                if ((PastEdge(label, plate) ?? (plate is Button ? PastEdge(plate, PlateOf(plate)) : null)) is string past)
                {
                    return $"'{label.Text}': {past}";
                }
            }
            return null;
        }

        // A line's box has 3 px or more of empty room above its capitals, in both fonts.
        private static string PastEdge(Control inner, Control plate) =>
            plate == null || plate.GetGlobalRect().Grow(2f).Encloses(inner.GetGlobalRect()) ? null
            : $"{inner.Name} {inner.GetGlobalRect()} runs past {plate.Name} {plate.GetGlobalRect()}";

        /// <summary>
        /// Two texts on one of the column's plates, the dial's, the clock's, the pack glance's, the held tool's or the guide's, that are over each other: those
        /// are laid out by hand. A button's text counts as its plate's.
        /// </summary>
        public static string WrittenOver(SceneTree tree)
        {
            var byHand = new HashSet<Control>(Hud(tree).City.Plates.Append(Menu(tree).Held.Plate).Append(Guide(tree).Plate)
                .Append(Hud(tree).Steam.Plate).Append(Hud(tree).Clock.Bar).Append(Hud(tree).Pack.Plate));
            foreach (IGrouping<Control, Label> plate in Labels(tree)
                .GroupBy(l => PlateOf(l) is Button button ? PlateOf(button) : PlateOf(l)).Where(g => byHand.Contains(g.Key)))
            {
                List<Label> labels = plate.ToList();
                for (int i = 0; i < labels.Count; i++)
                {
                    // Each label is as large as its text, and a line's box is a pixel taller than what's drawn.
                    Label over = labels.Skip(i + 1).FirstOrDefault(l => l.GetGlobalRect().Grow(-1f).Intersects(labels[i].GetGlobalRect().Grow(-1f)));
                    if (over != null)
                    {
                        return $"'{over.Text}' {over.GetGlobalRect()} is over '{labels[i].Text}' {labels[i].GetGlobalRect()}";
                    }
                }
            }
            return null;
        }

        /// <summary>A pixel font off its one size, or a text under the smallest a sentence is written.</summary>
        public static string WrongType(SceneTree tree)
        {
            foreach (Label label in Labels(tree))
            {
                Font font = label.GetThemeFont("font");
                int size = label.GetThemeFontSize("font_size");
                if (font == HudStyle.TitleFont && size != HudStyle.TitleSize || font == HudStyle.BannerFont && size != HudStyle.BannerSize)
                {
                    return $"'{label.Text}' is in a pixel font at {size}";
                }
                if (size < HudStyle.SentenceSize)
                {
                    return $"'{label.Text}' is only {size} px";
                }
            }
            return null;
        }

        /// <summary>How wide <paramref name="text"/> is in <paramref name="label"/>'s font.</summary>
        public static float Width(Label label, string text) =>
            label.GetThemeFont("font").GetStringSize(text, HorizontalAlignment.Left, -1f, label.GetThemeFontSize("font_size")).X;

        private static IEnumerable<Label> Labels(SceneTree tree) =>
            new Node[] { Hud(tree), Menu(tree), Guide(tree) }.SelectMany(n => n.FindChildren("*", "Label", true, false)).OfType<Label>()
                .Where(l => l.IsVisibleInTree() && l.Text.Length > 0);

        private static Control PlateOf(Node node)
        {
            for (Node at = node.GetParent(); at != null; at = at.GetParent())
            {
                if (at is Panel or Button)
                {
                    return (Control)at;
                }
            }
            return null;
        }
    }
}
