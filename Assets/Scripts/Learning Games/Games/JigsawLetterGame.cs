using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Letter jigsaw: a letter (or number) on a colorful card is cut into real jigsaw pieces.
/// Kids drag the pieces onto the board; pieces snap when close. Letters only, no pictures.
/// </summary>
public class JigsawLetterGame : LearningMiniGame
{
    private const float TabMargin = JigsawShapes.Margin;

    private RectTransform play;
    private RectTransform board;
    private RectTransform piecesLayer;
    private LearningItem item;
    private int puzzleIndex;
    private int placedMask;
    private string SaveKey => ProgressKey + "_board";
    private int placed;
    private int total;
    private float boardSize;
    private int artSeed;

    protected override void OnBegin()
    {
        NextPuzzle();
    }

    private void NextPuzzle()
    {
        ClearRoot();
        App.SetInstruction("Drag the pieces into place!");
        puzzleIndex = Application.isPlaying ? CurrentItemIndex() : 0;
        item = Set.Get(puzzleIndex);
        if (Application.isPlaying) RestorePuzzle();
        else artSeed = 42;
        var layout = new System.Random(artSeed);
        if (Application.isPlaying) StartPuzzleAudio();
        BuildPuzzle(layout);
    }

    private void RestorePuzzle()
    {
        // Restore the same difficulty, artwork and tabs when returning from the menu.
        Round = PlayerPrefs.GetInt(SaveKey + "_round", Round);
        artSeed = PlayerPrefs.GetInt(SaveKey + "_seed", -1);
        if (artSeed < 0)
        {
            artSeed = UnityEngine.Random.Range(0, 100000);
            PlayerPrefs.SetInt(SaveKey + "_seed", artSeed);
            PlayerPrefs.SetInt(SaveKey + "_round", Round);
        }
        placedMask = PlayerPrefs.GetInt(SaveKey, 0);
    }

    private void StartPuzzleAudio()
    {
        PrepareAudio(item.sound);
        PrepareAudio(item.wordSound);
        PrepareAudio(Content.snapClip ?? Content.popClip);
        PrepareAudio(Content.tapClip);
        App.PlayVoice(item.sound);
    }

    private void BuildPuzzle(System.Random layout)
    {
        int grid = Round < 2 ? 2 : 3;
        Color artColor = LearningUI.Lighten(LearningUI.PaletteColor(Round + (int)Set.id), 0.35f);

        Vector2 area = AreaSize;
        play = LearningUI.Stretch(LearningUI.NewRect("Play", Root));
        boardSize = Mathf.Min(area.y * 0.86f, area.x * 0.42f, 760f);
        Vector2 boardPos = new Vector2(-area.x * 0.2f, -10f);

        // Board backing, faint picture and cell grid.
        Image backing = LearningUI.AddBoard(play, "Board Backing");
        LearningUI.Place(backing.rectTransform, boardPos, Vector2.one * (boardSize + 40f));
        board = LearningUI.NewRect("Board", play);
        LearningUI.Place(board, boardPos, Vector2.one * boardSize);
        RectTransform ghost = BuildArt(board, "Ghost", artColor);
        CanvasGroup ghostGroup = ghost.gameObject.AddComponent<CanvasGroup>();
        ghostGroup.alpha = 0.22f;
        ghostGroup.blocksRaycasts = false;
        float cell = boardSize / grid;
        for (int i = 1; i < grid; i++)
        {
            Image v = LearningUI.AddImage(board, "Grid V", null, new Color(0.3f, 0.2f, 0.5f, 0.18f));
            LearningUI.Place(v.rectTransform, new Vector2(-boardSize * 0.5f + i * cell, 0f), new Vector2(4f, boardSize));
            Image h = LearningUI.AddImage(board, "Grid H", null, new Color(0.3f, 0.2f, 0.5f, 0.18f));
            LearningUI.Place(h.rectTransform, new Vector2(0f, -boardSize * 0.5f + i * cell), new Vector2(boardSize, 4f));
        }

        piecesLayer = LearningUI.Stretch(LearningUI.NewRect("Pieces", play));

        // Random tab directions for inner edges. hTabs[r, c] is the edge between (r, c) and (r, c+1).
        int[,] hTabs = new int[grid, grid];
        int[,] vTabs = new int[grid, grid];
        for (int r = 0; r < grid; r++)
        {
            for (int c = 0; c < grid; c++)
            {
                hTabs[r, c] = layout.Next(2) == 0 ? 1 : -1;
                vTabs[r, c] = layout.Next(2) == 0 ? 1 : -1;
            }
        }

        // Tray area on the right.
        float trayMinX = boardPos.x + boardSize * 0.5f + 90f + cell * 0.5f;
        float trayMaxX = area.x * 0.5f - 40f - cell * 0.5f;
        float trayMinY = -area.y * 0.5f + 40f + cell * 0.5f;
        float trayMaxY = area.y * 0.5f - 40f - cell * 0.5f;
        List<Vector2> trayPositions = TraySlots(grid * grid, trayMinX, trayMaxX, trayMinY, trayMaxY);

        placed = 0;
        total = grid * grid;
        int slot = 0;
        for (int r = 0; r < grid; r++)
        {
            for (int c = 0; c < grid; c++)
            {
                // r = 0 is the top row.
                int top = r == 0 ? 0 : -vTabs[r - 1, c];
                int bottom = r == grid - 1 ? 0 : vTabs[r, c];
                int left = c == 0 ? 0 : -hTabs[r, c - 1];
                int right = c == grid - 1 ? 0 : hTabs[r, c];

                Vector2 cellCenter = new Vector2(-boardSize * 0.5f + (c + 0.5f) * cell, boardSize * 0.5f - (r + 0.5f) * cell);
                Vector2 target = boardPos + cellCenter;
                JigsawPiece piece = BuildPiece(top, right, bottom, left, cell, cellCenter, artColor);
                int bit = 1 << (r * grid + c);
                piece.Init(this, target, cell * 0.38f, bit);
                RectTransform prt = (RectTransform)piece.transform;
                prt.anchoredPosition = target;
                if ((placedMask & bit) != 0)
                {
                    piece.LockInPlace();
                    prt.SetAsFirstSibling();
                    placed++;
                    continue;
                }
                Vector2 tray = trayPositions[slot++];
                if (placedMask != 0 || !Application.isPlaying)
                {
                    prt.anchoredPosition = tray;
                    piece.Ready = true;
                }
                else StartCoroutine(Scatter(prt, tray, 0.25f + 0.06f * slot));
            }
        }
    }

