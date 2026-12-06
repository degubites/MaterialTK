using UnityEngine;
using UnityEngine.UIElements;

namespace Ceui.Runtime
{
    internal sealed class UiSwitchTrack : VisualElement
    {
        private const float TrackWidth = 52;
        private const float TrackHeight = 32;
        private const float OnThumb = 24;
        private const float OffThumb = 16;
        private readonly UiHost host;
        private readonly VisualElement thumb;
        private bool selected;
        private float from;
        private float displayed;
        private float target;
        private double start;

        internal UiSwitchTrack(UiHost host, bool value)
        {
            this.host = host;
            selected = value;
            displayed = value ? 1 : 0;
            target = displayed;
            pickingMode = PickingMode.Ignore;
            style.width = TrackWidth;
            style.height = TrackHeight;
            style.marginRight = 12;
            style.flexShrink = 0;
            UiLayout.Corners(this, TrackHeight / 2);
            thumb = new VisualElement { pickingMode = PickingMode.Ignore };
            thumb.style.position = Position.Absolute;
            Add(thumb);
            RegisterCallback<DetachFromPanelEvent>(evt =>
            {
                if (evt.target == this)
                {
                    host.StopUpdating(Advance);
                    displayed = target;
                }
            });
            Paint();
        }

        internal void SetValue(bool value)
        {
            if (selected == value)
            {
                if (host.Theme.ReducedMotion)
                {
                    displayed = target;
                    host.StopUpdating(Advance);
                }
                Paint();
                return;
            }
            selected = value;
            from = displayed;
            target = value ? 1 : 0;
            start = host.Clock.NowMilliseconds;
            if (panel == null || host.Theme.ReducedMotion)
            {
                displayed = target;
                Paint();
            }
            else
            {
                host.StartUpdating(Advance);
            }
        }

        private void Advance(double time)
        {
            var t = (float)((time - start) / PilotTokens.StyleAnimationMs);
            displayed = Mathf.Lerp(from, target, UiMotion.EaseOut(t));
            Paint();
            if (t >= 1)
                host.StopUpdating(Advance);
        }

        private void Paint()
        {
            var theme = host.Theme;
            style.backgroundColor = Color.Lerp(theme[UiColor.SurfaceContainerHighest], theme[UiColor.Primary], displayed);
            var borderWidth = displayed >= 1 ? 0 : 2;
            UiLayout.Border(this, borderWidth,
                UiTheme.WithAlpha(theme[UiColor.Outline], 1 - displayed));
            var size = Mathf.Lerp(OffThumb, OnThumb, displayed);
            thumb.style.width = size;
            thumb.style.height = size;
            thumb.style.left = Mathf.Lerp(8, TrackWidth - OnThumb - 4, displayed);
            thumb.style.top = (TrackHeight - size) / 2 - borderWidth;
            thumb.style.backgroundColor = Color.Lerp(theme[UiColor.Outline], theme[UiColor.OnPrimary], displayed);
            UiLayout.Corners(thumb, size / 2);
        }
    }
}
