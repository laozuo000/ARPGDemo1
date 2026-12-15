using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>独立于关卡进度保存本机的音量和显示偏好。</summary>
public static class GameSettings
{
    [Serializable]
    private sealed class Options
    {
        public float volume = 1f;
        public int width;
        public int height;
        public bool fullscreen;
    }

    private static Options options = new();
    private static bool dirty;
    private static string SettingsPath => Path.Combine(Application.persistentDataPath, "outpost-settings-v1.json");

    private static readonly Vector2Int[] CommonSizes =
    {
        new(960, 540), new(1024, 576), new(1024, 768), new(1280, 720), new(1280, 800),
        new(1366, 768), new(1440, 900), new(1600, 900), new(1920, 1080), new(1920, 1200),
        new(2560, 1440), new(2560, 1600), new(3440, 1440), new(3840, 2160)
    };

    public static void Load()
    {
        options = new Options();
        dirty = false;
        try
        {
            if (File.Exists(SettingsPath))
                JsonUtility.FromJsonOverwrite(File.ReadAllText(SettingsPath), options);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
        {
            options = new Options();
            Debug.LogWarning($"无法读取设置，已使用默认值。{ex.Message}");
        }
        AudioListener.volume = Mathf.Clamp01(options.volume);
        if (HasDisplayArguments()) return;
        var size = new Vector2Int(options.width, options.height);
        // 更换显示器后，保留当前可用画面，避免恢复一个超出新桌面的窗口。
        if (!FitsDisplay(size, DesktopSize())) return;
        SetDisplay(size, options.fullscreen);
    }

    private static bool HasDisplayArguments()
    {
        foreach (string argument in Environment.GetCommandLineArgs())
        {
            switch (argument.ToLowerInvariant())
            {
                case "-screen-width":
                case "-screen-height":
                case "-screen-fullscreen":
                case "-window-mode":
                case "-parenthwnd":
                    return true;
            }
        }
        return false;
    }

    public static void SetVolume(float volume)
    {
        AudioListener.volume = Mathf.Clamp01(volume);
        options.volume = AudioListener.volume;
        dirty = true;
    }

    public static bool Save()
    {
        if (!dirty) return true;
        string path = SettingsPath;
        string temp = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(temp, JsonUtility.ToJson(options, true));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            dirty = false;
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            Debug.LogWarning($"设置仅在本次游戏中生效。{ex.Message}");
            return false;
        }
    }

    public static List<Vector2Int> AvailableResolutions()
    {
        var desktop = DesktopSize();
        var sizes = new HashSet<Vector2Int> { new(Screen.width, Screen.height) };
        foreach (Resolution mode in Screen.resolutions)
        {
            var size = new Vector2Int(mode.width, mode.height);
            if (FitsDisplay(size, desktop)) sizes.Add(size);
        }
        foreach (var size in CommonSizes)
            if (FitsDisplay(size, desktop)) sizes.Add(size);

        var result = new List<Vector2Int>(sizes);
        result.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        return result;
    }

    private static Vector2Int DesktopSize()
    {
        Resolution mode = Screen.currentResolution;
        return new Vector2Int(Mathf.Max(mode.width, Screen.width), Mathf.Max(mode.height, Screen.height));
    }

    private static bool FitsDisplay(Vector2Int size, Vector2Int desktop) =>
        size.x >= 800 && size.y >= 450 && size.x <= desktop.x && size.y <= desktop.y;

    public static bool ApplyDisplay(Vector2Int size, bool fullscreen)
    {
        SetDisplay(size, fullscreen);
        options.width = size.x;
        options.height = size.y;
        options.fullscreen = fullscreen;
        dirty = true;
        return Save();
    }

    private static void SetDisplay(Vector2Int size, bool fullscreen)
    {
        if (Screen.width == size.x && Screen.height == size.y && Screen.fullScreen == fullscreen) return;
        Screen.SetResolution(size.x, size.y, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }
}
