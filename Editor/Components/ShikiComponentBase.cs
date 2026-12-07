using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using SHIKI.UI.Animation;

namespace SHIKI.UI
{
    public abstract class ShikiValueElement<T> : VisualElement, INotifyValueChanged<T>
    {
        private T m_Value;

        public virtual T value
        {
            get => m_Value;
            set => SetValue(value);
        }

        public void SetValueWithoutNotify(T newValue)
        {
            newValue = NormalizeValue(newValue);
            if (EqualityComparer<T>.Default.Equals(m_Value, newValue))
                return;

            m_Value = newValue;
            OnValueUpdated();
        }

        protected void SetValue(T newValue)
        {
            newValue = NormalizeValue(newValue);
            if (EqualityComparer<T>.Default.Equals(m_Value, newValue))
                return;

            var previousValue = m_Value;
            m_Value = newValue;
            OnValueUpdated();
            using (var evt = ChangeEvent<T>.GetPooled(previousValue, newValue))
            {
                evt.target = this;
                SendEvent(evt);
            }
        }

        protected virtual void OnValueUpdated()
        {
        }

        protected virtual T NormalizeValue(T newValue)
        {
            return newValue;
        }
    }

    /// <summary>Repeats one ShikiTween only while its element is visible in an attached panel.</summary>
    internal sealed class ShikiTweenLoop
    {
        private readonly VisualElement m_Element;
        private readonly string m_Key;
        private readonly float m_From;
        private readonly float m_To;
        private readonly int m_DurationMs;
        private readonly Action<float> m_Setter;
        private readonly Func<bool> m_IsVisible;
        private IVisualElementScheduledItem m_NextCycle;
        private bool m_Requested;
        private bool m_TweenActive;
        private bool m_Attached;

        internal ShikiTweenLoop(VisualElement element, string key, float from, float to, int durationMs,
            Action<float> setter, Func<bool> isVisible)
        {
            m_Element = element;
            m_Key = key;
            m_From = from;
            m_To = to;
            m_DurationMs = durationMs;
            m_Setter = setter;
            m_IsVisible = isVisible;
            m_Element.RegisterCallback<AttachToPanelEvent>(OnAttached);
            m_Element.RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }

        internal void Start()
        {
            m_Requested = true;
            TryStart();
        }

        internal void Stop()
        {
            m_Requested = false;
            StopTween();
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            if (m_Attached)
                return;

            m_Attached = true;
            ShikiSettings.ReduceMotionChanged += OnReduceMotionChanged;
            m_Element.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            TryStart();
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            if (m_Attached)
            {
                ShikiSettings.ReduceMotionChanged -= OnReduceMotionChanged;
                m_Element.UnregisterCallback<GeometryChangedEvent>(OnGeometryChanged);
                m_Attached = false;
            }

            StopTween();
        }

        private void OnGeometryChanged(GeometryChangedEvent evt)
        {
            if (CanRun())
                TryStart();
            else
                StopTween();
        }

        private void OnReduceMotionChanged(bool reduceMotion)
        {
            if (reduceMotion)
                StopTween();
            else
                TryStart();
        }

        private bool CanRun()
        {
            return m_Requested && m_Attached && !ShikiSettings.ReduceMotion &&
                   m_Element.panel != null && (m_IsVisible == null || m_IsVisible());
        }

        private void TryStart()
        {
            if (!CanRun() || m_TweenActive)
                return;

            m_TweenActive = true;
            ShikiTween.Custom(m_Element, m_Key, m_From, m_To, m_DurationMs, OnTweenValue);
            m_NextCycle = m_Element.schedule.Execute(OnCycleComplete).StartingIn(m_DurationMs);
        }

        private void OnTweenValue(float value)
        {
            m_Setter?.Invoke(value);
        }

        private void OnCycleComplete()
        {
            m_TweenActive = false;
            if (CanRun())
                TryStart();
        }

        private void StopTween()
        {
            m_NextCycle?.Pause();
            m_NextCycle = null;
            if (!m_TweenActive)
                return;

            m_TweenActive = false;
            ShikiTween.Custom(m_Element, m_Key, m_From, m_From, 0, OnTweenValue);
        }
    }

    internal static class ShikiComponentUtility
    {
        internal static VisualElement FindOverlayHost(VisualElement anchor, VisualElement overlay)
        {
            var foundTheme = false;
            for (var element = anchor; element != null; element = element.parent)
            {
                if (element is ShikiDialog || element.ClassListContains("shiki-panel"))
                    return element;

                if (!foundTheme)
                {
                    var dark = element.ClassListContains("shiki-theme-dark");
                    var light = element.ClassListContains("shiki-theme-light");
                    if (dark || light)
                    {
                        overlay.AddToClassList(dark ? "shiki-theme-dark" : "shiki-theme-light");
                        foundTheme = true;
                    }
                }
            }

            return anchor.panel.visualTree;
        }

        internal static bool IsVisible(VisualElement element)
        {
            if (element == null || element.panel == null || element.resolvedStyle.display == DisplayStyle.None ||
                element.resolvedStyle.visibility != Visibility.Visible)
                return false;

            return element.layout.width > 0f && element.layout.height > 0f;
        }

        internal static void SetRotation(VisualElement element, float degrees)
        {
            element.style.rotate = new StyleRotate(new Rotate(new Angle(degrees, AngleUnit.Degree)));
        }

        internal static void SendChange<T>(VisualElement target, T previous, T next)
        {
            using (var evt = ChangeEvent<T>.GetPooled(previous, next))
            {
                evt.target = target;
                target.SendEvent(evt);
            }
        }

        internal static bool IsActivationKey(KeyDownEvent evt)
        {
            return evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter ||
                   evt.keyCode == KeyCode.Space;
        }
    }
}
