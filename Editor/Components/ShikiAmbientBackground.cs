using UnityEngine;
using UnityEngine.UIElements;
using SHIKI.UI.Animation;

namespace SHIKI.UI
{
    /// <summary>
    /// A very quiet living backdrop: two huge, faint color glows drifting slowly plus a handful of
    /// tiny motes. Put it as the FIRST child of a container (it is an absolute, non-picking overlay) so the
    /// real content draws above it. Updates at about 15 fps and freezes under Reduce Motion.
    /// </summary>
    public sealed class ShikiAmbientBackground : ShikiAnimatedElement
    {
        private const int GlowLayers = 7;
        private const int MoteCount = 14;
        private float m_Intensity = 1f;
        private float m_Speed = 1f;
        private bool m_ShowMotes = true;

        public ShikiAmbientBackground()
        {
            AddToClassList("shiki-ambient-background");
        }

        /// <summary>Overall strength multiplier, 0 to 2. Default 1 (a very low alpha).</summary>
        public float Intensity
        {
            get => m_Intensity;
            set { m_Intensity = Mathf.Clamp(value, 0f, 2f); MarkDirtyRepaint(); }
        }

        /// <summary>Drift speed multiplier, 0.1 to 3. Default 1.</summary>
        public float Speed
        {
            get => m_Speed;
            set { m_Speed = Mathf.Clamp(value, 0.1f, 3f); }
        }

        /// <summary>Whether the tiny floating motes are drawn. Default true.</summary>
        public bool ShowMotes
        {
            get => m_ShowMotes;
            set { m_ShowMotes = value; MarkDirtyRepaint(); }
        }

        protected override int FocusedIntervalMs => 66;
        protected override int BackgroundIntervalMs => 200;

        protected override void Draw(Painter2D painter, Rect rect, double elapsedSeconds, bool isStatic)
        {
            var t = isStatic ? 0f : (float)elapsedSeconds * m_Speed;
            var from = ThemeColorFrom;
            var to = ThemeColorTo;
            var size = Mathf.Max(rect.width, rect.height);

            // Glow A drifts on a slow Lissajous around the upper-left, glow B around the lower-right.
            var a = new Vector2(rect.width * (0.28f + 0.10f * Mathf.Sin(t * 0.11f)),
                rect.height * (0.25f + 0.12f * Mathf.Cos(t * 0.083f)));
            var b = new Vector2(rect.width * (0.74f + 0.10f * Mathf.Cos(t * 0.095f)),
                rect.height * (0.78f + 0.10f * Mathf.Sin(t * 0.12f)));
            DrawGlow(painter, a, size * 0.42f, from, 0.050f * m_Intensity);
            DrawGlow(painter, b, size * 0.36f, to, 0.042f * m_Intensity);

            if (!m_ShowMotes)
                return;

            for (var i = 0; i < MoteCount; i++)
            {
                var seedX = Hash(i * 2 + 1);
                var seedY = Hash(i * 2 + 2);
                var phase = Hash(i * 7 + 3) * 6.2832f;
                var drift = 0.012f + 0.02f * Hash(i * 5 + 4);
                var x = Mathf.Repeat(seedX + t * drift * 0.4f + 0.02f * Mathf.Sin(t * 0.3f + phase), 1f) * rect.width;
                var y = Mathf.Repeat(seedY - t * drift, 1f) * rect.height;
                var twinkle = 0.55f + 0.45f * Mathf.Sin(t * 0.7f + phase);
                var radius = 1.0f + 1.2f * Hash(i * 3 + 9);
                painter.fillColor = Mix(from, to, Hash(i + 40), 0.16f * twinkle * m_Intensity);
                painter.BeginPath();
                painter.Arc(new Vector2(x, y), radius, 0f, 360f);
                painter.ClosePath();
                painter.Fill();
            }
        }

        // Concentric translucent discs approximate a radial gradient (Painter2D has no radial fill).
        private static void DrawGlow(Painter2D painter, Vector2 center, float radius, Color color, float alpha)
        {
            var perLayer = alpha / GlowLayers;
            for (var i = 0; i < GlowLayers; i++)
            {
                var r = radius * (1f - i / (float)GlowLayers);
                var c = color;
                c.a = Mathf.Clamp01(perLayer);
                painter.fillColor = c;
                painter.BeginPath();
                painter.Arc(center, r, 0f, 360f);
                painter.ClosePath();
                painter.Fill();
            }
        }

        private static float Hash(int n)
        {
            var x = Mathf.Sin(n * 12.9898f) * 43758.5453f;
            return x - Mathf.Floor(x);
        }
    }
}
