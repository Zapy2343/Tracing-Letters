using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Free drawing without questions or stars. Every finger draws its own line, the eraser rubs out lines and stickers,
/// and a sticker follows the finger until it lifts. The page is saved on leaving and is there next time.
/// </summary>
public class DrawingBoardGame : LearningMiniGame
{
    private enum Tool { Draw, Erase, Sticker }

    private sealed class Stroke
    {
        public Vector2 Point, Middle;
        public float Radius, Length;
        public Color32 Color;
        public bool Rainbow;
    }

    // Fixed height keeps the drawing cost the same on every screen. The width follows the shape of the board.
    private const int PageHeight = 540;
    private static readonly float[] PenRadius = { 5f, 11f, 22f };
    private static readonly float[] StickerSize = { 90f, 140f, 210f };
    private static readonly float[] SizeDot = { .15f, .25f, .38f };
    private static readonly Color ButtonPaper = new Color32(255, 253, 243, 255);
    private static readonly Color Selected = new Color32(255, 226, 135, 255);

    // The last swatch is the rainbow crayon, so it has no color of its own.
    private static readonly Color32[] Crayons =
    {
        new Color32(235, 52, 66, 255), new Color32(255, 140, 26, 255), new Color32(255, 212, 0, 255), new Color32(52, 178, 74, 255),
        new Color32(33, 133, 240, 255), new Color32(138, 74, 224, 255), new Color32(255, 110, 180, 255), new Color32(140, 84, 48, 255),
        new Color32(35, 35, 45, 255)
    };

    private readonly Dictionary<int, Stroke> strokes = new Dictionary<int, Stroke>();
    private readonly List<Image> toolCards = new List<Image>();
    private readonly List<RectTransform> crayonDots = new List<RectTransform>();
    private readonly List<Image> stickerCards = new List<Image>();
    private DrawingSurface surface;
    private Texture2D texture;
    private RectTransform page, crayonTray, stickerTray, sizeDot;
    private CanvasGroup undoLook;
    private Image floating;
    private int floatingPointer;
    private Tool tool;
    private int crayon = 4;
    private int sticker;
    private int size = 1;
    private bool unsaved;

    private static string SavePath => Path.Combine(Application.persistentDataPath, "drawing-board.png");

    /// <summary>Hub picture: a page with a rainbow, a flower and a pencil.</summary>
    public static void BuildIcon(RectTransform parent)
    {
        Image sheet = LearningUI.AddPanel(parent, "Page", Color.white);
        LearningUI.Anchor(sheet.rectTransform, new Vector2(.2f, .32f), new Vector2(.8f, .91f));
        Shadow edge = sheet.gameObject.AddComponent<Shadow>();
        edge.effectColor = new Color32(26, 76, 132, 90);
        edge.effectDistance = new Vector2(0f, -6f);
        AddPicture(sheet.transform, DrawingPicture.Stickers[4], new Vector2(.06f, .16f), new Vector2(.62f, .94f));
        AddPicture(sheet.transform, DrawingPicture.Stickers[2], new Vector2(.6f, .06f), new Vector2(.9f, .5f));
        AddPicture(parent, DrawingPicture.Pencil, new Vector2(.58f, .46f), new Vector2(.9f, .97f));
    }

    protected override void OnBegin()
    {
        BuildPage();
        BuildTrays();

        RectTransform left = Column("Tools", .02f, .115f);
        AddTool(left, 0, "Draw", DrawingPicture.Pencil, () => Choose(Tool.Draw));
        AddTool(left, 1, "Erase", DrawingPicture.Eraser, () => Choose(Tool.Erase));
        AddTool(left, 2, "Stickers", DrawingPicture.Stickers[0], () => Choose(Tool.Sticker));

        RectTransform right = Column("Page tools", .885f, .98f);
        Image sizeCard = AddCard(right, 0, "Size", NextSize);
        Image dot = LearningUI.AddGlyph(sizeCard.transform, "Dot", LearningUI.CircleSprite, LearningUI.Ink);
        sizeDot = dot.rectTransform;
        Image undo = AddCard(right, 1, "Undo", Undo);
        AddPicture(undo.transform, DrawingPicture.UndoArrow, new Vector2(.16f, .3f), new Vector2(.84f, .94f));
        undoLook = undo.gameObject.AddComponent<CanvasGroup>();
        Image fresh = AddCard(right, 2, "New page", NewPage);
        AddPicture(fresh.transform, DrawingPicture.NewPage, new Vector2(.16f, .3f), new Vector2(.84f, .94f));

        ShowSize();
        Choose(Tool.Draw);
        Upload();
    }

