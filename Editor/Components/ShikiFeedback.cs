using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace SHIKI.UI
{
    /// <summary>A tooltip element used by the delayed WithTooltip extension.</summary>
    public sealed class ShikiTooltip : Label
    {
        public ShikiTooltip(string text = null) : base()
        {
            this.text = text ?? string.Empty;
            AddToClassList("shiki-tooltip");
            pickingMode = PickingMode.Ignore;
            focusable = false;
            style.position = Position.Absolute;
        }
    }

    /// <summary>Delayed, panel-local tooltips for arbitrary UI Toolkit elements.</summary>
    public static class ShikiTooltipExtensions
    {
        private static readonly ConditionalWeakTable<VisualElement, TooltipController> Controllers =
            new ConditionalWeakTable<VisualElement, TooltipController>();

        public static T WithTooltip<T>(this T element, string text) where T : VisualElement
        {
            if (element == null)
                throw new ArgumentNullException(nameof(element));

            var controller = Controllers.GetValue(element, target => new TooltipController(target));
            controller.Text = text;
            return element;
        }

        private sealed class TooltipController
        {
            private readonly VisualElement m_Target;
            private ShikiTooltip m_Tooltip;
            private IVisualElementScheduledItem m_Delay;
            private IVisualElementScheduledItem m_PositionUpdate;
            private string m_Text;
            private bool m_Attached;

            internal TooltipController(VisualElement target)
            {
                m_Target = target;
                m_Target.RegisterCallback<AttachToPanelEvent>(OnAttached);
                m_Target.RegisterCallback<DetachFromPanelEvent>(OnDetached);
                if (m_Target.panel != null)
                    OnAttached(null);
            }

            internal string Text
            {
                get => m_Text;
                set
                {
                    m_Text = value;
                    if (m_Tooltip != null)
                        m_Tooltip.text = value ?? string.Empty;
                    if (string.IsNullOrEmpty(value))
                        Hide();
                }
            }

            private void OnAttached(AttachToPanelEvent evt)
            {
                if (m_Attached)
                    return;

                m_Attached = true;
                m_Target.RegisterCallback<MouseEnterEvent>(OnMouseEnter);
                m_Target.RegisterCallback<MouseLeaveEvent>(OnMouseLeave);
                m_Target.RegisterCallback<KeyDownEvent>(OnKeyDown);
            }

            private void OnDetached(DetachFromPanelEvent evt)
            {
                if (m_Attached)
                {
                    m_Target.UnregisterCallback<MouseEnterEvent>(OnMouseEnter);
                    m_Target.UnregisterCallback<MouseLeaveEvent>(OnMouseLeave);
                    m_Target.UnregisterCallback<KeyDownEvent>(OnKeyDown);
                    m_Attached = false;
                }

                m_Delay?.Pause();
                m_Delay = null;
                Hide();
            }

            private void OnMouseEnter(MouseEnterEvent evt)
            {
                if (string.IsNullOrEmpty(Text))
                    return;

                m_Delay?.Pause();
                m_Delay = m_Target.schedule.Execute(Show).StartingIn(500);
            }

            private void OnMouseLeave(MouseLeaveEvent evt)
            {
                m_Delay?.Pause();
                m_Delay = null;
                Hide();
            }

            private void OnKeyDown(KeyDownEvent evt)
            {
                if (evt.keyCode != KeyCode.Escape || m_Tooltip == null)
                    return;

                Hide();
                evt.StopPropagation();
            }

            private void Show()
            {
                m_Delay = null;
                if (string.IsNullOrEmpty(Text) || m_Target.panel == null)
                    return;

                m_Tooltip = new ShikiTooltip(Text);
                var overlayHost = ShikiComponentUtility.FindOverlayHost(m_Target, m_Tooltip);
                m_Tooltip.RegisterCallback<GeometryChangedEvent>(OnTooltipGeometryChanged);
                overlayHost.Add(m_Tooltip);
                m_Tooltip.BringToFront();
                PositionTooltip();
                m_PositionUpdate = m_Tooltip.schedule.Execute(PositionTooltip);
            }

            private void PositionTooltip()
            {
                if (m_Tooltip == null || m_Target.panel == null)
                    return;

                var overlayHost = m_Tooltip.parent;
                var anchor = m_Target.worldBound;
                var local = overlayHost.WorldToLocal(anchor.position);
                var width = overlayHost.layout.width;
                var height = overlayHost.layout.height;
                var popupWidth = m_Tooltip.layout.width;
                var popupHeight = m_Tooltip.layout.height;
                if (float.IsNaN(popupWidth) || popupWidth <= 0f)
                    popupWidth = 320f;
                if (float.IsNaN(popupHeight) || popupHeight <= 0f)
                    popupHeight = 28f;

                var left = Mathf.Clamp(local.x, 0f, Mathf.Max(0f, width - popupWidth));
                var below = local.y + anchor.height + 6f;
                var top = below + popupHeight <= height ? below : local.y - popupHeight - 6f;
                top = Mathf.Clamp(top, 0f, Mathf.Max(0f, height - popupHeight));
                m_Tooltip.style.left = left;
                m_Tooltip.style.top = top;
                m_Tooltip.style.maxWidth = Mathf.Clamp(width, 0f, 320f);
            }

            private void OnTooltipGeometryChanged(GeometryChangedEvent evt)
            {
                PositionTooltip();
            }

            private void Hide()
            {
                if (m_Tooltip == null)
                    return;

                m_Tooltip.UnregisterCallback<GeometryChangedEvent>(OnTooltipGeometryChanged);
                m_PositionUpdate?.Pause();
                m_PositionUpdate = null;
                // VisualElement.Clear() on an ancestor detaches children one by one while their parent
                // reference is still set, so RemoveFromHierarchy would throw "Index out of range: -1".
                // Only remove the tooltip when its parent still lists it.
                var tooltip = m_Tooltip;
                m_Tooltip = null;
                var host = tooltip.hierarchy.parent;
                if (host != null && host.hierarchy.IndexOf(tooltip) >= 0)
                    tooltip.RemoveFromHierarchy();
            }
        }
    }

    /// <summary>A determinate or indeterminate progress bar. Shimmer runs only while requested and visible.</summary>
    public sealed class ShikiProgress : ShikiValueElement<float>
    {
        private readonly VisualElement m_Track;
        private readonly VisualElement m_Fill;
        private readonly VisualElement m_Shimmer;
        private readonly ShikiTweenLoop m_ShimmerLoop;
        private readonly ShikiTweenLoop m_IndeterminateLoop;
        private bool m_Indeterminate;
        private bool m_Running;

        public ShikiProgress(float initialValue = 0f)
        {
            AddToClassList("shiki-progress");
            focusable = false;
            m_Track = new VisualElement();
            m_Track.AddToClassList("shiki-progress__track");
            Add(m_Track);

            m_Fill = new VisualElement();
            m_Fill.AddToClassList("shiki-progress__fill");
            m_Track.Add(m_Fill);
            m_Shimmer = new VisualElement();
            m_Shimmer.AddToClassList("shiki-progress__shimmer");
            m_Fill.Add(m_Shimmer);

            m_ShimmerLoop = new ShikiTweenLoop(m_Shimmer, "shiki-progress-shimmer", -40f, 100f, 1050,
                value => m_Shimmer.style.left = new Length(value, LengthUnit.Percent),
                () => !m_Indeterminate && m_Running && ShikiComponentUtility.IsVisible(m_Shimmer));
            m_IndeterminateLoop = new ShikiTweenLoop(m_Fill, "shiki-progress-indeterminate", -35f, 100f, 1250,
                value => m_Fill.style.left = new Length(
                    m_Running && !ShikiSettings.ReduceMotion ? value : 0f, LengthUnit.Percent),
                () => m_Indeterminate && m_Running && ShikiComponentUtility.IsVisible(m_Fill));
            SetValueWithoutNotify(initialValue);
        }

        public bool Indeterminate
        {
            get => m_Indeterminate;
            set
            {
                if (m_Indeterminate == value)
                    return;

                m_Indeterminate = value;
                EnableInClassList("shiki-progress--indeterminate", value);
                UpdateMotion();
                OnValueUpdated();
            }
        }

        public bool Running
        {
            get => m_Running;
            set
            {
                if (m_Running == value)
                    return;

                m_Running = value;
                EnableInClassList("shiki-progress--running", value);
                UpdateMotion();
            }
        }

        protected override float NormalizeValue(float newValue)
        {
            if (float.IsNaN(newValue) || newValue < 0f)
                return 0f;
            if (float.IsInfinity(newValue) || newValue > 1f)
                return 1f;
            return newValue;
        }

        protected override void OnValueUpdated()
        {
            if (m_Fill == null)
                return;

            m_Fill.style.width = new Length(m_Indeterminate ? 35f : value * 100f, LengthUnit.Percent);
            var left = m_Indeterminate && m_Running && !ShikiSettings.ReduceMotion ? -35f : 0f;
            m_Fill.style.left = new Length(left, LengthUnit.Percent);
        }

        private void UpdateMotion()
        {
            if (!m_Running)
            {
                m_ShimmerLoop.Stop();
                m_IndeterminateLoop.Stop();
                return;
            }

            if (m_Indeterminate)
            {
                m_ShimmerLoop.Stop();
                m_IndeterminateLoop.Start();
            }
            else
            {
                m_IndeterminateLoop.Stop();
                m_ShimmerLoop.Start();
            }
        }
    }

    /// <summary>A static placeholder that pulses only while attached, visible, and motion is allowed.</summary>
    public sealed class ShikiSkeleton : VisualElement
    {
        private readonly ShikiTweenLoop m_PulseLoop;
        private bool m_Running = true;
        private bool m_SettingsCallbackRegistered;

        public ShikiSkeleton()
        {
            AddToClassList("shiki-skeleton");
            pickingMode = PickingMode.Ignore;
            m_PulseLoop = new ShikiTweenLoop(this, "shiki-skeleton-pulse", 0.58f, 1f, 1050,
                value => style.opacity = value,
                () => m_Running && ShikiComponentUtility.IsVisible(this));
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }

        public bool Running
        {
            get => m_Running;
            set
            {
                m_Running = value;
                if (value)
                    m_PulseLoop.Start();
                else
                {
                    m_PulseLoop.Stop();
                    style.opacity = 1f;
                }
            }
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            if (!m_SettingsCallbackRegistered)
            {
                ShikiSettings.ReduceMotionChanged += OnReduceMotionChanged;
                m_SettingsCallbackRegistered = true;
            }
            if (m_Running)
                m_PulseLoop.Start();
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            if (m_SettingsCallbackRegistered)
            {
                ShikiSettings.ReduceMotionChanged -= OnReduceMotionChanged;
                m_SettingsCallbackRegistered = false;
            }
            m_PulseLoop.Stop();
            style.opacity = 1f;
        }

        private void OnReduceMotionChanged(bool reduceMotion)
        {
            if (reduceMotion)
                style.opacity = 1f;
            else if (m_Running)
                m_PulseLoop.Start();
        }
    }

    /// <summary>A ScrollView using the SHIKI thin-scrollbar styles.</summary>
    public sealed class ShikiScrollArea : ScrollView
    {
        public ShikiScrollArea(ScrollViewMode mode = ScrollViewMode.Vertical)
            : base(mode)
        {
            AddToClassList("shiki-scroll-area");
        }
    }
}
