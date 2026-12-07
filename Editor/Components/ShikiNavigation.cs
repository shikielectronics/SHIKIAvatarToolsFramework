using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using SHIKI.UI.Icons;

namespace SHIKI.UI
{
    /// <summary>A string choice control with an in-panel popup for docked and floating editor windows.</summary>
    public sealed class ShikiSelect : ShikiValueElement<int>
    {
        private readonly Button m_Button;
        private readonly Label m_SelectedLabel;
        private readonly VisualElement m_Chevron;
        private readonly List<string> m_Choices = new List<string>();
        private readonly List<Button> m_OptionButtons = new List<Button>();
        private ShikiScrollArea m_Popup;
        private VisualElement m_OverlayHost;
        private int m_HighlightIndex;
        private bool m_Open;

        public ShikiSelect(IEnumerable<string> choices, int initialIndex = 0)
        {
            AddToClassList("shiki-select");
            focusable = true;
            tabIndex = 0;

            var selected = new VisualElement();
            selected.AddToClassList("shiki-select__selected");
            Add(selected);
            m_SelectedLabel = new Label();
            m_SelectedLabel.AddToClassList("shiki-select__value");
            selected.Add(m_SelectedLabel);
            m_Chevron = new SvgIcon("chevron-down");
            m_Chevron.AddToClassList("shiki-select__chevron");
            selected.Add(m_Chevron);

            m_Button = new Button();
            m_Button.AddToClassList("shiki-select__button");
            m_Button.focusable = false;
            m_Button.tabIndex = -1;
            Add(m_Button);

            SetChoices(choices, false);
            SetValueWithoutNotify(initialIndex);
            OnValueUpdated();
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }

        public IReadOnlyList<string> Choices => m_Choices;

        public bool Disabled
        {
            get => !enabledSelf;
            set
            {
                SetEnabled(!value);
                focusable = !value;
                tabIndex = value ? -1 : 0;
                m_Button.SetEnabled(!value);
                if (value)
                    ClosePopup();
                EnableInClassList("shiki-select--disabled", value);
            }
        }

        public void SetChoices(IEnumerable<string> choices)
        {
            SetChoices(choices, true);
        }

        public void ClosePopup()
        {
            if (!m_Open)
                return;

            m_Open = false;
            EnableInClassList("shiki-select--open", false);
            if (m_Popup != null)
            {
                m_Popup.UnregisterCallback<KeyDownEvent>(OnPopupKeyDown);
                m_Popup.UnregisterCallback<GeometryChangedEvent>(OnPopupGeometryChanged);
                m_OverlayHost.UnregisterCallback<PointerDownEvent>(OnOutsidePointerDown, TrickleDown.TrickleDown);
                m_OverlayHost.UnregisterCallback<GeometryChangedEvent>(OnPopupGeometryChanged);
                var popupHost = m_Popup.hierarchy.parent;
                if (popupHost != null && popupHost.hierarchy.IndexOf(m_Popup) >= 0)
                    m_Popup.RemoveFromHierarchy();
                m_Popup = null;
                m_OverlayHost = null;
            }
            m_OptionButtons.Clear();
        }

        protected override int NormalizeValue(int newValue)
        {
            if (m_Choices.Count == 0)
                return -1;

            return Mathf.Clamp(newValue, 0, m_Choices.Count - 1);
        }

        protected override void OnValueUpdated()
        {
            m_SelectedLabel.text = value >= 0 && value < m_Choices.Count ? m_Choices[value] : string.Empty;
            m_HighlightIndex = value;
            UpdateOptionHighlight();
        }

        private void SetChoices(IEnumerable<string> choices, bool notify)
        {
            m_Choices.Clear();
            if (choices != null)
            {
                foreach (var choice in choices)
                    m_Choices.Add(choice ?? string.Empty);
            }

            ClosePopup();
            if (notify)
                value = NormalizeValue(value);
            else
                SetValueWithoutNotify(NormalizeValue(value));
            OnValueUpdated();
        }

        private void TogglePopup()
        {
            if (!enabledInHierarchy)
                return;

            if (m_Open)
            {
                ClosePopup();
                Focus();
            }
            else
                OpenPopup();
        }