    public static void PrepareAudio(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
    }

    private static List<Vector2> TraySlots(int count, float minX, float maxX, float minY, float maxY)
    {
        List<Vector2> slots = new List<Vector2>();
        int cols = count <= 4 ? 2 : 3;
        int rows = Mathf.CeilToInt(count / (float)cols);
        for (int i = 0; i < count; i++)
        {
            int c = i % cols;
            int r = i / cols;
            float x = cols == 1 ? (minX + maxX) * 0.5f : Mathf.Lerp(minX, maxX, c / (float)(cols - 1));
            float y = rows == 1 ? (minY + maxY) * 0.5f : Mathf.Lerp(maxY, minY, r / (float)(rows - 1));
            slots.Add(new Vector2(x + UnityEngine.Random.Range(-18f, 18f), y + UnityEngine.Random.Range(-18f, 18f)));
        }

        LearningUI.Shuffle(slots);
        return slots;
    }

    private IEnumerator Scatter(RectTransform piece, Vector2 to, float delay)
    {
        yield return new WaitForSecondsRealtime(0.6f + delay);
        if (piece == null) yield break;
        piece.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-8f, 8f));
        yield return LearningUI.MoveTo(piece, to, 0.35f);
        JigsawPiece p = piece.GetComponent<JigsawPiece>();
        if (p != null) p.Ready = true;
    }

    /// <summary>The puzzle picture: a soft colorful card with the letter in the middle.</summary>
    private RectTransform BuildArt(RectTransform parent, string name, Color color)
    {
        RectTransform art = LearningUI.NewRect(name, parent);
        LearningUI.Place(art, Vector2.zero, Vector2.one * boardSize);

        Image card = LearningUI.AddImage(art, "Card", null, color);
        LearningUI.Stretch(card.rectTransform);

        System.Random rng = new System.Random(artSeed);
        for (int i = 0; i < 14; i++)
        {
            float s = boardSize * (0.06f + (float)rng.NextDouble() * 0.12f);
            Vector2 p = new Vector2(((float)rng.NextDouble() - 0.5f) * boardSize, ((float)rng.NextDouble() - 0.5f) * boardSize);
            Sprite shape = i % 3 == 0 ? LearningUI.StarSprite : (i % 3 == 1 ? LearningUI.CircleSprite : LearningUI.HeartSprite);
            Image dot = LearningUI.AddGlyph(art, "Dot", shape, new Color(1f, 1f, 1f, 0.45f));
            LearningUI.Place(dot.rectTransform, p, new Vector2(s, s));
            dot.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (float)rng.NextDouble() * 360f);
        }

        Image glow = LearningUI.AddGlyph(art, "Glow", LearningUI.SoftCircleSprite, new Color(1f, 1f, 1f, 0.8f));
        LearningUI.Place(glow.rectTransform, Vector2.zero, Vector2.one * boardSize * 1.05f);
        Image glyph = LearningUI.AddGlyph(art, "Letter", item.glyph);
        LearningUI.Place(glyph.rectTransform, Vector2.zero, Vector2.one * boardSize * 0.82f);
        return art;
    }

    private JigsawPiece BuildPiece(int top, int right, int bottom, int left, float cell, Vector2 cellCenter, Color artColor)
    {
        float pieceSize = cell * (1f + 2f * TabMargin);
        JigsawShapes.Shape shape = JigsawShapes.GetShape(top, right, bottom, left);

        Image maskImage = LearningUI.AddImage(piecesLayer, "Piece", shape.Fill, Color.white, true);
        maskImage.alphaHitTestMinimumThreshold = 0.5f;
        RectTransform prt = maskImage.rectTransform;
        LearningUI.Place(prt, cellCenter, Vector2.one * pieceSize);
        Mask mask = maskImage.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        RectTransform art = BuildArt(prt, "Art", artColor);
        art.anchoredPosition = -cellCenter;

        Image outline = LearningUI.AddImage(prt, "Outline", shape.Outline, new Color(1f, 1f, 1f, 0.95f));
        LearningUI.Stretch(outline.rectTransform);

        return maskImage.gameObject.AddComponent<JigsawPiece>();
    }

    public void OnPiecePicked(JigsawPiece piece)
    {
        piece.transform.SetAsLastSibling();
        App.PlaySfx(Content.tapClip, 0.6f);
    }

    public void OnPiecePlaced(JigsawPiece piece)
    {
        // Placed pieces go under loose ones.
        piece.transform.SetAsFirstSibling();
        placed++;
        placedMask |= piece.Bit;
        if (placed < total) PlayerPrefs.SetInt(SaveKey, placedMask);
        App.PlaySfx(Content.snapClip != null ? Content.snapClip : Content.popClip, placed == total ? .35f : 1f);
        App.Sparkle(piecesLayer, piece.Target, LearningUI.PaletteColor(placed));
        if (placed >= total) StartCoroutine(Complete());
    }

    private IEnumerator Complete()
    {
        AdvanceItemIndex(puzzleIndex);
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.DeleteKey(SaveKey + "_seed");
        PlayerPrefs.DeleteKey(SaveKey + "_round");
        App.PlayVoice(item.wordSound != null ? item.wordSound : item.sound);
        PrepareAudio(Set.Get((puzzleIndex + 1) % Set.Count).sound);
        yield return new WaitForSecondsRealtime(0.12f);
        RectTransform full = BuildArt(board, "Complete", LearningUI.Lighten(LearningUI.PaletteColor(Round + (int)Set.id), 0.35f));
        CanvasGroup g = full.gameObject.AddComponent<CanvasGroup>();
        g.alpha = 0f;
        full.SetParent(play, true);
        StartCoroutine(LearningUI.Fade(g, 1f, 0.3f));
        yield return LearningUI.Punch(full, 0.08f, 0.4f);
        while (App.IsVoicePlaying) yield return null;
        Round++;
        Win(3, NextPuzzle);
    }
}

