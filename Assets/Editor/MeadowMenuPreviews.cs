using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Preview the actual scene objects. Startup visibility and game data stay unchanged.
internal static class MeadowMenuPreviews
{
    private const string Menu = "Tools/Meadow UI/";
    private enum Screen { Home, Settings, Question, Report, RemoveAds }

    [MenuItem(Menu + "Home")]
    private static void Home() => Show(Screen.Home);

    [MenuItem(Menu + "Settings")]
    private static void Settings() => Show(Screen.Settings);

    [MenuItem(Menu + "Parents - Question")]
    private static void Question() => Show(Screen.Question);

    [MenuItem(Menu + "Parents - Progress")]
    private static void Report() => Show(Screen.Report);

    [MenuItem(Menu + "Remove Ads")]
    private static void RemoveAds() => Show(Screen.RemoveAds);

    [MenuItem(Menu + "Home", true)]
    [MenuItem(Menu + "Settings", true)]
    [MenuItem(Menu + "Parents - Question", true)]
    [MenuItem(Menu + "Parents - Progress", true)]
    [MenuItem(Menu + "Remove Ads", true)]
    private static bool CanPreview() =>
        !EditorApplication.isPlayingOrWillChangePlaymode &&
        SceneManager.GetActiveScene().path == "Assets/Scenes/MainScreen.unity";

    private static void Show(Screen screen)
    {
        var roots = SceneManager.GetActiveScene().GetRootGameObjects();
        var home = roots.Single(root => root.TryGetComponent<SettingsMenuController>(out _));
        var parents = roots.Single(root => root.TryGetComponent<ParentMathQuestionGate>(out _));
        var ads = roots.Single(root => root.name == "Remove Ads Menu Canvas");
        var settings = home.transform.Find("Settings panel").gameObject;
        var question = parents.transform.Find("Question Panel").gameObject;
        var report = parents.GetComponentInChildren<ProgressStatsDisplay>(true).gameObject;
        bool viewingParents = screen == Screen.Question || screen == Screen.Report;
        var canvas = viewingParents ? parents : screen == Screen.RemoveAds ? ads : home;

        const string undo = "Preview meadow menu";
        Undo.RecordObjects(roots.Where(root => root.TryGetComponent<CanvasGroupToggle>(out _))
            .Select(root => root.GetComponent<CanvasGroup>()).ToArray(), undo);
        Undo.RecordObjects(new Object[] { settings, question, report }, undo);
        canvas.GetComponent<CanvasGroupToggle>().Show();
        settings.SetActive(screen == Screen.Settings);
        report.SetActive(screen == Screen.Report);
        question.SetActive(screen != Screen.Report);
        Selection.activeGameObject = screen == Screen.Settings ? settings :
            viewingParents ? (screen == Screen.Report ? report : question) : canvas;
        SceneView.RepaintAll();
    }
}
