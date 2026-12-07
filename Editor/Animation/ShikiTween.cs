using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SHIKI.UI.Animation
{
    public enum ShikiEasing
    {
        EaseOut,
        EaseInOut
    }

    /// <summary>Small, panel-bound float tweens with no idle update loop.</summary>
    public static class ShikiTween
    {
        private static readonly ConditionalWeakTable<VisualElement, Dictionary<string, TweenRunner>> ActiveTweens =
            new ConditionalWeakTable<VisualElement, Dictionary<string, TweenRunner>>();

        public static void Opacity(VisualElement element, float from, float to, int durationMs,
            ShikiEasing easing = ShikiEasing.EaseOut)
        {
            Custom(element, "opacity", from, to, durationMs, value => element.style.opacity = value, easing);
        }

        public static void TranslateY(VisualElement element, float from, float to, int durationMs,
            ShikiEasing easing = ShikiEasing.EaseOut)
        {
            Custom(element, "translate-y", from, to, durationMs, value =>
            {
                element.style.translate = new StyleTranslate(new Translate(
                    new Length(0f, LengthUnit.Pixel), new Length(value, LengthUnit.Pixel)));
            }, easing);
        }

        public static void Width(VisualElement element, float from, float to, int durationMs,
            ShikiEasing easing = ShikiEasing.EaseOut)
        {
            Custom(element, "width", from, to, durationMs,
                value => element.style.width = new Length(value, LengthUnit.Pixel), easing);
        }

        public static void Height(VisualElement element, float from, float to, int durationMs,
            ShikiEasing easing = ShikiEasing.EaseOut)
        {
            Custom(element, "height", from, to, durationMs,
                value => element.style.height = new Length(value, LengthUnit.Pixel), easing);
        }

        public static void Custom(VisualElement element, string propertyKey, float from, float to, int durationMs,
            Action<float> setter, ShikiEasing easing = ShikiEasing.EaseOut)
        {
            if (element == null)
                throw new ArgumentNullException(nameof(element));
            if (string.IsNullOrEmpty(propertyKey))
                throw new ArgumentException("A tween property key is required.", nameof(propertyKey));
            if (setter == null)
                throw new ArgumentNullException(nameof(setter));

            var tweens = ActiveTweens.GetValue(element, _ => new Dictionary<string, TweenRunner>());
            if (tweens.TryGetValue(propertyKey, out var previous))
                previous.Cancel();

            if (ShikiSettings.ReduceMotion || durationMs <= 0 || Mathf.Approximately(from, to))
            {
                setter(to);
                return;
            }

            var runner = new TweenRunner(element, propertyKey, from, to, durationMs, setter, easing);
            tweens[propertyKey] = runner;
            runner.Start();
        }

        private static void Forget(VisualElement element, string propertyKey, TweenRunner runner)
        {
            if (!ActiveTweens.TryGetValue(element, out var tweens))
                return;

            if (tweens.TryGetValue(propertyKey, out var current) && ReferenceEquals(current, runner))
                tweens.Remove(propertyKey);

        }

        private sealed class TweenRunner
        {
            private readonly VisualElement m_Element;
            private readonly string m_PropertyKey;
            private readonly float m_From;
            private readonly float m_To;
            private readonly double m_DurationSeconds;
            private readonly Action<float> m_Setter;
            private readonly ShikiEasing m_Easing;
            private double m_StartTime;
            private IVisualElementScheduledItem m_ScheduledItem;
            private bool m_Stopped;

            internal TweenRunner(VisualElement element, string propertyKey, float from, float to, int durationMs,
                Action<float> setter, ShikiEasing easing)
            {
                m_Element = element;
                m_PropertyKey = propertyKey;
                m_From = from;
                m_To = to;
                m_DurationSeconds = durationMs / 1000.0;
                m_Setter = setter;
                m_Easing = easing;
            }

            internal void Start()
            {
                m_Setter(m_From);
                m_StartTime = EditorApplication.timeSinceStartup;
                m_Element.RegisterCallback<DetachFromPanelEvent>(OnDetached);
                m_ScheduledItem = m_Element.schedule.Execute(Tick).Every(16);
            }

            internal void Cancel()
            {
                Stop();
            }

            private void Tick()
            {
                if (m_Stopped)
                    return;

                if (ShikiSettings.ReduceMotion)
                {
                    m_Setter(m_To);
                    Stop();
                    return;
                }

                var elapsed = EditorApplication.timeSinceStartup - m_StartTime;
                var progress = Mathf.Clamp01((float)(elapsed / m_DurationSeconds));
                if (progress >= 1f)
                {
                    m_Setter(m_To);
                    Stop();
                    return;
                }

                m_Setter(Mathf.LerpUnclamped(m_From, m_To, ApplyEasing(progress, m_Easing)));
            }

            private void OnDetached(DetachFromPanelEvent evt)
            {
                Stop();
            }

            private void Stop()
            {
                if (m_Stopped)
                    return;

                m_Stopped = true;
                m_ScheduledItem?.Pause();
                m_Element.UnregisterCallback<DetachFromPanelEvent>(OnDetached);
                Forget(m_Element, m_PropertyKey, this);
            }

            private static float ApplyEasing(float progress, ShikiEasing easing)
            {
                if (easing == ShikiEasing.EaseInOut)
                {
                    return progress < 0.5f
                        ? 4f * progress * progress * progress
                        : 1f - Mathf.Pow(-2f * progress + 2f, 3f) * 0.5f;
                }

                var inverse = 1f - progress;
                return 1f - inverse * inverse * inverse;
            }
        }
    }

    /// <summary>Common SHIKI panel animations.</summary>
    public static class ShikiAnimation
    {
        public static void FadeIn(VisualElement element, int durationMs = 180, float yOffset = 4f)
        {
            if (element == null)
                throw new ArgumentNullException(nameof(element));

            ShikiTween.Opacity(element, 0f, 1f, durationMs, ShikiEasing.EaseOut);
            ShikiTween.TranslateY(element, yOffset, 0f, durationMs, ShikiEasing.EaseOut);
        }

        /// <summary>Counts a label value using a standard numeric format such as N0 or 0.0.</summary>
        public static void CountTo(Label label, float from, float to, string format, int durationMs = 250)
        {
            if (label == null)
                throw new ArgumentNullException(nameof(label));

            var numberFormat = string.IsNullOrEmpty(format) ? "0" : format;
            ShikiTween.Custom(label, "text-count", from, to, durationMs, value =>
            {
                label.text = value.ToString(numberFormat, CultureInfo.CurrentCulture);
            }, ShikiEasing.EaseOut);
        }
    }
}
