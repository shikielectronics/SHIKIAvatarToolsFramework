using System;
using UnityEngine;
using UnityEngine.UIElements;
using SHIKI.UI.Animation;

namespace SHIKI.UI
{
    /// <summary>Ready-made beam settings for the few places that should draw attention.</summary>
    public enum ShikiBeamPreset
    {
        /// <summary>Main call-to-action button (for example the export button).</summary>
        Primary,
        /// <summary>Large card such as the current step or an empty-state guide.</summary>
        Card
    }

    /// <summary>
    /// A band of light that travels around the edge of its host, drawn with Painter2D.
    /// Add it as the last child of any element (it is an absolute, non-picking overlay). The host's corner
    /// radius is followed automatically. Under Reduce Motion it becomes a static, faint gradient ring.
    /// </summary>
    public sealed class ShikiBorderBeam : ShikiAnimatedElement
    {
        public const string AutoClass = "shiki-border-beam";
        private const int BeamSegments = 20;
        private const int StaticSegments = 48;
        private const int CornerSteps = 6;

        private float m_Size = 90f;
        private float m_BorderWidth = 1.5f;
        private float m_Duration = 6f;
        private float m_Delay;
        private float m_InitialOffset;
        private float m_GlowStrength = 0.6f;
        private float m_CornerRadius = -1f;
        private bool m_Reverse;
        private ShikiBeamPreset? m_AppliedPreset;
        private bool m_FollowHostBorder = true;
        private Color? m_FromOverride;
        private Color? m_ToOverride;

        private float[] m_X = new float[0];
        private float[] m_Y = new float[0];
        private float[] m_Cum = new float[0];
        private float m_CacheW = -1f, m_CacheH = -1f, m_CacheR = -1f, m_CacheInset = -1f;
        private int m_AppliedOutset = int.MinValue;

        public ShikiBorderBeam()
        {
            AddToClassList(AutoClass);
            RegisterCallback<GeometryChangedEvent>(_ => SyncOutset());
            RegisterCallback<AttachToPanelEvent>(_ => SyncOutset());
        }

        public ShikiBorderBeam(ShikiBeamPreset preset) : this()
        {
            Apply(preset);
        }

        /// <summary>Length of the beam along the border, in pixels. Default 90.</summary>
        public float Size
        {
            get => m_Size;
            set { m_Size = Mathf.Max(4f, value); MarkDirtyRepaint(); }
        }

        /// <summary>Stroke width in pixels. Default 1.5.</summary>
        public float BorderWidth
        {
            get => m_BorderWidth;
            set { m_BorderWidth = Mathf.Max(0.5f, value); MarkDirtyRepaint(); }
        }

        /// <summary>Seconds for one lap. Default 6.</summary>
        public float Duration
        {
            get => m_Duration;
            set { m_Duration = Mathf.Max(0.5f, value); MarkDirtyRepaint(); }
        }

        /// <summary>Seconds to wait after attaching before the beam appears. Default 0.</summary>
        public float Delay
        {
            get => m_Delay;
            set { m_Delay = Mathf.Max(0f, value); MarkDirtyRepaint(); }
        }

        /// <summary>Start position as a fraction of the perimeter (0 to 1). Default 0.</summary>
        public float InitialOffset
        {
            get => m_InitialOffset;
            set { m_InitialOffset = Mathf.Repeat(value, 1f); MarkDirtyRepaint(); }
        }

        /// <summary>Travel counter-clockwise when true. Default false.</summary>
        public bool Reverse
        {
            get => m_Reverse;
            set { m_Reverse = value; MarkDirtyRepaint(); }
        }

        /// <summary>Strength of the soft halo drawn under the beam, 0 to 1. Default 0.6.</summary>
        public float GlowStrength
        {
            get => m_GlowStrength;
            set { m_GlowStrength = Mathf.Clamp01(value); MarkDirtyRepaint(); }
        }

        /// <summary>Corner radius in pixels; a negative value (default) follows the host's border radius.</summary>
        public float CornerRadius
        {
            get => m_CornerRadius;
            set { m_CornerRadius = value; MarkDirtyRepaint(); }
        }

        /// <summary>
        /// When true (default) the overlay extends over the host's border so the beam rides on it.
        /// Set false for hosts that clip their children (overflow hidden) to draw just inside the border.
        /// </summary>
        public bool FollowHostBorder
        {
            get => m_FollowHostBorder;
            set { m_FollowHostBorder = value; m_AppliedOutset = int.MinValue; SyncOutset(); }
        }

        /// <summary>Beam start color. Setting it overrides the theme token --shiki-color-beam-from.</summary>
        public Color ColorFrom
        {
            get => m_FromOverride ?? ThemeColorFrom;
            set { m_FromOverride = value; MarkDirtyRepaint(); }
        }

