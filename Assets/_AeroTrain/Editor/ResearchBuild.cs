using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace AeroTrain.Editor
{
    public static class ResearchBuild
    {
        public static void Windows()
        {
            string target = Environment.GetEnvironmentVariable("AEROTRAIN_BUILD_OUTPUT");
            string revision = Environment.GetEnvironmentVariable("AEROTRAIN_BUILD_REVISION");
            if (string.IsNullOrWhiteSpace(target) || !System.Text.RegularExpressions.Regex.IsMatch(revision ?? "", "^[0-9a-f]{40}$"))
                throw new InvalidOperationException("Set AEROTRAIN_BUILD_OUTPUT and the full AEROTRAIN_BUILD_REVISION.");
            const string asset = "Assets/_AeroTrain/Settings/Resources/ResearchBuildRevision.txt";
            if (File.Exists(asset) || File.Exists(asset + ".meta"))
                throw new IOException("Build stamp target already exists.");
            try
            {
                File.WriteAllText(asset, revision);
                AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceSynchronousImport);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target)));
                var build = BuildPipeline.BuildPlayer(EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
                    target, BuildTarget.StandaloneWindows64, BuildOptions.None);
                if (build.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException(build.summary.result + " errors=" + build.summary.totalErrors);
            }
            finally
            {
                if (File.Exists(asset) && !AssetDatabase.DeleteAsset(asset))
                {
                    File.Delete(asset);
                    if (File.Exists(asset + ".meta")) File.Delete(asset + ".meta");
                    AssetDatabase.Refresh();
                }
            }
        }
    }
}
