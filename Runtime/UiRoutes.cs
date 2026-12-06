using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Ceui.Runtime
{
    public sealed class UiRoutes : IDisposable
    {
        private sealed class Page
        {
            internal Page(VisualElement view) => View = view;
            internal readonly VisualElement View;
            internal VisualElement LastFocus;
        }

        private readonly UiHost host;
        private readonly VisualElement container;
        private readonly List<Page> pages = new List<Page>();
        private bool disposed;

        public UiRoutes(UiHost host, VisualElement container = null)
        {
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            this.container = container ?? host.Content;
            host.Surface.RegisterCallback<NavigationCancelEvent>(OnNavigationCancel, TrickleDown.TrickleDown);
            host.Surface.RegisterCallback<KeyDownEvent>(OnEscape, TrickleDown.TrickleDown);
        }

        public int Depth => pages.Count;
        public VisualElement Current => Depth == 0 ? null : pages[Depth - 1].View;

        public void Push(VisualElement page)
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(UiRoutes));
            if (page == null || page.parent != null)
                throw new ArgumentException("Provide an unmounted route view.", nameof(page));

            if (Depth > 0)
            {
                var current = pages[Depth - 1];
                var focused = host.Surface.focusController?.focusedElement as VisualElement;
                current.LastFocus = current.View.Contains(focused) ? focused : null;
                current.View.style.display = DisplayStyle.None;
            }

            page.style.flexGrow = 1;
            page.style.minHeight = 0;
            pages.Add(new Page(page));
            container.Add(page);
            host.ScheduleAccessibilityRefresh();
            page.schedule.Execute(() =>
            {
                if (Current == page && !host.Dialogs.BlocksGameplayInput)
                    FocusFirst(page);
            });
        }

        public bool Pop()
        {
            if (disposed || Depth < 2)
                return false;
            var old = pages[Depth - 1];
            pages.RemoveAt(Depth - 1);
            Drop(old);
            var next = pages[Depth - 1];
            next.View.style.display = DisplayStyle.Flex;
            host.ScheduleAccessibilityRefresh();
            next.View.schedule.Execute(() =>
            {
                if (disposed || Current != next.View || host.Dialogs.BlocksGameplayInput)
                    return;
                var previous = next.LastFocus;
                if (previous != null && previous.enabledInHierarchy && previous.panel != null &&
                    next.View.Contains(previous))
                    previous.Focus();
                else
                    FocusFirst(next.View);
            });
            return true;
        }

        public bool Back() => host.Dialogs.HandleCancel() || Pop();

        private void OnNavigationCancel(NavigationCancelEvent evt)
        {
            if (Back())
                evt.StopImmediatePropagation();
        }

        private void OnEscape(KeyDownEvent evt)
        {
            if (evt.keyCode == UnityEngine.KeyCode.Escape && Back())
                evt.StopImmediatePropagation();
        }

        private static bool FocusFirst(VisualElement element)
        {
            if (element.resolvedStyle.display == DisplayStyle.None ||
                element.resolvedStyle.visibility == Visibility.Hidden)
                return false;
            if (element.focusable && element.enabledInHierarchy && element.tabIndex >= 0)
            {
                element.Focus();
                return true;
            }
            foreach (var child in element.Children())
            {
                if (FocusFirst(child))
                    return true;
            }
            return false;
        }

        private static void Drop(Page page)
        {
            if (page.View is IDisposable disposable)
                disposable.Dispose();
            page.View.RemoveFromHierarchy();
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            host.Surface.UnregisterCallback<NavigationCancelEvent>(OnNavigationCancel, TrickleDown.TrickleDown);
            host.Surface.UnregisterCallback<KeyDownEvent>(OnEscape, TrickleDown.TrickleDown);
            for (var index = Depth - 1; index >= 0; index--)
                Drop(pages[index]);
            pages.Clear();
        }
    }
}
