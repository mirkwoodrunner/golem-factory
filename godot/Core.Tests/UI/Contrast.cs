using GolemFactory.Compat;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>WCAG's contrast ratio, and what is seen where one colour is drawn over another.</summary>
    internal static class Contrast
    {
        private static float ToLinear(float channel) =>
            channel <= 0.04045f ? channel / 12.92f : Mathf.Pow((channel + 0.055f) / 1.055f, 2.4f);

        public static float Luminance(Color c) =>
            0.2126f * ToLinear(c.r) + 0.7152f * ToLinear(c.g) + 0.0722f * ToLinear(c.b);

        public static float Ratio(Color a, Color b)
        {
            float la = Luminance(a);
            float lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        public static Color Over(Color top, Color under, float alpha) => new Color(
            alpha * top.r + (1f - alpha) * under.r,
            alpha * top.g + (1f - alpha) * under.g,
            alpha * top.b + (1f - alpha) * under.b);
    }
}
