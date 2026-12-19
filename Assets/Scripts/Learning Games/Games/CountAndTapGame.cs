using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Count and tap: tap each object to count it out loud (English or Nepali numbers),
/// then pick how many there were. Shows the English and Nepali numeral side by side at the end.
/// </summary>
public class CountAndTapGame : LearningMiniGame
{
    private enum ThingKind { Fruit, Star, Balloon, Flower, Heart }

    private LearningSet otherSet;
    private RectTransform field;
    private RectTransform sidePanel;
    private Image bigNumber;
    private TextMeshProUGUI sideLabel;
    private int target;
    private int counted;
    private int lastTarget;
    private bool answering;
    private int wrongTries;

    protected override void OnBegin()
    {
        LearningSetId otherId = Set.id == LearningSetId.NepaliDigits ? LearningSetId.EnglishDigits : LearningSetId.NepaliDigits;
        otherSet = Content.GetSet(otherId);
        NextRound();
        if (!Application.isPlaying && App.PreviewVariant == 1)
        {
            var choices = AskHowMany();
            while (choices.MoveNext()) { }
        }
    }

    private Sprite Numeral(LearningSet set, int n)
    {
        LearningItem item = set != null ? set.FindByNumber(n) : null;
        return item != null ? item.glyph : null;
    }

    private void SayNumber(int n)
    {
        LearningItem item = Set.FindByNumber(n);
        if (item != null) App.PlayVoice(item.sound);
    }

    private void NextRound()
    {
        StopAllCoroutines();
        ClearRoot();
        answering = false;
        counted = 0;
        wrongTries = 0;
        int max = Round < 3 ? 5 : 9;
        do
        {
            target = Random.Range(1, max + 1);
        } while (target == lastTarget && max > 1);

        lastTarget = target;
        ThingKind kind = (ThingKind)Random.Range(0, 5);
        Color color = LearningUI.PaletteColor(Random.Range(0, LearningUI.Palette.Length));
        App.SetInstruction("Tap each one to count it!");

        Vector2 area = AreaSize;
        float sideW = 440f;

        // Play field
        Image fieldBg = LearningUI.AddBoard(Root, "Field");
        field = fieldBg.rectTransform;
        field.anchorMin = new Vector2(0f, 0f);
        field.anchorMax = new Vector2(1f, 1f);
        field.offsetMin = new Vector2(60f, 40f);
        field.offsetMax = new Vector2(-sideW - 60f, -10f);

        // Side panel with the running count.
        Image side = LearningUI.AddBoard(Root, "Count Panel");
        sidePanel = side.rectTransform;
        sidePanel.anchorMin = new Vector2(1f, 0f);
        sidePanel.anchorMax = new Vector2(1f, 1f);
        sidePanel.pivot = new Vector2(1f, 0.5f);
        sidePanel.offsetMin = new Vector2(-sideW - 30f, 40f);
        sidePanel.offsetMax = new Vector2(-40f, -10f);
        sideLabel = LearningUI.AddText(sidePanel, "Label", "Count", 54f, LearningUI.Ink);
        LearningUI.Anchor(sideLabel.rectTransform, new Vector2(0.05f, 0.82f), new Vector2(0.95f, 0.97f));
        bigNumber = LearningUI.AddGlyph(sidePanel, "Number", null);
        LearningUI.Anchor(bigNumber.rectTransform, new Vector2(0.12f, 0.3f), new Vector2(0.88f, 0.8f));
        bigNumber.enabled = false;

        // Things to count, spread out without overlapping.
        float fieldW = area.x - sideW - 120f - 30f;
        float fieldH = area.y - 50f;
        float thingSize = Mathf.Clamp(Mathf.Min(fieldW, fieldH) / (target <= 4 ? 3.2f : 4.4f), 110f, 200f);
        List<Vector2> spots = Spots(target, fieldW - thingSize, fieldH - thingSize, thingSize * 1.15f);
        for (int i = 0; i < target; i++)
        {
            BuildThing(kind, color, spots[i], thingSize, i);
        }
    }

    private static List<Vector2> Spots(int count, float w, float h, float minDist)
    {
        List<Vector2> result = new List<Vector2>();
        int guard = 0;
        while (result.Count < count && guard < 4000)
        {
            guard++;
            Vector2 p = new Vector2(Random.Range(-w * 0.5f, w * 0.5f), Random.Range(-h * 0.5f, h * 0.5f));
            bool ok = true;
            foreach (Vector2 q in result)
            {
                if (Vector2.Distance(p, q) < minDist)
                {
                    ok = false;
                    break;
                }
            }

            if (ok || guard > 3000) result.Add(p);
        }

        return result;
    }

