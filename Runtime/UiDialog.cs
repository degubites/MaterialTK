using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Ceui.Runtime
{
    public sealed class UiDialog
    {
        private readonly UiHost host;
        private readonly UiDialogs owner;
        private readonly Action<UiDialogResult> onClosed;
        private readonly VisualElement scrim;
        private readonly Label title;
        private readonly Label body;
        private readonly UiButton accept;
        private readonly UiButton cancel;
        private readonly VisualElement actions;
        private readonly bool dismissOnBackdrop;
        private float progress;
        private float from;
        private float duration;
        private double started;
        private UiDialogResult result;
        private IVisualElementScheduledItem pendingFocus;
        private bool animating;
        private bool released;

        internal UiDialog(UiHost host, UiDialogs owner, UiDialogOptions options,
            VisualElement previousFocus, Action<UiDialogResult> onClosed)
        {
            this.host = host;
            this.owner = owner;
            this.onClosed = onClosed;
            PreviousFocus = previousFocus;
            InitialFocus = options.InitialFocus;
            DismissOnCancel = options.DismissOnCancel;
            dismissOnBackdrop = options.DismissOnBackdrop;
            AccessibleName = string.IsNullOrWhiteSpace(options.AccessibleName) ? options.Title ?? "" : options.AccessibleName;
            AccessibleDescription = options.Body ?? "";

            Layer = new VisualElement { name = "ceui-dialog-layer", focusable = true, tabIndex = -1 };
            UiLayout.Fill(Layer);
            Layer.style.justifyContent = Justify.Center;
            Layer.style.alignItems = Align.Center;

            scrim = new VisualElement { name = "ceui-dialog-scrim" };
            UiLayout.Fill(scrim);
            scrim.RegisterCallback<ClickEvent>(OnBackdrop);
            Layer.Add(scrim);

            Panel = new VisualElement { name = "ceui-dialog" };
            UiLayout.Corners(Panel, PilotTokens.DialogRadius);
            Panel.style.paddingTop = PilotTokens.DialogInsetVertical;
            Panel.style.paddingBottom = PilotTokens.DialogInsetVertical;
            Panel.style.paddingLeft = PilotTokens.DialogInsetVertical;
            Panel.style.paddingRight = PilotTokens.DialogInsetVertical;
            Panel.style.maxWidth = PilotTokens.DialogMaxWidth;
            Panel.style.maxHeight = Length.Percent(100);
            Panel.style.flexShrink = 1;
            Panel.RegisterCallback<PointerDownEvent>(OnPanelPointerDown, TrickleDown.TrickleDown);
            Layer.Add(Panel);

            title = new Label(options.Title ?? "");
            title.style.whiteSpace = WhiteSpace.Normal;
            if (!string.IsNullOrEmpty(options.Title))
                Panel.Add(title);

            body = new Label(options.Body ?? "");
            body.style.whiteSpace = WhiteSpace.Normal;
            if (options.Content != null || !string.IsNullOrEmpty(options.Body))
            {
                var scroll = new ScrollView(ScrollViewMode.Vertical)
                {
                    name = "ceui-dialog-body",
                    mouseWheelScrollSize = PilotTokens.DialogInsetVertical,
                };
                scroll.style.flexShrink = 1;
                scroll.style.marginTop = PilotTokens.DialogInsetVertical * 0.5f;
                if (!string.IsNullOrEmpty(options.Body))
                    scroll.Add(body);
                if (options.Content != null)
                    scroll.Add(options.Content);
                Panel.Add(scroll);
            }

            actions = options.Actions ?? UiLayout.Row();
            if (options.Actions == null)
            {
                if (!string.IsNullOrEmpty(options.CancelLabel))
                {
                    cancel = new UiButton(host, options.CancelLabel,
                        () => Close(UiDialogResult.Canceled), UiButtonVariant.Tonal);
                    actions.Add(cancel);
                }
                if (!string.IsNullOrEmpty(options.AcceptLabel))
                {
                    accept = new UiButton(host, options.AcceptLabel,
                        () => Close(UiDialogResult.Accepted));
                    accept.style.marginLeft = cancel == null ? 0 : 8;
                    actions.Add(accept);
                }
                actions.style.justifyContent = Justify.FlexEnd;
                actions.style.flexWrap = Wrap.Wrap;
            }
            actions.style.marginTop = PilotTokens.DialogInsetVertical;
            if (options.Actions != null || accept != null || cancel != null)
                Panel.Add(actions);

            Layer.RegisterCallback<GeometryChangedEvent>(OnGeometry);
            host.ThemeChanged += ApplyTheme;
            ApplyTheme();
        }

        public bool IsClosing { get; private set; }
        public float Opacity => Panel.resolvedStyle.opacity;

        internal VisualElement Layer { get; }
        internal VisualElement Panel { get; }
        internal VisualElement PreviousFocus { get; }
        internal VisualElement InitialFocus { get; }
        internal bool DismissOnCancel { get; }
        internal string AccessibleName { get; }
        internal string AccessibleDescription { get; }

        public bool Close(UiDialogResult result = UiDialogResult.Canceled)
        {
            if (released || IsClosing || owner.Top != this)
                return false;
            var time = host.Clock.NowMilliseconds;
            ReadProgress(time);
            this.result = result;
            IsClosing = true;
            BeginAnimation(time, host.Theme.ReducedMotion ? PilotTokens.DialogReducedMs : PilotTokens.DialogOutMs,
                progress);
            host.RefreshAccessibilityScope();
            return true;
        }

        internal void Open()
        {
            BeginAnimation(host.Clock.NowMilliseconds,
                host.Theme.ReducedMotion ? PilotTokens.DialogReducedMs : PilotTokens.DialogInMs, 1);
            RequestFocus();
        }

        internal void RequestFocus()
        {
            if (released || pendingFocus != null)
                return;
            pendingFocus = Layer.schedule.Execute(() =>
            {
                pendingFocus = null;
                owner.FocusInitial(this);
            });
        }

        private void OnBackdrop(ClickEvent evt)
        {
            if (dismissOnBackdrop)
                Close(UiDialogResult.Backdrop);
            evt.StopImmediatePropagation();
        }

        private void OnPanelPointerDown(PointerDownEvent evt)
        {
            if (IsClosing)
                evt.StopImmediatePropagation();
        }

        private void OnGeometry(GeometryChangedEvent evt)
        {
            var width = evt.newRect.width;
            var height = evt.newRect.height;
            var horizontal = Mathf.Min(PilotTokens.DialogInsetHorizontal, width * 0.12f);
            var vertical = Mathf.Min(PilotTokens.DialogInsetVertical, height * 0.12f);
            Layer.style.paddingLeft = horizontal;
            Layer.style.paddingRight = horizontal;
            Layer.style.paddingTop = vertical;
            Layer.style.paddingBottom = vertical;
            Panel.style.minWidth = Mathf.Min(PilotTokens.DialogMinWidth,
                Mathf.Max(0, width - horizontal * 2));
        }

        private void ApplyTheme()
        {
            var theme = host.Theme;
            scrim.style.backgroundColor = (Color)PilotTokens.DialogScrim;
            Panel.style.backgroundColor = theme[UiColor.SurfaceContainerHigh];
            title.style.color = theme[UiColor.OnSurface];
            body.style.color = theme[UiColor.OnSurfaceVariant];
            title.style.fontSize = PilotTokens.DialogTitleSize * theme.TextScale;
            body.style.fontSize = PilotTokens.DialogBodySize * theme.TextScale;
            RenderProgress();
        }

        private void BeginAnimation(double time, float fullDuration, float distance)
        {
            started = time;
            from = progress;
            duration = fullDuration * distance;
            animating = true;
            host.StartUpdating(Advance);
            RenderProgress();
        }

        private bool ReadProgress(double time)
        {
            if (!animating)
                return true;
            var elapsed = duration <= 0 ? 1 : Mathf.Clamp01((float)((time - started) / duration));
            progress = Mathf.Lerp(from, IsClosing ? 0 : 1, elapsed);
            return elapsed >= 1;
        }

        private void RenderProgress()
        {
            Panel.style.opacity = UiMotion.EaseOut(progress);
            scrim.style.opacity = UiMotion.Ease(progress);
        }

        private void Advance(double time)
        {
            var done = ReadProgress(time);
            RenderProgress();
            if (!done)
                return;

            animating = false;
            host.StopUpdating(Advance);
            if (IsClosing)
                owner.Finish(this, result);
        }

        internal void NotifyClosed(UiDialogResult value) => onClosed?.Invoke(value);

        internal void Release()
        {
            if (released)
                return;
            released = true;
            host.StopUpdating(Advance);
            host.ThemeChanged -= ApplyTheme;
            pendingFocus?.Pause();
            pendingFocus = null;
            accept?.Dispose();
            cancel?.Dispose();
            Layer.RemoveFromHierarchy();
        }
    }
}
