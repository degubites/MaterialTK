using System;
using Ceui.Runtime;
using UnityEngine;
using UnityEngine.UIElements;

namespace Ceui.Samples
{
    internal sealed class PreferencesPage : VisualElement, IDisposable
    {
        private readonly UiTree tree;
        private readonly UiHost host;
        private readonly bool korean;
        private readonly GalleryPreferences preferences;
        private readonly UiSnackbar snackbar;
        private readonly Label summary;
        private readonly VisualElement tabContent;
        private IVisualElementScheduledItem tabAnimation;

        internal PreferencesPage(UiHost host, UiSnackbar snackbar, bool korean, GalleryPreferences preferences, Action close)
        {
            this.host = host;
            this.snackbar = snackbar;
            this.korean = korean;
            this.preferences = preferences;
            style.flexGrow = 1;

            var form = UiLayout.Column();
            form.style.paddingLeft = 16;
            form.style.paddingRight = 16;
            form.style.paddingTop = 8;
            form.style.paddingBottom = 8;
            var tabs = new UiTabs(host, new[] { Text("Game", "게임"), Text("Display", "화면") });
            tabs.Changed += selected => ChangeTab(selected == 1);
            form.Add(tabs);
            var viewport = new VisualElement();
            viewport.style.overflow = Overflow.Hidden;
            tabContent = UiLayout.Column();
            tabContent.name = "settings-tab-content";
            viewport.Add(tabContent);
            form.Add(viewport);
            tree = new UiTree(tabContent);

            var scroll = new UiScrollView(host, policy: UiScrollPolicy.Clamped);
            scroll.Add(UiSurfaces.Card(host, form));
            summary = UiSurfaces.Text(host, Text("Settings are ready to edit.", "설정을 편집할 수 있습니다."));
            var footer = UiLayout.Row(summary, new UiButton(host, Text("Apply", "적용"), Apply));
            summary.style.flexGrow = 1;
            footer.style.alignItems = Align.Center;
            footer.style.paddingLeft = 16;
            footer.style.paddingRight = 16;
            footer.style.paddingTop = 8;
            footer.style.paddingBottom = 8;
            var back = new UiButton(host, Text("Back", "뒤로"), close, UiButtonVariant.Tonal);
            back.style.alignSelf = Align.Center;
            Add(UiSurfaces.Scaffold(host, scroll, UiSurfaces.AppBar(host, Text("Settings", "설정"), back), footer));
            Render(false);
        }

        private void ChangeTab(bool display)
        {
            var distance = tabContent.layout.width;
            StopTabAnimation();
            Render(display);
            if (host.Theme.ReducedMotion || !float.IsFinite(distance) || distance <= 0)
                return;

            const double durationMs = 220;
            var start = host.Clock.NowMilliseconds;
            var offset = display ? distance : -distance;
            tabContent.style.translate = new Translate(offset, 0);
            tabAnimation = tabContent.schedule.Execute(() =>
            {
                var progress = Mathf.Clamp01((float)((host.Clock.NowMilliseconds - start) / durationMs));
                if (progress >= 1 || host.Theme.ReducedMotion)
                    StopTabAnimation();
                else
                    tabContent.style.translate = new Translate(Mathf.SmoothStep(offset, 0, progress), 0);
            }).Every(8);
        }

        private void StopTabAnimation()
        {
            tabAnimation?.Pause();
            tabAnimation = null;
            tabContent.style.translate = new Translate(0, 0);
        }

        private void Render(bool display)
        {
            if (display)
            {
                tree.Render(
                    UiDescription.For("dark", () => Bind(
                        UiFields.Switch(host, Text("Dark theme", "어두운 테마"), host.Theme.Dark),
                        value => ApplyTheme(dark: value)), control => control.Value = host.Theme.Dark),
                    UiDescription.For("motion", () => Bind(
                        UiFields.Checkbox(host, Text("Reduced motion", "모션 감소"), host.Theme.ReducedMotion),
                        value => ApplyTheme(reduced: value)), control => control.Value = host.Theme.ReducedMotion),
                    UiDescription.For("scale", () => Bind(
                        UiFields.Slider(host, Text("Text scale", "텍스트 크기"), 1, 1.7f, host.Theme.TextScale),
                        value => ApplyTheme(scale: value)), control => control.Value = host.Theme.TextScale),
                    UiDescription.For("quality", () => Bind(UiFields.Radio(host, Text("Quality", "품질"),
                        new[] { Text("Low", "낮음"), Text("High", "높음") }, preferences.Quality), value => preferences.Quality = value),
                        control => control.Value = preferences.Quality),
                    UiDescription.For("performance", () => Bind(
                        UiFields.Chip(host, Text("Performance stats", "성능 통계"), preferences.ShowPerformance),
                        value => preferences.ShowPerformance = value), control => control.Value = preferences.ShowPerformance));
                return;
            }

            tree.Render(
                UiDescription.For("name", () => Bind(
                    UiFields.TextField(host, Text("Player name", "플레이어 이름"), preferences.PlayerName),
                    value => preferences.PlayerName = value), control => control.Value = preferences.PlayerName),
                UiDescription.For("subtitles", () => Bind(
                    UiFields.Switch(host, Text("Subtitles", "자막"), preferences.Subtitles), value => preferences.Subtitles = value),
                    control => control.Value = preferences.Subtitles),
                UiDescription.For("tooltips", () => Bind(
                    UiFields.Checkbox(host, Text("Control hints", "조작 힌트"), preferences.Tooltips), value => preferences.Tooltips = value),
                    control => control.Value = preferences.Tooltips),
                UiDescription.For("volume", () => Bind(
                    UiFields.Slider(host, Text("Volume", "음량"), 0, 1, preferences.Volume), value => preferences.Volume = value),
                    control => control.Value = preferences.Volume),
                UiDescription.For("channel", () => Bind(
                    UiFields.Dropdown(host, Text("Audio channels", "오디오 채널"),
                        new[] { "Mono", "Stereo" }, preferences.Channel == "Mono" ? 0 : 1), value => preferences.Channel = value),
                    control => control.Value = preferences.Channel));
        }

        private static UiField<T> Bind<T>(UiField<T> field, Action<T> update)
        {
            field.Changed += update;
            return field;
        }

        private void ApplyTheme(bool? dark = null, bool? reduced = null, float? scale = null)
        {
            var theme = host.Theme;
            host.SetTheme(new UiTheme(dark ?? theme.Dark, theme.Density, reduced ?? theme.ReducedMotion,
                scale ?? theme.TextScale, theme.Font));
        }

        private void Apply()
        {
            summary.text = Text("Settings applied for this session.", "현재 세션에 설정을 적용했습니다.");
            UnityEngine.AudioListener.volume = preferences.Volume;
            snackbar.Show(summary.text);
        }

        private string Text(string english, string localized) => korean ? localized : english;

        public void Dispose()
        {
            StopTabAnimation();
            tree.Dispose();
            RemoveFromHierarchy();
        }
    }
}
