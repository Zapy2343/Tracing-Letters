using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TracingMenuPreviews
{
    private const string Menu = "Tools/Meadow UI/Tracing/";

    private enum State { Page, Quiz, Answer, Result, Celebration, Turn, AnswerCelebration }

    [MenuItem(Menu + "Page")]
    private static void Page() => Preview(State.Page);

    [MenuItem(Menu + "Bubble quiz")]
    private static void Quiz() => Preview(State.Quiz);

    [MenuItem(Menu + "Correct answer")]
    private static void Answer() => Preview(State.Answer);

    [MenuItem(Menu + "Set complete")]
    private static void Result() => Preview(State.Result);

    [MenuItem(Menu + "Trace celebration")]
    private static void Celebrate() => Preview(State.Celebration);

    [MenuItem(Menu + "Answer celebration")]
    private static void CelebrateAnswer() => Preview(State.AnswerCelebration);

    [MenuItem(Menu + "Page turn")]
    private static void Turn() => Preview(State.Turn);

    [MenuItem(Menu + "Trace celebration", true)]
    [MenuItem(Menu + "Answer celebration", true)]
    [MenuItem(Menu + "Page turn", true)]
    [MenuItem(Menu + "Page", true)]
    [MenuItem(Menu + "Bubble quiz", true)]
    [MenuItem(Menu + "Correct answer", true)]
    [MenuItem(Menu + "Set complete", true)]
    private static bool Available() => !EditorApplication.isPlayingOrWillChangePlaymode &&
        SceneManager.GetActiveScene().path == "Assets/Scenes/Tracing Letter.unity";

    private static void Preview(State state)
    {
        var scene = SceneManager.GetActiveScene();
        var page = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<TracingPageView>(true))
            .FirstOrDefault(item => item != null);
        if (page == null) return;

        var view = new SerializedObject(page);
        var card = new SerializedObject(page.GetComponentInParent<Canvas>().GetComponentInChildren<TracingSetCompletionView>(true));

        bool answer = state == State.Answer || state == State.AnswerCelebration;
        bool quiz = state == State.Quiz;
        bool result = state == State.Result;

        var effects = new SerializedObject(page.GetComponentInParent<Canvas>().GetComponentInChildren<TracingFXManager>(true));
        SelectEffect(effects, "traceCelebration", state == State.Celebration);
        SelectEffect(effects, "answerCelebration", state == State.AnswerCelebration);
        SelectEffect(effects, "pageTurn", state == State.Turn);

        Toggle(view, "ribbon", !answer && !result);
        Toggle(view, "quizPreview", quiz);
        Toggle(view, "stationery", !quiz);
        Label(view, "prompt", view.FindProperty(quiz ? "quizPrompt" : state == State.Celebration ? "praise" : "letterPrompt").stringValue);
        Toggle(card, "overlay", answer || result);
        Toggle(card, "answerPanel", !result);
        Toggle(card, "resultPanel", result);
        Label(card, "buttonLabel", result ? "Back to menu" : "Next");
        Undo.SetCurrentGroupName("Preview tracing screen");
    }

    private static void SelectEffect(SerializedObject effects, string property, bool show)
    {
        var animation = effects.FindProperty(property).objectReferenceValue as Animation;
        if (animation == null) return;
        Toggle(effects, property, show);
        if (show) Selection.activeGameObject = animation.gameObject;
    }

    private static void Toggle(SerializedObject source, string property, bool show)
    {
        var target = source.FindProperty(property).objectReferenceValue;
        var obj = target is Component component ? component.gameObject : (GameObject)target;
        if (obj.activeSelf == show) return;
        Undo.RecordObject(obj, "Preview tracing screen");
        obj.SetActive(show);
    }

    private static void Label(SerializedObject source, string property, string value)
    {
        var label = (TMP_Text)source.FindProperty(property).objectReferenceValue;
        if (label.text == value) return;
        Undo.RecordObject(label, "Preview tracing screen");
        label.text = value;
    }
}
