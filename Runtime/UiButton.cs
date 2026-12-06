using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Ceui.Runtime
{
    public enum UiButtonVariant
    {
        Filled,
        Tonal,
    }

    public sealed class UiButton : VisualElement, IDisposable
    {
        private readonly UiHost host;
        private readonly Button control;
        private readonly VisualElement stateLayer;
        private readonly VisualElement ink;
        private readonly VisualElement focusRing;
        private readonly UiButtonVariant variant;
        private readonly bool touchTarget;
        private bool attached;
        private bool disposed;
        private bool hovered;
        private bool focused;
        private int? pointer;
        private long? submittedAction;
        private float layerFrom;
        private float layerTo;
        private float layerDuration;
        private double layerStarted;
        private double keyboardPressUntil;
        private double inkStarted;
        private double inkReleased;
        private float releaseScale;
        private float releaseAlpha;
        private float inkScale;
        private float inkAlpha;
        private bool inkActive;
        private bool inkEnding;
        private bool inkCanceled;
        private string accessibleName;

        public UiButton(UiHost host, string label, Action activate = null,
            UiButtonVariant variant = UiButtonVariant.Filled, bool touchTarget = false)
        {
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            this.variant = variant;
            this.touchTarget = touchTarget;
            AddToClassList("ceui-button");
            style.alignSelf = Align.FlexStart;
            control = new Button(ActivateFromNative) { text = label ?? "" };
            control.style.flexGrow = 1;
            control.style.overflow = Overflow.Hidden;
            control.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            UiLayout.Border(control, 0, Color.clear);
            control.style.unityTextAlign = TextAnchor.MiddleCenter;
            control.style.unityFontStyleAndWeight = FontStyle.Normal;
            control.style.whiteSpace = WhiteSpace.Normal;
            control.style.minWidth = 0;
            control.style.opacity = 1;
            control.style.marginLeft = 0;
            control.style.marginRight = 0;
            control.style.marginTop = 0;
            control.style.marginBottom = 0;
            control.style.paddingTop = 0;
            control.style.paddingBottom = 0;
            control.style.unityTextAlign = TextAnchor.MiddleCenter;
            control.style.unityFontStyleAndWeight = FontStyle.Normal;
            control.style.whiteSpace = WhiteSpace.Normal;
            control.style.minWidth = 0;
            control.style.opacity = 1;
            control.style.unityFontStyleAndWeight = FontStyle.Bold;
            UiLayout.Border(control, 0, Color.clear);
            Add(control);

            stateLayer = new VisualElement { name = "ceui-button-state", pickingMode = PickingMode.Ignore };
            UiLayout.Fill(stateLayer);
            stateLayer.style.opacity = 0;
            control.Add(stateLayer);

            ink = new VisualElement { name = "ceui-button-ink", pickingMode = PickingMode.Ignore };
            ink.style.position = Position.Absolute;
            ink.style.display = DisplayStyle.None;
            control.Add(ink);

            focusRing = new VisualElement { pickingMode = PickingMode.Ignore };
            UiLayout.Fill(focusRing);
            focusRing.style.display = DisplayStyle.None;
            control.Add(focusRing);

            Activated = activate;
            control.SetEnabled(activate != null);
            ApplyTheme();

            control.RegisterCallback<GeometryChangedEvent>(OnGeometry);
            control.RegisterCallback<PointerEnterEvent>(OnEnter);
            control.RegisterCallback<PointerLeaveEvent>(OnLeave);
            control.RegisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            control.RegisterCallback<PointerUpEvent>(OnUp, TrickleDown.TrickleDown);
            control.RegisterCallback<PointerCancelEvent>(OnCancel);
            control.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
            control.RegisterCallback<FocusInEvent>(OnFocus);
            control.RegisterCallback<FocusOutEvent>(OnBlur);
            RegisterCallback<AttachToPanelEvent>(OnAttach);
            RegisterCallback<DetachFromPanelEvent>(OnDetach);
        }

        public event Action Activated;

        public string Label
        {
            get => control.text;
            set
            {
                control.text = value ?? "";
                if (attached)
                {
                    control.schedule.Execute(UpdateMinimumWidth);
                    host.ScheduleAccessibilityRefresh();
                }
            }
        }

        public string AccessibleName
        {
            get => string.IsNullOrWhiteSpace(accessibleName) ? Label : accessibleName;
            set
            {
                accessibleName = value;
                host.ScheduleAccessibilityRefresh();
            }
        }

        internal bool CanActivate => attached && !disposed && control.enabledInHierarchy;

        internal bool InvokeAccessible()
        {
            if (!CanActivate)
                return false;
            ActivateFromNative();
            return true;
        }

        public bool Interactable
        {
            get => control.enabledSelf;
            set
            {
                if (disposed || control.enabledSelf == value)
                    return;
                control.SetEnabled(value);
                if (!value)
                {
                    pointer = null;
                    hovered = false;
                    focused = false;
                    keyboardPressUntil = 0;
                    EndInk(true);
                }
                ApplyTheme();
                host.ScheduleAccessibilityRefresh();
            }
        }

        public void RequestFocus() => control.Focus();

        public bool Submit(long actionId)
        {
            if (disposed || !control.enabledInHierarchy || submittedAction == actionId)
                return false;
            submittedAction = actionId;
            ActivateFromNative();
            return true;
        }

        private void ActivateFromNative()
        {
            if (disposed || !control.enabledInHierarchy)
                return;
            if (!inkActive && host.FocusVisible)
            {
                keyboardPressUntil = host.Clock.NowMilliseconds + PilotTokens.KeyboardFeedbackMs;
                BeginInk(control.contentRect.center);
                EndInk(false);
                RefreshLayer();
            }
            Activated?.Invoke();
        }

        private void ApplyTheme()
        {
            var theme = host.Theme;
            var foreground = theme[variant == UiButtonVariant.Filled
                ? UiColor.OnPrimary
                : UiColor.OnSecondaryContainer];
            var background = theme[variant == UiButtonVariant.Filled
                ? UiColor.Primary
                : UiColor.SecondaryContainer];
            var disabled = theme[UiColor.OnSurface];
            control.style.color = Interactable
                ? foreground
                : UiTheme.WithAlpha(disabled, PilotTokens.DisabledForegroundAlpha);
            control.style.backgroundColor = Interactable
                ? background
                : UiTheme.WithAlpha(disabled, PilotTokens.DisabledBackgroundAlpha);

            var compactAdjustment = theme.Density == UiDensity.Compact ? PilotTokens.CompactButtonDelta : 0;
            style.minWidth = PilotTokens.ButtonMinWidth - compactAdjustment;
            control.style.minHeight = touchTarget
                ? PilotTokens.ButtonTouchTarget
                : PilotTokens.ButtonMinHeight - compactAdjustment;
            control.style.fontSize = PilotTokens.ButtonLabelSize * theme.TextScale;
            var padding = theme.TextScale <= 2f
                ? Mathf.Lerp(PilotTokens.ButtonPadding, PilotTokens.ButtonPaddingAt2x, theme.TextScale - 1f)
                : Mathf.Lerp(PilotTokens.ButtonPaddingAt2x, PilotTokens.ButtonPaddingAt3x, theme.TextScale - 2f);
            control.style.paddingLeft = padding;
            control.style.paddingRight = padding;
            stateLayer.style.backgroundColor = foreground;
            ink.style.backgroundColor = foreground;
            UiLayout.Border(focusRing, 2, theme[UiColor.OnSurface]);
            if (theme.ReducedMotion)
                HideInk();
            RefreshLayer();
            if (attached)
                control.schedule.Execute(UpdateMinimumWidth);
        }

        private void UpdateMinimumWidth()
        {
            if (!attached || disposed)
                return;
            var measured = control.MeasureTextSize(Label, 0, MeasureMode.Undefined, 0, MeasureMode.Undefined);
            var padding = control.resolvedStyle.paddingLeft + control.resolvedStyle.paddingRight;
            var compact = host.Theme.Density == UiDensity.Compact ? PilotTokens.CompactButtonDelta : 0;
            var desired = Mathf.Max(PilotTokens.ButtonMinWidth - compact, Mathf.Ceil(measured.x + padding));
            var available = parent?.contentRect.width ?? 0f;
            if (available > 0)
                desired = Mathf.Min(desired, available);
            if (!float.IsNaN(desired) && !Mathf.Approximately(style.minWidth.value.value, desired))
                style.minWidth = desired;
        }

        private void OnGeometry(GeometryChangedEvent evt)
        {
            var radius = evt.newRect.height * 0.5f;
            UiLayout.Corners(control, radius);
            UiLayout.Corners(focusRing, radius);
            UpdateMinimumWidth();
            host.ScheduleAccessibilityRefresh();
        }

        private void OnAttach(AttachToPanelEvent evt)
        {
            if (evt.target != this || attached || disposed)
                return;
            attached = true;
            host.ThemeChanged += ApplyTheme;
            host.InputModeChanged += RefreshLayer;
            ApplyTheme();
            host.ScheduleAccessibilityRefresh();
        }

        private void OnDetach(DetachFromPanelEvent evt)
        {
            if (evt.target == this)
                ClearAttachment();
        }

        private void ClearAttachment()
        {
            if (!attached)
                return;
            attached = false;
            host.ScheduleAccessibilityRefresh();
            host.ThemeChanged -= ApplyTheme;
            host.InputModeChanged -= RefreshLayer;
            host.StopUpdating(Advance);
            pointer = null;
            keyboardPressUntil = 0;
            layerTo = 0;
            layerDuration = 0;
            stateLayer.style.opacity = 0;
            hovered = false;
            focused = false;
            HideInk();
        }

        private void OnEnter(PointerEnterEvent evt)
        {
            hovered = evt.pointerType == UnityEngine.UIElements.PointerType.mouse && Interactable;
            RefreshLayer();
        }

        private void OnLeave(PointerLeaveEvent evt)
        {
            if (evt.pointerType != UnityEngine.UIElements.PointerType.mouse)
                return;
            hovered = false;
            RefreshLayer();
        }

        private void OnFocus(FocusInEvent evt)
        {
            focused = true;
            RefreshLayer();
        }

        private void OnBlur(FocusOutEvent evt)
        {
            focused = false;
            RefreshLayer();
        }

        private void OnDown(PointerDownEvent evt)
        {
            if (!Interactable || !evt.isPrimary || evt.button != 0 || pointer.HasValue)
                return;
            pointer = evt.pointerId;
            BeginInk(evt.localPosition);
            RefreshLayer();
        }

        private void OnUp(PointerUpEvent evt)
        {
            if (pointer != evt.pointerId)
                return;
            pointer = null;
            EndInk(!control.ContainsPoint(evt.localPosition));
            RefreshLayer();
        }

        private void OnCancel(PointerCancelEvent evt) => CancelPress(evt.pointerId);
        private void OnCaptureOut(PointerCaptureOutEvent evt) => CancelPress(evt.pointerId);

        private void CancelPress(int pointerId)
        {
            if (pointer != pointerId)
                return;
            pointer = null;
            EndInk(true);
            RefreshLayer();
        }

        private void RefreshLayer()
        {
            var time = host.Clock.NowMilliseconds;
            var showFocus = focused && host.FocusVisible && Interactable;
            focusRing.style.display = showFocus ? DisplayStyle.Flex : DisplayStyle.None;
            var pressed = pointer.HasValue || time < keyboardPressUntil;
            var desired = Interactable ? ResolveLayer(pressed, showFocus) : 0f;
            if (desired != layerTo)
            {
                layerFrom = LayerAt(time);
                layerTo = desired;
                layerStarted = time;
                layerDuration = host.Theme.ReducedMotion ? 0 :
                    pressed || layerFrom >= PilotTokens.PressAlpha
                        ? PilotTokens.PressMs
                        : PilotTokens.HoverFocusMs;
            }
            stateLayer.style.opacity = LayerAt(time);
            if (attached && (inkActive || time < layerStarted + layerDuration || keyboardPressUntil > time))
                host.StartUpdating(Advance);
        }

        private float ResolveLayer(bool pressed, bool showFocus)
        {
            if (pressed)
                return PilotTokens.PressAlpha;
            if (hovered)
                return PilotTokens.HoverAlpha;
            return showFocus ? PilotTokens.FocusAlpha : 0f;
        }

        private float LayerAt(double time)
        {
            if (layerDuration <= 0)
                return layerTo;
            return Mathf.Lerp(layerFrom, layerTo,
                UiMotion.EaseOut((float)((time - layerStarted) / layerDuration)));
        }

        private void BeginInk(Vector2 origin)
        {
            if (host.Theme.ReducedMotion || !attached)
                return;
            var bounding = control.layout.size;
            var horizontal = Mathf.Max(origin.x, bounding.x - origin.x);
            var vertical = Mathf.Max(origin.y, bounding.y - origin.y);
            var radius = Mathf.Sqrt(horizontal * horizontal + vertical * vertical);
            if (radius <= 0 || float.IsNaN(radius))
                return;
            ink.style.left = origin.x - radius;
            ink.style.top = origin.y - radius;
            ink.style.width = radius * 2;
            ink.style.height = radius * 2;
            UiLayout.Corners(ink, radius);
            ink.style.display = DisplayStyle.Flex;
            inkActive = true;
            inkEnding = false;
            inkCanceled = false;
            inkStarted = host.Clock.NowMilliseconds;
            UpdateInk(inkStarted);
            host.StartUpdating(Advance);
        }

        private void EndInk(bool canceled)
        {
            if (!inkActive || inkEnding)
                return;
            var time = host.Clock.NowMilliseconds;
            UpdateInk(time);
            releaseScale = inkScale;
            releaseAlpha = inkAlpha;
            inkEnding = true;
            inkCanceled = canceled;
            inkReleased = time;
        }

        private void UpdateInk(double time)
        {
            if (!inkActive)
                return;
            var age = (float)(time - inkStarted);
            if (!inkEnding)
            {
                inkScale = Mathf.Lerp(0.08f, 1, UiMotion.EaseOut(age / PilotTokens.RippleUnconfirmedMs));
                inkAlpha = PilotTokens.PressAlpha * Mathf.Clamp01(age / PilotTokens.RippleFadeInMs);
            }
            else if (inkCanceled)
            {
                inkScale = releaseScale;
                inkAlpha = Mathf.Lerp(releaseAlpha, 0, (float)(time - inkReleased) / PilotTokens.RippleCancelMs);
            }
            else
            {
                var sinceRelease = (float)(time - inkReleased);
                inkScale = Mathf.Lerp(releaseScale, 1, UiMotion.EaseOut(sinceRelease / PilotTokens.RippleRadiusMs));
                var fadeStart = Math.Max(inkReleased, inkStarted + PilotTokens.RippleFadeInMs);
                var fade = Mathf.Clamp01((float)(time - fadeStart) / PilotTokens.RippleFadeOutMs);
                inkAlpha = PilotTokens.PressAlpha * (1 - fade) * Mathf.Clamp01(age / PilotTokens.RippleFadeInMs);
            }
            ink.style.scale = new Scale(new Vector2(inkScale, inkScale));
            ink.style.opacity = inkAlpha;
            if (inkEnding && inkAlpha <= 0 && time > inkReleased)
                HideInk();
        }

        private void HideInk()
        {
            inkActive = false;
            ink.style.display = DisplayStyle.None;
        }

        private void Advance(double time)
        {
            if (keyboardPressUntil > 0 && time >= keyboardPressUntil)
            {
                keyboardPressUntil = 0;
                RefreshLayer();
            }
            stateLayer.style.opacity = LayerAt(time);
            UpdateInk(time);
            if (!inkActive && keyboardPressUntil == 0 && time >= layerStarted + layerDuration)
                host.StopUpdating(Advance);
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            ClearAttachment();
            control.SetEnabled(false);
            Activated = null;
            RemoveFromHierarchy();
        }
    }
}
