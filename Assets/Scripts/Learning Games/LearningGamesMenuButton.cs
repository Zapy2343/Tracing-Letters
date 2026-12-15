using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "More Games" button for the main menu. Put it on any RectTransform: if the object has no Image yet,
/// it draws its own rounded button with a label. Tapping it opens the Learning Games scene.
/// Optionally set <see cref="openGame"/> to jump straight into one game.
/// </summary>
public class LearningGamesMenuButton : MonoBehaviour
{
    [SerializeField] private string label = "More Games";
    [SerializeField] private Color color = new Color(0.98f, 0.5f, 0.62f, 1f);
    [SerializeField] private bool openSpecificGame;
    [SerializeField] private LearningGameKind openGame = LearningGameKind.Jigsaw;
    [SerializeField] private AudioClip clickClip;
    [SerializeField] private bool bob = true;

    private Button button;
    private Vector3 baseScale = Vector3.one;

    private void Awake()
    {
        baseScale = transform.localScale;
        button = GetComponent<Button>();
        if (GetComponent<Graphic>() == null) BuildVisuals();
        if (button == null) button = gameObject.AddComponent<Button>();
        button.onClick.AddListener(Open);
    }

    private void OnEnable()
    {
        if (bob) StartCoroutine(Bob());
    }

    private void BuildVisuals()
    {
        LearningGamesContent content = LearningGamesContent.Load();
        if (content != null && content.font != null) LearningUI.Font = content.font;

        Button built = LearningUI.AddButton(transform, "Button", null, color, null);
        LearningUI.Stretch((RectTransform)built.transform);
        RectTransform face = (RectTransform)built.targetGraphic.transform;
        button = built;

        Image star = LearningUI.AddGlyph(face, "Star", content != null && content.starSprite != null ? content.starSprite : LearningUI.StarSprite,
            content != null && content.starSprite != null ? Color.white : new Color(1f, 0.85f, 0.3f, 1f));
        star.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        star.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        star.rectTransform.sizeDelta = new Vector2(70f, 70f);
        star.rectTransform.anchoredPosition = new Vector2(60f, 0f);
        star.gameObject.AddComponent<LearningFloat>().spin = 40f;

        TextMeshProUGUI text = LearningUI.AddText(face, "Label", label, 52f, Color.white);
        LearningUI.Stretch(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(105f, 6f);
        text.rectTransform.offsetMax = new Vector2(-20f, -6f);
        LearningUI.AddOutline(text);
    }

    private void Open()
    {
        if (clickClip != null && GlobalSoundManager.Instance != null) GlobalSoundManager.Instance.PlaySfx(clickClip);
        LearningGamesApp.PendingGame = openSpecificGame ? openGame : (LearningGameKind?)null;
        SmoothSceneLoader.LoadScene(LearningGamesApp.SceneName);
    }

    private IEnumerator Bob()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(3.5f);
            float t = 0f;
            while (t < 0.5f)
            {
                t += Time.unscaledDeltaTime;
                transform.localScale = baseScale * (1f + Mathf.Sin(t / 0.5f * Mathf.PI * 2f) * 0.05f * (1f - t / 0.5f));
                yield return null;
            }

            transform.localScale = baseScale;
        }
    }
}
