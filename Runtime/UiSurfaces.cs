using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Ceui.Runtime
{
    public enum UiTextRole
    {
        Body,
        Label,
        Title,
        Headline,
    }

    public enum UiCardVariant
    {
        Elevated,
        Filled,
        Outlined,
    }

    public static class UiSurfaces
    {
        public static Label Text(UiHost host, string text, UiTextRole role = UiTextRole.Body,
            UiColor foreground = UiColor.OnSurface)
        {
            var label = new Label(text ?? "");
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginTop = 0;
            label.style.marginBottom = 0;
            label.style.marginLeft = 0;
            label.style.marginRight = 0;
            BindAppearance(host, label, theme =>
            {
                label.style.fontSize = PointSize(role) * theme.TextScale;
                label.style.color = theme[foreground];
            });
            return label;
        }

        public static Image Image(Texture texture, float width, float height, string label = null)
        {
            var image = new Image
            {
                image = texture,
                scaleMode = ScaleMode.ScaleToFit,
                tooltip = label,
                pickingMode = PickingMode.Ignore,
            };
            image.style.width = width;
            image.style.height = height;
            image.style.flexShrink = 0;
            return image;
        }

        public static Image Icon(UiHost host, Texture texture, string label = null)
        {
            var image = Image(texture, 24, 24, label);
            BindAppearance(host, image, theme => image.tintColor = theme[UiColor.OnSurfaceVariant]);
            return image;
        }

        public static VisualElement Card(UiHost host, VisualElement child,
            UiCardVariant variant = UiCardVariant.Elevated)
        {
            var card = UiLayout.Column(child);
            card.AddToClassList("ceui-card");
            UiLayout.Corners(card, 12);
            card.style.marginTop = 4;
            card.style.marginBottom = 4;
            card.style.marginLeft = 4;
            card.style.marginRight = 4;
            BindAppearance(host, card, theme =>
            {
                card.style.backgroundColor = theme[CardSurface(variant)];
                UiLayout.Border(card, variant == UiCardVariant.Outlined ? 1 : 0,
                    theme[UiColor.OutlineVariant]);
            });
            return card;
        }

        public static VisualElement ListTile(UiHost host, string title, string secondary = null,
            VisualElement leading = null, VisualElement trailing = null)
        {
            var titleText = Text(host, title);
            var copy = UiLayout.Column(titleText);
            copy.style.flexGrow = 1;
            if (secondary != null)
                copy.Add(Text(host, secondary, UiTextRole.Body, UiColor.OnSurfaceVariant));
            var tile = UiLayout.Row();
            tile.AddToClassList("ceui-list-tile");
            tile.style.alignItems = Align.Center;
            tile.style.paddingLeft = 16;
            tile.style.paddingRight = 16;
            tile.style.paddingTop = 8;
            tile.style.paddingBottom = 8;
            if (leading != null)
            {
                leading.style.marginRight = 16;
                tile.Add(leading);
            }
            tile.Add(copy);
            if (trailing != null)
            {
                trailing.style.marginLeft = 16;
                trailing.style.flexShrink = 0;
                tile.Add(trailing);
            }
            BindAppearance(host, tile, theme =>
            {
                tile.style.minHeight = theme.Density == UiDensity.Compact ? 48 : 56;
                titleText.style.fontSize = 16 * theme.TextScale;
            });
            return tile;
        }

        public static VisualElement Badge(UiHost host, string text = null)
        {
            var badge = new VisualElement { pickingMode = PickingMode.Ignore };
            badge.style.alignSelf = Align.FlexStart;
            badge.style.minWidth = text == null ? 6 : 16;
            badge.style.minHeight = text == null ? 6 : 16;
            badge.style.justifyContent = Justify.Center;
            badge.style.alignItems = Align.Center;
            UiLayout.Corners(badge, 999);
            if (text != null)
            {
                badge.style.paddingLeft = 4;
                badge.style.paddingRight = 4;
                var value = Text(host, text, UiTextRole.Label, UiColor.OnError);
                BindAppearance(host, value, theme => value.style.fontSize = 11 * theme.TextScale);
                value.pickingMode = PickingMode.Ignore;
                badge.Add(value);
            }
            BindAppearance(host, badge, theme => badge.style.backgroundColor = theme[UiColor.Error]);
            return badge;
        }

        public static VisualElement Scaffold(UiHost host, VisualElement body,
            VisualElement appBar = null, VisualElement footer = null)
        {
            if (body == null)
                throw new ArgumentNullException(nameof(body));
            var scaffold = UiLayout.Column();
            scaffold.AddToClassList("ceui-scaffold");
            scaffold.style.flexGrow = 1;
            if (appBar != null)
                scaffold.Add(appBar);
            body.style.flexGrow = 1;
            body.style.minHeight = 0;
            scaffold.Add(body);
            if (footer != null)
                scaffold.Add(footer);
            BindAppearance(host, scaffold, theme => scaffold.style.backgroundColor = theme[UiColor.Surface]);
            return scaffold;
        }

        public static VisualElement AppBar(UiHost host, string title, VisualElement leading = null,
            VisualElement trailing = null)
        {
            var text = Text(host, title, UiTextRole.Title);
            text.style.flexGrow = 1;
            var bar = UiLayout.Row();
            bar.AddToClassList("ceui-app-bar");
            bar.style.minHeight = 56;
            bar.style.alignItems = Align.Center;
            bar.style.flexShrink = 0;
            bar.style.paddingLeft = 16;
            bar.style.paddingRight = 16;
            if (leading != null)
            {
                leading.style.marginRight = 16;
                bar.Add(leading);
            }
            bar.Add(text);
            if (trailing != null)
                bar.Add(trailing);
            BindAppearance(host, bar, theme => bar.style.backgroundColor = theme[UiColor.Surface]);
            return bar;
        }

        internal static void BindAppearance(UiHost host, VisualElement element, Action<UiTheme> paint)
        {
            void Refresh() => paint(host.Theme);
            void Attach(AttachToPanelEvent evt)
            {
                if (evt.target != element)
                    return;
                host.ThemeChanged += Refresh;
                Refresh();
            }

            void Detach(DetachFromPanelEvent evt)
            {
                if (evt.target == element)
                    host.ThemeChanged -= Refresh;
            }

            element.RegisterCallback<AttachToPanelEvent>(Attach);
            element.RegisterCallback<DetachFromPanelEvent>(Detach);
            Refresh();
        }

        private static float PointSize(UiTextRole role)
        {
            switch (role)
            {
                case UiTextRole.Title:
                    return 22;
                case UiTextRole.Headline:
                    return PilotTokens.DialogTitleSize;
                case UiTextRole.Label:
                    return PilotTokens.ButtonLabelSize;
                default:
                    return PilotTokens.DialogBodySize;
            }
        }

        private static UiColor CardSurface(UiCardVariant variant)
        {
            switch (variant)
            {
                case UiCardVariant.Filled:
                    return UiColor.SurfaceContainerHighest;
                case UiCardVariant.Outlined:
                    return UiColor.Surface;
                default:
                    return UiColor.SurfaceContainerLow;
            }
        }
    }
}