    // ---------- Building ----------

    private void BuildPage()
    {
        Image board = LearningUI.AddBoard(Root, "Drawing board");
        LearningUI.Anchor(board.rectTransform, new Vector2(.125f, .19f), new Vector2(.875f, .95f));
        page = LearningUI.Stretch(LearningUI.NewRect("Page", board.transform), 18f);
        // Stickers near the edge must not hang over the frame while they follow a finger.
        page.gameObject.AddComponent<RectMask2D>();

        Canvas.ForceUpdateCanvases();
        Vector2 area = page.rect.size;
        float aspect = area.x > 1f && area.y > 1f ? area.x / area.y : 2f;
        surface = new DrawingSurface(Mathf.RoundToInt(PageHeight * Mathf.Clamp(aspect, .5f, 4f)), PageHeight);
        LoadPage();
        texture = LearningUI.NewTexture(surface.Width, surface.Height, "Drawing page");
        RawImage paper = LearningUI.NewRect("Paper", page).gameObject.AddComponent<RawImage>();
        LearningUI.Stretch(paper.rectTransform);
        paper.texture = texture;
        paper.raycastTarget = true;
        paper.gameObject.AddComponent<DrawingTouch>().Board = this;
    }

    private RectTransform Column(string name, float from, float to)
    {
        RectTransform column = LearningUI.NewRect(name, Root);
        return LearningUI.Anchor(column, new Vector2(from, .19f), new Vector2(to, .95f));
    }

    private Image AddCard(RectTransform column, int row, string label, Action onTap)
    {
        Image card = AddPanelButton(column, label, onTap);
        LearningUI.Anchor(card.rectTransform, new Vector2(0f, 1f - (row + 1f) / 3f), new Vector2(1f, 1f - row / 3f));
        card.rectTransform.offsetMin = new Vector2(0f, row < 2 ? 9f : 0f);
        card.rectTransform.offsetMax = new Vector2(0f, row > 0 ? -9f : 0f);
        var text = LearningUI.AddText(card.transform, "Label", label, 38f, LearningUI.Ink);
        LearningUI.Anchor(text.rectTransform, new Vector2(.05f, .05f), new Vector2(.95f, .28f));
        text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        return card;
    }

    private void AddTool(RectTransform column, int row, string label, DrawingPicture picture, Action onTap)
    {
        Image card = AddCard(column, row, label, onTap);
        AddPicture(card.transform, picture, new Vector2(.14f, .3f), new Vector2(.86f, .94f));
        toolCards.Add(card);
    }

    private void BuildTrays()
    {
        crayonTray = Tray("Crayons");
        int count = Crayons.Length + 1;
        for (int i = 0; i < count; i++)
        {
            int index = i;
            bool rainbow = i == Crayons.Length;
            RectTransform cell = TrayCell(crayonTray, i, count);
            Image dot = LearningUI.AddGlyph(cell, "Crayon", rainbow ? DrawingPicture.Wheel.Sprite : LearningUI.CircleSprite,
                rainbow ? Color.white : (Color)Crayons[i]);
            LearningUI.Stretch(dot.rectTransform, 6f);
            AddTap(dot, () =>
            {
                crayon = index;
                Choose(Tool.Draw);
            });
            crayonDots.Add(dot.rectTransform);
        }

        stickerTray = Tray("Stickers");
        count = DrawingPicture.Stickers.Count;
        for (int i = 0; i < count; i++)
        {
            int index = i;
            Image card = AddPanelButton(TrayCell(stickerTray, i, count), "Sticker", () =>
            {
                sticker = index;
                Choose(Tool.Sticker);
            });
            LearningUI.Stretch(card.rectTransform, 4f);
            AddPicture(card.transform, DrawingPicture.Stickers[i], new Vector2(.08f, .08f), new Vector2(.92f, .92f));
            stickerCards.Add(card);
        }
    }

    private RectTransform Tray(string name)
    {
        Image tray = LearningUI.AddPanel(Root, name, new Color32(255, 251, 231, 235));
        LearningUI.Anchor(tray.rectTransform, new Vector2(.125f, .02f), new Vector2(.875f, .165f));
        return LearningUI.Stretch(LearningUI.NewRect("Row", tray.transform), 10f);
    }

    private static RectTransform TrayCell(RectTransform tray, int index, int count) =>
        LearningUI.Anchor(LearningUI.NewRect("Cell", tray), new Vector2(index / (float)count, 0f), new Vector2((index + 1f) / count, 1f));

