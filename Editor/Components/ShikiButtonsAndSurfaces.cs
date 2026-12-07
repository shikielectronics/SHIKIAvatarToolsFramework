using System;
using UnityEngine.UIElements;
using SHIKI.UI.Icons;

namespace SHIKI.UI
{
    public enum ShikiButtonVariant
    {
        Primary,
        Secondary,
        Ghost,
        Destructive
    }

    public enum ShikiButtonSize
    {
        Sm,
        Md,
        Lg
    }

    /// <summary>A themed button with an optional leading icon and a Reduce Motion-aware loading spinner.</summary>
    public sealed class ShikiButton : Button, INotifyValueChanged<string>
    {
        private readonly Label m_Label;
        private readonly SvgIcon m_Spinner;
        private readonly ShikiTweenLoop m_SpinnerLoop;
        private ShikiButtonVariant m_Variant;
        private ShikiButtonSize m_Size;
        private bool m_Loading;
        private bool m_WasEnabledBeforeLoading;
        private bool m_WasFocusableBeforeLoading;
        private int m_WasTabIndexBeforeLoading;

        public ShikiButton(string text, ShikiButtonVariant variant = ShikiButtonVariant.Secondary,
            ShikiButtonSize size = ShikiButtonSize.Md, SvgIcon leadingIcon = null, Action onClick = null)
            : base(onClick)
        {
            AddToClassList("shiki-button");
            SetVariant(variant);
            SetSize(size);

            if (leadingIcon != null)
            {
                AddToClassList("shiki-button--with-icon");
                leadingIcon.AddToClassList("shiki-button__icon");
                Insert(0, leadingIcon);
            }

            m_Spinner = new SvgIcon("loader");
            m_Spinner.AddToClassList("shiki-button__spinner");
            m_Spinner.style.display = DisplayStyle.None;
            Insert(0, m_Spinner);
            m_SpinnerLoop = new ShikiTweenLoop(m_Spinner, "shiki-button-spinner", 0f, 360f, 850,
                value => ShikiComponentUtility.SetRotation(m_Spinner, value),
                () => ShikiComponentUtility.IsVisible(m_Spinner));

            // The native Button keeps its click and keyboard behavior. Only the child Label lays out text.
            m_Label = new Label { pickingMode = PickingMode.Ignore };
            m_Label.AddToClassList("shiki-button__label");
            Add(m_Label);
            ((INotifyValueChanged<string>)this).SetValueWithoutNotify(text);

            var focusRing = new VisualElement { pickingMode = PickingMode.Ignore };
            focusRing.AddToClassList("shiki-button__focus-ring");
            Add(focusRing);
            focusable = true;
            tabIndex = 0;
        }

        public override string text
        {
            get => m_Label?.text ?? string.Empty;
            set
            {
                var previous = text;
                var next = value ?? string.Empty;
                if (m_Label == null || previous == next)
                    return;

                ((INotifyValueChanged<string>)this).SetValueWithoutNotify(next);
                if (panel != null)
                    ShikiComponentUtility.SendChange(this, previous, next);
            }
        }

        string INotifyValueChanged<string>.value
        {
            get => text;
            set => text = value;
        }

        void INotifyValueChanged<string>.SetValueWithoutNotify(string newValue)
        {
            ((INotifyValueChanged<string>)m_Label).SetValueWithoutNotify(newValue ?? string.Empty);
            m_Label.EnableInClassList("shiki-button__label--empty", m_Label.text.Length == 0);
        }

        public ShikiButtonVariant Variant
        {
            get => m_Variant;
            set => SetVariant(value);
        }

        public ShikiButtonSize Size
        {
            get => m_Size;
            set => SetSize(value);
        }

