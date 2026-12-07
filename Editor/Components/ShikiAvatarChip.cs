using System;
using UnityEngine;
using UnityEngine.UIElements;
using SHIKI.UI.Icons;

namespace SHIKI.UI
{
    /// <summary>The avatar selector shown in the center of a SHIKI window header.</summary>
    public sealed class ShikiAvatarChip : Button
    {
        private readonly VisualElement thumb;
        private readonly Label title;
        private readonly Label meta;

        public ShikiAvatarChip(Action onClick) : base(onClick)
        {
            AddToClassList("shiki-avatar-chip");
            focusable = true;
            tabIndex = 0;

            thumb = new VisualElement { pickingMode = PickingMode.Ignore };
            thumb.AddToClassList("shiki-avatar-chip__thumb");
            Add(thumb);

            title = new Label { pickingMode = PickingMode.Ignore };
            title.AddToClassList("shiki-avatar-chip__name");
            Add(title);

            meta = new Label { pickingMode = PickingMode.Ignore };
            meta.AddToClassList("shiki-avatar-chip__meta");
            Add(meta);

            Add(new SvgIcon("swap") { Size = 14f, pickingMode = PickingMode.Ignore });
        }

        public void SetContent(string name, string details, string tooltipText)
        {
            title.text = name ?? string.Empty;
            meta.text = details ?? string.Empty;
            meta.style.display = string.IsNullOrEmpty(details) ? DisplayStyle.None : DisplayStyle.Flex;
            thumb.style.display = string.IsNullOrEmpty(name) ? DisplayStyle.None : DisplayStyle.Flex;
            tooltip = tooltipText ?? string.Empty;
        }
    }
}