    private Image AddPanelButton(Transform parent, string name, Action onTap)
    {
        Image card = LearningUI.AddPanel(parent, name, ButtonPaper);
        Shadow edge = card.gameObject.AddComponent<Shadow>();
        edge.effectColor = new Color32(26, 76, 132, 90);
        edge.effectDistance = new Vector2(0f, -6f);
        AddTap(card, onTap);
        return card;
    }

    private void AddTap(Image image, Action onTap)
    {
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() =>
        {
            FinishStrokes();
            App.PlaySfx(Content.tapClip, .7f);
            onTap();
        });
        image.gameObject.AddComponent<LearningPressBounce>();
    }

    private static Image AddPicture(Transform parent, DrawingPicture picture, Vector2 min, Vector2 max)
    {
        Image image = LearningUI.AddGlyph(parent, picture.Name, picture.Sprite);
        LearningUI.Anchor(image.rectTransform, min, max);
        return image;
    }

    // ---------- Buttons ----------

    private void Choose(Tool next)
    {
        tool = next;
        for (int i = 0; i < toolCards.Count; i++) toolCards[i].color = i == (int)tool ? Selected : ButtonPaper;
        crayonTray.parent.gameObject.SetActive(tool != Tool.Sticker);
        stickerTray.parent.gameObject.SetActive(tool == Tool.Sticker);
        // The press bounce owns the scale of a crayon, so the chosen one shows its full size through its margins.
        for (int i = 0; i < crayonDots.Count; i++)
            LearningUI.Stretch(crayonDots[i], tool == Tool.Draw && i == crayon ? -8f : 12f);
        for (int i = 0; i < stickerCards.Count; i++) stickerCards[i].color = i == sticker ? Selected : ButtonPaper;
        App.SetInstruction(tool == Tool.Draw ? "Draw with your finger!" : tool == Tool.Erase ? "Rub to erase" : "Tap to add a sticker");
    }

    private void NextSize()
    {
        size = (size + 1) % PenRadius.Length;
        ShowSize();
    }

    private void ShowSize()
    {
        float r = SizeDot[size];
        LearningUI.Anchor(sizeDot, new Vector2(.5f - r, .62f - r * .8f), new Vector2(.5f + r, .62f + r * .8f));
    }

    private void Undo()
    {
        if (surface.Undo()) unsaved = true;
    }

    private void NewPage()
    {
        if (!surface.Clear()) return;
        unsaved = true;
        App.PlaySfx(Content.cardFlipClip);
    }

    // ---------- Fingers ----------

    internal void Press(PointerEventData eventData)
    {
        if (!OnPaper(eventData)) return;
        if (tool == Tool.Sticker)
        {
            if (floating != null) return;
            floatingPointer = eventData.pointerId;
            floating = LearningUI.AddGlyph(page, "New sticker", DrawingPicture.Stickers[sticker].Sprite);
            float side = StickerSize[size] / PageHeight * page.rect.height;
            LearningUI.Place(floating.rectTransform, ScreenToLocal(page, eventData), new Vector2(side, side));
            return;
        }

        surface.Begin();
        Vector2 point = ToPixels(eventData);
        var stroke = new Stroke
        {
            Point = point,
            Middle = point,
            Radius = PenRadius[size] * (tool == Tool.Erase ? 2f : 1f),
            Rainbow = tool == Tool.Draw && crayon == Crayons.Length,
            Color = tool == Tool.Erase ? DrawingSurface.Paper : Crayons[Mathf.Min(crayon, Crayons.Length - 1)]
        };
        strokes[eventData.pointerId] = stroke;
        Segment(stroke, point, point);
        unsaved = true;
    }

    internal void Move(PointerEventData eventData)
    {
        if (floating != null && eventData.pointerId == floatingPointer)
        {
            floating.rectTransform.anchoredPosition = ScreenToLocal(page, eventData);
            return;
        }
        if (strokes.TryGetValue(eventData.pointerId, out Stroke stroke)) Extend(stroke, ToPixels(eventData));
    }

    internal void Release(PointerEventData eventData)
    {
        if (floating != null && eventData.pointerId == floatingPointer)
        {
            PlaceSticker(eventData);
            return;
        }
        if (!strokes.TryGetValue(eventData.pointerId, out Stroke stroke)) return;
        Segment(stroke, stroke.Middle, stroke.Point);
        strokes.Remove(eventData.pointerId);
        if (strokes.Count == 0) surface.Commit();
    }

    private void PlaceSticker(PointerEventData eventData)
    {
        Vector2 spot = ScreenToLocal(page, eventData);
        RemoveFloating();
        // Dragging a sticker off the page puts it away.
        if (!page.rect.Contains(spot)) return;
        surface.Begin();
        surface.Stamp(DrawingPicture.Stickers[sticker].Pixels, DrawingPicture.Size, ToPixels(eventData), StickerSize[size]);
        surface.Commit();
        unsaved = true;
        App.PlaySfx(Content.popClip);
        App.Sparkle(page, spot, LearningUI.PaletteColor(sticker));
    }

    // Curves through the middle of each pair of touch points, so a fast finger does not leave corners.
    private void Extend(Stroke stroke, Vector2 point)
    {
        if ((point - stroke.Point).sqrMagnitude < 1f) return;
        Vector2 end = (stroke.Point + point) * .5f;
        Vector2 start = stroke.Middle, bend = stroke.Point, from = start;
        int parts = Mathf.Clamp(Mathf.CeilToInt((end - start).magnitude / 12f), 1, 24);
        for (int i = 1; i <= parts; i++)
        {
            float t = i / (float)parts;
            Vector2 to = Vector2.Lerp(Vector2.Lerp(start, bend, t), Vector2.Lerp(bend, end, t), t);
            Segment(stroke, from, to);
            from = to;
        }
        stroke.Middle = end;
        stroke.Point = point;
    }

    private void Segment(Stroke stroke, Vector2 from, Vector2 to)
    {
        if (stroke.Rainbow)
        {
            stroke.Length += (to - from).magnitude;
            stroke.Color = Color.HSVToRGB(Mathf.Repeat(stroke.Length / 420f, 1f), .8f, 1f);
        }
        surface.Line(from, to, stroke.Radius, stroke.Color);
    }

    private bool OnPaper(PointerEventData eventData) =>
        RectTransformUtility.RectangleContainsScreenPoint(page, eventData.position, eventData.pressEventCamera);

    private Vector2 ToPixels(PointerEventData eventData)
    {
        Rect rect = page.rect;
        Vector2 local = ScreenToLocal(page, eventData);
        return new Vector2((local.x - rect.xMin) / rect.width * surface.Width, (local.y - rect.yMin) / rect.height * surface.Height);
    }

    // A tool button or an app switch ends whatever the other fingers were doing.
    private void FinishStrokes()
    {
        strokes.Clear();
        surface.Commit();
        RemoveFloating();
    }

    private void RemoveFloating()
    {
        if (floating != null) Destroy(floating.gameObject);
        floating = null;
    }

    // ---------- Screen and save ----------

    private void LateUpdate()
    {
        if (surface != null && surface.Dirty) Upload();
        if (undoLook != null && surface != null) undoLook.alpha = surface.CanUndo ? 1f : .45f;
    }

    private void Upload()
    {
        surface.Dirty = false;
        texture.SetPixels32(surface.Pixels);
        texture.Apply(false, false);
    }

    private void LoadPage()
    {
        if (!Application.isPlaying) return;
        Texture2D saved = null;
        try
        {
            if (!File.Exists(SavePath)) return;
            saved = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (saved.LoadImage(File.ReadAllBytes(SavePath))) surface.Load(saved.GetPixels32(), saved.width, saved.height);
        }
        catch (Exception e)
        {
            Debug.LogWarning("DrawingBoardGame: the saved drawing did not load. " + e.Message);
        }
        finally
        {
            if (saved != null) Destroy(saved);
        }
    }

    private void SavePage()
    {
        if (!unsaved || !Application.isPlaying || texture == null) return;
        try
        {
            if (surface.Dirty) Upload();
            File.WriteAllBytes(SavePath, texture.EncodeToPNG());
            unsaved = false;
        }
        catch (Exception e)
        {
            Debug.LogWarning("DrawingBoardGame: the drawing was not saved. " + e.Message);
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused || surface == null) return;
        FinishStrokes();
        SavePage();
    }

    private void OnDestroy()
    {
        if (surface == null) return;
        SavePage();
        if (texture != null) Destroy(texture);
    }
}

/// <summary>
/// Hands touches on the paper to the board. It sits on the paper and not on the game root, because a drag handler
/// above the buttons would cancel a tap whenever the finger moves a little.
/// </summary>
public class DrawingTouch : MonoBehaviour, IInitializePotentialDragHandler, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public DrawingBoardGame Board;

    public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;
    public void OnPointerDown(PointerEventData eventData) => Board.Press(eventData);
    public void OnDrag(PointerEventData eventData) => Board.Move(eventData);
    public void OnPointerUp(PointerEventData eventData) => Board.Release(eventData);
}