        private void OpenPopup()
        {
            if (panel == null || m_Choices.Count == 0)
                return;

            m_Popup = new ShikiScrollArea();
            m_Popup.AddToClassList("shiki-select__popup");
            m_Popup.focusable = true;
            m_Popup.tabIndex = 0;
            m_Popup.RegisterCallback<KeyDownEvent>(OnPopupKeyDown);
            m_Popup.RegisterCallback<GeometryChangedEvent>(OnPopupGeometryChanged);

            m_OptionButtons.Clear();
            for (var index = 0; index < m_Choices.Count; index++)
            {
                var choiceIndex = index;
                var option = new Button(() => Choose(choiceIndex))
                {
                    text = m_Choices[index],
                    focusable = true,
                    tabIndex = 0
                };
                option.AddToClassList("shiki-select__option");
                m_OptionButtons.Add(option);
                m_Popup.Add(option);
            }

            m_OverlayHost = ShikiComponentUtility.FindOverlayHost(this, m_Popup);
            m_OverlayHost.Add(m_Popup);
            m_OverlayHost.RegisterCallback<PointerDownEvent>(OnOutsidePointerDown, TrickleDown.TrickleDown);
            m_OverlayHost.RegisterCallback<GeometryChangedEvent>(OnPopupGeometryChanged);
            m_Popup.BringToFront();
            m_Open = true;
            EnableInClassList("shiki-select--open", true);
            m_HighlightIndex = value >= 0 ? value : 0;
            UpdateOptionHighlight();
            PositionPopup();
            m_Popup.Focus();
        }

        private void OnPopupGeometryChanged(GeometryChangedEvent evt)
        {
            PositionPopup();
            if (evt.target == m_Popup && evt.oldRect.size != evt.newRect.size && m_HighlightIndex >= 0)
                m_Popup.ScrollTo(m_OptionButtons[m_HighlightIndex]);
        }

        private void PositionPopup()
        {
            if (!m_Open || m_Popup == null || panel == null)
                return;

            var buttonBounds = m_OverlayHost.WorldToLocal(worldBound);
            var rootWidth = m_OverlayHost.layout.width;
            var rootHeight = m_OverlayHost.layout.height;
            var popupWidth = Mathf.Min(buttonBounds.width, rootWidth);
            var left = Mathf.Clamp(buttonBounds.x, 0f, Mathf.Max(0f, rootWidth - popupWidth));
            var popupHeight = m_Popup.layout.height;
            if (float.IsNaN(popupHeight))
                popupHeight = 0f;
            var top = buttonBounds.yMax;
            if (popupHeight > 0f && top + popupHeight > rootHeight)
                top = buttonBounds.yMin - popupHeight;
            m_Popup.style.left = left;
            m_Popup.style.top = Mathf.Clamp(top, 0f, Mathf.Max(0f, rootHeight - popupHeight));
            m_Popup.style.width = popupWidth;
        }

        private void Choose(int index)
        {
            if (!enabledInHierarchy || index < 0 || index >= m_Choices.Count)
                return;

            value = index;
            ClosePopup();
            Focus();
        }

        private void OnClosedKeyDown(KeyDownEvent evt)
        {
            if (!enabledInHierarchy || m_Open)
                return;

            if (ShikiComponentUtility.IsActivationKey(evt) || evt.keyCode == KeyCode.DownArrow)
            {
                OpenPopup();
                evt.StopPropagation();
            }
        }

        private void OnPopupKeyDown(KeyDownEvent evt)
        {
            if (!m_Open || !enabledInHierarchy)
                return;

            if (evt.keyCode == KeyCode.DownArrow)
            {
                MoveHighlight(1);
                evt.StopPropagation();
            }
            else if (evt.keyCode == KeyCode.UpArrow)
            {
                MoveHighlight(-1);
                evt.StopPropagation();
            }
            else if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                Choose(m_HighlightIndex);
                evt.StopPropagation();
            }
            else if (evt.keyCode == KeyCode.Escape)
            {
                ClosePopup();
                Focus();
                evt.StopPropagation();
            }
            else if (!char.IsControl(evt.character) && !char.IsWhiteSpace(evt.character))
            {
                JumpTo(evt.character);
                evt.StopPropagation();
            }
        }

        private void MoveHighlight(int direction)
        {
            if (m_Choices.Count == 0)
                return;

            m_HighlightIndex = (m_HighlightIndex + direction + m_Choices.Count) % m_Choices.Count;
            UpdateOptionHighlight();
            m_Popup.ScrollTo(m_OptionButtons[m_HighlightIndex]);
        }

