using System;
using System.Collections.Generic;
using SHIKI.UI.Icons;
using UnityEngine;
using UnityEngine.UIElements;

namespace SHIKI.UI
{
    public enum ShikiStatus
    {
        Ok,
        Warning,
        Error,
        Working
    }

    public sealed class ShikiSidebar : VisualElement
    {
        private readonly List<Button> m_Items = new List<Button>();
        private readonly HashSet<VisualElement> m_Groups = new HashSet<VisualElement>();
        private readonly HashSet<string> m_ItemIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly ShikiScrollArea m_Navigation;
        private readonly ShikiIconButton m_Toggle;
        private Button m_Selected;
        private bool m_AutomaticCollapse;
        private bool m_UserCollapse;

        public ShikiSidebar(string toggleTooltip = "Toggle sidebar") : this(toggleTooltip, null) { }

        public ShikiSidebar(string toggleTooltip, string collapseLabel)
        {
            AddToClassList("shiki-sidebar");
            m_Toggle = new ShikiIconButton(toggleTooltip, "panel-left", () => Collapsed = !Collapsed);
            m_Toggle.AddToClassList("shiki-sidebar__toggle");
            m_Toggle.AddToClassList("shiki-sidebar__item");
            if (!string.IsNullOrEmpty(collapseLabel))
                AddItemLabel(m_Toggle, collapseLabel);
            Add(m_Toggle);
            m_Navigation = new ShikiScrollArea();
            m_Navigation.AddToClassList("shiki-sidebar__navigation");
            Add(m_Navigation);
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }

        public event Action<string> SelectionChanged;
        public event Action<string> ItemActivated;
        public string SelectedId => m_Selected?.name;
        public bool UserCollapsed => m_UserCollapse;

        public bool Collapsed
        {
            get => m_AutomaticCollapse || m_UserCollapse;
            set
            {
                m_UserCollapse = value;
                UpdateCollapse();
            }
        }

        internal void SetAutomaticCollapse(bool collapsed)
        {
            if (m_AutomaticCollapse == collapsed)
                return;

            m_AutomaticCollapse = collapsed;
            UpdateCollapse();
            if (collapsed && Equals(focusController?.focusedElement, m_Toggle))
                m_Selected?.Focus();
        }

        private void UpdateCollapse()
        {
            EnableInClassList("shiki-sidebar--collapsed", Collapsed);
            EnableInClassList("shiki-sidebar--auto-collapsed", m_AutomaticCollapse);
        }

        public VisualElement AddGroup(string heading)
        {
            var group = new VisualElement();
            group.AddToClassList("shiki-sidebar__group");
            m_Navigation.Add(group);
            m_Groups.Add(group);
            var label = new Label(heading);
            label.AddToClassList("shiki-sidebar__heading");
            group.Add(label);
            return group;
        }

        public Button AddItem(VisualElement group, string id, string label, string iconName,
            ShikiStatus? status = null, int? count = null)
        {
            // ScrollView routes Add through its content container while retaining the logical parent.
            if (group == null || !m_Groups.Contains(group) || group.hierarchy.parent != m_Navigation.contentContainer)
                throw new ArgumentException("Use a group created by this sidebar.", nameof(group));
            if (string.IsNullOrEmpty(id) || m_ItemIds.Contains(id))
                throw new ArgumentException("A sidebar item needs a unique ID.", nameof(id));

            var item = new Button { name = id, tabIndex = -1 };
            item.AddToClassList("shiki-sidebar__item");
            item.WithTooltip(label);
            item.Add(new SvgIcon(iconName));
            AddItemLabel(item, label);
            var selectionBar = new VisualElement { pickingMode = PickingMode.Ignore };
            selectionBar.AddToClassList("shiki-sidebar__selection-bar");
            item.Add(selectionBar);
            SetIndicator(item, status, count);

            item.clicked += () => Activate(item);
            m_ItemIds.Add(id);
            m_Items.Add(item);
            group.Add(item);
            if (m_Selected == null)
                Select(item);
            return item;
        }

        public void SetItemIndicator(string id, ShikiStatus? status, int? count = null)
        {
            var item = m_Items.Find(candidate => candidate.name == id);
            if (item != null) SetIndicator(item, status, count);
        }

        private static void SetIndicator(Button item, ShikiStatus? status, int? count)
        {
            item.Q<VisualElement>(className: "shiki-sidebar__indicator")?.RemoveFromHierarchy();
            if (count.HasValue)
            {
                var badge = new ShikiBadge(count.Value.ToString(),
                    status == ShikiStatus.Error ? ShikiBadgeVariant.Danger :
                    status == ShikiStatus.Warning ? ShikiBadgeVariant.Warning : ShikiBadgeVariant.Neutral)
                    { pickingMode = PickingMode.Ignore };
                badge.AddToClassList("shiki-sidebar__indicator");
                item.Add(badge);
            }
            else if (status.HasValue)
            {
                var dot = ShikiStatusBar.CreateDot();
                ShikiStatusBar.StyleStatus(dot, status.Value);
                dot.AddToClassList("shiki-sidebar__indicator");
                item.Add(dot);
            }

        }

