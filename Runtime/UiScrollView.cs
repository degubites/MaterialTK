using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Ceui.Runtime
{
    public enum UiScrollAxis
    {
        Vertical,
        Horizontal,
    }

    public enum UiScrollPolicy
    {
        Elastic,
        Clamped,
    }

    public sealed partial class UiScrollView : VisualElement, IDisposable
    {
        private readonly UiHost host;
        private readonly ScrollView native;
        private readonly Scroller scroller;
        private readonly UiScrollPolicy policy;
        private readonly float dpr;
        private readonly bool mouseDrag;
        private ElasticMotion elastic;
        private double animationStart;
        private float animationFrom;
        private float animationTarget;
        private float animationDuration;
        private double lastVelocity;
        private bool tweening;
        private bool wheelTween;
        private bool attached;
        private bool disposed;
        private float lastOffset;

        public UiScrollView(UiHost host, UiScrollAxis axis = UiScrollAxis.Vertical,
            UiScrollPolicy policy = UiScrollPolicy.Elastic, bool mouseDrag = false,
            float referenceDevicePixelRatio = 1f)
        {
            if (referenceDevicePixelRatio <= 0 || float.IsNaN(referenceDevicePixelRatio) ||
                float.IsInfinity(referenceDevicePixelRatio))
                throw new ArgumentOutOfRangeException(nameof(referenceDevicePixelRatio));

            this.host = host ?? throw new ArgumentNullException(nameof(host));
            this.policy = policy;
            this.mouseDrag = mouseDrag;
            dpr = referenceDevicePixelRatio;
            Axis = axis;
            AddToClassList("ceui-scroll");
            style.minWidth = 0;
            style.minHeight = 0;
            native = new ScrollView(axis == UiScrollAxis.Vertical
                ? ScrollViewMode.Vertical
                : ScrollViewMode.Horizontal)
            {
                mouseWheelScrollSize = PilotTokens.WheelLineStep,
                horizontalScrollerVisibility = axis == UiScrollAxis.Horizontal
                    ? ScrollerVisibility.Auto
                    : ScrollerVisibility.Hidden,
                verticalScrollerVisibility = axis == UiScrollAxis.Vertical
                    ? ScrollerVisibility.Auto
                    : ScrollerVisibility.Hidden,
            };
            UiLayout.Fill(native);
            native.contentViewport.style.overflow = Overflow.Hidden;
            scroller = axis == UiScrollAxis.Vertical ? native.verticalScroller : native.horizontalScroller;
            hierarchy.Add(native);

            scroller.valueChanged += OnNativeOffset;
            native.contentViewport.RegisterCallback<GeometryChangedEvent>(OnExtentChanged);
            native.contentContainer.RegisterCallback<GeometryChangedEvent>(OnExtentChanged);
            RegisterCallback<AttachToPanelEvent>(OnAttach, TrickleDown.NoTrickleDown);
            RegisterCallback<DetachFromPanelEvent>(OnDetach, TrickleDown.NoTrickleDown);
            RegisterInput();
            ApplyPolicy();
        }

        public event Action ScrollStarted;
        public event Action<float> OffsetChanged;
        public event Action ScrollEnded;

        public override VisualElement contentContainer => native?.contentContainer ?? base.contentContainer;
        public UiScrollAxis Axis { get; }
        public UiScrollState State { get; private set; }
        public float Offset => AxisValue(native.scrollOffset);

        public float MaxOffset
        {
            get
            {
                var extent = scroller.highValue - scroller.lowValue;
                return float.IsNaN(extent) ? 0 : Mathf.Max(0, extent);
            }
        }

        private bool ElasticEnabled => policy == UiScrollPolicy.Elastic && !host.Theme.ReducedMotion;

        public void ScrollTo(float offset, float durationMs = 0)
        {
            ValidateFinite(offset, nameof(offset));
            ValidateFinite(durationMs, nameof(durationMs));
            if (disposed)
                return;
            CancelGesture();
            StartTween(Clamp(offset), Mathf.Max(0, durationMs), false);
        }

        public float ScrollByTrackpad(float deltaLU)
        {
            ValidateFinite(deltaLU, nameof(deltaLU));
            return disposed ? deltaLU : ApplyWheel(deltaLU, true);
        }

        private static void ValidateFinite(float value, string name)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name);
        }

        private float AxisValue(Vector2 value) => Axis == UiScrollAxis.Vertical ? value.y : value.x;
        private float Clamp(float offset) => Mathf.Clamp(offset, 0, MaxOffset);

        private void SetOffset(float value)
        {
            native.scrollOffset = Axis == UiScrollAxis.Vertical ? new Vector2(0, value) : new Vector2(value, 0);
            OnNativeOffset(Offset);
        }

        private void OnNativeOffset(float offset)
        {
            if (disposed || Mathf.Approximately(lastOffset, offset))
                return;
            lastOffset = offset;
            if (attached)
                OffsetChanged?.Invoke(offset);
        }

        private void SetState(UiScrollState next)
        {
            if (next == State)
                return;
            var wasIdle = State == UiScrollState.Idle;
            State = next;
            if (!attached || disposed)
                return;
            if (wasIdle)
                ScrollStarted?.Invoke();
            if (next == UiScrollState.Idle)
                ScrollEnded?.Invoke();
        }

        private void StartTween(float target, float duration, bool wheel)
        {
            ClearMotion();
            var current = wheel ? Clamp(Offset) : Offset;
            if (!Mathf.Approximately(current, Offset))
                SetOffset(current);
            if (Mathf.Approximately(current, target))
            {
                SetState(UiScrollState.Idle);
                return;
            }

            SetState(UiScrollState.Programmatic);
            if (disposed || !attached || duration == 0 || host.Theme.ReducedMotion)
            {
                SetOffset(target);
                SetState(UiScrollState.Idle);
                return;
            }
            animationFrom = current;
            animationTarget = target;
            animationDuration = duration;
            animationStart = host.Clock.NowMilliseconds;
            tweening = true;
            wheelTween = wheel;
            host.StartUpdating(Advance);
        }

        private float ApplyWheel(float delta, bool direct)
        {
            if (Mathf.Approximately(delta, 0) || gestureOwned || nativeScrollbarDrag)
                return delta;
            var start = !direct && wheelTween ? animationTarget : Clamp(Offset);
            var target = Clamp(start + delta);
            if (!Mathf.Approximately(start, target))
                StartTween(target, direct ? 0 : PilotTokens.WheelDurationMs, !direct);
            else if (!Mathf.Approximately(start, Offset) && !wheelTween)
                StartTween(start, 0, false);
            return delta - (target - start);
        }

        private void StartBallistic(float velocity)
        {
            var offset = Offset;
            ClearMotion();
            if (!ElasticEnabled)
            {
                SetOffset(Clamp(offset));
                SetState(UiScrollState.Idle);
                return;
            }
            var tolerance = PilotTokens.ToleranceDistance / (dpr * PilotTokens.ToleranceWindowMs / 1000f);
            if (offset >= 0 && offset <= MaxOffset && Mathf.Abs(velocity) < tolerance)
            {
                SetState(UiScrollState.Idle);
                return;
            }

            elastic = new ElasticMotion(offset, velocity, 0, MaxOffset, dpr);
            animationStart = host.Clock.NowMilliseconds;
            SetState(offset < 0 || offset > MaxOffset ? UiScrollState.SpringBack : UiScrollState.Ballistic);
            host.StartUpdating(Advance);
        }

        private void Advance(double time)
        {
            if (elastic != null)
            {
                var sample = elastic.At(Math.Max(0, time - animationStart) / 1000d);
                lastVelocity = sample.Velocity;
                SetOffset((float)sample.Offset);
                if (!sample.Done)
                {
                    SetState(sample.State);
                    return;
                }
            }
            else if (tweening)
            {
                var progress = (float)((time - animationStart) / animationDuration);
                SetOffset(Mathf.Lerp(animationFrom, animationTarget, UiMotion.EaseOut(progress)));
                if (progress < 1)
                    return;
            }
            ClearMotion();
            SetState(UiScrollState.Idle);
        }

        private void ClearMotion()
        {
            host.StopUpdating(Advance);
            elastic = null;
            tweening = false;
            wheelTween = false;
            lastVelocity = 0;
        }

        private void ApplyPolicy()
        {
            native.touchScrollBehavior = ElasticEnabled
                ? ScrollView.TouchScrollBehavior.Elastic
                : ScrollView.TouchScrollBehavior.Clamped;
            native.scrollDecelerationRate = host.Theme.ReducedMotion ? 0 : 0.135f;
            ThemeScrollbar();
            if (!ElasticEnabled && elastic != null)
            {
                ClearMotion();
                SetOffset(Clamp(Offset));
                SetState(UiScrollState.Idle);
            }
        }

        private void ThemeScrollbar()
        {
            const float thickness = 8;
            if (Axis == UiScrollAxis.Vertical)
                scroller.style.width = thickness;
            else
                scroller.style.height = thickness;
            scroller.style.backgroundColor = Color.clear;
            scroller.lowButton.style.display = DisplayStyle.None;
            scroller.highButton.style.display = DisplayStyle.None;
            var tracker = scroller.slider.Q<VisualElement>(className: Slider.trackerUssClassName);
            if (tracker != null)
            {
                tracker.style.backgroundColor = host.Theme[UiColor.SurfaceContainerLow];
                UiLayout.Border(tracker, 0, Color.clear);
                UiLayout.Corners(tracker, thickness / 2);
            }
            var thumb = scroller.slider.Q<VisualElement>(className: Slider.draggerUssClassName);
            if (thumb != null)
            {
                thumb.style.backgroundColor = host.Theme[UiColor.Outline];
                thumb.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                UiLayout.Border(thumb, 0, Color.clear);
                UiLayout.Corners(thumb, thickness / 2);
            }
        }


        private void OnExtentChanged(GeometryChangedEvent evt)
        {
            if (evt.oldRect.size == evt.newRect.size)
                return;
            var clamped = Clamp(Offset);
            if (Mathf.Approximately(clamped, Offset) && (!tweening || animationTarget <= MaxOffset))
                return;
            CancelGesture();
            ClearMotion();
            SetOffset(clamped);
            SetState(UiScrollState.Idle);
        }

        private void OnAttach(AttachToPanelEvent evt)
        {
            if (evt.target != this || attached || disposed)
                return;
            attached = true;
            host.ThemeChanged += ApplyPolicy;
            ApplyPolicy();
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
            host.ThemeChanged -= ApplyPolicy;
            CancelGesture();
            ClearMotion();
            State = UiScrollState.Idle;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            ClearAttachment();
            scroller.valueChanged -= OnNativeOffset;
            ScrollStarted = null;
            OffsetChanged = null;
            ScrollEnded = null;
            RemoveFromHierarchy();
        }
    }
}