        /// <summary>Beam end (leading) color. Setting it overrides the theme token --shiki-color-beam-to.</summary>
        public Color ColorTo
        {
            get => m_ToOverride ?? ThemeColorTo;
            set { m_ToOverride = value; MarkDirtyRepaint(); }
        }

        /// <summary>Returns to the theme colors.</summary>
        public void ClearColorOverrides()
        {
            m_FromOverride = null;
            m_ToOverride = null;
            MarkDirtyRepaint();
        }

        public void Apply(ShikiBeamPreset preset)
        {
            m_AppliedPreset = preset;
            switch (preset)
            {
                case ShikiBeamPreset.Card:
                    Size = 200f;
                    BorderWidth = 1.5f;
                    Duration = 9f;
                    GlowStrength = 0.5f;
                    FollowHostBorder = false;
                    break;
                default:
                    Size = 70f;
                    BorderWidth = 1.5f;
                    Duration = 4.5f;
                    GlowStrength = 0.7f;
                    FollowHostBorder = true;
                    break;
            }
        }

        /// <summary>Perimeter length of a rounded rectangle used for the beam path.</summary>
        public static float ComputePerimeter(float width, float height, float radius)
        {
            width = Mathf.Max(0f, width);
            height = Mathf.Max(0f, height);
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(width, height) * 0.5f);
            return 2f * (width - 2f * radius) + 2f * (height - 2f * radius) + 2f * Mathf.PI * radius;
        }

        /// <summary>Adds (or removes) a beam on the host. Returns the beam, or null when removed.</summary>
        public static ShikiBorderBeam Toggle(VisualElement host, bool enabled,
            ShikiBeamPreset preset = ShikiBeamPreset.Primary)
        {
            if (host == null)
                throw new ArgumentNullException(nameof(host));

            ShikiBorderBeam existing = null;
            foreach (var child in host.Children())
            {
                if (child is ShikiBorderBeam beam)
                {
                    existing = beam;
                    break;
                }
            }

            if (!enabled)
            {
                existing?.RemoveFromHierarchy();
                return null;
            }

            if (existing != null)
            {
                if (existing.m_AppliedPreset != preset)
                    existing.Apply(preset);
                return existing;
            }

            var created = new ShikiBorderBeam(preset);
            host.Add(created);
            return created;
        }

        protected override void Draw(Painter2D painter, Rect rect, double elapsedSeconds, bool isStatic)
        {
            var from = m_FromOverride ?? ThemeColorFrom;
            var to = m_ToOverride ?? ThemeColorTo;
            var inset = m_BorderWidth * 0.5f;
            var w = rect.width - m_BorderWidth;
            var h = rect.height - m_BorderWidth;
            if (w <= 2f || h <= 2f)
                return;

            var hostRadius = m_CornerRadius >= 0f ? m_CornerRadius : ResolveHostRadius();
            var radius = Mathf.Clamp(hostRadius - inset, 0f, Mathf.Min(w, h) * 0.5f);
            EnsurePath(w, h, radius, inset);
            var perimeter = m_Cum[m_Cum.Length - 1];
            if (perimeter < 8f)
                return;

            painter.lineJoin = LineJoin.Round;
            painter.lineCap = LineCap.Butt;

            if (isStatic)
            {
                DrawStaticRing(painter, from, to, perimeter);
                return;
            }

            var t = (float)(elapsedSeconds - m_Delay);
            if (t < 0f)
                return;

            var lap = Mathf.Repeat(t / m_Duration, 1f);
            if (m_Reverse)
                lap = 1f - lap;
            var head = Mathf.Repeat(m_InitialOffset + lap, 1f) * perimeter;
            var length = Mathf.Min(m_Size, perimeter * 0.9f);

            if (m_GlowStrength > 0.01f)
                DrawBand(painter, from, to, head, length, m_BorderWidth * 3.5f, 0.16f * m_GlowStrength, perimeter);
            DrawBand(painter, from, to, head, length, m_BorderWidth, 1f, perimeter);
        }

        private void DrawBand(Painter2D painter, Color from, Color to, float head, float length, float width,
            float alphaScale, float perimeter)
        {
            painter.lineWidth = width;
            var step = length / BeamSegments;
            var tail = head - length;
            for (var i = 0; i < BeamSegments; i++)
            {
                var u = (i + 0.5f) / BeamSegments;
                // Soft tail, bright head, tiny fade at the very tip.
                var alpha = u * u * (3f - 2f * u) * (u > 0.92f ? 0.7f : 1f) * alphaScale;
                painter.strokeColor = Mix(from, to, u, alpha);
                var s0 = Mathf.Repeat(tail + i * step, perimeter);
                AppendRange(painter, s0, s0 + step + 0.6f);
                painter.Stroke();
            }
        }

