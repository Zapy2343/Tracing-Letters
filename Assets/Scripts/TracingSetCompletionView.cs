using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class TracingSetCompletionView : MonoBehaviour
{
    [SerializeField] private RectTransform overlay;
    [SerializeField] private RectTransform card;
    [SerializeField] private CanvasGroup cardFade;
    [SerializeField] private GameObject answerPanel;
    [SerializeField] private Image answerPicture;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private GameObject sideStars;
    [SerializeField] private TMP_Text heading;
    [SerializeField] private TMP_Text message;
    [SerializeField] private TMP_Text buttonLabel;
    [SerializeField] private Button button;

    private Coroutine presentation;
    private Action onContinue;

    public bool IsVisible => overlay != null && overlay.gameObject.activeSelf;

    private void Awake()
    {
        // The scene can be saved while a result is being previewed.
        overlay.gameObject.SetActive(false);
        button.onClick.AddListener(Continue);
    }

    private void OnDestroy()
    {
        if (button != null) button.onClick.RemoveListener(Continue);
    }

    public void ShowAnswer(Canvas canvas, Sprite answer, string actionLabel, float wait, Action continueAction)
    {
        resultPanel.SetActive(false);
        answerPanel.SetActive(true);
        answerPicture.sprite = answer;
        Present(actionLabel, wait, continueAction);
    }

    public void Show(Canvas canvas, TracingSet set, bool complete, Action continueAction)
    {
        answerPanel.SetActive(false);
        resultPanel.SetActive(true);
        sideStars.SetActive(complete);
        heading.text = complete ? "Congratulations!" : "Great tracing!";
        string range = SetLabel(set);
        message.text = complete ? $"You completed {range}!" : $"You reached the end of {range}.";
        Present(complete ? "Back to menu" : "Finish remaining traces", 0f, continueAction);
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

    private void Continue()
    {
        if (onContinue == null || !button.interactable) return;
        Action action = onContinue;
        onContinue = null;
        button.interactable = false;
        action();
    }
}
