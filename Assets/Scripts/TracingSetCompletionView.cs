using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class TracingSetCompletionView : MonoBehaviour
{
    [SerializeField] private Sprite panelSprite;
    [SerializeField] private Sprite buttonSprite;
    [SerializeField] private Sprite starSprite;
    [SerializeField] private TMP_FontAsset font;

    private RectTransform overlay;
    private TMP_Text heading;
    private TMP_Text message;
    private TMP_Text buttonLabel;
    private Button button;
    private Action onContinue;

    public bool IsVisible => overlay != null && overlay.gameObject.activeSelf;

    public void Show(Canvas canvas, TracingSet set, bool complete, Action continueAction)
    {
        if (overlay == null) Build(canvas.transform);

        heading.text = complete ? "Congratulations!" : "Great tracing!";
        string range = SetLabel(set);
        message.text = complete ? $"You completed {range}!" : $"You reached the end of {range}.";
        buttonLabel.text = complete ? "Back to menu" : "Finish remaining traces";
        onContinue = continueAction;
        button.interactable = true;
        overlay.SetAsLastSibling();
        overlay.gameObject.SetActive(true);
    }

    public void Hide()
    {
        onContinue = null;
        if (overlay != null) overlay.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (overlay != null) Destroy(overlay.gameObject);
    }

    private static string SetLabel(TracingSet set) => set switch
    {
        TracingSet.KaKha => "Ka to Gya",
        TracingSet.Uppercase => "uppercase A–Z",
        TracingSet.Lowercase => "lowercase a–z",
        TracingSet.WesternDigits => "0–9",
        TracingSet.NepaliDigits => "Nepali digits 0–9",
        TracingSet.NepaliVowels => "the Nepali vowels",
        _ => "this set"
    };

    private void Build(Transform canvas)
    {
        overlay = CreateRect("Tracing Set Result", canvas, Vector2.zero, Vector2.one);
        Image dim = overlay.gameObject.AddComponent<Image>();
        dim.color = new Color(0.12f, 0.08f, 0.06f, 0.64f);

        RectTransform frame = CreateRect("Card Frame", overlay, new Vector2(.13f, .08f), new Vector2(.87f, .92f));
        RectTransform card = CreateRect("Card", frame, Vector2.zero, Vector2.one);
        var fit = card.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectRatio = 1.48f;
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        AddImage(card, panelSprite);

        Image star = AddImage(CreateRect("Star", card, new Vector2(.4f, .68f), new Vector2(.6f, .93f)), starSprite);
        star.preserveAspect = true;
        heading = CreateText("Heading", card, new Vector2(.09f, .49f), new Vector2(.91f, .68f), 88, FontStyles.Bold);
        message = CreateText("Message", card, new Vector2(.10f, .33f), new Vector2(.90f, .49f), 51, FontStyles.Normal);

        RectTransform action = CreateRect("Continue", card, new Vector2(.23f, .10f), new Vector2(.77f, .29f));
        Image background = AddImage(action, buttonSprite);
        background.color = new Color32(255, 214, 136, 255);
        background.raycastTarget = true;
        button = action.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(Continue);
        buttonLabel = CreateText("Label", action, new Vector2(.10f, .06f), new Vector2(.90f, .94f), 48, FontStyles.Bold);
    }

    private void Continue()
    {
        if (onContinue == null) return;
        button.interactable = false;
        onContinue();
    }

    private TMP_Text CreateText(string name, RectTransform parent, Vector2 min, Vector2 max, float size, FontStyles style)
    {
        var text = CreateRect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.color = new Color32(88, 49, 25, 255);
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = 12;
        text.fontSizeMax = size;
        text.raycastTarget = false;
        return text;
    }

    private static Image AddImage(RectTransform rect, Sprite sprite)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }
}