    private void BuildThing(ThingKind kind, Color color, Vector2 pos, float size, int order)
    {
        Image hit = LearningUI.AddImage(field, "Thing", LearningUI.CircleSprite, new Color(1f, 1f, 1f, 0f), true);
        RectTransform rt = hit.rectTransform;
        LearningUI.Place(rt, pos, Vector2.one * size);

        Image shadow = LearningUI.AddGlyph(rt, "Shadow", LearningUI.SoftCircleSprite, new Color(0.2f, 0.1f, 0.35f, 0.25f));
        LearningUI.Place(shadow.rectTransform, new Vector2(0f, -size * 0.42f), new Vector2(size * 0.8f, size * 0.22f));

        Sprite body;
        switch (kind)
        {
            case ThingKind.Star: body = Content.starSprite != null ? Content.starSprite : LearningUI.StarSprite; break;
            case ThingKind.Balloon: body = LearningUI.BalloonSprite; break;
            case ThingKind.Flower: body = LearningUI.FlowerSprite; break;
            case ThingKind.Heart: body = LearningUI.HeartSprite; break;
            default: body = LearningUI.FruitSprite; break;
        }

        bool tint = !(kind == ThingKind.Star && Content.starSprite != null);
        Image bodyImg = LearningUI.AddGlyph(rt, "Body", body, tint ? color : Color.white);
        LearningUI.Stretch(bodyImg.rectTransform, size * 0.06f);

        if (kind == ThingKind.Fruit)
        {
            Image leaf = LearningUI.AddGlyph(rt, "Leaf", LearningUI.LeafSprite, new Color(0.3f, 0.75f, 0.35f, 1f));
            LearningUI.Place(leaf.rectTransform, new Vector2(size * 0.14f, size * 0.42f), Vector2.one * size * 0.34f);
        }
        else if (kind == ThingKind.Flower)
        {
            Image center = LearningUI.AddGlyph(rt, "Center", LearningUI.CircleSprite, new Color(1f, 0.85f, 0.3f, 1f));
            LearningUI.Place(center.rectTransform, Vector2.zero, Vector2.one * size * 0.32f);
        }
        else if (kind == ThingKind.Balloon)
        {
            Image stringLine = LearningUI.AddImage(rt, "String", null, new Color(0.4f, 0.3f, 0.5f, 0.7f));
            LearningUI.Place(stringLine.rectTransform, new Vector2(0f, -size * 0.62f), new Vector2(4f, size * 0.3f));
        }

        Image shine = LearningUI.AddGlyph(rt, "Shine", LearningUI.SoftCircleSprite, new Color(1f, 1f, 1f, 0.6f));
        LearningUI.Place(shine.rectTransform, new Vector2(-size * 0.18f, size * 0.16f), Vector2.one * size * 0.28f);

        Button b = hit.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        bool done = false;
        b.onClick.AddListener(() =>
        {
            if (done || answering || App.IsCelebrating) return;
            done = true;
            OnCounted(rt, size);
        });

        LearningFloat f = hit.gameObject.AddComponent<LearningFloat>();
        f.amplitude = 6f;
        f.speed = Random.Range(1f, 1.8f);

        if (!Application.isPlaying) return;
        rt.localScale = Vector3.zero;
        StartCoroutine(PopIn(rt, order * 0.07f));
    }

    private IEnumerator PopIn(Transform t, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        yield return LearningUI.ScaleTo(t, Vector3.one, 0.3f, true);
    }

    private void OnCounted(RectTransform thing, float size)
    {
        counted++;
        SayNumber(counted);
        App.PlaySfx(Content.popClip, 0.5f);
        StartCoroutine(LearningUI.Punch(thing, 0.25f, 0.35f));

        // Number badge on the thing.
        Image badge = LearningUI.AddGlyph(thing, "Badge", LearningUI.CircleSprite, Color.white);
        LearningUI.Place(badge.rectTransform, new Vector2(size * 0.32f, size * 0.32f), Vector2.one * size * 0.46f);
        Image n = LearningUI.AddGlyph(badge.rectTransform, "Numeral", Numeral(Set, counted));
        LearningUI.Stretch(n.rectTransform, size * 0.05f);
        badge.rectTransform.localScale = Vector3.zero;
        StartCoroutine(LearningUI.ScaleTo(badge.rectTransform, Vector3.one, 0.25f, true));

        bigNumber.enabled = true;
        bigNumber.sprite = Numeral(Set, counted);
        StartCoroutine(LearningUI.Punch(bigNumber.rectTransform, 0.2f, 0.3f));

        if (counted >= target) StartCoroutine(AskHowMany());
    }

