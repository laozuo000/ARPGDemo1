using System;
using UnityEngine;

public static class GameUIFont
{
    public static Font Acquire(int size, out bool ownsFont)
    {
        string[] installed = Font.GetOSInstalledFontNames();
        foreach (string family in new[] { "Microsoft YaHei", "Microsoft YaHei UI", "PingFang SC", "Noto Sans CJK SC", "SimHei" })
        {
            if (Array.IndexOf(installed, family) < 0) continue;
            Font font = Font.CreateDynamicFontFromOSFont(family, size);
            if (font == null) continue;
            ownsFont = true;
            return font;
        }

        // 资源字体由多个面板共享。只有从系统字体临时创建的 Font 才随面板释放。
        ownsFont = false;
        return Resources.Load<Font>("OutpostSans");
    }
}