        public bool Loading
        {
            get => m_Loading;
            set
            {
                if (m_Loading == value)
                    return;

                m_Loading = value;
                EnableInClassList("shiki-button--loading", value);
                m_Spinner.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
                if (value)
                {
                    m_WasEnabledBeforeLoading = enabledSelf;
                    m_WasFocusableBeforeLoading = focusable;
                    m_WasTabIndexBeforeLoading = tabIndex;
                    SetEnabled(false);
                    focusable = false;
                    tabIndex = -1;
                    EnableInClassList("shiki-button--disabled", true);
                    m_SpinnerLoop.Start();
                }
                else
                {
                    m_SpinnerLoop.Stop();
                    SetEnabled(m_WasEnabledBeforeLoading);
                    focusable = m_WasFocusableBeforeLoading;
                    tabIndex = m_WasTabIndexBeforeLoading;
                    EnableInClassList("shiki-button--disabled", !m_WasEnabledBeforeLoading);
                }
            }
        }

        /// <summary>Draws a traveling Border Beam on this button. Use for the one main action of a screen.</summary>
        public bool Beam
        {
            get => HasBeam(this);
            set => ShikiBorderBeam.Toggle(this, value, ShikiBeamPreset.Primary);
        }

        private static bool HasBeam(VisualElement host)
        {
            foreach (var child in host.Children())
            {
                if (child is ShikiBorderBeam)
                    return true;
            }

            return false;
        }

        public bool Disabled
        {
            get => m_Loading ? !m_WasEnabledBeforeLoading : !enabledSelf;
            set
            {
                if (m_Loading)
                {
                    m_WasEnabledBeforeLoading = !value;
                    m_WasFocusableBeforeLoading = !value;
                    m_WasTabIndexBeforeLoading = value ? -1 : 0;
                    SetEnabled(false);
                    focusable = false;
                    tabIndex = -1;
                    EnableInClassList("shiki-button--disabled", value);
                    return;
                }

                SetEnabled(!value);
                focusable = !value;
                tabIndex = value ? -1 : 0;
                EnableInClassList("shiki-button--disabled", value);
            }
        }

        private void SetVariant(ShikiButtonVariant value)
        {
            RemoveFromClassList("shiki-button--primary");
            RemoveFromClassList("shiki-button--secondary");
            RemoveFromClassList("shiki-button--ghost");
            RemoveFromClassList("shiki-button--destructive");
            m_Variant = Enum.IsDefined(typeof(ShikiButtonVariant), value) ? value : ShikiButtonVariant.Secondary;
            AddToClassList("shiki-button--" + m_Variant.ToString().ToLowerInvariant());
        }

        private void SetSize(ShikiButtonSize value)
        {
            RemoveFromClassList("shiki-button--sm");
            RemoveFromClassList("shiki-button--md");
            RemoveFromClassList("shiki-button--lg");
            m_Size = Enum.IsDefined(typeof(ShikiButtonSize), value) ? value : ShikiButtonSize.Md;
            AddToClassList("shiki-button--" + m_Size.ToString().ToLowerInvariant());
        }
    }

    /// <summary>A compact ghost button whose constructor argument supplies its accessible name and tooltip.</summary>
    public sealed class ShikiIconButton : Button
    {
        public ShikiIconButton(string accessibleName, string iconName, Action onClick = null, bool small = false)
            : base(onClick)
        {
            if (string.IsNullOrWhiteSpace(accessibleName))
                throw new ArgumentException("An accessible name is required.", nameof(accessibleName));
            if (string.IsNullOrWhiteSpace(iconName))
                throw new ArgumentException("An icon name is required.", nameof(iconName));

            AddToClassList("shiki-icon-button");
            AddToClassList("shiki-icon-button--ghost");
            EnableInClassList("shiki-icon-button--sm", small);
            AccessibleName = accessibleName;
            text = string.Empty;
            var icon = new SvgIcon(iconName);
            icon.AddToClassList("shiki-icon-button__icon");
            Insert(0, icon);
            focusable = true;
            tabIndex = 0;
        }

        public string AccessibleName
        {
            get => name;
            set
            {
                if (string.IsNullOrWhiteSpace(value))
                    throw new ArgumentException("An accessible name is required.", nameof(value));
                name = value;
                tooltip = value;
            }
        }

        public bool Disabled
        {
            get => !enabledSelf;
            set
            {
                SetEnabled(!value);
                focusable = !value;
                tabIndex = value ? -1 : 0;
                EnableInClassList("shiki-icon-button--disabled", value);
            }
        }
    }

