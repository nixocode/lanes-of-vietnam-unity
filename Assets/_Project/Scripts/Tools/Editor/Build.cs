using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace LanesOfVietnam.Tools
{
    /// <summary>
    /// WebGL builds from the command line, and the size report PLAN §2 is
    /// judged against.
    ///
    /// <code>
    /// tools/unity.sh -nographics -executeMethod LanesOfVietnam.Tools.Build.WebGL
    /// tools/unity.sh -nographics -executeMethod LanesOfVietnam.Tools.Build.WebGL -lovScene Assets/_Project/Scenes/Main.unity -lovOut Builds/web -lovDev
    /// tools/unity.sh -nographics -executeMethod LanesOfVietnam.Tools.Build.EmptyFloor
    /// </code>
    ///
    /// Every build prints each file it produced and the total, and writes the
    /// same numbers to <c>size.json</c> beside the build, so a size claim is a
    /// file anyone can read rather than a number someone remembers.
    /// </summary>
    public static class Build
    {
        public const string MainScene = "Assets/_Project/Scenes/Main.unity";
        public const string EmptyScene = "Assets/_Project/Scenes/Empty.unity";

        /// <summary>
        /// PLAN §10 step 0: the size of an empty URP scene, which is the floor
        /// every other build is measured against. Whatever this costs is the
        /// engine, not the game.
        /// </summary>
        public static void EmptyFloor()
        {
            MakeEmptyScene();
            Run(EmptyScene, "Builds/empty-floor", development: false);
        }

        /// <summary>
        /// PLAN §12.9: what each engine module costs once something uses it.
        /// Builds the empty scene once per <c>LOV_PROBE_*</c> define (see
        /// <c>View/Diagnostics/ModuleProbe.cs</c>) and prints each against the
        /// probe-free floor. <c>-lovProbes a,b,c</c> picks the variants.
        /// </summary>
        public static void ModuleDeltas()
        {
            MakeEmptyScene();
            var target = UnityEditor.Build.NamedBuildTarget.WebGL;
            string saved = PlayerSettings.GetScriptingDefineSymbols(target);
            var variants = (Arg("-lovProbes") ?? "NONE,PARTICLES,TERRAIN,ASSETBUNDLE,ANIMATION,ALL").Split(',');
            var sizes = new System.Collections.Generic.Dictionary<string, long>();
            try
            {
                foreach (var v in variants)
                {
                    string def = v == "NONE" ? "" : "LOV_PROBE_" + v;
                    PlayerSettings.SetScriptingDefineSymbols(target, string.IsNullOrEmpty(saved) ? def : (def == "" ? saved : saved + ";" + def));
                    string outDir = $"Builds/probe-{v.ToLowerInvariant()}";
                    Run(EmptyScene, outDir, development: false);
                    var initial = Directory.GetFiles(Path.Combine(outDir, "Build")).Sum(f => new FileInfo(f).Length);
                    sizes[v] = initial;
                }
            }
            finally
            {
                PlayerSettings.SetScriptingDefineSymbols(target, saved);
            }
            long floor = sizes.TryGetValue("NONE", out long f0) ? f0 : 0;
            foreach (var kv in sizes)
            {
                Debug.Log($"[LOV] module {kv.Key,-12} initial {kv.Value / 1048576.0:F2} MB   delta {(kv.Value - floor) / 1048576.0:+0.00;-0.00} MB");
            }
        }

        public static void WebGL()
        {
            string scene = Arg("-lovScene") ?? MainScene;
            string outDir = Arg("-lovOut") ?? "Builds/web";
            bool dev = Environment.GetCommandLineArgs().Contains("-lovDev");
            // The game's scene is made by SceneBuilder from what is on disk, every time: built from the scene file as
            // it last happened to be saved, a build was whatever game that was. (On 2026-10-14 the saved one was
            // playtest 7's, and a build from it measured 5 MB lighter and half a millisecond faster than the game.)
            if (scene == MainScene) SceneBuilder.BuildMain();
            Run(scene, outDir, dev);
        }

        private static void Run(string scene, string outDir, bool development)
        {
            if (!File.Exists(scene)) Fail($"no scene at {scene}");
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
            // The game fills the window (Assets/WebGLTemplates/Lanes): on the stock
            // template's 960x600 island a trackpad scrolled the page, not the camera.
            PlayerSettings.WebGL.template = "PROJECT:Lanes";
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { scene },
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = development ? BuildOptions.Development : BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            if (s.result != BuildResult.Succeeded)
            {
                Fail($"build {s.result}: {s.totalErrors} errors — see the log");
            }
            Bundles(outDir);
            Report(outDir, scene, s);
        }

        /// <summary>
        /// Each theatre's own art in a bundle beside the build, StreamingAssets/Theatres/&lt;name&gt;, fetched when one of its
        /// maps is chosen (PLAN §12.82; SceneBuilder makes the TheatreArt, View/Theatre.cs fetches it). LZMA, the smallest
        /// to fetch: it is unpacked once as it loads.
        /// </summary>
        private static void Bundles(string outDir)
        {
            var arts = AssetDatabase.FindAssets("t:TheatreArt", new[] { "Assets/_Project/Art/Theatres" }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            if (arts.Length == 0) return;
            var builds = arts.Select(p => new AssetBundleBuild
            {
                assetBundleName = Path.GetFileNameWithoutExtension(p),
                assetNames = new[] { p },
                addressableNames = new[] { LanesOfVietnam.View.TheatreArt.AssetName },
            }).ToArray();
            const string tmp = "Library/LovBundles";
            Directory.CreateDirectory(tmp);
            var manifest = BuildPipeline.BuildAssetBundles(tmp, builds, BuildAssetBundleOptions.None, BuildTarget.WebGL);
            if (manifest == null) Fail("the theatres' bundles did not build");
            string dest = Path.Combine(outDir, "StreamingAssets", LanesOfVietnam.View.TheatreArt.Folder);
            Directory.CreateDirectory(dest);
            foreach (var b in builds)
            {
                File.Copy(Path.Combine(tmp, b.assetBundleName), Path.Combine(dest, b.assetBundleName), true);
                Debug.Log($"[LOV] build   bundle {b.assetBundleName}: {new FileInfo(Path.Combine(dest, b.assetBundleName)).Length / 1048576.0:F2} MB");
            }
        }

        /// <summary>Print and save every file's size. Compressed, because that is the download.</summary>
        private static void Report(string outDir, string scene, BuildSummary s)
        {
            var files = Directory.GetFiles(outDir, "*", SearchOption.AllDirectories)
                                 .Select(f => new FileInfo(f))
                                 .OrderByDescending(f => f.Length)
                                 .ToArray();
            long total = files.Sum(f => f.Length);
            // What a browser must fetch before the first frame: the loader and
            // the three compressed payloads. Everything else (template art,
            // streamed content) is outside that.
            long initial = files.Where(f => f.DirectoryName.EndsWith("Build"))
                                .Sum(f => f.Length);

            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append($"  \"scene\": \"{scene}\",\n");
            sb.Append($"  \"built\": \"{DateTime.UtcNow:O}\",\n");
            sb.Append($"  \"unity\": \"{Application.unityVersion}\",\n");
            sb.Append($"  \"buildSeconds\": {s.totalTime.TotalSeconds:F1},\n");
            sb.Append($"  \"initialBytes\": {initial},\n");
            sb.Append($"  \"totalBytes\": {total},\n");
            sb.Append("  \"files\": {\n");
            for (int i = 0; i < files.Length; i++)
            {
                string rel = Path.GetRelativePath(outDir, files[i].FullName).Replace('\\', '/');
                sb.Append($"    \"{rel}\": {files[i].Length}{(i < files.Length - 1 ? "," : "")}\n");
                Debug.Log($"[LOV] build   {files[i].Length / 1048576.0,8:F2} MB  {rel}");
            }
            sb.Append("  }\n}\n");
            File.WriteAllText(Path.Combine(outDir, "size.json"), sb.ToString());
            Debug.Log($"[LOV] build   initial {initial / 1048576.0:F2} MB, total {total / 1048576.0:F2} MB, "
                      + $"{s.totalTime.TotalSeconds:F0} s — {outDir}/size.json");
        }

        /// <summary>A camera and a light, nothing else. The floor.</summary>
        private static void MakeEmptyScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(EmptyScene));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(UniversalAdditionalCameraData));
            cam.tag = "MainCamera";
            var sun = new GameObject("Sun", typeof(Light));
            sun.GetComponent<Light>().type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(50, -30, 0);
            EditorSceneManager.SaveScene(scene, EmptyScene);
        }

        internal static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        internal static void Fail(string why)
        {
            Debug.LogError($"[LOV] {why}");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            throw new Exception(why);
        }
    }
}
