using System;
using UnityEngine;
using UnityEngine.UIElements;
using SHIKI.UI.Icons;

namespace SHIKI.UI
{
    /// <summary>A compact, label-less switch implementing Unity's value-change contract.</summary>
    public sealed class ShikiSwitch : ShikiValueElement<bool>
    {
        private readonly VisualElement m_Track;
        private readonly VisualElement m_Thumb;
        private readonly Clickable m_Clickable;

        public ShikiSwitch()
        {
            AddToClassList("shiki-switch");
            focusable = true;
            tabIndex = 0;
            m_Track = new VisualElement();
            m_Track.AddToClassList("shiki-switch__track");
            Add(m_Track);
            m_Thumb = new VisualElement();
            m_Thumb.AddToClassList("shiki-switch__thumb");
            m_Track.Add(m_Thumb);
            m_Clickable = new Clickable(OnClick);
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }

        public bool Disabled
        {
            get => !enabledSelf;
            set
            {
                SetEnabled(!value);
                focusable = !value;
                tabIndex = value ? -1 : 0;
                EnableInClassList("shiki-switch--disabled", value);
            }
        }

        protected override void OnValueUpdated()
        {
            EnableInClassList("shiki-switch--checked", value);
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            this.AddManipulator(m_Clickable);
            RegisterCallback<KeyDownEvent>(OnKeyDown);
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            this.RemoveManipulator(m_Clickable);
            UnregisterCallback<KeyDownEvent>(OnKeyDown);
        }

        private void OnClick()
        {
            if (enabledInHierarchy)
                SetValue(!value);
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (!enabledInHierarchy || !ShikiComponentUtility.IsActivationKey(evt))
                return;

            SetValue(!value);
            evt.StopPropagation();
        }
    }

    /// <summary>A label-less checkbox implementing Unity's value-change contract.</summary>
    public sealed class ShikiCheckbox : ShikiValueElement<bool>
    {
        private readonly VisualElement m_Box;
        private readonly Clickable m_Clickable;

        public ShikiCheckbox()
        {
            AddToClassList("shiki-checkbox");
            focusable = true;
            tabIndex = 0;
            m_Box = new VisualElement();
            m_Box.AddToClassList("shiki-checkbox__box");
            var check = new SvgIcon("check");
            check.AddToClassList("shiki-checkbox__check");
            m_Box.Add(check);
            Add(m_Box);
            m_Clickable = new Clickable(OnClick);
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }

        public bool Disabled
        {
            get => !enabledSelf;
            set
            {
                SetEnabled(!value);
                focusable = !value;
                tabIndex = value ? -1 : 0;
                EnableInClassList("shiki-checkbox--disabled", value);
            }
        }

        protected override void OnValueUpdated()
        {
            EnableInClassList("shiki-checkbox--checked", value);
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            this.AddManipulator(m_Clickable);
            RegisterCallback<KeyDownEvent>(OnKeyDown);
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            this.RemoveManipulator(m_Clickable);
            UnregisterCallback<KeyDownEvent>(OnKeyDown);
        }

        private void OnClick()
        {
            if (enabledInHierarchy)
                SetValue(!value);
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (!enabledInHierarchy || !ShikiComponentUtility.IsActivationKey(evt))
                return;

            SetValue(!value);
            evt.StopPropagation();
        }
    }

    /// <summary>A range slider paired with an editable numeric field.</summary>
    public sealed class ShikiSlider : ShikiValueElement<float>
    {
        private readonly Slider m_Slider;
        private readonly VisualElement m_Fill;
        private readonly FloatField m_NumberField;
        private readonly float m_Minimum;
        private readonly float m_Maximum;
        private readonly float m_Step;

