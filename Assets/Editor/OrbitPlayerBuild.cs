using UnityEditor;
using UnityEditor.Build.Reporting;

public static class OrbitPlayerBuild
{
    [MenuItem("Tools/Blackhole/Build Windows capture player")]
    public static void Build()
    {
        var report = BuildPipeline.BuildPlayer(new[] { "Assets/Scenes/SampleScene.unity" },
            "Builds/Orbit/Orbit.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded)
            throw new System.InvalidOperationException(report.summary.result.ToString());
    }
}
