using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

internal static class WorldSetup
{
    const string Base = "Assets/FormosaMeridian/Scenes/";
    const string World = Base + "Touqian.unity", Type = Base + "Typography.unity";
    const string OpenMenu = "Formosa Meridian/Phase 01/Open World";
    const string TypeMenu = "Formosa Meridian/Phase 01/Open Typography";
    const string BuildMenu = "Formosa Meridian/Phase 01/Build Mac World";

    const string Roads = Base + "Roads.unity";
    const string RoadMenu = "Formosa Meridian/Phase 02/Open Roads";
    const string RoadBuild = "Formosa Meridian/Phase 02/Build Mac Roads";
    const string Review = "Formosa Meridian/Phase 02/Build and Review Mac";

    const string Traffic = Base + "Traffic.unity";
    const string TrafficMenu = "Formosa Meridian/Phase 03/Open Traffic";
    const string TrafficBuild = "Formosa Meridian/Phase 03/Build Mac Traffic";
    const string TrafficTest = "Formosa Meridian/Phase 03/Build Mac Playtest";
    const string TrafficReview = "Formosa Meridian/Phase 03/Build and Review Mac";

    const string Taipei = Base + "Taipei.unity";
    const string TaipeiMenu = "Formosa Meridian/Phase 03/Open Taipei";

    [MenuItem(TaipeiMenu)]
    static void OpenTaipei() => Open(Taipei);

    [MenuItem(TaipeiMenu, true)]
    [MenuItem(TrafficMenu, true)]
    [MenuItem(TrafficBuild, true)]
    [MenuItem(TrafficReview, true)]
    [MenuItem(TrafficTest, true)]
    [MenuItem(RoadMenu, true)]
    [MenuItem(RoadBuild, true)]
    [MenuItem(Review, true)]
    [MenuItem(OpenMenu, true)]
    [MenuItem(TypeMenu, true)]
    [MenuItem(BuildMenu, true)]
    static bool Ready() => !EditorApplication.isPlayingOrWillChangePlaymode &&
        !EditorApplication.isCompiling && !BuildPipeline.isBuildingPlayer;

    [MenuItem(OpenMenu)]
    static void OpenWorld() => Open(World);

    [MenuItem(TypeMenu)]
    static void OpenType() => Open(Type);

    static void Open(string path)
    {
        if (Ready() && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(path);
    }

    [MenuItem(BuildMenu)]
    static void Build() => BuildPlayer("Formosa Meridian World",PlayerMode.Release,World,Type);

    [MenuItem(TrafficMenu)]
    static void OpenTraffic() => Open(Traffic);

    [MenuItem(TrafficBuild)]
    static void BuildTraffic() => BuildPlayer("Formosa Meridian",PlayerMode.Release,Traffic);

    [MenuItem(TrafficTest)]
    static void TestTraffic() => BuildPlayer("Formosa Meridian Playtest",PlayerMode.Playtest,Traffic);

    [MenuItem(TrafficReview)]
    static void ReviewTraffic() => BuildPlayer("Formosa Meridian Playtest",PlayerMode.Review,Traffic);

    [MenuItem(RoadMenu)]
    static void OpenRoads() => Open(Roads);

    [MenuItem(RoadBuild)]
    static void BuildRoads() => BuildPlayer("Formosa Meridian Roads",PlayerMode.Release,Roads);

    [MenuItem(Review)]
    static void ReviewRoads() => BuildPlayer("Formosa Meridian Roads",PlayerMode.Review,Roads);

    enum PlayerMode { Release, Playtest, Review }

    static void BuildPlayer(string name,PlayerMode mode,params string[] scenes)
    {
        if (!Ready() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneOSX)
            throw new InvalidOperationException("Switch the active build target to macOS first.");
        EditorUserBuildSettings.SetPlatformSettings("Standalone","OSXUniversal","Architecture","ARM64");
        if (mode==PlayerMode.Review && Application.platform!=RuntimePlatform.OSXEditor)
            throw new InvalidOperationException("Launch the review from the macOS Editor.");
        string output = "Builds/macOS/"+name+".app";
        Directory.CreateDirectory("Builds/macOS");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = scenes,
            target = BuildTarget.StandaloneOSX,
            locationPathName = output,
            extraScriptingDefines = mode!=PlayerMode.Release
                ? new[] { "FORMOSA_MERIDIAN_TEST_TOOLS" } : Array.Empty<string>(),
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException(report.summary.result.ToString());
        Debug.Log("Built " + output);
        if (mode==PlayerMode.Review)
        {
            string flag=scenes[0]==Traffic ? "-trafficReview" : "-roadsReview";
            var start = new System.Diagnostics.ProcessStartInfo("/usr/bin/open",
                "-n \""+Path.GetFullPath(output)+"\" --args "+flag) { UseShellExecute=false };
            using (System.Diagnostics.Process.Start(start)) { }
            return;
        }
        EditorUtility.RevealInFinder(Path.GetFullPath(output));
    }
}