        private void JumpTo(char character)
        {
            if (m_Choices.Count == 0)
                return;

            var needle = char.ToString(character);
            for (var offset = 1; offset <= m_Choices.Count; offset++)
            {
                var index = (m_HighlightIndex + offset) % m_Choices.Count;
                if (!m_Choices[index].StartsWith(needle, StringComparison.CurrentCultureIgnoreCase))
                    continue;

                m_HighlightIndex = index;
                UpdateOptionHighlight();
                m_Popup.ScrollTo(m_OptionButtons[m_HighlightIndex]);
                return;
            }
        }

        private void UpdateOptionHighlight()
        {
            for (var index = 0; index < m_OptionButtons.Count; index++)
                m_OptionButtons[index].EnableInClassList("shiki-select__option--highlighted", index == m_HighlightIndex);
        }

        private void OnOutsidePointerDown(PointerDownEvent evt)
        {
            if (evt.target is VisualElement target &&
                target != this && !Contains(target) && target != m_Popup && !m_Popup.Contains(target))
                ClosePopup();
        }

        private void OnTooltip(TooltipEvent evt)
        {
            if (!m_SelectedLabel.isElided)
                return;

            evt.tooltip = m_SelectedLabel.text;
            evt.rect = worldBound;
            evt.StopImmediatePropagation();
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            m_Button.clicked += TogglePopup;
            RegisterCallback<KeyDownEvent>(OnClosedKeyDown);
            RegisterCallback<TooltipEvent>(OnTooltip);
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            m_Button.clicked -= TogglePopup;
            UnregisterCallback<KeyDownEvent>(OnClosedKeyDown);
            UnregisterCallback<TooltipEvent>(OnTooltip);
            ClosePopup();
        }
    }

    /// <summary>A roving single-selection strip with Left/Right keyboard navigation.</summary>
    public sealed class ShikiSegmented : ShikiValueElement<int>
    {
        private readonly List<string> m_Choices = new List<string>();
        private readonly List<Button> m_Buttons = new List<Button>();

        public ShikiSegmented(IEnumerable<string> choices, int initialIndex = 0)
        {
            AddToClassList("shiki-segmented");
            focusable = true;
            tabIndex = 0;
            if (choices != null)
            {
                foreach (var choice in choices)
                    m_Choices.Add(choice ?? string.Empty);
            }

            for (var index = 0; index < m_Choices.Count; index++)
            {
                var choiceIndex = index;
                var option = new Button(() => Select(choiceIndex))
                {
                    text = m_Choices[index],
                    focusable = false,
                    tabIndex = -1
                };
                option.AddToClassList("shiki-segmented__option");
                m_Buttons.Add(option);
                Add(option);
            }

            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
            SetValueWithoutNotify(initialIndex);
            OnValueUpdated();
        }

        public IReadOnlyList<string> Choices => m_Choices;

        public bool Disabled
        {
            get => !enabledSelf;
            set
            {
                SetEnabled(!value);
                focusable = !value;
                tabIndex = value ? -1 : 0;
                EnableInClassList("shiki-segmented--disabled", value);
            }
        }

        protected override int NormalizeValue(int newValue)
        {
            return m_Choices.Count == 0 ? -1 : Mathf.Clamp(newValue, 0, m_Choices.Count - 1);
        }

        protected override void OnValueUpdated()
        {
            for (var index = 0; index < m_Buttons.Count; index++)
                m_Buttons[index].EnableInClassList("shiki-segmented__option--checked", index == value);
        }

        private void OnAttached(AttachToPanelEvent evt) => RegisterCallback<KeyDownEvent>(OnKeyDown);

        private void OnDetached(DetachFromPanelEvent evt) => UnregisterCallback<KeyDownEvent>(OnKeyDown);

        private void Select(int index)
        {
            if (!enabledInHierarchy)
                return;

            value = index;
            Focus();
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (!enabledInHierarchy || m_Choices.Count == 0)
                return;

            if (evt.keyCode == KeyCode.LeftArrow)
            {
                value = (value - 1 + m_Choices.Count) % m_Choices.Count;
                evt.StopPropagation();
            }
            else if (evt.keyCode == KeyCode.RightArrow)
            {
                value = (value + 1) % m_Choices.Count;
                evt.StopPropagation();
            }
        }
    }
}
