using System;
using System.Collections;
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
    private RectTransform card;
    private CanvasGroup cardFade;
    private TMP_Text heading;
    private TMP_Text message;
    private TMP_Text buttonLabel;
    private Button button;
    private Image centerStar;
    private Image leftStar;
    private Image rightStar;
    private Image answerPicture;
    private RectTransform pictureFrame;
    private Coroutine presentation;
    private Action onContinue;

    public bool IsVisible => overlay != null && overlay.gameObject.activeSelf;

    public void ShowAnswer(Canvas canvas, Sprite answer, string actionLabel, float wait, Action continueAction)
    {
        if (overlay == null) Build(canvas.transform);

        heading.text = "You found it!";
        SetAnchors(heading.rectTransform, new Vector2(.09f, .76f), new Vector2(.91f, .93f));
        message.enabled = false;
        pictureFrame.gameObject.SetActive(true);
        answerPicture.sprite = answer;
        centerStar.enabled = false;
        SetSideStars(true, .38f, .57f, new Color32(255, 244, 225, 255));
        Present(actionLabel, wait, continueAction);
    }

    public void Show(Canvas canvas, TracingSet set, bool complete, Action continueAction)
    {
        if (overlay == null) Build(canvas.transform);
        heading.text = complete ? "Congratulations!" : "Great tracing!";
        SetAnchors(heading.rectTransform, new Vector2(.09f, .49f), new Vector2(.91f, .68f));
        string range = SetLabel(set);
        message.text = complete ? $"You completed {range}!" : $"You reached the end of {range}.";
        message.enabled = true;
        pictureFrame.gameObject.SetActive(false);
        centerStar.enabled = true;
        SetSideStars(complete, .70f, .86f, Color.white);
        Present(complete ? "Back to menu" : "Finish remaining traces", 0f, continueAction);
    }

    private void SetSideStars(bool visible, float bottom, float top, Color tint)
    {
        leftStar.enabled = visible;
        rightStar.enabled = visible;
        leftStar.color = tint;
        rightStar.color = tint;
        SetAnchors(leftStar.rectTransform, new Vector2(.20f, bottom), new Vector2(.34f, top));
        SetAnchors(rightStar.rectTransform, new Vector2(.66f, bottom), new Vector2(.80f, top));
    }

    private void Present(string label, float wait, Action continueAction)
    {
        if (presentation != null) StopCoroutine(presentation);
        buttonLabel.text = label;
        onContinue = continueAction;
        button.interactable = false;
        overlay.SetAsLastSibling();
        overlay.gameObject.SetActive(true);
        presentation = StartCoroutine(AnimateCard(Time.realtimeSinceStartupAsDouble + wait));
    }

    private IEnumerator AnimateCard(double readyAt)
    {
        const float entranceDuration = .28f;
        float elapsed = 0f;
        while (elapsed < entranceDuration)
        {
            float t = elapsed / entranceDuration;
            cardFade.alpha = Mathf.SmoothStep(0f, 1f, t);
            card.localScale = Vector3.one * Mathf.SmoothStep(.91f, 1f, t);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        cardFade.alpha = 1f;
        card.localScale = Vector3.one;
        while (Time.realtimeSinceStartupAsDouble < readyAt) yield return null;
        button.interactable = true;
        presentation = null;
    }

    public void Hide()
    {
        onContinue = null;
        if (presentation != null) StopCoroutine(presentation);
        presentation = null;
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
        dim.color = new Color32(66, 50, 89, 112);

        RectTransform frame = CreateRect("Card Frame", overlay, new Vector2(.13f, .08f), new Vector2(.87f, .92f));
        card = CreateRect("Card", frame, Vector2.zero, Vector2.one);
        cardFade = card.gameObject.AddComponent<CanvasGroup>();
        var fit = card.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectRatio = 1.48f;
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        AddImage(card, panelSprite);

        centerStar = AddStar(card, new Vector2(.41f, .71f), new Vector2(.59f, .93f), 0f);
        leftStar = AddStar(card, new Vector2(.29f, .70f), new Vector2(.41f, .86f), -15f);
        rightStar = AddStar(card, new Vector2(.59f, .70f), new Vector2(.71f, .86f), 15f);
        heading = CreateText("Heading", card, new Vector2(.09f, .49f), new Vector2(.91f, .68f), 88, FontStyles.Bold);
        message = CreateText("Message", card, new Vector2(.10f, .33f), new Vector2(.90f, .49f), 51, FontStyles.Normal);

        pictureFrame = CreateRect("Picture Sticker", card, new Vector2(.34f, .30f), new Vector2(.66f, .75f));
        AddImage(pictureFrame, panelSprite).color = new Color32(230, 221, 255, 255);
        answerPicture = AddImage(CreateRect("Answer Picture", pictureFrame, new Vector2(.09f, .10f), new Vector2(.91f, .90f)), null);
        answerPicture.preserveAspect = true;

        RectTransform action = CreateRect("Continue", card, new Vector2(.23f, .10f), new Vector2(.77f, .29f));
        Image background = AddImage(action, buttonSprite);
        background.color = new Color32(255, 214, 136, 255);
        background.raycastTarget = true;
        button = action.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(Continue);
        buttonLabel = CreateText("Label", action, new Vector2(.10f, .06f), new Vector2(.90f, .94f), 48, FontStyles.Bold);
    }

    private Image AddStar(RectTransform card, Vector2 min, Vector2 max, float angle)
    {
        RectTransform rect = CreateRect("Star", card, min, max);
        rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        Image star = AddImage(rect, starSprite);
        star.preserveAspect = true;
        return star;
    }

    private void Continue()
    {
        if (onContinue == null || !button.interactable) return;
        Action action = onContinue;
        onContinue = null;
        button.interactable = false;
        action();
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
        SetAnchors(rect, min, max);
        return rect;
    }

    private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
