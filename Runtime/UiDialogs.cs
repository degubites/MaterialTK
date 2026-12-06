using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Ceui.Runtime
{
    public enum UiDialogResult
    {
        Accepted,
        Canceled,
        Backdrop,
    }

    public sealed class UiDialogOptions
    {
        public string Title { get; set; }
        public string AccessibleName { get; set; }
        public string Body { get; set; }
        public string AcceptLabel { get; set; } = "OK";
        public string CancelLabel { get; set; } = "Cancel";
        public bool DismissOnBackdrop { get; set; } = true;
        public bool DismissOnCancel { get; set; } = true;
        public VisualElement Content { get; set; }
        public VisualElement Actions { get; set; }
        public VisualElement InitialFocus { get; set; }
    }

    public sealed class UiDialogs : IDisposable
    {
        private readonly UiHost host;
        private readonly List<UiDialog> stack = new List<UiDialog>();
        private readonly List<VisualElement> focusable = new List<VisualElement>();
        private bool disposed;

        internal UiDialogs(UiHost host)
        {
            this.host = host;
            host.Surface.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            host.Surface.RegisterCallback<NavigationCancelEvent>(OnNavigationCancel, TrickleDown.TrickleDown);
            host.Surface.RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
            host.Surface.RegisterCallback<NavigationSubmitEvent>(OnNavigationSubmit, TrickleDown.TrickleDown);
            host.Surface.RegisterCallback<FocusInEvent>(OnFocusIn, TrickleDown.TrickleDown);
        }

        public bool BlocksGameplayInput => stack.Count != 0;
        public UiDialog Top => stack.Count == 0 ? null : stack[stack.Count - 1];

        public UiDialog Show(UiDialogOptions options, Action<UiDialogResult> onClosed = null)
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(UiDialogs));
            if (options == null)
                throw new ArgumentNullException(nameof(options));

            var previous = host.Surface.focusController?.focusedElement as VisualElement;
            var dialog = new UiDialog(host, this, options, previous, onClosed);
            stack.Add(dialog);
            host.OverlayLayer.Add(dialog.Layer);
            dialog.Open();
            host.RefreshAccessibilityScope();
            return dialog;
        }

        public bool HandleCancel()
        {
            var top = Top;
            if (top == null)
                return false;
            if (top.DismissOnCancel)
                top.Close(UiDialogResult.Canceled);
            return true;
        }

        internal void Finish(UiDialog dialog, UiDialogResult result)
        {
            var wasTop = Top == dialog;
            if (!stack.Remove(dialog))
                return;
            dialog.Release();
            if (wasTop)
            {
                var previous = dialog.PreviousFocus;
                var top = Top;
                if (Eligible(previous) && (top == null || top.Layer.Contains(previous)))
                    previous.Focus();
                else if (top != null)
                    FocusInitial(top);
                else
                    host.Content.Focus();
            }
            host.RefreshAccessibilityScope();
            dialog.NotifyClosed(result);
        }

        internal void FocusInitial(UiDialog dialog)
        {
            if (disposed || dialog != Top || dialog.Layer.panel == null)
                return;
            if (Eligible(dialog.InitialFocus) && dialog.Layer.Contains(dialog.InitialFocus))
            {
                dialog.InitialFocus.Focus();
                return;
            }
            CollectFocus(dialog);
            if (focusable.Count > 0)
                focusable[0].Focus();
            else
                dialog.Layer.Focus();
            focusable.Clear();
        }

        private void MoveFocus(UiDialog dialog, bool backwards)
        {
            if (dialog.IsClosing)
                return;

            CollectFocus(dialog);
            var current = host.Surface.focusController?.focusedElement as VisualElement;
            var index = focusable.IndexOf(current);
            if (focusable.Count == 0)
                dialog.Layer.Focus();
            else if (index < 0)
                focusable[backwards ? focusable.Count - 1 : 0].Focus();
            else
                focusable[(index + (backwards ? focusable.Count - 1 : 1)) % focusable.Count].Focus();
            focusable.Clear();
        }

        private void CollectFocus(UiDialog dialog)
        {
            focusable.Clear();
            for (var index = 0; index < dialog.Panel.hierarchy.childCount; index++)
                CollectChildren(dialog.Panel.hierarchy[index]);
        }

        private void CollectChildren(VisualElement element)
        {
            if (element.resolvedStyle.display == DisplayStyle.None ||
                element.resolvedStyle.visibility == Visibility.Hidden)
                return;
            if (Eligible(element) && element.tabIndex >= 0)
                focusable.Add(element);
            for (var index = 0; index < element.hierarchy.childCount; index++)
                CollectChildren(element.hierarchy[index]);
        }

        private static bool Eligible(VisualElement element) =>
            element != null && element.panel != null && element.focusable && element.enabledInHierarchy &&
            element.resolvedStyle.display != DisplayStyle.None &&
            element.resolvedStyle.visibility != Visibility.Hidden;

        private void OnKeyDown(KeyDownEvent evt)
        {
            var dialog = Top;
            if (dialog == null)
                return;
            if (evt.target is VisualElement target && target != dialog.Layer && !dialog.Layer.Contains(target))
            {
                dialog.RequestFocus();
                evt.StopImmediatePropagation();
                return;
            }
            if (evt.keyCode == UnityEngine.KeyCode.Escape)
                HandleCancel();
            else if (evt.keyCode == UnityEngine.KeyCode.Tab)
                MoveFocus(dialog, evt.shiftKey);
            else
                return;
            evt.StopImmediatePropagation();
        }

        private void OnNavigationCancel(NavigationCancelEvent evt)
        {
            if (HandleCancel())
                evt.StopImmediatePropagation();
        }

        private void OnNavigationMove(NavigationMoveEvent evt)
        {
            var dialog = Top;
            if (dialog == null)
                return;
            var backwards = evt.direction == NavigationMoveEvent.Direction.Up ||
                evt.direction == NavigationMoveEvent.Direction.Left ||
                evt.direction == NavigationMoveEvent.Direction.Previous;
            MoveFocus(dialog, backwards);
            evt.StopImmediatePropagation();
        }

        private void OnNavigationSubmit(NavigationSubmitEvent evt)
        {
            var dialog = Top;
            if (dialog != null && (dialog.IsClosing ||
                    !(evt.target is VisualElement target) || !dialog.Layer.Contains(target)))
                evt.StopImmediatePropagation();
        }

        private void OnFocusIn(FocusInEvent evt)
        {
            var dialog = Top;
            if (dialog != null && evt.target is VisualElement target && target != dialog.Layer &&
                !dialog.Layer.Contains(target))
                dialog.RequestFocus();
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            host.Surface.UnregisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            host.Surface.UnregisterCallback<NavigationCancelEvent>(OnNavigationCancel, TrickleDown.TrickleDown);
            host.Surface.UnregisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
            host.Surface.UnregisterCallback<NavigationSubmitEvent>(OnNavigationSubmit, TrickleDown.TrickleDown);
            host.Surface.UnregisterCallback<FocusInEvent>(OnFocusIn, TrickleDown.TrickleDown);
            foreach (var dialog in stack)
                dialog.Release();
            stack.Clear();
            focusable.Clear();
        }
    }
}
