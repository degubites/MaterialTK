using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ceui.Runtime
{
    public static class UiFonts
    {
        public static Font CreateKoreanFont()
        {
            var installed = new HashSet<string>(Font.GetOSInstalledFontNames(), StringComparer.OrdinalIgnoreCase);
            foreach (var candidate in new[] { "Malgun Gothic", "Noto Sans CJK KR", "Noto Sans KR", "Apple SD Gothic Neo" })
            {
                if (!installed.Contains(candidate))
                    continue;
                var font = Font.CreateDynamicFontFromOSFont(candidate, 16);
                if (font != null && font.HasCharacter('설') && font.HasCharacter('정'))
                    return font;
                if (font != null)
                    UnityEngine.Object.Destroy(font);
            }
            return null;
        }
    }
}
