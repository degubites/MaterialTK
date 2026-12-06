using System;
using UnityEngine;
using UnityEngine.UIElements;
using PointerKind = UnityEngine.UIElements.PointerType;

namespace Ceui.Runtime
{
    public sealed partial class UiScrollView
    {
        private int? activePointer;
        private float startPointer;
        private float lastPointer;
        private double lastMove;
        private double releaseVelocity;
        private double carriedVelocity;
        private bool gestureOwned;
        private int? scrollbarPointer;
        private bool nativeScrollbarDrag => scrollbarPointer.HasValue;

        private void RegisterInput()
        {
            focusable = true;
            RegisterCallback<WheelEvent>(OnWheel, TrickleDown.TrickleDown);
            RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            RegisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);
            RegisterCallback<PointerCancelEvent>(OnPointerCancel, TrickleDown.TrickleDown);
            RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
            RegisterCallback<FocusInEvent>(OnFocusIn);
            RegisterCallback<KeyDownEvent>(OnKeyDown);
            RegisterCallback<NavigationMoveEvent>(OnNavigationMove);
        }

        private static UiScrollView NearestScroll(VisualElement element)
        {
            for (var current = element; current != null; current = current.parent)
            {
                if (current is UiScrollView scroll)
                    return scroll;
            }
            return null;
        }

        private void OnWheel(WheelEvent evt)
        {
            if (disposed || evt.ctrlKey || !(evt.target is VisualElement target) || NearestScroll(target) != this)
                return;
            var lines = Axis == UiScrollAxis.Vertical || Mathf.Approximately(evt.delta.x, 0)
                ? evt.delta.y
                : evt.delta.x;
            var delta = lines * PilotTokens.WheelLineStep;
            for (var scroll = this; scroll != null && !Mathf.Approximately(delta, 0);
                 scroll = NearestScroll(scroll.parent))
                delta = scroll.ApplyWheel(delta, false);
            evt.StopImmediatePropagation();
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (disposed || !evt.isPrimary || evt.button != 0 || activePointer.HasValue ||
                !(evt.target is VisualElement target) || NearestScroll(target) != this)
                return;

            if (target == scroller || scroller.Contains(target))
            {
                ClearMotion();
                scrollbarPointer = evt.pointerId;
                SetState(UiScrollState.ScrollbarDragging);
                return;
            }

            var fromMouse = evt.pointerType == PointerKind.mouse;
            if ((fromMouse && !mouseDrag) || (!fromMouse && !ElasticEnabled) || MaxOffset <= 0)
                return;

            carriedVelocity = ScrollPhysics.CarriedMomentum(lastVelocity);
            ClearMotion();
            activePointer = evt.pointerId;
            startPointer = AxisValue(evt.position);
            lastPointer = startPointer;
            lastMove = host.Clock.NowMilliseconds;
            releaseVelocity = 0;
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (activePointer != evt.pointerId)
                return;

            var position = AxisValue(evt.position);
            if (!gestureOwned)
            {
                var distance = position - startPointer;
                if (Mathf.Abs(distance) <= PilotTokens.DragThreshold)
                {
                    evt.StopImmediatePropagation();
                    return;
                }

                gestureOwned = true;
                this.CapturePointer(evt.pointerId);
                lastPointer = startPointer + Mathf.Sign(distance) * PilotTokens.DragThreshold;
                SetState(UiScrollState.Dragging);
            }

            var rawDelta = position - lastPointer;
            var time = host.Clock.NowMilliseconds;
            var elapsed = time - lastMove;
            if (elapsed > 0)
                releaseVelocity = -rawDelta * 1000d / elapsed;
            lastMove = time;
            lastPointer = position;

            var viewport = AxisValue(native.contentViewport.layout.size);
            var applied = ElasticEnabled
                ? (float)ScrollPhysics.ApplyDrag(Offset, rawDelta, 0, MaxOffset, viewport)
                : rawDelta;
            var positionAfterDrag = Offset - applied;
            SetOffset(ElasticEnabled ? positionAfterDrag : Clamp(positionAfterDrag));
            evt.StopImmediatePropagation();
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (scrollbarPointer == evt.pointerId)
            {
                scrollbarPointer = null;
                SetState(UiScrollState.Idle);
                return;
            }

            if (activePointer != evt.pointerId)
                return;
            var drag = gestureOwned;
            var velocity = host.Clock.NowMilliseconds - lastMove <= PilotTokens.ToleranceWindowMs
                ? releaseVelocity
                : 0;
            if (Math.Abs(velocity) < PilotTokens.MinFlingVelocity)
                velocity = 0;
            if (Math.Sign(velocity) == Math.Sign(carriedVelocity))
                velocity += carriedVelocity;
            CancelGesture();
            StartBallistic(Mathf.Clamp((float)velocity, -PilotTokens.MaxFlingVelocity, PilotTokens.MaxFlingVelocity));
            if (drag)
            {
                // The outer view owns motion. End the native view's pending down
                // after releasing capture so it never starts a parallel fling.
                using (var cancel = PointerCancelEvent.GetPooled(evt))
                    native.contentContainer.SendEvent(cancel);
                evt.StopImmediatePropagation();
            }
        }

        private void OnPointerCancel(PointerCancelEvent evt)
        {
            EndCanceled(evt.pointerId);
        }

        private void OnCaptureOut(PointerCaptureOutEvent evt)
        {
            if (evt.target == this || scrollbarPointer == evt.pointerId)
                EndCanceled(evt.pointerId);
        }

        private void EndCanceled(int pointerId)
        {
            if (scrollbarPointer == pointerId)
            {
                scrollbarPointer = null;
                SetState(UiScrollState.Idle);
            }
            if (activePointer != pointerId)
                return;
            CancelGesture();
            StartBallistic(0);
        }

        private void CancelGesture()
        {
            var pointer = activePointer;
            activePointer = null;
            gestureOwned = false;
            scrollbarPointer = null;
            if (pointer.HasValue && this.HasPointerCapture(pointer.Value))
                this.ReleasePointer(pointer.Value);
        }

        private void OnFocusIn(FocusInEvent evt)
        {
            if (evt.target is VisualElement target && target != native.contentContainer &&
                native.contentContainer.Contains(target) && NearestScroll(target) == this && !gestureOwned)
                native.ScrollTo(target);
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.target != this)
                return;
            var viewport = AxisValue(native.contentViewport.layout.size);
            if (evt.keyCode == KeyCode.PageDown)
                ScrollByTrackpad(viewport);
            else if (evt.keyCode == KeyCode.PageUp)
                ScrollByTrackpad(-viewport);
            else
                return;
            evt.StopImmediatePropagation();
        }

        private void OnNavigationMove(NavigationMoveEvent evt)
        {
            if (evt.target != this)
                return;
            switch (evt.direction)
            {
                case NavigationMoveEvent.Direction.Down when Axis == UiScrollAxis.Vertical:
                case NavigationMoveEvent.Direction.Right when Axis == UiScrollAxis.Horizontal:
                    ScrollByTrackpad(PilotTokens.WheelLineStep);
                    break;
                case NavigationMoveEvent.Direction.Up when Axis == UiScrollAxis.Vertical:
                case NavigationMoveEvent.Direction.Left when Axis == UiScrollAxis.Horizontal:
                    ScrollByTrackpad(-PilotTokens.WheelLineStep);
                    break;
                default:
                    return;
            }
            evt.StopImmediatePropagation();
        }
    }
}
