using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Ceui.Runtime
{
    public sealed class UiSnackbar : IDisposable
    {
        private sealed class Message
        {
            internal string Text;
            internal string ActionLabel;
            internal Action Action;
            internal float Duration;
        }

        private readonly UiHost host;
        private readonly Queue<Message> messages = new Queue<Message>();
        private VisualElement bar;
        private UiButton action;
        private Message current;
        private double started;
        private bool disposed;

        public UiSnackbar(UiHost host)
        {
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            host.Surface.RegisterCallback<DetachFromPanelEvent>(OnDetach);
        }

        public string CurrentMessage => current?.Text;

        public void Show(string message, string actionLabel = null, Action invoke = null, float durationMs = 4000)
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(UiSnackbar));
            if (string.IsNullOrEmpty(message))
                throw new ArgumentException("Provide a snackbar message.", nameof(message));
            if (durationMs <= 0 || float.IsNaN(durationMs) || float.IsInfinity(durationMs))
                throw new ArgumentOutOfRangeException(nameof(durationMs));

            messages.Enqueue(new Message
            {
                Text = message,
                ActionLabel = actionLabel,
                Action = invoke,
                Duration = durationMs,
            });
            if (current == null)
                ShowNext();
        }

        private void ShowNext()
        {
            RemoveCurrent();
            if (messages.Count == 0)
                return;
            current = messages.Dequeue();
            started = host.Clock.NowMilliseconds;
            var label = UiSurfaces.Text(host, current.Text, foreground: UiColor.OnInverseSurface);
            label.style.flexGrow = 1;
            bar = UiLayout.Row(label);
            bar.name = "ceui-snackbar";
            bar.style.position = Position.Absolute;
            bar.style.left = 16;
            bar.style.right = 16;
            bar.style.bottom = 16;
            bar.style.minHeight = 48;
            bar.style.paddingLeft = 16;
            bar.style.paddingRight = 16;
            bar.style.paddingTop = 8;
            bar.style.paddingBottom = 8;
            bar.style.alignItems = Align.Center;
            UiLayout.Corners(bar, 4);
            UiSurfaces.BindAppearance(host, bar, theme => bar.style.backgroundColor = theme[UiColor.InverseSurface]);
            if (current.Action != null && !string.IsNullOrEmpty(current.ActionLabel))
            {
                action = new UiButton(host, current.ActionLabel, InvokeAction, UiButtonVariant.Tonal);
                action.style.marginLeft = 8;
                bar.Add(action);
            }
            bar.style.opacity = 0;
            host.OverlayLayer.Insert(0, bar);
            host.StartUpdating(Advance);
        }

        private void InvokeAction()
        {
            var callback = current?.Action;
            ShowNext();
            callback?.Invoke();
        }

        private void Advance(double time)
        {
            var elapsed = time - started;
            if (elapsed >= current.Duration)
            {
                ShowNext();
                return;
            }

            var transition = Math.Min(current.Duration / 2,
                host.Theme.ReducedMotion ? PilotTokens.DialogReducedMs : PilotTokens.DialogInMs);
            var progress = (float)Math.Min(elapsed, current.Duration - elapsed) / transition;
            bar.style.opacity = UiMotion.EaseOut(progress);
        }

        private void RemoveCurrent()
        {
            host.StopUpdating(Advance);
            action?.Dispose();
            action = null;
            bar?.RemoveFromHierarchy();
            bar = null;
            current = null;
        }

        private void OnDetach(DetachFromPanelEvent evt)
        {
            if (evt.target != host.Surface)
                return;
            RemoveCurrent();
            messages.Clear();
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            host.Surface.UnregisterCallback<DetachFromPanelEvent>(OnDetach);
            RemoveCurrent();
            messages.Clear();
        }
    }
}
