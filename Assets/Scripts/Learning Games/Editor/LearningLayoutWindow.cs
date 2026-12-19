using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Page = LearningGamesApp.LayoutPage;

[CustomEditor(typeof(LearningGamesApp))]
public class LearningGamesInspector : Editor
{
    public override void OnInspectorGUI()
    {
        if (GUILayout.Button("Edit learning game layouts", GUILayout.Height(32)))
            LearningLayoutWindow.Open();
        DrawDefaultInspector();
    }
}

public class LearningLayoutWindow : EditorWindow
{
    [SerializeField] private Page page;
    [SerializeField] private LearningGameKind game = LearningGameKind.BeforeAfter;
    [SerializeField] private LearningSetId set = LearningSetId.Uppercase;
    [SerializeField] private int variant;
    private Vector2 scroll;
    private string status;

    [InitializeOnLoadMethod]
    private static void RegisterScenePreview()
    {
        EditorSceneManager.sceneOpened += (scene, mode) =>
        {
            if (scene.path != "Assets/Scenes/Learning Games.unity" ||
                mode != OpenSceneMode.Single || Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorApplication.delayCall += () =>
            {
                if (!scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
                var app = FindAnyObjectByType<LearningGamesApp>();
                if (app != null && app.gameObject.scene == scene && !app.HasLayoutPreview)
                    app.PreviewLayout(Page.Hub, LearningGameKind.Jigsaw, LearningSetId.Uppercase, 0);
            };
        };
    }

    [MenuItem("Tools/Meadow UI/Learning games/Edit layouts", false, 1)]
    public static void Open()
    {
        var window = GetWindow<LearningLayoutWindow>("Game layouts");
        window.minSize = new Vector2(320, 360);
        var app = FindAnyObjectByType<LearningGamesApp>();
        if (app != null && !app.HasLayoutPreview && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            window.page = Page.Hub;
            app.PreviewLayout(Page.Hub, window.game, window.set, 0);
        }
    }

    private void OnGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorGUILayout.HelpBox("Stop Play Mode to edit layouts.", MessageType.Info);
            return;
        }
        var app = FindAnyObjectByType<LearningGamesApp>();
        if (app == null)
        {
            if (GUILayout.Button("Open Learning Games scene") && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene("Assets/Scenes/Learning Games.unity");
                Open();
            }
            return;
        }
        if (app.Content == null)
        {
            EditorGUILayout.HelpBox("Assign LearningGamesContent to Learning Games in the Inspector.", MessageType.Warning);
            return;
        }
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("Learning Games", EditorStyles.boldLabel);
        page = (Page)EditorGUILayout.EnumPopup("Screen", page);
        if (page == Page.Game || page == Page.Sets)
        {
            var next = (LearningGameKind)EditorGUILayout.EnumPopup("Game", game);
            if (next != game) variant = 0;
            game = next;
        }
        bool levels = page == Page.BubbleLevels || (page == Page.Game && game == LearningGameKind.ClassicBubblePop);
        bool valid = page != Page.Sets || LearningGamesApp.GameUsesSets(game);
        if (!valid) EditorGUILayout.HelpBox("This game opens directly. Select Game to edit it.", MessageType.Info);
        if (levels || (page == Page.Game && LearningGamesApp.GameUsesSets(game)))
        {
            var sets = app.SetsFor(levels ? LearningGameKind.ClassicBubblePop : game);
            if (levels) sets.RemoveAll(s => s.id == LearningSetId.KaKha);
            if (sets.Count == 0) valid = false;
            else
            {
                int index = Mathf.Max(0, sets.FindIndex(s => s.id == set));
                index = EditorGUILayout.Popup("Example set", index, sets.Select(s => s.title).ToArray());
                set = sets[index].id;
            }
        }
        if (levels)
            EditorGUILayout.HelpBox("The original Ka Kha level menu lives in MainScreen. Edit the Bubble POP scene for the pop game itself.", MessageType.Info);
        if (page == Page.Game)
        {
            string[] choices = Variants(game);
            if (choices != null)
                variant = EditorGUILayout.Popup("Example", Mathf.Clamp(variant, 0, choices.Length - 1), choices);
            else variant = 0;
        }
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(!valid))
        {
            if (GUILayout.Button("Show layout", GUILayout.Height(30)))
            {
                if (app.HasLayoutPreview && app.LayoutChanged() &&
                    !EditorUtility.DisplayDialog("Unsaved layout", "Discard the current edits and load the selected layout?", "Discard", "Cancel"))
                {
                    EditorGUILayout.EndScrollView();
                    return;
                }
                app.PreviewLayout(levels ? Page.BubbleLevels : page, game, set, variant);
                status = null;
                Selection.activeTransform = app.PreviewRoot;
                SceneView.RepaintAll();
            }
        }
        EditorGUILayout.HelpBox("Expand Learning layout preview in the Hierarchy. Edit existing RectTransforms, colors, sprites, fonts, alignment and labels. Use Max Size for auto-sized text. Save before changing layouts or entering Play Mode.", MessageType.Info);
        using (new EditorGUI.DisabledScope(!app.HasLayoutPreview))
        {
            if (GUILayout.Button("Select preview in Hierarchy")) Selection.activeTransform = app.PreviewRoot;
            if (GUILayout.Button("Save layout changes", GUILayout.Height(32)))
                status = "Saved changes to " + app.SaveLayout() + " elements.";
            if (GUILayout.Button("Close preview") && (!app.LayoutChanged() ||
                EditorUtility.DisplayDialog("Unsaved layout", "Discard unsaved layout changes?", "Discard", "Cancel")))
            {
                app.ClearPreview();
                status = null;
            }
        }
        if (GUILayout.Button("Edit shared sprites, sounds and content")) Selection.activeObject = app.Content;
        if (GUILayout.Button("Reset selected layout element"))
        {
            status = app.ResetElement(Selection.activeTransform)
                ? "Reset saved edits. Reload the layout to see the defaults."
                : "Select a preview element with saved changes.";
        }
        if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.Info);
        EditorGUILayout.HelpBox("The toolbar and background are shared. Examples show generated game states. Keep object names and hierarchy unchanged. Gameplay controls moving elements and live scores.", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private static string[] Variants(LearningGameKind kind)
    {
        switch (kind)
        {
            case LearningGameKind.BeforeAfter: return new[] { "Before", "After", "Between" };
            case LearningGameKind.ShapeTracing: return new[] { "Line", "Standing Line", "Circle", "Square", "Triangle", "Zigzag", "Rectangle", "Wave", "Diamond", "Oval", "Heart", "Star", "Spiral" };
            case LearningGameKind.Jigsaw: return new[] { "Four pieces", "Four pieces, second palette", "Nine pieces" };
            case LearningGameKind.MemoryCards: return new[] { "Three pairs", "Four pairs", "Six pairs" };
            case LearningGameKind.CasePairs: return new[] { "Four pairs", "Four pairs, second round", "Five pairs" };
            case LearningGameKind.CountAndTap: return new[] { "Counting", "Choose the answer" };
            case LearningGameKind.SoundMatch: return new[] { "Three choices", "Four choices" };
            default: return null;
        }
    }
}
