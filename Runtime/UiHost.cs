using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Ceui.Runtime
{
    public sealed class UiHost : IDisposable
    {
        private readonly VisualElement surface;
        private readonly HashSet<Action<double>> updates = new HashSet<Action<double>>();
        private readonly List<Action<double>> frame = new List<Action<double>>();
        private IVisualElementScheduledItem scheduler;
        private UiScreenReader screenReader;
        private bool disposed;
        private bool updating;

        public UiHost(UIDocument document, UiTheme theme = null, IUiClock clock = null)
            : this(DocumentRoot(document), theme, clock)
        {
        }

        private static VisualElement DocumentRoot(UIDocument document)
        {
            if (document == null)
                throw new ArgumentNullException(nameof(document));
            var root = document.rootVisualElement
                ?? throw new InvalidOperationException("Enable the UIDocument before mounting the UI.");
            var settings = document.panelSettings;
            if (settings != null && settings.themeStyleSheet == null)
                settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("CEUI/RuntimeTheme");
            UiLayout.Fill(root);
            return root;
        }

        public UiHost(VisualElement mount, UiTheme theme = null, IUiClock clock = null)
        {
            if (mount == null)
                throw new ArgumentNullException(nameof(mount));

            Theme = theme ?? new UiTheme();
            Clock = clock ?? new RealtimeUiClock();
            surface = new VisualElement { name = "ceui-surface" };
            surface.style.flexGrow = 1f;
            surface.style.minWidth = 0f;
            surface.style.minHeight = 0f;

            Content = new VisualElement { name = "ceui-content", focusable = true, tabIndex = -1 };
            Content.style.flexGrow = 1f;
            Content.style.minHeight = 0f;
            OverlayLayer = new VisualElement
            {
                name = "ceui-overlays",
                pickingMode = PickingMode.Ignore,
            };
            UiLayout.Fill(OverlayLayer);
            surface.Add(Content);
            surface.Add(OverlayLayer);
            surface.RegisterCallback<PointerDownEvent>(OnPointerInput, TrickleDown.TrickleDown);
            surface.RegisterCallback<KeyDownEvent>(OnKeyboardInput, TrickleDown.TrickleDown);
            surface.RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
            surface.RegisterCallback<NavigationSubmitEvent>(OnNavigationSubmit, TrickleDown.TrickleDown);
            surface.RegisterCallback<AttachToPanelEvent>(OnAttach);
            surface.RegisterCallback<DetachFromPanelEvent>(OnDetach);
            Dialogs = new UiDialogs(this);
            ApplyTheme();
            mount.Add(surface);
        }

        public VisualElement Content { get; }
        public UiTheme Theme { get; private set; }
        public IUiClock Clock { get; }
        public UiDialogs Dialogs { get; }
        public bool FocusVisible { get; private set; } = true;

        internal VisualElement OverlayLayer { get; }
        internal VisualElement Surface => surface;
        internal event Action ThemeChanged;
        internal event Action InputModeChanged;

        public void EnableScreenReaderSupport()
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(UiHost));
            if (screenReader == null)
                screenReader = new UiScreenReader(this);
        }

        internal void ScheduleAccessibilityRefresh() => screenReader?.ScheduleRefresh();
        internal void RefreshAccessibilityScope() => screenReader?.Refresh();

        public void SetTheme(UiTheme theme)
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(UiHost));
            if (theme == null)
                throw new ArgumentNullException(nameof(theme));
            if (ReferenceEquals(Theme, theme))
                return;

            Theme = theme;
            ApplyTheme();
            ThemeChanged?.Invoke();
        }

        public void PumpFrame()
        {
            if (updating || disposed || surface.panel == null || updates.Count == 0)
                return;

            updating = true;
            frame.AddRange(updates);
            try
            {
                var time = Clock.NowMilliseconds;
                foreach (var callback in frame)
                {
                    if (updates.Contains(callback))
                        callback(time);
                }
            }
            finally
            {
                frame.Clear();
                updating = false;
            }
        }

        internal void StartUpdating(Action<double> callback)
        {
            if (disposed)
                return;
            updates.Add(callback);
            EnsureScheduler();
        }

        internal void StopUpdating(Action<double> callback)
        {
            updates.Remove(callback);
            if (updates.Count == 0)
                PauseScheduler();
        }

        private void EnsureScheduler()
        {
            if (scheduler == null && updates.Count > 0 && surface.panel != null)
                scheduler = surface.schedule.Execute(PumpFrame).Every(8);
        }

        private void PauseScheduler()
        {
            scheduler?.Pause();
            scheduler = null;
        }

        private void OnAttach(AttachToPanelEvent evt)
        {
            if (evt.target == surface)
            {
                EnsureScheduler();
                screenReader?.Refresh();
            }
        }

        private void OnDetach(DetachFromPanelEvent evt)
        {
            if (evt.target == surface)
            {
                PauseScheduler();
                screenReader?.Detach();
            }
        }

        private void ApplyTheme()
        {
            surface.style.backgroundColor = Theme[UiColor.Surface];
            surface.style.color = Theme[UiColor.OnSurface];
            surface.style.fontSize = 14 * Theme.TextScale;
            surface.style.unityFontDefinition = Theme.Font == null
                ? new StyleFontDefinition(StyleKeyword.Null)
                : new StyleFontDefinition(FontDefinition.FromFont(Theme.Font));
        }

        private void SetInputMode(bool focusVisible)
        {
            if (FocusVisible == focusVisible)
                return;
            FocusVisible = focusVisible;
            InputModeChanged?.Invoke();
        }

        private void OnPointerInput(PointerDownEvent evt) => SetInputMode(false);
        private void OnKeyboardInput(KeyDownEvent evt) => SetInputMode(true);
        private void OnNavigationMove(NavigationMoveEvent evt) => SetInputMode(true);
        private void OnNavigationSubmit(NavigationSubmitEvent evt) => SetInputMode(true);

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            screenReader?.Dispose();
            screenReader = null;
            Dialogs.Dispose();
            PauseScheduler();
            updates.Clear();
            surface.RemoveFromHierarchy();
            ThemeChanged = null;
            InputModeChanged = null;
        }
    }
}
