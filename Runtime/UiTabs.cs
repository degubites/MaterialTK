using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Ceui.Runtime
{
    public sealed class UiTabs : VisualElement, IDisposable
    {
        private readonly UiHost host;
        private readonly Button[] buttons;
        private int selected;
        private bool disposed;

        public UiTabs(UiHost host, IReadOnlyList<string> labels, int index = 0)
        {
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            if (labels == null || labels.Count == 0)
                throw new ArgumentException("Supply at least one tab label.", nameof(labels));
            if (index < 0 || index >= labels.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            selected = index;
            buttons = new Button[labels.Count];
            style.flexDirection = FlexDirection.Row;
            style.flexShrink = 0;
            for (var slot = 0; slot < buttons.Length; slot++)
            {
                var tab = slot;
                var button = new Button(() => Select(tab)) { text = labels[slot] };
                buttons[slot] = button;
                button.style.flexGrow = 1;
                button.style.minHeight = 46;
                button.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                button.style.marginTop = 0;
                button.style.marginBottom = 0;
                button.style.marginLeft = 0;
                button.style.marginRight = 0;
                button.style.whiteSpace = WhiteSpace.Normal;
                button.RegisterCallback<FocusInEvent>(evt => Paint(tab, true));
                button.RegisterCallback<FocusOutEvent>(evt => Paint(tab, false));
                Add(button);
            }
            UiSurfaces.BindAppearance(host, this, _ => Refresh());
        }

        public event Action<int> Changed;

        public int Selected
        {
            get => selected;
            set
            {
                if (value < 0 || value >= buttons.Length)
                    throw new ArgumentOutOfRangeException(nameof(value));
                if (selected == value)
                    return;
                selected = value;
                Refresh();
            }
        }

        private void Select(int index)
        {
            if (disposed || selected == index || !buttons[index].enabledInHierarchy)
                return;
            Selected = index;
            Changed?.Invoke(index);
        }

        private void Refresh()
        {
            style.backgroundColor = host.Theme[UiColor.Surface];
            for (var index = 0; index < buttons.Length; index++)
                Paint(index, buttons[index].focusController?.focusedElement == buttons[index]);
        }

        private void Paint(int index, bool focused)
        {
            var button = buttons[index];
            var active = selected == index;
            var theme = host.Theme;
            button.style.backgroundColor = focused && host.FocusVisible
                ? theme[UiColor.SurfaceContainerHigh]
                : Color.clear;
            button.style.color = theme[active ? UiColor.Primary : UiColor.OnSurfaceVariant];
            button.style.fontSize = PilotTokens.ButtonLabelSize * theme.TextScale;
            UiLayout.Border(button, 0, Color.clear);
            button.style.borderBottomWidth = active ? 3 : 1;
            button.style.borderBottomColor = theme[active ? UiColor.Primary : UiColor.OutlineVariant];
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            Changed = null;
            RemoveFromHierarchy();
        }
    }
}