        public ShikiSlider(float minimum, float maximum, float step = 0f, float initialValue = 0f)
        {
            if (float.IsNaN(minimum) || float.IsInfinity(minimum))
                throw new ArgumentOutOfRangeException(nameof(minimum));
            if (float.IsNaN(maximum) || float.IsInfinity(maximum) || maximum <= minimum)
                throw new ArgumentOutOfRangeException(nameof(maximum), "Maximum must be greater than minimum.");
            if (float.IsNaN(step) || float.IsInfinity(step) || step < 0f)
                throw new ArgumentOutOfRangeException(nameof(step));

            m_Minimum = minimum;
            m_Maximum = maximum;
            m_Step = step;
            AddToClassList("shiki-slider");
            focusable = false;

            m_Slider = new Slider();
            m_Slider.AddToClassList("shiki-slider__range");
            m_Slider.lowValue = minimum;
            m_Slider.highValue = maximum;
            m_Slider.focusable = true;
            m_Slider.tabIndex = 0;
            Add(m_Slider);

            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("shiki-slider__track");
            m_Fill = new VisualElement { pickingMode = PickingMode.Ignore };
            m_Fill.AddToClassList("shiki-slider__fill");
            track.Add(m_Fill);
            // Keep Unity's thumb and input handling above the decorative track.
            m_Slider.Q(className: BaseSlider<float>.dragContainerUssClassName).Insert(0, track);

            m_NumberField = new FloatField();
            m_NumberField.AddToClassList("shiki-slider__number");
            m_NumberField.focusable = true;
            m_NumberField.tabIndex = 0;
            Add(m_NumberField);

            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
            SetValueWithoutNotify(initialValue);
            OnValueUpdated();
        }

        public float Minimum => m_Minimum;
        public float Maximum => m_Maximum;
        public float Step => m_Step;
        public Slider RangeControl => m_Slider;
        public FloatField NumberField => m_NumberField;

        private void OnAttached(AttachToPanelEvent evt)
        {
            m_Slider.RegisterValueChangedCallback(OnSliderChanged);
            m_Slider.RegisterCallback<NavigationMoveEvent>(OnSliderNavigation, TrickleDown.TrickleDown);
            m_Slider.RegisterCallback<FocusInEvent>(OnSliderFocusIn);
            m_Slider.RegisterCallback<FocusOutEvent>(OnSliderFocusOut);
            m_NumberField.RegisterValueChangedCallback(OnNumberChanged);
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            m_Slider.UnregisterValueChangedCallback(OnSliderChanged);
            m_Slider.UnregisterCallback<NavigationMoveEvent>(OnSliderNavigation, TrickleDown.TrickleDown);
            m_Slider.UnregisterCallback<FocusInEvent>(OnSliderFocusIn);
            m_Slider.UnregisterCallback<FocusOutEvent>(OnSliderFocusOut);
            m_Slider.RemoveFromClassList("shiki-slider__range--focused");
            m_NumberField.UnregisterValueChangedCallback(OnNumberChanged);
        }

        private void OnSliderFocusIn(FocusInEvent evt) =>
            m_Slider.AddToClassList("shiki-slider__range--focused");

        private void OnSliderFocusOut(FocusOutEvent evt) =>
            m_Slider.RemoveFromClassList("shiki-slider__range--focused");

        public bool Disabled
        {
            get => !enabledSelf;
            set
            {
                SetEnabled(!value);
                m_Slider.SetEnabled(!value);
                m_NumberField.SetEnabled(!value);
                m_Slider.focusable = !value;
                m_NumberField.focusable = !value;
                m_Slider.tabIndex = value ? -1 : 0;
                m_NumberField.tabIndex = value ? -1 : 0;
                EnableInClassList("shiki-slider--disabled", value);
            }
        }

        protected override void OnValueUpdated()
        {
            m_Slider.SetValueWithoutNotify(value);
            m_NumberField.SetValueWithoutNotify(value);
            m_Fill.style.width = new Length(100f * Mathf.InverseLerp(m_Minimum, m_Maximum, value),
                LengthUnit.Percent);
        }

        private void OnSliderNavigation(NavigationMoveEvent evt)
        {
            if (m_Step <= 0f || (evt.direction != NavigationMoveEvent.Direction.Left &&
                                evt.direction != NavigationMoveEvent.Direction.Right))
                return;

            // UI Toolkit sends this after the physical arrow key in an Editor panel.
            // Advance by the configured step before the native slider applies its own increment.
            var increase = (evt.direction == NavigationMoveEvent.Direction.Right) != m_Slider.inverted;
            evt.StopImmediatePropagation();
            evt.PreventDefault();
            SetValue(value + (increase ? m_Step : -m_Step));
        }

        protected override float NormalizeValue(float candidate)
        {
            return Normalize(candidate);
        }

