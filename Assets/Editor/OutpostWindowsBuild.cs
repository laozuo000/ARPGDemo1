using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class OutpostWindowsBuild
{
    [MenuItem("ARPG/构建 Windows 试玩版")]
    public static void Run() => Build("Builds/Windows", "Builds/Outpost-Windows.zip");

    [MenuItem("ARPG/验证并构建面试版")]
    public static void BuildInterview()
    {
        OutpostFeatureChecks.Run();
        CameraFeatureChecks.Run();
        CombatFeatureChecks.Run();
        Build("Builds/Interview", "Builds/Outpost-Interview-Windows.zip");
    }

    private static void Build(string folder, string archive)
    {
        string directory = Path.GetFullPath(folder);
        string output = Path.Combine(directory, "Outpost.exe");
        Directory.CreateDirectory(directory);
        PlayerSettings.productName = "夺回驿站";
        PlayerSettings.companyName = "OutpostDemo";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        BuildReport result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/MainMenu.unity", "Assets/Scenes/SampleScene.unity" },
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.CompressWithLz4HC
        });
        if (result.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("Windows build ended with " + result.summary.result);
        File.Copy("README.md", Path.Combine(directory, "README.md"), true);
        string licenses = Path.Combine(directory, "ThirdParty");
        Directory.CreateDirectory(licenses);
        File.Copy("Assets/CombatUI/Resources/OutpostFontLicense.txt", Path.Combine(licenses, "OutpostFontLicense.txt"), true);
        WriteArchive(directory, Path.GetFullPath(archive));
        Debug.Log($"OUTPOST_BUILD_OK {result.summary.totalSize} bytes at {output}");
    }

    private static void WriteArchive(string directory, string destination)
    {
        string pending = destination + ".tmp";
        using (var stream = File.Create(pending))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
            {
                string entry = file.Substring(directory.Length + 1).Replace('\\', '/');
                if (entry.Contains("DoNotShip") || entry.Contains("ButDontShipIt") || entry.EndsWith(".pdb"))
                    continue;
                archive.CreateEntryFromFile(file, entry, System.IO.Compression.CompressionLevel.Optimal);
            }
        }
        if (File.Exists(destination)) File.Replace(pending, destination, null);
        else File.Move(pending, destination);
    }
}

