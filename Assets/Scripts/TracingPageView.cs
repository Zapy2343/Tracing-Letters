using TMPro;
using UnityEngine;

/// <summary>Displays the active lesson without owning tracing or quiz progress.</summary>
public sealed class TracingPageView : MonoBehaviour
{
    [SerializeField] private PenDrawer pen;
    [SerializeField] private LetterSwitcher letters;
    [SerializeField] private TracingBubbleChoiceGame quiz;
    [SerializeField] private TracingSetCompletionView completion;
    [SerializeField] private GameObject ribbon;
    [SerializeField] private TMP_Text prompt;
    [SerializeField] private TMP_Text counter;
    [SerializeField] private GameObject stationery;
    [SerializeField] private string letterPrompt = "Trace the letter";
    [SerializeField] private string numberPrompt = "Trace the number";
    [SerializeField] private string praise = "Great job!";
    [SerializeField] private string quizPrompt = "Find the match";

#if UNITY_EDITOR
    [SerializeField] private GameObject quizPreview;

    private void Awake()
    {
        quizPreview.SetActive(false);
    }
#endif

    private int displayedItem = -1;
    private bool showingQuiz;
    private bool finished;

    private void LateUpdate()
    {
        if (ribbon.activeSelf == completion.IsVisible) ribbon.SetActive(!completion.IsVisible);

        int item = pen.CurrentLetterNumber;
        bool picking = quiz.IsQuizActive;
        bool complete = pen.IsDrawingLockedAfterCompletion;
        if (item == displayedItem && showingQuiz == picking && finished == complete) return;
        finished = complete;

        displayedItem = item;
        showingQuiz = picking;
        stationery.SetActive(!picking);
        bool number = pen.ActiveTracingSet == TracingSet.WesternDigits || pen.ActiveTracingSet == TracingSet.NepaliDigits;
        prompt.text = picking ? quizPrompt : complete ? praise : number ? numberPrompt : letterPrompt;

        int first = KaKhaTracingProgress.SetStart(item);
        int last = KaKhaTracingProgress.SetEnd(item, letters.GetTotalCount());
        counter.text = $"{item - first + 1} / {last - first + 1}";
    }
}
