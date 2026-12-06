using Ceui.Runtime;
using UnityEngine;
using UnityEngine.UIElements;

namespace Ceui.Samples
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class SettingsGallery : MonoBehaviour
    {
        [SerializeField] private bool dark;
        [SerializeField] private bool korean;
        [SerializeField] private bool reducedMotion;
        [SerializeField] private Font displayFont;
        private UIDocument document;
        private PanelSettings ownedSettings;
        private UiHost host;
        private readonly GalleryPreferences preferences = new GalleryPreferences();
        private UiRoutes routes;
        private UiSnackbar snackbar;
        private Font localizedFont;
        private Label activations;
        private int activationCount;
        private bool pausedByGallery;
        private float previousTimeScale;

        public UiHost Host => host;

        private void OnEnable()
        {
            document = GetComponent<UIDocument>();
            if (document.panelSettings == null)
            {
                ownedSettings = ScriptableObject.CreateInstance<PanelSettings>();
                document.panelSettings = ownedSettings;
            }
            Build();
        }

        private void Build()
        {
            if (displayFont == null && korean)
                localizedFont = UiFonts.CreateKoreanFont();
            host = new UiHost(document,
                new UiTheme(dark, UiDensity.Compact, reducedMotion, font: displayFont != null ? displayFont : localizedFont));
            routes = new UiRoutes(host);
            host.EnableScreenReaderSupport();
            snackbar = new UiSnackbar(host);
            var page = new UiScrollView(host, policy: UiScrollPolicy.Clamped) { name = "gallery-page" };
            page.style.flexGrow = 1;
            routes.Push(page);

            var column = UiLayout.Column();
            column.style.marginLeft = 24;
            column.style.marginRight = 24;
            column.style.marginTop = 20;
            column.style.marginBottom = 24;
            page.Add(column);

            column.Add(Heading(Text("Settings gallery", "설정 갤러리"), 24));
            column.Add(Section(Text("Buttons", "버튼")));
            var buttons = UiLayout.Row(
                new UiButton(host, Text("Apply", "적용"), Activate) { name = "gallery-filled" },
                new UiButton(host, Text("Preview", "미리보기"), Activate, UiButtonVariant.Tonal) { name = "gallery-tonal" },
                new UiButton(host, Text("Unavailable", "사용 불가")) { name = "gallery-disabled" });
            buttons.style.flexWrap = Wrap.Wrap;
            foreach (var button in buttons.Children())
                button.style.marginRight = 8;
            column.Add(buttons);

            activations = new Label(CountLabel());
            activations.style.marginTop = 12;
            column.Add(activations);

            column.Add(Section(Text("Elastic scroll", "탄성 스크롤")));
            var list = new UiScrollView(host, mouseDrag: true) { name = "gallery-scroll" };
            list.style.height = 248;
            for (var index = 1; index <= 32; index++)
            {
                var row = new Label(Text($"Setting {index}", $"설정 항목 {index}"));
                row.style.height = 49;
                row.style.marginTop = 0;
                row.style.marginBottom = 0;
                row.style.marginLeft = 0;
                row.style.marginRight = 0;
                row.style.flexShrink = 0;
                row.style.paddingLeft = 16;
                row.style.unityTextAlign = TextAnchor.MiddleLeft;
                row.style.borderBottomWidth = 1f;
                row.style.borderBottomColor = host.Theme[UiColor.OutlineVariant];
                list.Add(row);
            }
            column.Add(list);

            column.Add(Section(Text("Dialog", "대화상자")));
            column.Add(new UiButton(host, Text("Review settings", "설정 확인"), ShowSettings,
                UiButtonVariant.Tonal) { name = "gallery-dialog" });
            var pause = new UiButton(host, Text("Pause", "일시정지"), Pause, UiButtonVariant.Tonal)
            {
                name = "gallery-pause",
            };
            pause.style.marginTop = 8;
            column.Add(pause);
            var preferences = new UiButton(host, Text("Open settings", "설정 열기"), OpenPreferences, UiButtonVariant.Tonal)
            {
                name = "gallery-preferences",
            };
            preferences.style.marginTop = 8;
            column.Add(preferences);
        }

        private void Activate()
        {
            activationCount++;
            activations.text = CountLabel();
        }

        private void ShowSettings()
        {
            UiDialog dialog = null;
            var details = new UiButton(host, Text("Details", "상세 정보"), ShowDetails, UiButtonVariant.Tonal);
            var cancel = new UiButton(host, Text("Cancel", "취소"),
                () => dialog.Close(UiDialogResult.Canceled), UiButtonVariant.Tonal);
            var apply = new UiButton(host, Text("Apply", "적용"), () => dialog.Close(UiDialogResult.Accepted));
            var actions = UiLayout.Row(details, cancel, apply);
            actions.style.justifyContent = Justify.FlexEnd;
            actions.style.flexWrap = Wrap.Wrap;
            dialog = host.Dialogs.Show(new UiDialogOptions
            {
                Title = Text("Apply changes?", "변경사항 적용"),
                Body = Text("Changes take effect in this session.", "설정이 현재 세션에 적용됩니다."),
                Actions = actions,
            }, result =>
            {
                if (result == UiDialogResult.Accepted)
                    Activate();
                details.Dispose();
                apply.Dispose();
                cancel.Dispose();
            });
        }

        private void ShowDetails()
        {
            host.Dialogs.Show(new UiDialogOptions
            {
                Title = Text("Details", "상세 정보"),
                Body = Text("Defaults are restored when this session ends.", "이 세션이 끝나면 기본값으로 돌아갑니다."),
                AcceptLabel = Text("Close", "닫기"),
                CancelLabel = null,
            });
        }

        private void OpenPreferences()
        {
            routes.Push(new PreferencesPage(host, snackbar, korean, preferences, () => routes.Back()));
        }

        private void Pause()
        {
            if (pausedByGallery)
                return;
            previousTimeScale = Time.timeScale;
            pausedByGallery = true;
            Time.timeScale = 0;
            host.Dialogs.Show(new UiDialogOptions
            {
                Title = Text("Paused", "일시정지됨"),
                Body = Text("The UI is active while the game is paused.", "게임이 멈춘 동안에도 메뉴를 사용할 수 있습니다."),
                AcceptLabel = Text("Resume", "계속"),
                CancelLabel = null,
            }, _ => Resume());
        }

        private void Resume()
        {
            if (!pausedByGallery)
                return;
            Time.timeScale = previousTimeScale;
            pausedByGallery = false;
        }

        private Label Section(string label)
        {
            var heading = Heading(label, 22);
            heading.style.marginTop = 24;
            heading.style.marginBottom = 12;
            return heading;
        }

        private Label Heading(string label, float size)
        {
            var heading = new Label(label);
            heading.style.fontSize = size * host.Theme.TextScale;
            heading.style.whiteSpace = WhiteSpace.Normal;
            return heading;
        }

        private string CountLabel() => Text($"Activations {activationCount}", $"실행 횟수 {activationCount}회");
        private string Text(string english, string localized) => korean ? localized : english;

        private void OnDisable()
        {
            routes?.Dispose();
            routes = null;
            snackbar?.Dispose();
            snackbar = null;
            host?.Dispose();
            if (localizedFont != null)
            {
                Destroy(localizedFont);
                localizedFont = null;
            }
            host = null;
            Resume();
            if (ownedSettings != null)
            {
                document.panelSettings = null;
                Destroy(ownedSettings);
                ownedSettings = null;
            }
        }
    }
}
