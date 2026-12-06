using System;
using UnityEngine;

namespace Ceui.Runtime
{
    public enum UiDensity
    {
        Comfortable,
        Compact,
    }

    public sealed class UiTheme
    {
        private readonly Color32[] palette;

        public UiTheme(bool dark = false, UiDensity density = UiDensity.Comfortable,
            bool reducedMotion = false, float textScale = 1f, Font font = null)
            : this(dark ? PilotTokens.DarkPalette() : PilotTokens.LightPalette(),
                dark, density, reducedMotion, textScale, font)
        {
        }

        private UiTheme(Color32[] palette, bool dark, UiDensity density,
            bool reducedMotion, float textScale, Font font)
        {
            if (float.IsNaN(textScale) || float.IsInfinity(textScale) || textScale <= 0)
                throw new ArgumentOutOfRangeException(nameof(textScale));

            this.palette = palette;
            Dark = dark;
            Density = density;
            ReducedMotion = reducedMotion;
            TextScale = textScale;
            Font = font;
        }

        public bool Dark { get; }
        public UiDensity Density { get; }
        public bool ReducedMotion { get; }
        public float TextScale { get; }
        public Font Font { get; }
        public Color this[UiColor role] => palette[(int)role];

        public UiTheme WithColor(UiColor role, Color32 color)
        {
            var next = (Color32[])palette.Clone();
            next[(int)role] = color;
            return new UiTheme(next, Dark, Density, ReducedMotion, TextScale, Font);
        }

        internal static Color WithAlpha(Color color, float alpha)
        {
            color.a *= alpha;
            return color;
        }
    }
}
