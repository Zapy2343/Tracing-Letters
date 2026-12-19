using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Letter and number groups the learning games can use. Values are stored in PlayerPrefs, so append new ones at the end.
/// </summary>
public enum LearningSetId
{
    KaKha = 0,
    NepaliVowels = 1,
    Uppercase = 2,
    Lowercase = 3,
    EnglishDigits = 4,
    NepaliDigits = 5
}

[Serializable]
public class LearningItem
{
    [Tooltip("Stable id, e.g. 'Upper_A' or 'Nepali_3'.")]
    public string key;

    [Tooltip("Readable name shown in the inspector, e.g. 'A', 'क', '३'.")]
    public string label;

    [Tooltip("Colorful letter/number artwork (the Design.png used by tracing).")]
    public Sprite glyph;
    public Sprite bubblePicture;
    public int bubbleLevelIndex;

    [Tooltip("Plain white silhouette of the glyph (optional, used for tinted shapes).")]
    public Sprite whiteGlyph;

    [Tooltip("Short sound that says the letter/number.")]
    public AudioClip sound;

    [Tooltip("Optional longer sound, e.g. 'A for Apple'.")]
    public AudioClip wordSound;

    [Tooltip("Numeric value for digits, -1 for letters.")]
    public int number = -1;
}

[Serializable]
public class LearningSet
{
    public LearningSetId id;
    public string title = "Letters";
    [Tooltip("Small preview text shown on the set picker (ASCII only, Devanagari sets use their first glyph instead).")]
    public string subtitle = "";
    public Color color = new Color(0.55f, 0.75f, 1f, 1f);
    public List<LearningItem> items = new List<LearningItem>();

    public int Count => items != null ? items.Count : 0;

    public bool HasSounds
    {
        get
        {
            if (items == null || items.Count == 0) return false;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] == null || items[i].sound == null) return false;
            }

            return true;
        }
    }

    public LearningItem Get(int index)
    {
        if (items == null || items.Count == 0) return null;
        index = ((index % items.Count) + items.Count) % items.Count;
        return items[index];
    }

    public LearningItem FindByNumber(int number)
    {
        if (items == null) return null;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] != null && items[i].number == number) return items[i];
        }

        return null;
    }
}

/// <summary>
/// One asset that holds every sprite and sound the learning games need, so they work in builds without AssetDatabase.
/// Lives at Assets/Resources/LearningGamesContent.asset. Rebuild it with Tools > Learning Games > Rebuild Content.
/// </summary>
[CreateAssetMenu(fileName = "LearningGamesContent", menuName = "Tracing Letters/Learning Games Content")]
public class LearningGamesContent : ScriptableObject
{
    public const string ResourcesPath = "LearningGamesContent";
    [HideInInspector] public List<LearningLayoutEdit> layoutEdits = new List<LearningLayoutEdit>();

    [Header("Letter and number sets")]
    public List<LearningSet> sets = new List<LearningSet>();

    [Header("Look")]
    public TMP_FontAsset font;
    public Sprite backButtonSprite;
    public Sprite starSprite;
    public Sprite heartSprite;
    public Sprite handSprite;
    [Header("Meadow theme")]
    public Sprite backgroundSprite;
    public Sprite ribbon;
    public Sprite arrow;
    public Sprite bubble;
    [Tooltip("Hub illustrations indexed by LearningGameKind.")]
    public Sprite[] gameIcons;
    public Sprite levelLock;
    public Material lessonLetter;
    public Sprite panel;
    public Sprite[] gameButtons;
    [Range(0.6f, 1f)] public float iconScale = 1f;
    [Range(0f, 36f)] public float cardInset = 16f;
    public RuntimeAnimatorController bubblePopAnimator;

    [Header("Sounds")]
    public AudioClip tapClip;
    public AudioClip correctClip;
    public AudioClip wrongClip;
    public AudioClip winClip;
    public AudioClip popClip;
    public AudioClip cardFlipClip;
    public AudioClip cardMatchClip;
    public AudioClip snapClip;

    private static LearningGamesContent cached;

    public static LearningGamesContent Load()
    {
        if (cached == null)
        {
            cached = Resources.Load<LearningGamesContent>(ResourcesPath);
        }

        return cached;
    }

    public LearningSet GetSet(LearningSetId id)
    {
        for (int i = 0; i < sets.Count; i++)
        {
            if (sets[i] != null && sets[i].id == id) return sets[i];
        }

        return null;
    }
}
