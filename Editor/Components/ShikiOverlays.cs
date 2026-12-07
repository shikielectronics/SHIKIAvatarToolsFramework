using System;
using System.Collections.Generic;
using SHIKI.UI.Animation;
using SHIKI.UI.Icons;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SHIKI.UI
{
    public enum ShikiToastVariant
    {
        Success,
        Info,
        Warning,
        Error
    }

    public sealed class ShikiToast : VisualElement
    {
        public const int AutoDismissMilliseconds = 5000;
        private const int MotionMilliseconds = 180;
        private const float SlideDistance = 8f;
        private readonly VisualElement m_Actions;
        private readonly bool m_AutoDismiss;
        private IVisualElementScheduledItem m_Timer;
        private double m_Deadline;
        private double m_Remaining = AutoDismissMilliseconds / 1000d;

        public ShikiToast(ShikiToastVariant variant, string title, string message)
            : this(variant, title, message, true) { }

        internal ShikiToast(ShikiToastVariant variant, string title, string message, bool autoDismiss)
        {
            m_AutoDismiss = autoDismiss;
            AddToClassList("shiki-toast");
            var iconName = variant switch
            {
                ShikiToastVariant.Success => "check-circle",
                ShikiToastVariant.Warning => "alert-triangle",
                ShikiToastVariant.Error => "x-circle",
                _ => "info"
            };
            var status = variant switch
            {
                ShikiToastVariant.Success => ShikiStatus.Ok,
                ShikiToastVariant.Warning => ShikiStatus.Warning,
                ShikiToastVariant.Error => ShikiStatus.Error,
                _ => ShikiStatus.Working
            };
            var icon = new SvgIcon(iconName);
            icon.AddToClassList("shiki-toast__icon");
            ShikiStatusBar.StyleStatus(icon, status);
            Add(icon);
            var content = new VisualElement();
            content.AddToClassList("shiki-toast__content");
            Add(content);
            var heading = new Label(title);
            heading.AddToClassList("shiki-toast__title");
            content.Add(heading);
            if (!string.IsNullOrEmpty(message))
            {
                var detail = new Label(message);
                detail.AddToClassList("shiki-toast__message");
                content.Add(detail);
            }
            m_Actions = new VisualElement();
            m_Actions.AddToClassList("shiki-toast__actions");
            content.Add(m_Actions);
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }

        internal bool IsDismissing { get; private set; }

        public void AddAction(string text, Action action)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));
            if (m_Actions.childCount == 2)
                throw new InvalidOperationException("A toast supports up to two actions.");

            m_Actions.Add(new ShikiButton(text, size: ShikiButtonSize.Sm, onClick: () =>
            {
                Dismiss();
                action();
            }));
        }

        public void Dismiss()
        {
            if (IsDismissing)
                return;

            IsDismissing = true;
            PauseTimer();
            if (panel == null || ShikiSettings.ReduceMotion)
            {
                RemoveFromHierarchy();
                return;
            }

            SetEnabled(false);
            ShikiTween.Opacity(this, style.opacity.value, 0f, MotionMilliseconds);
            ShikiTween.TranslateY(this, style.translate.value.y.value, SlideDistance, MotionMilliseconds);
            m_Timer = schedule.Execute(RemoveFromHierarchy).StartingIn(MotionMilliseconds);
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            if (IsDismissing)
            {
                m_Timer = schedule.Execute(RemoveFromHierarchy);
                return;
            }

            RegisterCallback<PointerEnterEvent>(OnPointerEnter);
            RegisterCallback<PointerLeaveEvent>(OnPointerLeave);
            ShikiAnimation.FadeIn(this, MotionMilliseconds, SlideDistance);
            ResumeTimer();
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            UnregisterCallback<PointerEnterEvent>(OnPointerEnter);
            UnregisterCallback<PointerLeaveEvent>(OnPointerLeave);
            PauseTimer();
        }

        private void OnPointerEnter(PointerEnterEvent evt)
        {
            if (!IsDismissing)
                PauseTimer();
        }

        private void OnPointerLeave(PointerLeaveEvent evt)
        {
            if (!IsDismissing)
                ResumeTimer();
        }

        private void ResumeTimer()
        {
            if (!m_AutoDismiss || m_Timer != null)
                return;
            m_Deadline = EditorApplication.timeSinceStartup + m_Remaining;
            m_Timer = schedule.Execute(Dismiss).StartingIn((long)Math.Ceiling(m_Remaining * 1000d));
        }

        private void PauseTimer()
        {
            if (m_Timer == null)
                return;
            m_Timer.Pause();
            m_Timer = null;
            m_Remaining = Math.Max(0d, m_Deadline - EditorApplication.timeSinceStartup);
        }
    }

    public sealed class ShikiToastHost : VisualElement
    {
        private readonly VisualElement m_KeyboardScope;
        private VisualElement m_KeyboardTarget;

        public ShikiToastHost(VisualElement keyboardScope = null)
        {
            m_KeyboardScope = keyboardScope;
            AddToClassList("shiki-toast-host");
            pickingMode = PickingMode.Ignore;
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }

        public void Show(ShikiToast toast)
        {
            if (toast == null)
                throw new ArgumentNullException(nameof(toast));
            if (toast.parent != null || toast.IsDismissing)
                throw new InvalidOperationException("Show a new toast for each notification.");
            Add(toast);
        }

        public bool DismissLatest()
        {
            for (var i = childCount - 1; i >= 0; i--)
            {
                if (!(this[i] is ShikiToast toast) || toast.IsDismissing)
                    continue;
                toast.Dismiss();
                return true;
            }
            return false;
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            m_KeyboardTarget = evt.destinationPanel.visualTree;
            m_KeyboardTarget.RegisterCallback<KeyDownEvent>(OnKeyDown);
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            m_KeyboardTarget?.UnregisterCallback<KeyDownEvent>(OnKeyDown);
            m_KeyboardTarget = null;
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Escape)
                return;
            if (m_KeyboardScope != null && focusController?.focusedElement is VisualElement focused &&
                focused != m_KeyboardTarget && focused != m_KeyboardScope && !m_KeyboardScope.Contains(focused))
                return;
            if (!DismissLatest())
                return;

            evt.StopImmediatePropagation();
            evt.PreventDefault();
        }
    }

    public sealed class ShikiDialog : VisualElement
    {
        private readonly VisualElement m_Surface;
        private VisualElement m_PanelRoot;
        private VisualElement m_Opener;
        private IVisualElementScheduledItem m_FocusRequest;

        public ShikiDialog(string title, string cancelText = "Cancel")
        {
            AddToClassList("shiki-dialog");
            m_Surface = new VisualElement { focusable = true, tabIndex = -1 };
            m_Surface.AddToClassList("shiki-dialog__surface");
            Add(m_Surface);
            var heading = new Label(title);
            heading.AddToClassList("shiki-dialog__title");
            m_Surface.Add(heading);
            var scroll = new ShikiScrollArea();
            scroll.AddToClassList("shiki-dialog__scroll");
            m_Surface.Add(scroll);
            Body = scroll.contentContainer;
            Footer = new VisualElement();
            Footer.AddToClassList("shiki-dialog__footer");
            m_Surface.Add(Footer);
            CancelButton = new ShikiButton(cancelText, onClick: Close);
            Footer.Add(CancelButton);
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }

        public VisualElement Body { get; }
        public VisualElement Footer { get; }
        public ShikiButton CancelButton { get; }
        public bool IsOpen => parent != null;

        /// <summary>Opens the modal over the supplied host. Use the window content root for a window-wide scrim.</summary>
        public void Show(VisualElement host, VisualElement opener = null)
        {
            if (host == null)
                throw new ArgumentNullException(nameof(host));
            if (IsOpen)
                return;

            m_Opener = opener ?? host.focusController?.focusedElement as VisualElement;
            host.hierarchy.Add(this);
        }

        public void Close()
        {
            if (!IsOpen)
                return;
            var opener = m_Opener;
            var previousPanel = panel;
            RemoveFromHierarchy();
            m_Opener = null;
            if (previousPanel != null && opener?.panel == previousPanel)
                opener.Focus();
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            m_PanelRoot = evt.destinationPanel.visualTree;
            m_PanelRoot.RegisterCallback<KeyDownEvent>(OnOutsideKeyDown, TrickleDown.TrickleDown);
            m_PanelRoot.RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
            m_PanelRoot.RegisterCallback<NavigationSubmitEvent>(BlockOutside, TrickleDown.TrickleDown);
            m_PanelRoot.RegisterCallback<FocusInEvent>(OnFocusIn, TrickleDown.TrickleDown);
            m_PanelRoot.RegisterCallback<PointerDownEvent>(BlockOutside, TrickleDown.TrickleDown);
            m_PanelRoot.RegisterCallback<PointerUpEvent>(BlockOutside, TrickleDown.TrickleDown);
            m_PanelRoot.RegisterCallback<ClickEvent>(BlockOutside, TrickleDown.TrickleDown);
            m_PanelRoot.RegisterCallback<WheelEvent>(BlockOutside, TrickleDown.TrickleDown);
            RegisterCallback<PointerDownEvent>(StopAtScrim);
            RegisterCallback<PointerUpEvent>(StopAtScrim);
            RegisterCallback<ClickEvent>(StopAtScrim);
            RegisterCallback<WheelEvent>(StopAtScrim);
            RegisterCallback<KeyDownEvent>(OnDialogKeyDown);
            m_Surface.Focus();
            QueueFocus();
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            m_PanelRoot.UnregisterCallback<KeyDownEvent>(OnOutsideKeyDown, TrickleDown.TrickleDown);
            m_PanelRoot.UnregisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
            m_PanelRoot.UnregisterCallback<NavigationSubmitEvent>(BlockOutside, TrickleDown.TrickleDown);
            m_PanelRoot.UnregisterCallback<FocusInEvent>(OnFocusIn, TrickleDown.TrickleDown);
            m_PanelRoot.UnregisterCallback<PointerDownEvent>(BlockOutside, TrickleDown.TrickleDown);
            m_PanelRoot.UnregisterCallback<PointerUpEvent>(BlockOutside, TrickleDown.TrickleDown);
            m_PanelRoot.UnregisterCallback<ClickEvent>(BlockOutside, TrickleDown.TrickleDown);
            m_PanelRoot.UnregisterCallback<WheelEvent>(BlockOutside, TrickleDown.TrickleDown);
            m_PanelRoot = null;
            UnregisterCallback<PointerDownEvent>(StopAtScrim);
            UnregisterCallback<PointerUpEvent>(StopAtScrim);
            UnregisterCallback<ClickEvent>(StopAtScrim);
            UnregisterCallback<WheelEvent>(StopAtScrim);
            UnregisterCallback<KeyDownEvent>(OnDialogKeyDown);
            m_FocusRequest?.Pause();
            m_FocusRequest = null;
            m_Opener = null;
        }

        private void StopAtScrim(EventBase evt)
        {
            evt.StopPropagation();
            if (evt.target == this)
                evt.PreventDefault();
        }

        private void BlockOutside(EventBase evt)
        {
            if (!IsOutside(evt) || !IsTopmost())
                return;

            evt.StopImmediatePropagation();
            evt.PreventDefault();
        }

        private bool IsOutside(EventBase evt) =>
            evt.target is VisualElement target && target != this && !Contains(target);

        private void OnFocusIn(FocusInEvent evt)
        {
            if (IsOutside(evt) && IsTopmost())
                QueueFocus();
        }

        private bool IsTopmost()
        {
            ShikiDialog top = null;
            m_PanelRoot.Query<ShikiDialog>().ForEach(dialog => top = dialog);
            return top == this;
        }

        private void QueueFocus()
        {
            if (m_FocusRequest != null)
                return;
            m_FocusRequest = schedule.Execute(() =>
            {
                m_FocusRequest = null;
                if (!IsTopmost())
                    return;
                var focused = focusController?.focusedElement as VisualElement;
                if (focused == null || focused == m_Surface || !Contains(focused))
                    FocusNext(null, false);
            });
        }

        private void OnOutsideKeyDown(KeyDownEvent evt)
        {
            if (!IsOutside(evt) || !IsTopmost())
                return;

            evt.StopImmediatePropagation();
            evt.PreventDefault();
            if (evt.keyCode == KeyCode.Escape)
                Close();
            else
                QueueFocus();
        }

        private void OnDialogKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Escape || !IsTopmost())
                return;

            evt.StopImmediatePropagation();
            evt.PreventDefault();
            Close();
        }

        private void OnNavigationMove(NavigationMoveEvent evt)
        {
            var isTab = evt.direction == NavigationMoveEvent.Direction.Next ||
                        evt.direction == NavigationMoveEvent.Direction.Previous;
            if ((!isTab && !IsOutside(evt)) || !IsTopmost())
                return;

            evt.StopImmediatePropagation();
            evt.PreventDefault();
            if (isTab)
                FocusNext(evt.target as VisualElement, evt.direction == NavigationMoveEvent.Direction.Previous);
            else
                QueueFocus();
        }

        private void FocusNext(VisualElement current, bool backwards)
        {
            var stops = new List<VisualElement>();
            CollectTabStops(this, stops);
            if (stops.Count == 0)
            {
                m_Surface.Focus();
                return;
            }

            var index = current == null ? -1 : stops.FindIndex(stop => stop == current || stop.Contains(current));
            var next = backwards ? (index <= 0 ? stops.Count - 1 : index - 1) : (index + 1) % stops.Count;
            stops[next].Focus();
        }

        private static void CollectTabStops(VisualElement element, List<VisualElement> stops)
        {
            if (!element.enabledInHierarchy || !element.visible || element.resolvedStyle.display == DisplayStyle.None)
                return;
            if (element.canGrabFocus && element.tabIndex >= 0)
            {
                // Positive tab indices precede zero. Equal indices retain hierarchy order.
                var index = element.tabIndex == 0
                    ? -1
                    : stops.FindIndex(stop => stop.tabIndex == 0 || stop.tabIndex > element.tabIndex);
                if (index < 0)
                    stops.Add(element);
                else
                    stops.Insert(index, element);
                if (element.delegatesFocus)
                    return;
            }

            foreach (var child in element.hierarchy.Children())
                CollectTabStops(child, stops);
        }
    }
}