        private static void AddItemLabel(Button item, string label)
        {
            var title = new Label(label) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("shiki-sidebar__label");
            item.Add(title);
        }

        public bool Select(string id)
        {
            var item = m_Items.Find(candidate => candidate.name == id);
            if (item == null || !item.enabledInHierarchy)
                return false;

            Select(item);
            return true;
        }

        private void Select(Button item)
        {
            if (item == m_Selected)
                return;

            if (m_Selected != null)
                SetSelected(m_Selected, false);
            m_Selected = item;
            SetSelected(item, true);
            SelectionChanged?.Invoke(item.name);
        }

        private static void SetSelected(Button item, bool selected)
        {
            item.tabIndex = selected ? 0 : -1;
            item.EnableInClassList("shiki-sidebar__item--selected", selected);
        }

        private void Activate(Button item)
        {
            Select(item);
            ItemActivated?.Invoke(item.name);
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            UnregisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            UnregisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (!(evt.target is Button item) || !item.enabledInHierarchy)
                return;
            var index = m_Items.IndexOf(item);
            if (index < 0)
                return;

            // Enter is handled by Button through UI Toolkit's NavigationSubmitEvent.
            switch (evt.keyCode)
            {
                case KeyCode.Home:
                    MoveSelection(evt, 0, 1);
                    break;
                case KeyCode.End:
                    MoveSelection(evt, m_Items.Count - 1, -1);
                    break;
                case KeyCode.UpArrow:
                    MoveSelection(evt, index - 1, -1);
                    break;
                case KeyCode.DownArrow:
                    MoveSelection(evt, index + 1, 1);
                    break;
            }
        }

        private void OnNavigationMove(NavigationMoveEvent evt)
        {
            if (!(evt.target is Button item))
                return;
            var index = m_Items.IndexOf(item);
            if (index < 0)
                return;
            if (evt.direction == NavigationMoveEvent.Direction.Up)
                MoveSelection(evt, index - 1, -1);
            else if (evt.direction == NavigationMoveEvent.Direction.Down)
                MoveSelection(evt, index + 1, 1);
        }

        private void MoveSelection(EventBase evt, int start, int direction)
        {
            evt.StopImmediatePropagation();
            evt.PreventDefault();
            for (var i = start; i >= 0 && i < m_Items.Count; i += direction)
            {
                var item = m_Items[i];
                if (!item.enabledInHierarchy)
                    continue;
                Select(item);
                item.Focus();
                m_Navigation.ScrollTo(item);
                break;
            }
        }
    }

    public sealed class ShikiAppShell : VisualElement
    {
        public const float SidebarBreakpoint = 720f;

        public ShikiAppShell(string productName, string version, ShikiSidebar sidebar = null)
        {
            AddToClassList("shiki-app-shell");
            var header = new VisualElement();
            header.AddToClassList("shiki-app-shell__header");
            Add(header);
            var brand = new VisualElement();
            brand.AddToClassList("shiki-app-shell__brand");
            header.Add(brand);
            var logo = new ShikiLogo(15f);
            logo.AddToClassList("shiki-app-shell__logo");
            brand.Add(logo);
            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.AddToClassList("shiki-app-shell__divider");
            brand.Add(divider);
            var product = new Label(productName);
            product.AddToClassList("shiki-app-shell__product");
            brand.Add(product);
            brand.Add(new ShikiBadge(version));
            HeaderCenter = new VisualElement();
            HeaderCenter.AddToClassList("shiki-app-shell__header-center");
            header.Add(HeaderCenter);
            HeaderRight = new VisualElement();
            HeaderRight.AddToClassList("shiki-app-shell__header-right");
            header.Add(HeaderRight);

            var body = new VisualElement();
            body.AddToClassList("shiki-app-shell__body");
            Add(body);
            SidebarSlot = new VisualElement();
            SidebarSlot.AddToClassList("shiki-app-shell__sidebar");
            body.Add(SidebarSlot);
            Sidebar = sidebar ?? new ShikiSidebar();
            SidebarSlot.Add(Sidebar);
            var main = new VisualElement();
            main.AddToClassList("shiki-app-shell__main");
            body.Add(main);
            MainContent = new ShikiScrollArea();
            MainContent.AddToClassList("shiki-app-shell__content");
            MainContent.contentContainer.AddToClassList("shiki-app-shell__content-inner");
            main.Add(MainContent);
            Toasts = new ShikiToastHost(this);
            body.Add(Toasts);
            StatusBarSlot = new VisualElement();
            StatusBarSlot.AddToClassList("shiki-app-shell__status");
            main.Add(StatusBarSlot);

            RegisterCallback<AttachToPanelEvent>(_ => RegisterCallback<GeometryChangedEvent>(OnGeometryChanged));
            RegisterCallback<DetachFromPanelEvent>(_ => UnregisterCallback<GeometryChangedEvent>(OnGeometryChanged));
        }

