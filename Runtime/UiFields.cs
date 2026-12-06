using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Ceui.Runtime
{
    public sealed class UiField<T> : VisualElement, IDisposable
    {
        private readonly UiHost host;
        private readonly BaseField<T> field;
        private readonly Action<T> paint;
        private readonly Action<UiTheme> appearance;
        private bool attached;
        private bool disposed;

        internal UiField(UiHost host, BaseField<T> field, T value,
            Action<T> paint = null, Action<UiTheme> appearance = null)
        {
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            this.field = field ?? throw new ArgumentNullException(nameof(field));
            this.paint = paint;
            this.appearance = appearance;
            field.SetValueWithoutNotify(value);
            field.style.flexGrow = 1;
            field.style.marginTop = 0;
            field.style.marginBottom = 0;
            field.style.marginLeft = 0;
            field.style.marginRight = 0;
            hierarchy.Add(field);
            field.RegisterValueChangedCallback(OnChange);
            RegisterCallback<AttachToPanelEvent>(OnAttach);
            RegisterCallback<DetachFromPanelEvent>(OnDetach);
            ApplyTheme();
        }

        public event Action<T> Changed;

        public BaseField<T> NativeControl => field;

        public T Value
        {
            get => field.value;
            set
            {
                if (disposed || EqualityComparer<T>.Default.Equals(field.value, value))
                    return;
                field.SetValueWithoutNotify(value);
                paint?.Invoke(field.value);
            }
        }

        public bool Interactable
        {
            get => field.enabledSelf;
            set
            {
                if (disposed || field.enabledSelf == value)
                    return;
                field.SetEnabled(value);
                ApplyTheme();
            }
        }

        public void RequestFocus() => field.Focus();

        private void ApplyTheme()
        {
            var text = host.Theme[UiColor.OnSurface];
            field.style.fontSize = PilotTokens.ButtonLabelSize * host.Theme.TextScale;
            field.style.color = Interactable ? text : UiTheme.WithAlpha(text, PilotTokens.DisabledForegroundAlpha);
            appearance?.Invoke(host.Theme);
            paint?.Invoke(field.value);
        }

        private void OnChange(ChangeEvent<T> evt)
        {
            if (!disposed && field.enabledInHierarchy)
            {
                paint?.Invoke(evt.newValue);
                Changed?.Invoke(evt.newValue);
            }
            else if (!disposed)
            {
                field.SetValueWithoutNotify(evt.previousValue);
            }
        }

        private void OnAttach(AttachToPanelEvent evt)
        {
            if (evt.target != this || attached || disposed)
                return;
            attached = true;
            host.ThemeChanged += ApplyTheme;
            ApplyTheme();
        }

        private void OnDetach(DetachFromPanelEvent evt)
        {
            if (evt.target == this)
                Detach();
        }

        private void Detach()
        {
            if (!attached)
                return;
            attached = false;
            host.ThemeChanged -= ApplyTheme;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            Detach();
            field.UnregisterValueChangedCallback(OnChange);
            Changed = null;
            RemoveFromHierarchy();
        }
    }

    public static class UiFields
    {
        public static UiField<bool> Checkbox(UiHost host, string label, bool value = false)
        {
            var native = Toggle(label);
            var mark = native.Q<VisualElement>(className: UnityEngine.UIElements.Toggle.checkmarkUssClassName);
            mark.style.width = 18;
            mark.style.height = 18;
            return new UiField<bool>(host, native, value, selected =>
            {
                mark.style.backgroundColor = selected
                    ? host.Theme[UiColor.Primary]
                    : host.Theme[UiColor.Surface];
                mark.style.unityBackgroundImageTintColor = host.Theme[UiColor.OnPrimary];
                UiLayout.Border(mark, selected ? 0 : 2, host.Theme[UiColor.Outline]);
                UiLayout.Corners(mark, 2);
            });
        }

        public static UiField<bool> Switch(UiHost host, string label, bool value = false)
        {
            var native = Toggle(label);
            var input = native.Q<VisualElement>(className: UnityEngine.UIElements.Toggle.inputUssClassName);
            native.Q<VisualElement>(className: UnityEngine.UIElements.Toggle.checkmarkUssClassName)
                .style.display = DisplayStyle.None;
            var track = new UiSwitchTrack(host, value);
            input.Insert(0, track);
            return new UiField<bool>(host, native, value, track.SetValue);
        }

        public static UiField<bool> Chip(UiHost host, string label, bool selected = false)
        {
            var native = Toggle(label);
            native.style.minHeight = 32;
            native.style.paddingLeft = 12;
            native.style.paddingRight = 12;
            native.style.alignSelf = Align.FlexStart;
            UiLayout.Corners(native, 8);
            return new UiField<bool>(host, native, selected, active =>
            {
                var theme = host.Theme;
                native.style.backgroundColor = theme[active ? UiColor.SecondaryContainer : UiColor.Surface];
                native.style.color = theme[active ? UiColor.OnSecondaryContainer : UiColor.OnSurfaceVariant];
                UiLayout.Border(native, 1, theme[active ? UiColor.SecondaryContainer : UiColor.OutlineVariant]);
            });
        }

        public static UiField<int> Radio(UiHost host, string label, IEnumerable<string> options, int index = -1)
        {
            var choices = Options(options);
            if (index < -1 || index >= choices.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            var native = new RadioButtonGroup(label ?? "", choices);
            return new UiField<int>(host, native, index, appearance: theme =>
            {
                native.Query<RadioButton>().ForEach(button =>
                {
                    button.style.minHeight = PilotTokens.ButtonMinHeight;
                    button.style.color = theme[UiColor.OnSurface];
                });
            });
        }

        public static UiField<float> Slider(UiHost host, string label, float min, float max, float value)
        {
            if (float.IsNaN(min) || float.IsNaN(max) || float.IsInfinity(min) || float.IsInfinity(max) || max <= min)
                throw new ArgumentException("Slider bounds must be finite and increasing.");
            var native = new Slider(label ?? "", min, max);
            native.style.minHeight = PilotTokens.ButtonMinHeight;
            return new UiField<float>(host, native, value, appearance: theme =>
            {
                var track = native.Q<VisualElement>(className: UnityEngine.UIElements.Slider.trackerUssClassName);
                var thumb = native.Q<VisualElement>(className: UnityEngine.UIElements.Slider.draggerUssClassName);
                track.style.backgroundColor = theme[UiColor.SecondaryContainer];
                thumb.style.backgroundColor = theme[UiColor.Primary];
            });
        }

        public static UiField<string> TextField(UiHost host, string label, string value = "",
            bool multiline = false, bool password = false)
        {
            var native = new TextField(label ?? "") { multiline = multiline, isPasswordField = password };
            return new UiField<string>(host, native, value ?? "", appearance: theme => OutlineField(native, theme));
        }

        public static UiField<string> Dropdown(UiHost host, string label, IEnumerable<string> options,
            int index = 0)
        {
            var choices = Options(options);
            if (index < 0 || index >= choices.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            var native = new DropdownField(label ?? "", choices, index);
            return new UiField<string>(host, native, choices[index], appearance: theme => OutlineField(native, theme));
        }

        private static Toggle Toggle(string label)
        {
            var native = new Toggle { text = label ?? "" };
            native.style.minHeight = PilotTokens.ButtonTouchTarget;
            return native;
        }

        private static List<string> Options(IEnumerable<string> options)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));
            var choices = new List<string>(options);
            if (choices.Count == 0)
                throw new ArgumentException("Provide at least one choice.", nameof(options));
            return choices;
        }

        private static void OutlineField(BaseField<string> native, UiTheme theme)
        {
            native.style.minHeight = PilotTokens.ButtonTouchTarget;
            var input = native.Q<VisualElement>(className: BaseField<string>.inputUssClassName);
            if (input == null)
                return;
            input.style.backgroundColor = theme[UiColor.SurfaceContainerLowest];
            UiLayout.Corners(input, 4);
            UiLayout.Border(input, 1, theme[UiColor.Outline]);
        }
    }
}