        private float Normalize(float candidate)
        {
            if (float.IsNaN(candidate))
                candidate = m_Minimum;
            if (float.IsInfinity(candidate))
                candidate = candidate > 0f ? m_Maximum : m_Minimum;

            candidate = Mathf.Clamp(candidate, m_Minimum, m_Maximum);
            if (m_Step > 0f)
            {
                var steps = Mathf.Round((candidate - m_Minimum) / m_Step);
                candidate = Mathf.Clamp(m_Minimum + steps * m_Step, m_Minimum, m_Maximum);
            }

            return candidate;
        }

        private void OnSliderChanged(ChangeEvent<float> evt)
        {
            evt.StopPropagation();
            var normalized = Normalize(evt.newValue);
            if (normalized != evt.newValue)
                m_Slider.SetValueWithoutNotify(normalized);
            SetValue(normalized);
        }

        private void OnNumberChanged(ChangeEvent<float> evt)
        {
            evt.StopPropagation();
            var normalized = Normalize(evt.newValue);
            if (normalized != evt.newValue)
                m_NumberField.SetValueWithoutNotify(normalized);
            SetValue(normalized);
        }
    }

    /// <summary>A TextField wrapper with a manually rendered placeholder for Unity 2022.3.</summary>
    public sealed class ShikiTextField : ShikiValueElement<string>
    {
        private readonly TextField m_Field;
        private readonly Label m_PlaceholderLabel;
        private string m_Placeholder;
        private bool m_FieldFocused;
        private bool m_FocusCallbacksRegistered;

        public ShikiTextField(string placeholder = null, bool multiline = false)
        {
            AddToClassList("shiki-text-field");
            m_Field = new TextField();
            m_Field.AddToClassList("shiki-text-field__input");
            m_Field.multiline = multiline;
            Add(m_Field);

            m_PlaceholderLabel = new Label();
            m_PlaceholderLabel.AddToClassList("shiki-text-field__placeholder");
            m_PlaceholderLabel.pickingMode = PickingMode.Ignore;
            Add(m_PlaceholderLabel);

            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
            Placeholder = placeholder;
            SetValueWithoutNotify(string.Empty);
        }

        public string Placeholder
        {
            get => m_Placeholder;
            set
            {
                m_Placeholder = value ?? string.Empty;
                m_PlaceholderLabel.text = m_Placeholder;
                UpdatePlaceholderVisibility();
            }
        }

        public TextField Field => m_Field;

        public bool Disabled
        {
            get => !enabledSelf;
            set
            {
                SetEnabled(!value);
                m_Field.SetEnabled(!value);
                m_Field.focusable = !value;
                m_Field.tabIndex = value ? -1 : 0;
                EnableInClassList("shiki-text-field--disabled", value);
            }
        }

        protected override void OnValueUpdated()
        {
            m_Field.SetValueWithoutNotify(value ?? string.Empty);
            UpdatePlaceholderVisibility();
        }

        private void OnFieldChanged(ChangeEvent<string> evt)
        {
            evt.StopPropagation();
            SetValue(evt.newValue ?? string.Empty);
        }

        private void OnFieldFocusIn(FocusInEvent evt)
        {
            m_FieldFocused = true;
            AddToClassList("shiki-text-field--focused");
            UpdatePlaceholderVisibility();
        }

        private void OnFieldFocusOut(FocusOutEvent evt)
        {
            m_FieldFocused = false;
            RemoveFromClassList("shiki-text-field--focused");
            UpdatePlaceholderVisibility();
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            if (!m_FocusCallbacksRegistered)
            {
                m_Field.RegisterCallback<FocusInEvent>(OnFieldFocusIn);
                m_Field.RegisterCallback<FocusOutEvent>(OnFieldFocusOut);
                m_Field.RegisterValueChangedCallback(OnFieldChanged);
                m_FocusCallbacksRegistered = true;
            }
            UpdatePlaceholderVisibility();
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            if (m_FocusCallbacksRegistered)
            {
                m_Field.UnregisterCallback<FocusInEvent>(OnFieldFocusIn);
                m_Field.UnregisterCallback<FocusOutEvent>(OnFieldFocusOut);
                m_Field.UnregisterValueChangedCallback(OnFieldChanged);
                m_FocusCallbacksRegistered = false;
            }
            m_FieldFocused = false;
            RemoveFromClassList("shiki-text-field--focused");
            m_PlaceholderLabel.style.display = DisplayStyle.None;
        }