        public VisualElement HeaderCenter { get; }
        public VisualElement HeaderRight { get; }
        public VisualElement SidebarSlot { get; }
        public ShikiSidebar Sidebar { get; }
        public ShikiScrollArea MainContent { get; }
        public VisualElement StatusBarSlot { get; }
        public ShikiToastHost Toasts { get; }
        internal float ResponsiveSidebarBreakpoint { get; set; } = SidebarBreakpoint;

        public void ApplyResponsiveWidth(float width)
        {
            if (float.IsNaN(width) || width <= 0f)
                return;
            Sidebar.SetAutomaticCollapse(width < ResponsiveSidebarBreakpoint);
        }

        private void OnGeometryChanged(GeometryChangedEvent evt) => ApplyResponsiveWidth(evt.newRect.width);
    }

    public sealed class ShikiStatusBar : VisualElement
    {
        private readonly VisualElement m_Dot;
        private readonly VisualElement m_Summary;
        private readonly Label m_StatusText;
        private readonly Label m_Stage;
        private readonly VisualElement m_ProgressArea;
        private readonly ShikiProgress m_Progress;
        private readonly ShikiButton m_Cancel;
        private Action m_OnCancel;

        public ShikiStatusBar(string cancelText = "Cancel")
        {
            AddToClassList("shiki-status-bar");
            m_Summary = new VisualElement();
            m_Summary.AddToClassList("shiki-status-bar__summary");
            Add(m_Summary);
            m_Dot = CreateDot();
            m_Summary.Add(m_Dot);
            m_StatusText = new Label();
            m_StatusText.AddToClassList("shiki-status-bar__text");
            m_Summary.Add(m_StatusText);

            m_ProgressArea = new VisualElement();
            m_ProgressArea.AddToClassList("shiki-status-bar__progress");
            Add(m_ProgressArea);
            m_Progress = new ShikiProgress();
            m_ProgressArea.Add(m_Progress);
            m_Stage = new Label();
            m_Stage.AddToClassList("shiki-status-bar__stage");
            m_ProgressArea.Add(m_Stage);
            m_Cancel = new ShikiButton(cancelText, size: ShikiButtonSize.Sm, onClick: () => m_OnCancel?.Invoke());
            m_Cancel.style.display = DisplayStyle.None;
            m_ProgressArea.Add(m_Cancel);
            Issues = new VisualElement();
            Issues.AddToClassList("shiki-status-bar__issues");
            Add(Issues);
            Actions = new VisualElement();
            Actions.AddToClassList("shiki-status-bar__actions");
            Add(Actions);
            SetStatus(ShikiStatus.Ok, string.Empty);
        }

        public VisualElement Issues { get; }
        public VisualElement Actions { get; }

        public void SetStatus(ShikiStatus status, string text)
        {
            m_StatusText.text = text;
            StyleStatus(m_Dot, status);
            var working = status == ShikiStatus.Working;
            m_Summary.style.display = working ? DisplayStyle.None : DisplayStyle.Flex;
            m_ProgressArea.style.display = working ? DisplayStyle.Flex : DisplayStyle.None;
            m_Progress.Running = working;
        }

        public void SetProgress(float? fraction, string stage, Action cancel = null)
        {
            m_Progress.Indeterminate = !fraction.HasValue;
            m_Progress.value = fraction.GetValueOrDefault();
            m_Stage.text = stage;
            m_OnCancel = cancel;
            m_Cancel.style.display = cancel == null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public Button AddIssueBadge(string text, ShikiStatus status, Action onClick)
        {
            var badge = new Button(onClick) { text = text };
            badge.AddToClassList("shiki-status-bar__issue");
            StyleStatus(badge, status);
            Issues.Add(badge);
            return badge;
        }

        internal static VisualElement CreateDot()
        {
            var dot = new VisualElement { pickingMode = PickingMode.Ignore };
            dot.AddToClassList("shiki-status-dot");
            return dot;
        }

        internal static void StyleStatus(VisualElement element, ShikiStatus status)
        {
            element.EnableInClassList("shiki-status--ok", status == ShikiStatus.Ok);
            element.EnableInClassList("shiki-status--warning", status == ShikiStatus.Warning);
            element.EnableInClassList("shiki-status--error", status == ShikiStatus.Error);
            element.EnableInClassList("shiki-status--working", status == ShikiStatus.Working);
        }
    }
}
