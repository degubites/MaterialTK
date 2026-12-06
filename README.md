# MaterialTK

Material 3–inspired runtime UI components for Unity UI Toolkit. Includes themed controls, elastic scrolling, modal dialogs and a settings gallery that demonstrates how they fit together in a game.

![MaterialTK gallery showing buttons and an elastic list](Documentation~/images/unity-gallery.png)

## Install

Use Unity 6.3 LTS. In **Window → Package Management → Package Manager**, choose **+ → Install package from git URL** and paste:

```text
https://github.com/degubites/MaterialTK.git#v0.1.0
```

Select **MaterialTK** in Package Manager, import **Settings Gallery** under **Samples**, and open the imported `Settings Gallery` scene. The sample demonstrates keyboard navigation, nested dialogs, reduced motion, text scaling, and settings that remain available while the game is paused.

![MaterialTK settings screen with Game and Display tabs](Documentation~/images/unity-preferences.png)

## Use in a scene

Add a `UIDocument` with Panel Settings, then mount a `UiHost` after the document is enabled. Dispose the host when the screen closes.

```csharp
using Ceui.Runtime;

var ui = new UiHost(document);
ui.Content.Add(new UiButton(ui, "Apply", () =>
    ui.Dialogs.Show(new UiDialogOptions { Title = "Apply settings?" })));
```

Use `ui.Dialogs.BlocksGameplayInput` to gate game actions while a dialog is active. The first release was verified on Windows with Unity 6000.3.30f1. OS IME composition and physical controller mappings are still open verification items.

## License

[BSD-3-Clause](LICENSE.md), copyright nicotina04. See [Third Party Notices](Third%20Party%20Notices.md) for Flutter attribution.