    public enum ShikiBadgeVariant
    {
        Neutral,
        Accent,
        Success,
        Warning,
        Danger
    }

    public sealed class ShikiBadge : VisualElement
    {
        private readonly Label m_Label;
        private readonly VisualElement m_IconSlot;
        private ShikiBadgeVariant m_Variant;

        public ShikiBadge(string text, ShikiBadgeVariant variant = ShikiBadgeVariant.Neutral, SvgIcon icon = null)
        {
            AddToClassList("shiki-badge");
            m_IconSlot = new VisualElement();
            m_IconSlot.AddToClassList("shiki-badge__icon-slot");
            Add(m_IconSlot);
            if (icon != null)
            {
                icon.AddToClassList("shiki-badge__icon");
                m_IconSlot.Add(icon);
            }
            else
            {
                m_IconSlot.style.display = DisplayStyle.None;
            }

            m_Label = new Label(text ?? string.Empty);
            m_Label.AddToClassList("shiki-badge__text");
            Add(m_Label);
            Variant = variant;
        }

        public string Text
        {
            get => m_Label.text;
            set => m_Label.text = value ?? string.Empty;
        }

        public ShikiBadgeVariant Variant
        {
            get => m_Variant;
            set
            {
                RemoveFromClassList("shiki-badge--neutral");
                RemoveFromClassList("shiki-badge--accent");
                RemoveFromClassList("shiki-badge--success");
                RemoveFromClassList("shiki-badge--warning");
                RemoveFromClassList("shiki-badge--danger");
                m_Variant = Enum.IsDefined(typeof(ShikiBadgeVariant), value) ? value : ShikiBadgeVariant.Neutral;
                AddToClassList("shiki-badge--" + m_Variant.ToString().ToLowerInvariant());
            }
        }
    }

    public enum ShikiSeparatorOrientation
    {
        Horizontal,
        Vertical
    }

    public sealed class ShikiSeparator : VisualElement
    {
        public ShikiSeparator(ShikiSeparatorOrientation orientation = ShikiSeparatorOrientation.Horizontal)
        {
            AddToClassList("shiki-separator");
            EnableInClassList("shiki-separator--vertical", orientation == ShikiSeparatorOrientation.Vertical);
            pickingMode = PickingMode.Ignore;
        }
    }

    public class ShikiCard : VisualElement
    {
        private readonly Label m_Title;
        private readonly Label m_Description;
        protected readonly VisualElement HeaderElement;
        protected readonly VisualElement HeaderActionsElement;
        protected readonly VisualElement BodyElement;

        public ShikiCard(string title, string description = null)
        {
            AddToClassList("shiki-card");
            HeaderElement = new VisualElement();
            HeaderElement.AddToClassList("shiki-card__header");
            Add(HeaderElement);

            var titleGroup = new VisualElement();
            titleGroup.AddToClassList("shiki-card__title-group");
            HeaderElement.Add(titleGroup);

            m_Title = new Label(title ?? string.Empty);
            m_Title.AddToClassList("shiki-card__title");
            titleGroup.Add(m_Title);

            m_Description = new Label(description ?? string.Empty);
            m_Description.AddToClassList("shiki-card__description");
            m_Description.style.display = string.IsNullOrEmpty(description) ? DisplayStyle.None : DisplayStyle.Flex;
            titleGroup.Add(m_Description);

            HeaderActionsElement = new VisualElement();
            HeaderActionsElement.AddToClassList("shiki-card__actions");
            HeaderElement.Add(HeaderActionsElement);

            BodyElement = new VisualElement();
            BodyElement.AddToClassList("shiki-card__body");
            Add(BodyElement);
        }

        public string Title
        {
            get => m_Title.text;
            set => m_Title.text = value ?? string.Empty;
        }

