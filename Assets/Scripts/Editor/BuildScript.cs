using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace NetProto.EditorTools
{
    /// <summary>CI/batch entry points: -executeMethod NetProto.EditorTools.BuildScript.BuildWindows</summary>
    public static class BuildScript
    {
        public static void BuildWindows()
        {
            ProjectSetup.SetupAll();
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = "Builds/NetProto.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception($"Build failed: {report.summary.result}");
        }
    }
}