        private void UpdatePlaceholderVisibility()
        {
            m_PlaceholderLabel.style.display = string.IsNullOrEmpty(value) && !m_FieldFocused
                ? DisplayStyle.Flex
                : DisplayStyle.None;
        }
    }

    /// <summary>A search field with a delayed value-change event and a caller-localized clear name.</summary>
    public sealed class ShikiSearchField : VisualElement, INotifyValueChanged<string>
    {
        private readonly ShikiTextField m_Input;
        private readonly ShikiIconButton m_ClearButton;
        private IVisualElementScheduledItem m_Debounce;
        private string m_Value = string.Empty;
        private string m_LastNotifiedValue = string.Empty;

        public string value
        {
            get => m_Value;
            set
            {
                var normalized = value ?? string.Empty;
                if (m_Value == normalized)
                    return;

                var previous = m_Value;
                m_Value = normalized;
                UpdateControls();
                m_LastNotifiedValue = normalized;
                ShikiComponentUtility.SendChange(this, previous, normalized);
            }
        }

        public bool Disabled
        {
            get => !enabledSelf;
            set
            {
                SetEnabled(!value);
                m_Input.Disabled = value;
                m_ClearButton.Disabled = value;
                EnableInClassList("shiki-search-field--disabled", value);
            }
        }

        public ShikiSearchField(string placeholder, string clearAccessibleName)
        {
            AddToClassList("shiki-search-field");
            var searchIcon = new SvgIcon("search");
            searchIcon.AddToClassList("shiki-search-field__icon");
            Add(searchIcon);

            m_Input = new ShikiTextField(placeholder);
            m_Input.AddToClassList("shiki-search-field__input");
            Add(m_Input);

            m_ClearButton = new ShikiIconButton(clearAccessibleName, "x", OnClearClicked, true);
            m_ClearButton.AddToClassList("shiki-search-field__clear");
            m_ClearButton.style.display = DisplayStyle.None;
            Add(m_ClearButton);

            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
            SetValueWithoutNotify(string.Empty);
        }

        public void SetValueWithoutNotify(string newValue)
        {
            m_Value = newValue ?? string.Empty;
            UpdateControls();
        }

        public string Placeholder
        {
            get => m_Input.Placeholder;
            set => m_Input.Placeholder = value;
        }

        public string ClearAccessibleName
        {
            get => m_ClearButton.AccessibleName;
            set => m_ClearButton.AccessibleName = value;
        }

        public ShikiTextField Input => m_Input;

        private void UpdateControls()
        {
            var text = m_Value;
            m_Input.SetValueWithoutNotify(text);
            m_ClearButton.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void OnInputChanged(ChangeEvent<string> evt)
        {
            evt.StopPropagation();
            SetValueWithoutNotify(evt.newValue ?? string.Empty);
            ScheduleDebouncedNotification();
        }

        private void OnClearClicked()
        {
            if (!enabledInHierarchy)
                return;

            SetValueWithoutNotify(string.Empty);
            ScheduleDebouncedNotification();
            m_Input.Field.Focus();
        }

        private void ScheduleDebouncedNotification()
        {
            m_Debounce?.Pause();
            m_Debounce = schedule.Execute(DispatchDebouncedValue).StartingIn(150);
        }

        private void DispatchDebouncedValue()
        {
            if (m_LastNotifiedValue == m_Value)
                return;

            var previous = m_LastNotifiedValue;
            m_LastNotifiedValue = m_Value;
            ShikiComponentUtility.SendChange(this, previous, m_Value);
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            m_Input.UnregisterValueChangedCallback(OnInputChanged);
            m_Input.UnregisterCallback<FocusInEvent>(OnInputFocusIn);
            m_Input.UnregisterCallback<FocusOutEvent>(OnInputFocusOut);
            RemoveFromClassList("shiki-search-field--focused");
            m_Debounce?.Pause();
            m_Debounce = null;
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            m_Input.RegisterValueChangedCallback(OnInputChanged);
            m_Input.RegisterCallback<FocusInEvent>(OnInputFocusIn);
            m_Input.RegisterCallback<FocusOutEvent>(OnInputFocusOut);
        }

        private void OnInputFocusIn(FocusInEvent evt)
        {
            AddToClassList("shiki-search-field--focused");
        }

        private void OnInputFocusOut(FocusOutEvent evt)
        {
            RemoveFromClassList("shiki-search-field--focused");
        }
    }
}
