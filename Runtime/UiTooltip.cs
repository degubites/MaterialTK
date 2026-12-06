using System;
using UnityEngine;
using UnityEngine.UIElements;
using PointerKind = UnityEngine.UIElements.PointerType;

namespace Ceui.Runtime
{
    public sealed class UiTooltip : IDisposable
    {
        private readonly UiHost host;
        private readonly VisualElement anchor;
        private readonly Label label;
        private double showAt;
        private bool hovered;
        private bool focused;
        private bool disposed;

        public UiTooltip(UiHost host, VisualElement anchor, string text)
        {
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            this.anchor = anchor ?? throw new ArgumentNullException(nameof(anchor));
            label = UiSurfaces.Text(host, text, UiTextRole.Label, UiColor.OnInverseSurface);
            label.name = "ceui-tooltip";
            label.pickingMode = PickingMode.Ignore;
            label.style.position = Position.Absolute;
            label.style.maxWidth = 280;
            label.style.paddingLeft = 8;
            label.style.paddingRight = 8;
            label.style.paddingTop = 4;
            label.style.paddingBottom = 4;
            UiLayout.Corners(label, 4);
            UiSurfaces.BindAppearance(host, label, theme => label.style.backgroundColor = theme[UiColor.InverseSurface]);
            anchor.RegisterCallback<PointerEnterEvent>(OnEnter);
            anchor.RegisterCallback<PointerLeaveEvent>(OnLeave);
            anchor.RegisterCallback<FocusInEvent>(OnFocus);
            anchor.RegisterCallback<FocusOutEvent>(OnBlur);
            anchor.RegisterCallback<DetachFromPanelEvent>(OnDetach);
        }

        private void OnEnter(PointerEnterEvent evt)
        {
            if (evt.pointerType != PointerKind.mouse)
                return;
            hovered = true;
            Schedule(500);
        }

        private void OnLeave(PointerLeaveEvent evt)
        {
            hovered = false;
            if (!focused)
                Hide();
        }

        private void OnFocus(FocusInEvent evt)
        {
            focused = host.FocusVisible;
            if (focused)
                Schedule(0);
        }

        private void OnBlur(FocusOutEvent evt)
        {
            focused = false;
            if (!hovered)
                Hide();
        }

        private void OnDetach(DetachFromPanelEvent evt)
        {
            if (evt.target == anchor)
            {
                hovered = false;
                focused = false;
                Hide();
            }
        }

        private void Schedule(double delay)
        {
            showAt = host.Clock.NowMilliseconds + delay;
            host.StartUpdating(Advance);
        }

        private void Advance(double time)
        {
            if (time < showAt)
                return;
            host.StopUpdating(Advance);
            var modal = host.Dialogs.Top;
            if (anchor.panel == null || (!hovered && !focused) ||
                (modal != null && !modal.Layer.Contains(anchor)))
                return;

            var place = host.OverlayLayer.WorldToLocal(new Vector2(anchor.worldBound.xMin, anchor.worldBound.yMax));
            var width = host.OverlayLayer.contentRect.width;
            label.style.left = Mathf.Clamp(place.x, 4, Mathf.Max(4, width - 284));
            label.style.top = place.y + 8;
            if (label.parent == null)
                host.OverlayLayer.Add(label);
        }

        private void Hide()
        {
            host.StopUpdating(Advance);
            label.RemoveFromHierarchy();
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            anchor.UnregisterCallback<PointerEnterEvent>(OnEnter);
            anchor.UnregisterCallback<PointerLeaveEvent>(OnLeave);
            anchor.UnregisterCallback<FocusInEvent>(OnFocus);
            anchor.UnregisterCallback<FocusOutEvent>(OnBlur);
            anchor.UnregisterCallback<DetachFromPanelEvent>(OnDetach);
            Hide();
        }
    }
}