/// <summary>Draggable jigsaw piece that snaps into place near its target.</summary>
public class JigsawPiece : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public bool Ready;
    public bool Placed { get; private set; }
    public Vector2 Target { get; private set; }

    private JigsawLetterGame game;
    private float snapDistance;
    private RectTransform rt;
    private RectTransform parentRect;
    private Vector2 grabOffset;
    private bool dragging;

    public int Bit { get; private set; }

    public void Init(JigsawLetterGame owner, Vector2 target, float snap, int bit)
    {
        Bit = bit;
        game = owner;
        Target = target;
        snapDistance = snap;
        rt = (RectTransform)transform;
        parentRect = (RectTransform)rt.parent;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (Placed || !Ready) return;
        game.OnPiecePicked(this);
        rt.localScale = Vector3.one * 1.08f;
        rt.localRotation = Quaternion.identity;
        grabOffset = rt.anchoredPosition - LocalPoint(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!dragging) Drop();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (Placed || !Ready) return;
        dragging = true;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (Placed || !Ready) return;
        Vector2 p = LocalPoint(eventData) + grabOffset;
        Rect r = parentRect.rect;
        p.x = Mathf.Clamp(p.x, r.xMin, r.xMax);
        p.y = Mathf.Clamp(p.y, r.yMin, r.yMax);
        rt.anchoredPosition = p;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        dragging = false;
        Drop();
    }

    public void LockInPlace()
    {
        Placed = true;
        GetComponent<Image>().raycastTarget = false;
    }

    private void Drop()
    {
        if (Placed || !Ready) return;
        rt.localScale = Vector3.one;
        if (Vector2.Distance(rt.anchoredPosition, Target) <= snapDistance)
        {
            LockInPlace();
            StartCoroutine(LearningUI.MoveTo(rt, Target, 0.12f));
            game.OnPiecePlaced(this);
        }
    }

    private Vector2 LocalPoint(PointerEventData eventData)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, eventData.position, eventData.pressEventCamera, out Vector2 local);
        return local;
    }
}

