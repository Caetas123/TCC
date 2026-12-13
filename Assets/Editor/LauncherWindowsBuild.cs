using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

public static class LauncherWindowsBuild
{
    public static void Build()
    {
        string output = Environment.GetEnvironmentVariable("TLT_UNITY_OUTPUT");
        string[] args = Environment.GetCommandLineArgs();
        int outputArgument = Array.IndexOf(args, "-tltOutput");
        if (outputArgument >= 0 && outputArgument + 1 < args.Length)
            output = args[outputArgument + 1];
        if (string.IsNullOrWhiteSpace(output))
            throw new BuildFailedException("Set TLT_UNITY_OUTPUT to the Windows player output directory.");

        string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled)
            .Select(scene => scene.path).ToArray();
        if (scenes.Length == 0)
            throw new BuildFailedException("No enabled game scenes were found.");

        Directory.CreateDirectory(output);
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(output, "The Last Teacher.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("Windows player build failed: " + report.summary.result);
    }
}
