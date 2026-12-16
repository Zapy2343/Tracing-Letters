using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor helpers for the Learning Games:
/// - Tools > Learning Games > Rebuild Content: fills Assets/Resources/LearningGamesContent.asset from the existing
///   tracing data (letter sounds) and Design sprites for every set.
/// - Tools > Learning Games > Add Scene To Build Settings.
/// On editor load it also repairs the content asset if it is missing or has empty slots.
/// </summary>
[InitializeOnLoad]
public static class LearningGamesSetup
{
    public const string ContentPath = "Assets/Resources/LearningGamesContent.asset";
    public const string ScenePath = "Assets/Scenes/Learning Games.unity";

    static LearningGamesSetup()
    {
        EditorApplication.delayCall += AutoCheck;
    }

    private static void AutoCheck()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        LearningGamesContent content = AssetDatabase.LoadAssetAtPath<LearningGamesContent>(ContentPath);
        if (content == null || NeedsRepair(content))
        {
            Debug.Log("Learning Games: building content asset at " + ContentPath);
            RebuildContent();
        }

        AddSceneToBuildSettings(false);
    }

    private static bool NeedsRepair(LearningGamesContent content)
    {
        if (content.sets == null || content.sets.Count < 6) return true;
        foreach (LearningSet set in content.sets)
        {
            if (set == null || set.items == null || set.items.Count == 0) return true;
            if (set.items.Any(i => i == null || i.glyph == null)) return true;
        }

        return false;
    }

    [MenuItem("Tools/Learning Games/Rebuild Content")]
    public static void RebuildContent()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");

        LearningGamesContent content = AssetDatabase.LoadAssetAtPath<LearningGamesContent>(ContentPath);
        bool created = false;
        if (content == null)
        {
            content = ScriptableObject.CreateInstance<LearningGamesContent>();
            created = true;
        }

        content.sets = new List<LearningSet>
        {
            BuildKaKha(),
            BuildFromFolder(LearningSetId.NepaliVowels, "Vowels", new Color(0.66f, 0.52f, 1f), "Assets/Scriptable Data/Nepali Vowels", "Assets/Sprites/Nepali Vowels", null, false),
            BuildFromFolder(LearningSetId.Uppercase, "ABC", new Color(1f, 0.6f, 0.45f), "Assets/Scriptable Data/English Letters", "Assets/Sprites/English Letters", "Upper_", false),
            BuildFromFolder(LearningSetId.Lowercase, "abc", new Color(0.38f, 0.7f, 1f), "Assets/Scriptable Data/English Letters", "Assets/Sprites/English Letters", "Lower_", false),
            BuildFromFolder(LearningSetId.EnglishDigits, "123", new Color(0.45f, 0.8f, 0.45f), "Assets/Scriptable Data/Tracing Digits", "Assets/Sprites/Tracing Digits", "Western_", true),
            BuildFromFolder(LearningSetId.NepaliDigits, "Nepali 123", new Color(1f, 0.72f, 0.3f), "Assets/Scriptable Data/Tracing Digits", "Assets/Sprites/Tracing Digits", "Nepali_", true)
        };

        content.font = Load<TMP_FontAsset>("Assets/GUIPackCartoon/Demo/Fonts/LilitaOne - Regular SDF.asset") ?? content.font;
        content.backButtonSprite = LoadSprite("Assets/GUIPackCartoon/Demo/Sprites/Buttons/Circles/Blue.png") ?? content.backButtonSprite;
        content.starSprite = LoadSprite("Assets/GUIPackCartoon/Demo/Sprites/Icons/Icons Colored/Stars/Star Yellow.png") ?? content.starSprite;
        if (content.backgroundSprite == null) content.backgroundSprite = LoadSprite("Assets/Sprites/Himalayan Meadow.png");
        if (content.ribbon == null) content.ribbon = LoadSprite("Assets/GUIPackCartoon/Demo/Sprites/Backgrounds/Popup/Headline - Flag.png");
        if (content.arrow == null) content.arrow = LoadSprite("Assets/GUIPackCartoon/Demo/Sprites/Icons/Icons White/Arrows/Arrow - Left (Line).png");
        if (content.bubble == null) content.bubble = LoadSprite("Assets/Sprites/Meadow Bubble.png");
        var icons = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/More Games Icons.png").OfType<Sprite>().ToArray();
        int count = System.Enum.GetValues(typeof(LearningGameKind)).Length;
        if (content.gameIcons == null || content.gameIcons.Length < count)
            System.Array.Resize(ref content.gameIcons, count);
        foreach (LearningGameKind kind in System.Enum.GetValues(typeof(LearningGameKind)))
        {
            if (content.gameIcons[(int)kind] == null)
                content.gameIcons[(int)kind] = icons.FirstOrDefault(icon => icon.name == kind.ToString());
        }
        if (content.levelLock == null) content.levelLock = LoadSprite("Assets/GUIPackCartoon/Demo/Sprites/Icons/Icons White/Basic/Lock.png");
        if (content.lessonLetter == null) content.lessonLetter = Load<Material>("Assets/Shaders/LessonLetter.mat");
        if (content.panel == null) content.panel = LoadSprite("Assets/GUIPackCartoon/Demo/Sprites/Buttons/Rectangles/Shape.png");
        if (content.gameButtons == null || content.gameButtons.Length == 0)
        {
            string[] hues = { "Orange", "Blue", "Purple", "Green", "Teal", "Pink", "Yellow" };
            content.gameButtons = System.Array.ConvertAll(hues, hue =>
                LoadSprite("Assets/GUIPackCartoon/Demo/Sprites/Buttons/Rectangles/" + hue + ".png"));
        }
        content.heartSprite = LoadSprite("Assets/Sprites/GameAssets/NewSetOfIcons/heart.png") ?? content.heartSprite;
        content.handSprite = LoadSprite("Assets/Sprites/Hand.png") ?? content.handSprite;
        content.bubblePopAnimator = Load<RuntimeAnimatorController>("Assets/Sprites/Animations/BubbleAnimCtrl.controller") ?? content.bubblePopAnimator;

        content.tapClip = Load<AudioClip>("Assets/Sounds/Tap.wav") ?? content.tapClip;
        content.correctClip = Load<AudioClip>("Assets/Sounds/GemPop.mp3") ?? content.correctClip;
        content.wrongClip = Load<AudioClip>("Assets/Sounds/notification.mp3") ?? content.wrongClip;
        content.winClip = Load<AudioClip>("Assets/Sounds/Win.wav") ?? content.winClip;
        content.popClip = Load<AudioClip>("Assets/Sounds/SFX/Popin.mp3") ?? content.popClip;
        content.cardFlipClip = Load<AudioClip>("Assets/Sounds/Card Throw.mp3") ?? content.cardFlipClip;
        content.cardMatchClip = Load<AudioClip>("Assets/Sounds/card win.mp3") ?? content.cardMatchClip;
        content.snapClip = Load<AudioClip>("Assets/Sounds/GemPop.mp3") ?? content.snapClip;

        if (created) AssetDatabase.CreateAsset(content, ContentPath);
        EditorUtility.SetDirty(content);
        AssetDatabase.SaveAssets();
        Debug.Log("Learning Games content rebuilt: " + string.Join(", ", content.sets.Select(s => s.title + " (" + s.items.Count + ")")));
    }

    private static LearningSet BuildKaKha()
    {
        LearningSet set = new LearningSet { id = LearningSetId.KaKha, title = "Ka Kha", color = new Color(1f, 0.55f, 0.62f) };
        string[] labels =
        {
            "क", "ख", "ग", "घ", "ङ", "च", "छ", "ज", "झ", "ञ", "ट", "ठ", "ड", "ढ", "ण", "त", "थ", "द",
            "ध", "न", "प", "फ", "ब", "भ", "म", "य", "र", "ल", "व", "श", "ष", "स", "ह", "क्ष", "त्र", "ज्ञ"
        };

        for (int n = 1; n <= 36; n++)
        {
            Sprite glyph = LoadSprite("Assets/Sprites/Design Letters/" + n + ".png");
            if (glyph == null) continue;
            TracingLetterAsset data = Load<TracingLetterAsset>("Assets/Scriptable Data/Tracing Sequence Data_Letters/Letter_" + n.ToString("00") + ".asset");
            set.items.Add(new LearningItem
            {
                key = "KaKha_" + n,
                label = labels[n - 1],
                glyph = glyph,
                whiteGlyph = LoadSprite("Assets/Sprites/White letters/" + n + ".png"),
                sound = data != null ? data.StartSound : null,
                wordSound = data != null ? data.FinishingSound : null,
                number = -1
            });
        }

        return set;
    }

    private static LearningSet BuildFromFolder(LearningSetId id, string title, Color color, string dataFolder, string spriteFolder, string prefix, bool digits)
    {
        LearningSet set = new LearningSet { id = id, title = title, color = color };
        string[] guids = AssetDatabase.FindAssets("t:TracingLetterAsset", new[] { dataFolder });
        List<TracingLetterAsset> assets = guids
            .Select(g => AssetDatabase.LoadAssetAtPath<TracingLetterAsset>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(a => a != null && (prefix == null || a.name.StartsWith(prefix)))
            .OrderBy(a => a.LetterNumber)
            .ToList();

        foreach (TracingLetterAsset asset in assets)
        {
            Sprite glyph = LoadSprite(spriteFolder + "/" + asset.name + "/Design.png");
            if (glyph == null) glyph = asset.BubbleCorrectImage;
            if (glyph == null) continue;
            string label = prefix != null && asset.name.StartsWith(prefix) ? asset.name.Substring(prefix.Length) : asset.name;
            int number = -1;
            if (digits) int.TryParse(label, out number);
            set.items.Add(new LearningItem
            {
                key = asset.name,
                bubblePicture = asset.BubbleCorrectImage ?? glyph,
                bubbleLevelIndex = asset.LetterNumber - 1,
                label = label,
                glyph = glyph,
                sound = asset.StartSound,
                wordSound = asset.FinishingSound,
                number = digits ? number : -1
            });
        }

        return set;
    }

    private static T Load<T>(string path) where T : Object
    {
        return AssetDatabase.LoadAssetAtPath<T>(path);
    }

    private static Sprite LoadSprite(string path)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite != null) return sprite;
        // Multiple-mode textures: take the first sprite.
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
    }

    [MenuItem("Tools/Learning Games/Add Scene To Build Settings")]
    public static void AddSceneToBuildSettingsMenu()
    {
        AddSceneToBuildSettings(true);
    }

    public static void AddSceneToBuildSettings(bool log)
    {
        if (!File.Exists(ScenePath)) return;
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == ScenePath))
        {
            if (log) Debug.Log("Learning Games scene is already in Build Settings.");
            return;
        }

        scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log("Learning Games scene added to Build Settings.");
    }

    [MenuItem("Tools/Learning Games/Open Learning Games Scene")]
    public static void OpenScene()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
    }
}
