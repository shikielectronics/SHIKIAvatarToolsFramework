using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

namespace SHIKI.UI.Animation
{
    /// <summary>How actively an animated decoration should update right now.</summary>
    public enum ShikiAnimationTier
    {
        /// <summary>Hidden, zero-sized, detached, or the whole Editor application is in the background.</summary>
        Idle,
        /// <summary>Visible, but another Editor window has focus.</summary>
        Background,
        /// <summary>Visible in the focused Editor window.</summary>
        Focused
    }

    /// <summary>
    /// Base class for non-interactive decorations that redraw themselves over time with Painter2D.
    /// It lays itself out as an absolute overlay, ignores the pointer, starts its timer on AttachToPanel,
    /// stops it on DetachFromPanel, throttles itself when not focused, and freezes under Reduce Motion.
    /// </summary>
    public abstract class ShikiAnimatedElement : VisualElement
    {
        private static readonly CustomStyleProperty<Color> ColorFromProperty =
            new CustomStyleProperty<Color>("--shiki-color-beam-from");
        private static readonly CustomStyleProperty<Color> ColorToProperty =
            new CustomStyleProperty<Color>("--shiki-color-beam-to");

        private IVisualElementScheduledItem m_Tick;
        private int m_TickInterval;
        private bool m_Attached;
        private bool m_Scheduled;
        private double m_StartTime;
        private Color m_ThemeFrom = new Color(0.49f, 0.83f, 0.99f, 1f);
        private Color m_ThemeTo = new Color(0.77f, 0.65f, 1f, 1f);

        protected ShikiAnimatedElement()
        {
            pickingMode = PickingMode.Ignore;
            focusable = false;
            style.position = Position.Absolute;
            style.left = 0f;
            style.top = 0f;
            style.right = 0f;
            style.bottom = 0f;
            generateVisualContent += OnGenerateVisualContent;
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
            RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyleResolved);
            RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
        }

        /// <summary>True while the update timer exists. It is false when detached or when Reduce Motion is on.</summary>
        public bool IsScheduled => m_Scheduled;

        /// <summary>True when the decoration is drawn as a single frozen frame (Reduce Motion).</summary>
        public bool IsStatic => ShikiSettings.ReduceMotion;

        /// <summary>Update interval while this element is in the focused Editor window (about 30 fps).</summary>
        protected virtual int FocusedIntervalMs => 33;

        /// <summary>Update interval while another Editor window has focus.</summary>
        protected virtual int BackgroundIntervalMs => 100;

        /// <summary>Polling interval used while idle; nothing is repainted at this rate.</summary>
        protected virtual int IdleIntervalMs => 500;

        /// <summary>Seconds since the element attached to its panel.</summary>
        protected double ElapsedSeconds => EditorApplication.timeSinceStartup - m_StartTime;

        /// <summary>Theme beam start color (token --shiki-color-beam-from).</summary>
        protected Color ThemeColorFrom => m_ThemeFrom;

        /// <summary>Theme beam end color (token --shiki-color-beam-to).</summary>
        protected Color ThemeColorTo => m_ThemeTo;

        /// <summary>Called when the update timer starts, so a subclass can reset per-run state.</summary>
        protected virtual void OnAnimationStarted() { }

        /// <summary>Draws one frame. <paramref name="isStatic"/> is true under Reduce Motion.</summary>
        protected abstract void Draw(Painter2D painter, Rect rect, double elapsedSeconds, bool isStatic);

        /// <summary>Which tier this element is in right now.</summary>
        public ShikiAnimationTier CurrentTier => ResolveTier();

        private void OnGenerateVisualContent(MeshGenerationContext context)
        {
            var rect = contentRect;
            if (rect.width <= 1f || rect.height <= 1f)
                return;

            Draw(context.painter2D, rect, ElapsedSeconds, IsStatic);
        }

        private void OnCustomStyleResolved(CustomStyleResolvedEvent evt)
        {
            var changed = false;
            if (customStyle.TryGetValue(ColorFromProperty, out var from) && from != m_ThemeFrom)
            {
                m_ThemeFrom = from;
                changed = true;
            }

            if (customStyle.TryGetValue(ColorToProperty, out var to) && to != m_ThemeTo)
            {
                m_ThemeTo = to;
                changed = true;
            }

            if (changed)
                MarkDirtyRepaint();
        }

        private void OnGeometryChanged(GeometryChangedEvent evt)
        {
            if (IsStatic)
                MarkDirtyRepaint();
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            if (m_Attached)
                return;

            m_Attached = true;
            m_StartTime = EditorApplication.timeSinceStartup;
            ShikiSettings.ReduceMotionChanged += OnReduceMotionChanged;
            if (ShikiSettings.ReduceMotion)
                MarkDirtyRepaint();
            else
                StartTicking();
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            if (!m_Attached)
                return;

            m_Attached = false;
            ShikiSettings.ReduceMotionChanged -= OnReduceMotionChanged;
            StopTicking();
        }

        private void OnReduceMotionChanged(bool reduceMotion)
        {
            if (reduceMotion)
            {
                StopTicking();
                MarkDirtyRepaint();
            }
            else
            {
                StartTicking();
            }
        }

        private void StartTicking()
        {
            if (m_Scheduled || !m_Attached)
                return;

            m_Scheduled = true;
            m_TickInterval = FocusedIntervalMs;
            OnAnimationStarted();
            m_Tick = schedule.Execute(Tick).Every(m_TickInterval);
        }

        private void StopTicking()
        {
            if (!m_Scheduled)
                return;

            m_Scheduled = false;
            m_Tick?.Pause();
            m_Tick = null;
        }

        private void Tick()
        {
            if (!m_Scheduled)
                return;

            if (ShikiSettings.ReduceMotion)
            {
                StopTicking();
                MarkDirtyRepaint();
                return;
            }

            var tier = ResolveTier();
            var interval = tier == ShikiAnimationTier.Focused ? FocusedIntervalMs
                : tier == ShikiAnimationTier.Background ? BackgroundIntervalMs
                : IdleIntervalMs;
            if (interval != m_TickInterval)
            {
                m_TickInterval = interval;
                m_Tick.Every(interval);
            }

            if (tier != ShikiAnimationTier.Idle)
                MarkDirtyRepaint();
        }

        private ShikiAnimationTier ResolveTier()
        {
            if (panel == null || !ShikiComponentUtility.IsVisible(this) || !InternalEditorUtility.isApplicationActive)
                return ShikiAnimationTier.Idle;

            var focused = EditorWindow.focusedWindow;
            if (focused != null && focused.rootVisualElement != null && focused.rootVisualElement.panel == panel)
                return ShikiAnimationTier.Focused;

            return ShikiAnimationTier.Background;
        }

        /// <summary>Color interpolation helper shared by decorations.</summary>
        protected static Color Mix(Color from, Color to, float t, float alpha)
        {
            var c = Color.Lerp(from, to, Mathf.Clamp01(t));
            c.a = Mathf.Clamp01(alpha);
            return c;
        }
    }
}