    private IEnumerator AskHowMany()
    {
        answering = true;
        yield return new WaitForSecondsRealtime(1.1f);
        App.SetInstruction("How many are there?");
        sideLabel.text = "How many?";
        bigNumber.enabled = false;

        List<int> options = new List<int> { target };
        List<int> pool = new List<int>();
        for (int i = 1; i <= 9; i++)
        {
            if (i != target && Mathf.Abs(i - target) <= 3) pool.Add(i);
        }

        LearningUI.Shuffle(pool);
        for (int i = 0; i < pool.Count && options.Count < 3; i++) options.Add(pool[i]);
        LearningUI.Shuffle(options);

        for (int i = 0; i < options.Count; i++)
        {
            int value = options[i];
            Image card = LearningUI.AddPanel(sidePanel, "Option", LearningUI.Lighten(LearningUI.PaletteColor(i + 3), 0.55f), 1f, true);
            float h = 0.24f;
            LearningUI.Anchor(card.rectTransform, new Vector2(0.12f, 0.06f + (2 - i) * (h + 0.02f)), new Vector2(0.88f, 0.06f + (2 - i) * (h + 0.02f) + h));
            Image glyph = LearningUI.AddGlyph(card.rectTransform, "Numeral", Numeral(Set, value));
            LearningUI.Stretch(glyph.rectTransform, 10f);
            Button b = card.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            card.gameObject.AddComponent<LearningPressBounce>();
            RectTransform cardRect = card.rectTransform;
            b.onClick.AddListener(() => OnAnswer(value, cardRect));
            if (!Application.isPlaying) continue;
            cardRect.localScale = Vector3.zero;
            StartCoroutine(PopIn(cardRect, i * 0.08f));
        }
    }

    private void OnAnswer(int value, RectTransform card)
    {
        if (!answering || App.IsCelebrating) return;
        if (value != target)
        {
            wrongTries++;
            App.PlaySfx(Content.wrongClip, 0.7f);
            StartCoroutine(LearningUI.Shake(card));
            SayNumber(value);
            return;
        }

        answering = false;
        App.PlaySfx(Content.correctClip);
        App.Sparkle(sidePanel, card.anchoredPosition, LearningUI.Good);
        StartCoroutine(ShowBothAndWin());
    }

    private IEnumerator ShowBothAndWin()
    {
        LearningUI.DestroyChildren(sidePanel);
        TextMeshProUGUI label = LearningUI.AddText(sidePanel, "Label", "Yes!", 64f, LearningUI.Ink);
        LearningUI.Anchor(label.rectTransform, new Vector2(0.05f, 0.82f), new Vector2(0.95f, 0.97f));

        // English and Nepali numeral together, e.g. 5 = ५
        Image a = LearningUI.AddGlyph(sidePanel, "This", Numeral(Set, target));
        LearningUI.Anchor(a.rectTransform, new Vector2(0.08f, 0.42f), new Vector2(0.46f, 0.78f));
        TextMeshProUGUI eq = LearningUI.AddText(sidePanel, "Equals", "=", 80f, LearningUI.Ink);
        LearningUI.Anchor(eq.rectTransform, new Vector2(0.4f, 0.5f), new Vector2(0.6f, 0.7f));
        Image b = LearningUI.AddGlyph(sidePanel, "Other", Numeral(otherSet, target));
        LearningUI.Anchor(b.rectTransform, new Vector2(0.54f, 0.42f), new Vector2(0.92f, 0.78f));
        StartCoroutine(LearningUI.Punch(a.transform, 0.2f, 0.4f));
        StartCoroutine(LearningUI.Punch(b.transform, 0.2f, 0.4f));

        float len = 0f;
        LearningItem item = Set.FindByNumber(target);
        if (item != null) len = App.PlayVoice(item.sound);
        yield return new WaitForSecondsRealtime(Mathf.Clamp(len + 0.2f, 0.6f, 1.4f));
        LearningItem other = otherSet != null ? otherSet.FindByNumber(target) : null;
        if (other != null)
        {
            len = App.PlayVoice(other.sound);
            yield return new WaitForSecondsRealtime(Mathf.Clamp(len, 0.4f, 1.4f));
        }

        Round++;
        Win(wrongTries == 0 ? 3 : (wrongTries == 1 ? 2 : 1), NextRound);
    }
}
