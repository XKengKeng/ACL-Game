using System;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class CapstoneBuild
{
    [MenuItem("Tools/Pulse/Build Windows Player")]
    public static void Windows()
    {
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { "Assets/Scenes/RhythmPrototype.unity" },
            locationPathName = "Builds/Windows/Pulse.exe",
            target = BuildTarget.StandaloneWindows64
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Windows build ended with {report.summary.result}.");
    }
}
