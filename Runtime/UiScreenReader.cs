using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.UIElements;

namespace Ceui.Runtime
{
    internal sealed class UiScreenReader : IDisposable
    {
        private readonly UiHost host;
        private readonly AccessibilityHierarchy hierarchy = new AccessibilityHierarchy();
        private readonly Dictionary<UiButton, AccessibilityNode> nodes = new Dictionary<UiButton, AccessibilityNode>();
        private readonly List<UiButton> removed = new List<UiButton>();
        private IVisualElementScheduledItem pending;
        private UiDialog currentDialog;
        private AccessibilityNode dialogNode;

        internal UiScreenReader(UiHost host)
        {
            this.host = host;
            AssistiveSupport.screenReaderStatusChanged += OnStatusChanged;
            Refresh();
        }

        internal void ScheduleRefresh()
        {
            if (pending == null && SupportsCurrentPanel())
                pending = host.Surface.schedule.Execute(Refresh);
        }

        internal void Refresh()
        {
            pending?.Pause();
            pending = null;
            if (!SupportsCurrentPanel())
                return;

            var activeHierarchy = AssistiveSupport.activeHierarchy;
            if (activeHierarchy != null && activeHierarchy != hierarchy)
                return;

            var dialog = host.Dialogs.Top;
            var changedScope = dialog != currentDialog;
            if (changedScope)
            {
                Clear();
                currentDialog = dialog;
                if (dialog != null)
                {
                    dialogNode = hierarchy.AddNode(dialog.AccessibleName);
                    dialogNode.role = AccessibilityRole.Container;
                    dialogNode.hint = dialog.AccessibleDescription;
                    dialogNode.frameGetter = () => ScreenBounds(dialog.Panel);
                    dialogNode.dismissed += () => dialog == host.Dialogs.Top && dialog.DismissOnCancel && dialog.Close();
                }
            }

            var root = dialog?.Panel ?? host.Content;
            var visible = root.Query<UiButton>().Where(button => IsVisible(button, root)).ToList();
            foreach (var button in nodes.Keys)
            {
                if (!visible.Contains(button))
                    removed.Add(button);
            }
            foreach (var button in removed)
            {
                hierarchy.RemoveNode(nodes[button]);
                nodes.Remove(button);
            }
            removed.Clear();

            for (var index = 0; index < visible.Count; index++)
            {
                var button = visible[index];
                if (!nodes.TryGetValue(button, out var node))
                {
                    node = hierarchy.InsertNode(index, button.AccessibleName, dialogNode);
                    node.role = AccessibilityRole.Button;
                    node.frameGetter = () => ScreenBounds(button);
                    node.invoked += () => Invoke(button);
                    nodes.Add(button, node);
                }
                else if ((dialogNode?.children ?? hierarchy.rootNodes)[index] != node)
                {
                    hierarchy.MoveNode(node, dialogNode, index);
                }

                var name = button.AccessibleName;
                if (node.label != name)
                    node.label = name;
                var state = dialog?.IsClosing == true || !button.CanActivate
                    ? AccessibilityState.Disabled : AccessibilityState.None;
                if (node.state != state)
                    node.state = state;
            }

            if (activeHierarchy == null)
                AssistiveSupport.activeHierarchy = hierarchy;
            if (changedScope || activeHierarchy == null)
                AssistiveSupport.notificationDispatcher.SendScreenChanged(dialogNode);
            else
                AssistiveSupport.notificationDispatcher.SendLayoutChanged();
        }

        internal void Detach()
        {
            pending?.Pause();
            pending = null;
            if (AssistiveSupport.activeHierarchy == hierarchy)
                AssistiveSupport.activeHierarchy = null;
            Clear();
        }

        private void Clear()
        {
            hierarchy.Clear();
            nodes.Clear();
            currentDialog = null;
            dialogNode = null;
        }

        private void OnStatusChanged(bool enabled)
        {
            if (enabled)
                Refresh();
            else
                Detach();
        }

        private bool SupportsCurrentPanel() => host.Surface.panel != null && AssistiveSupport.isScreenReaderEnabled;

        private bool Invoke(UiButton button)
        {
            var top = host.Dialogs.Top;
            var root = top?.Panel ?? host.Content;
            return top?.IsClosing != true && IsVisible(button, root) && button.InvokeAccessible();
        }

        private static bool IsVisible(VisualElement element, VisualElement root)
        {
            for (var current = element; current != null; current = current.hierarchy.parent)
            {
                if (current.resolvedStyle.display == DisplayStyle.None || current.resolvedStyle.visibility == Visibility.Hidden)
                    return false;
                if (current == root)
                    return element.panel != null;
            }
            return false;
        }

        private static Rect ScreenBounds(VisualElement element)
        {
            var bounds = element.worldBound;
            var scale = element.panel?.scaledPixelsPerPoint ?? 1f;
            var position = bounds.position * scale;
            var size = bounds.size * scale;
            if (!float.IsFinite(position.x) || !float.IsFinite(position.y) ||
                !float.IsFinite(size.x) || !float.IsFinite(size.y))
                return Rect.zero;
            return new Rect(position, size);
        }

        public void Dispose()
        {
            AssistiveSupport.screenReaderStatusChanged -= OnStatusChanged;
            Detach();
        }
    }
}