/// <summary>Generates and caches jigsaw piece masks and outlines for every tab combination.</summary>
public static class JigsawShapes
{
    /// <summary>Extra space around the cell (as a fraction of the cell) that tabs can stick out into.</summary>
    public const float Margin = 0.28f;
    private const int CellPixels = 160;

    public struct Shape
    {
        public Sprite Fill;
        public Sprite Outline;
    }

    private static readonly Dictionary<int, Shape> cache = new Dictionary<int, Shape>();

    /// <summary>Edges are +1 for a tab sticking out, -1 for a hole and 0 for a flat border edge.</summary>
    public static Shape GetShape(int top, int right, int bottom, int left)
    {
        int key = (top + 1) * 27 + (right + 1) * 9 + (bottom + 1) * 3 + (left + 1);
        if (cache.TryGetValue(key, out Shape s) && s.Fill != null) return s;

        int m = Mathf.RoundToInt(CellPixels * Margin);
        int size = CellPixels + 2 * m;
        bool[] inside = new bool[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                inside[y * size + x] = Inside(x + 0.5f - m, y + 0.5f - m, top, right, bottom, left);
            }
        }

        Texture2D fill = LearningUI.NewTexture(size, size, "Jigsaw Fill");
        Texture2D outline = LearningUI.NewTexture(size, size, "Jigsaw Outline");
        Color32[] fp = new Color32[size * size];
        Color32[] op = new Color32[size * size];
        const int border = 4;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                bool inn = inside[i];
                fp[i] = inn ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                bool edge = false;
                if (inn)
                {
                    for (int dy = -border; dy <= border && !edge; dy += border)
                    {
                        for (int dx = -border; dx <= border && !edge; dx += border)
                        {
                            int nx = x + dx;
                            int ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= size || ny >= size || !inside[ny * size + nx]) edge = true;
                        }
                    }
                }

                op[i] = edge ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
        }

        fill.SetPixels32(fp);
        fill.Apply(false, false);
        outline.SetPixels32(op);
        outline.Apply(false, false);

        s = new Shape
        {
            Fill = Sprite.Create(fill, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f),
            Outline = Sprite.Create(outline, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f)
        };
        cache[key] = s;
        return s;
    }

    /// <summary>Convenience for icons: just the fill sprite.</summary>
    public static Sprite Get(int top, int right, int bottom, int left, int unused)
    {
        return GetShape(top, right, bottom, left).Fill;
    }

    private static bool Inside(float x, float y, int top, int right, int bottom, int left)
    {
        float c = CellPixels;
        float r = c * 0.16f;
        float off = r * 0.7f;
        bool result = x >= 0f && x <= c && y >= 0f && y <= c;

        // y grows upward in texture space: top edge is y = c.
        result = ApplyTab(result, x, y, new Vector2(c * 0.5f, c), Vector2.up, top, r, off);
        result = ApplyTab(result, x, y, new Vector2(c, c * 0.5f), Vector2.right, right, r, off);
        result = ApplyTab(result, x, y, new Vector2(c * 0.5f, 0f), Vector2.down, bottom, r, off);
        result = ApplyTab(result, x, y, new Vector2(0f, c * 0.5f), Vector2.left, left, r, off);
        return result;
    }

    private static bool ApplyTab(bool current, float x, float y, Vector2 edgeMid, Vector2 outward, int tab, float r, float off)
    {
        if (tab == 0) return current;
        Vector2 center = edgeMid + outward * off * tab;
        bool inCircle = (new Vector2(x, y) - center).sqrMagnitude <= r * r;
        if (tab > 0) return current || inCircle;
        return current && !inCircle;
    }
}