        private void DrawStaticRing(Painter2D painter, Color from, Color to, float perimeter)
        {
            painter.lineWidth = m_BorderWidth;
            var step = perimeter / StaticSegments;
            for (var i = 0; i < StaticSegments; i++)
            {
                var u = (i + 0.5f) / StaticSegments;
                var ping = u < 0.5f ? u * 2f : (1f - u) * 2f;
                painter.strokeColor = Mix(from, to, ping, 0.42f);
                AppendRange(painter, i * step, (i + 1) * step + 0.6f);
                painter.Stroke();
            }
        }

        private float ResolveHostRadius()
        {
            var host = parent;
            return host == null ? 0f : host.resolvedStyle.borderTopLeftRadius;
        }

        private void SyncOutset()
        {
            var host = parent;
            var outset = 0;
            if (m_FollowHostBorder && host != null)
                outset = Mathf.RoundToInt(host.resolvedStyle.borderTopWidth);
            if (outset == m_AppliedOutset)
                return;

            m_AppliedOutset = outset;
            style.left = -outset;
            style.top = -outset;
            style.right = -outset;
            style.bottom = -outset;
        }

        // ---- Rounded-rectangle polyline (clockwise from the top edge) ----

        private void EnsurePath(float w, float h, float r, float inset)
        {
            if (Mathf.Approximately(w, m_CacheW) && Mathf.Approximately(h, m_CacheH) &&
                Mathf.Approximately(r, m_CacheR) && Mathf.Approximately(inset, m_CacheInset))
                return;

            m_CacheW = w; m_CacheH = h; m_CacheR = r; m_CacheInset = inset;
            var count = 4 * (CornerSteps + 1);
            var xs = new float[count + 1];
            var ys = new float[count + 1];
            var n = 0;
            AddCorner(xs, ys, ref n, inset + w - r, inset + r, r, -90f);
            AddCorner(xs, ys, ref n, inset + w - r, inset + h - r, r, 0f);
            AddCorner(xs, ys, ref n, inset + r, inset + h - r, r, 90f);
            AddCorner(xs, ys, ref n, inset + r, inset + r, r, 180f);
            xs[n] = xs[0];
            ys[n] = ys[0];
            n++;

            m_X = xs;
            m_Y = ys;
            m_Cum = new float[n];
            for (var i = 1; i < n; i++)
            {
                var dx = xs[i] - xs[i - 1];
                var dy = ys[i] - ys[i - 1];
                m_Cum[i] = m_Cum[i - 1] + Mathf.Sqrt(dx * dx + dy * dy);
            }
        }

        private static void AddCorner(float[] xs, float[] ys, ref int n, float cx, float cy, float r, float startDeg)
        {
            for (var i = 0; i <= CornerSteps; i++)
            {
                var a = (startDeg + 90f * i / CornerSteps) * Mathf.Deg2Rad;
                xs[n] = cx + Mathf.Cos(a) * r;
                ys[n] = cy + Mathf.Sin(a) * r;
                n++;
            }
        }

        private int VertexCount => m_Cum.Length - 1;

        private float VertexDistance(int k)
        {
            var m = VertexCount;
            return m_Cum[k % m] + (k / m) * m_Cum[m];
        }

        private int FindVertexAtOrBefore(float s)
        {
            int lo = 0, hi = VertexCount - 1;
            while (lo < hi)
            {
                var mid = (lo + hi + 1) >> 1;
                if (m_Cum[mid] <= s)
                    lo = mid;
                else
                    hi = mid - 1;
            }

            return lo;
        }

        private Vector2 Sample(float unwrappedDistance)
        {
            var perimeter = m_Cum[m_Cum.Length - 1];
            var s = Mathf.Repeat(unwrappedDistance, perimeter);
            var i = FindVertexAtOrBefore(s);
            var j = i + 1;
            var seg = m_Cum[j] - m_Cum[i];
            var f = seg > 1e-5f ? (s - m_Cum[i]) / seg : 0f;
            return new Vector2(Mathf.Lerp(m_X[i], m_X[j], f), Mathf.Lerp(m_Y[i], m_Y[j], f));
        }

        /// <summary>Appends the path between two distances (s1 may exceed the perimeter) to the painter.</summary>
        private void AppendRange(Painter2D painter, float s0, float s1)
        {
            var perimeter = m_Cum[m_Cum.Length - 1];
            s0 = Mathf.Repeat(s0, perimeter);
            var start = Sample(s0);
            painter.BeginPath();
            painter.MoveTo(start);
            var m = VertexCount;
            var k = FindVertexAtOrBefore(s0) + 1;
            while (VertexDistance(k) < s1)
            {
                painter.LineTo(new Vector2(m_X[k % m], m_Y[k % m]));
                k++;
            }

            painter.LineTo(Sample(s1));
        }
    }
}