        public string Description
        {
            get => m_Description.text;
            set
            {
                m_Description.text = value ?? string.Empty;
                m_Description.style.display = string.IsNullOrEmpty(value) ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        /// <summary>Adds hover feedback (border, lift) for a card that acts like a button.</summary>
        public bool Interactive
        {
            get => ClassListContains("shiki-card--interactive");
            set => EnableInClassList("shiki-card--interactive", value);
        }

        /// <summary>Draws a traveling Border Beam around this card (current step, empty-state guide).</summary>
        public bool Beam
        {
            get
            {
                foreach (var child in Children())
                {
                    if (child is ShikiBorderBeam)
                        return true;
                }

                return false;
            }
            set => ShikiBorderBeam.Toggle(this, value, ShikiBeamPreset.Card);
        }

        public VisualElement Header => HeaderElement;
        public VisualElement HeaderActions => HeaderActionsElement;
        public VisualElement Body => BodyElement;
    }

    public sealed class ShikiAccordion : ShikiCard
    {
        private readonly SvgIcon m_Chevron;
        private bool m_Expanded;

        public ShikiAccordion(string title, string description = null, bool expanded = true)
            : base(title, description)
        {
            AddToClassList("shiki-accordion");
            HeaderElement.AddToClassList("shiki-accordion__header");
            m_Chevron = new SvgIcon("chevron-down");
            m_Chevron.AddToClassList("shiki-accordion__chevron");
            HeaderElement.Insert(0, m_Chevron);
            HeaderElement.focusable = true;
            HeaderElement.tabIndex = 0;
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
            SetExpandedWithoutNotify(expanded);
        }

        public event Action<bool> Changed;

        public bool Disabled
        {
            get => !enabledSelf;
            set
            {
                SetEnabled(!value);
                HeaderElement.focusable = !value;
                HeaderElement.tabIndex = value ? -1 : 0;
                EnableInClassList("shiki-accordion--disabled", value);
            }
        }

        public bool Expanded
        {
            get => m_Expanded;
            set => SetExpanded(value);
        }

        public void SetExpanded(bool expanded)
        {
            if (m_Expanded == expanded)
                return;

            SetExpandedWithoutNotify(expanded);
            Changed?.Invoke(m_Expanded);
        }

        public void SetExpandedWithoutNotify(bool expanded)
        {
            m_Expanded = expanded;
            BodyElement.style.display = expanded ? DisplayStyle.Flex : DisplayStyle.None;
            EnableInClassList("shiki-accordion--collapsed", !expanded);
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            HeaderElement.RegisterCallback<MouseUpEvent>(OnHeaderMouseUp);
            HeaderElement.RegisterCallback<KeyDownEvent>(OnHeaderKeyDown);
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            HeaderElement.UnregisterCallback<MouseUpEvent>(OnHeaderMouseUp);
            HeaderElement.UnregisterCallback<KeyDownEvent>(OnHeaderKeyDown);
        }

        private void OnHeaderMouseUp(MouseUpEvent evt)
        {
            if (evt.button != 0 || !enabledInHierarchy || IsWithinActions(evt.target as VisualElement))
                return;

            SetExpanded(!m_Expanded);
            evt.StopPropagation();
        }

        private void OnHeaderKeyDown(KeyDownEvent evt)
        {
            if (!enabledInHierarchy || !ShikiComponentUtility.IsActivationKey(evt) ||
                IsWithinActions(evt.target as VisualElement))
                return;

            SetExpanded(!m_Expanded);
            evt.StopPropagation();
        }

        private bool IsWithinActions(VisualElement target)
        {
            while (target != null && target != HeaderElement)
            {
                if (target == HeaderActionsElement)
                    return true;
                target = target.parent;
            }

            return false;
        }
    }

    public enum ShikiAlertVariant
    {
        Info,
        Warning,
        Danger,
        Success
    }

    public sealed class ShikiAlert : VisualElement
    {
        private SvgIcon m_Icon;
        private readonly Label m_Title;
        private readonly Label m_Message;
        private readonly VisualElement m_ActionSlot;
        private ShikiAlertVariant m_Variant;

        public ShikiAlert(ShikiAlertVariant variant, string title, string message, VisualElement action = null)
        {
            AddToClassList("shiki-alert");
            var copy = new VisualElement();
            copy.AddToClassList("shiki-alert__copy");
            Add(copy);
            m_Title = new Label(title ?? string.Empty);
            m_Title.AddToClassList("shiki-alert__title");
            m_Title.style.display = string.IsNullOrEmpty(title) ? DisplayStyle.None : DisplayStyle.Flex;
            copy.Add(m_Title);
            m_Message = new Label(message ?? string.Empty);
            m_Message.AddToClassList("shiki-alert__message");
            copy.Add(m_Message);

            m_ActionSlot = new VisualElement();
            m_ActionSlot.AddToClassList("shiki-alert__action");
            Add(m_ActionSlot);
            Action = action;
            Variant = variant;
        }

        public string Title
        {
            get => m_Title.text;
            set
            {
                m_Title.text = value ?? string.Empty;
                m_Title.style.display = string.IsNullOrEmpty(value) ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        public string Message
        {
            get => m_Message.text;
            set => m_Message.text = value ?? string.Empty;
        }

        public VisualElement ActionSlot => m_ActionSlot;

        public VisualElement Action
        {
            get => m_ActionSlot.childCount > 0 ? m_ActionSlot[0] : null;
            set
            {
                m_ActionSlot.Clear();
                if (value != null)
                    m_ActionSlot.Add(value);
                m_ActionSlot.style.display = value == null ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        public ShikiAlertVariant Variant
        {
            get => m_Variant;
            set
            {
                RemoveFromClassList("shiki-alert--info");
                RemoveFromClassList("shiki-alert--warning");
                RemoveFromClassList("shiki-alert--danger");
                RemoveFromClassList("shiki-alert--success");
                m_Variant = Enum.IsDefined(typeof(ShikiAlertVariant), value) ? value : ShikiAlertVariant.Info;
                AddToClassList("shiki-alert--" + m_Variant.ToString().ToLowerInvariant());
                if (m_Icon == null || m_Icon.IconName != IconFor(m_Variant))
                {
                    if (m_Icon != null)
                        Remove(m_Icon);
                    m_Icon = new SvgIcon(IconFor(m_Variant));
                    m_Icon.AddToClassList("shiki-alert__icon");
                    Insert(0, m_Icon);
                }
            }
        }

        private static string IconFor(ShikiAlertVariant variant)
        {
            switch (variant)
            {
                case ShikiAlertVariant.Warning:
                case ShikiAlertVariant.Danger:
                    return "alert-triangle";
                case ShikiAlertVariant.Success:
                    return "check-circle";
                default:
                    return "info";
            }
        }
    }

    /// <summary>A responsive two-column label/control row with an optional field-local error.</summary>
    public sealed class ShikiFormRow : VisualElement
    {
        private readonly VisualElement m_LabelColumn;
        private readonly Label m_Label;
        private readonly Label m_Description;
        private readonly Label m_AdvancedTag;
        private readonly VisualElement m_ControlColumn;
        private readonly VisualElement m_ControlSlot;
        private readonly Label m_ErrorLabel;
        private bool m_LayoutCallbackRegistered;

        public ShikiFormRow(string label, string description = null, string advancedTagText = null,
            VisualElement control = null)
        {
            AddToClassList("shiki-form-row");
            m_LabelColumn = new VisualElement();
            m_LabelColumn.AddToClassList("shiki-form-row__label-column");
            Add(m_LabelColumn);

            var labelLine = new VisualElement();
            labelLine.AddToClassList("shiki-form-row__label-line");
            m_LabelColumn.Add(labelLine);
            m_Label = new Label(label ?? string.Empty) { displayTooltipWhenElided = true };
            m_Label.AddToClassList("shiki-form-row__label");
            labelLine.Add(m_Label);

            m_AdvancedTag = new Label(advancedTagText ?? string.Empty);
            m_AdvancedTag.AddToClassList("shiki-form-row__advanced-tag");
            m_AdvancedTag.style.display = string.IsNullOrEmpty(advancedTagText) ? DisplayStyle.None : DisplayStyle.Flex;
            labelLine.Add(m_AdvancedTag);

            m_Description = new Label(description ?? string.Empty);
            m_Description.AddToClassList("shiki-form-row__description");
            m_Description.style.display = string.IsNullOrEmpty(description) ? DisplayStyle.None : DisplayStyle.Flex;
            m_LabelColumn.Add(m_Description);

            m_ControlColumn = new VisualElement();
            m_ControlColumn.AddToClassList("shiki-form-row__control-column");
            Add(m_ControlColumn);
            m_ControlSlot = new VisualElement();
            m_ControlSlot.AddToClassList("shiki-form-row__control");
            m_ControlColumn.Add(m_ControlSlot);
            m_ErrorLabel = new Label();
            m_ErrorLabel.AddToClassList("shiki-form-row__error");
            m_ErrorLabel.style.display = DisplayStyle.None;
            m_ControlColumn.Add(m_ErrorLabel);
            Control = control;

            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }

        public string Label
        {
            get => m_Label.text;
            set => m_Label.text = value ?? string.Empty;
        }

        public string Description
        {
            get => m_Description.text;
            set
            {
                m_Description.text = value ?? string.Empty;
                m_Description.style.display = string.IsNullOrEmpty(value) ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        public string AdvancedTagText
        {
            get => m_AdvancedTag.text;
            set
            {
                m_AdvancedTag.text = value ?? string.Empty;
                m_AdvancedTag.style.display = string.IsNullOrEmpty(value) ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        public string ErrorMessage
        {
            get => m_ErrorLabel.text;
            set
            {
                m_ErrorLabel.text = value ?? string.Empty;
                m_ErrorLabel.style.display = string.IsNullOrEmpty(value) ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        public Label ErrorLabel => m_ErrorLabel;
        public VisualElement ControlSlot => m_ControlSlot;

        public VisualElement Control
        {
            get => m_ControlSlot.childCount > 0 ? m_ControlSlot[0] : null;
            set
            {
                m_ControlSlot.Clear();
                if (value != null)
                    m_ControlSlot.Add(value);
            }
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            if (!m_LayoutCallbackRegistered)
            {
                RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
                m_LayoutCallbackRegistered = true;
            }
            EnableRowDividers(parent);
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            if (!m_LayoutCallbackRegistered)
                return;

            UnregisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            m_LayoutCallbackRegistered = false;
        }

        // Unity 2022.3 USS has no adjacent-sibling combinator, so the divider that
        // CSS would express as `.shiki-form-row + .shiki-form-row` is toggled from C#.
        // 2022.3 also has no child-change events, so every row refreshes its whole
        // container on attach and the container re-checks itself on any layout change.
        public static void UpdateRowDividers(VisualElement container)
        {
            if (container == null)
                return;
            bool seenVisibleRow = false;
            foreach (var child in container.Children())
            {
                if (!child.ClassListContains("shiki-form-row") || !IsRowVisible(child))
                    continue;
                child.EnableInClassList("shiki-form-row--divided", seenVisibleRow);
                seenVisibleRow = true;
            }
        }

        public static void EnableRowDividers(VisualElement container)
        {
            if (container == null)
                return;
            UpdateRowDividers(container);
            if (container.ClassListContains("shiki-form-rows-tracked"))
                return;
            container.AddToClassList("shiki-form-rows-tracked");
            container.RegisterCallback<GeometryChangedEvent>(OnTrackedContainerGeometryChanged);
        }

        private static void OnTrackedContainerGeometryChanged(GeometryChangedEvent evt)
        {
            UpdateRowDividers(evt.target as VisualElement);
        }

        private static bool IsRowVisible(VisualElement row)
        {
            var display = row.style.display;
            if (display.keyword == StyleKeyword.Undefined && display.value == DisplayStyle.None)
                return false;
            return row.panel == null || row.resolvedStyle.display != DisplayStyle.None;
        }

        private void OnGeometryChanged(GeometryChangedEvent evt)
        {
            if (evt.oldRect.width != evt.newRect.width)
                EnableInClassList("shiki-form-row--stacked", evt.newRect.width < 420f);
            // A sibling appearing above this row only shows up here as a moved row.
            if (evt.oldRect.yMin != evt.newRect.yMin)
                UpdateRowDividers(parent);
        }
    }
}
