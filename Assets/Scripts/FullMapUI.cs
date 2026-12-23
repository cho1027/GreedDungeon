using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 전체 지도 창. 씬에 둘 필요 없다 (MinimapUI 가 처음 열 때 스스로 만든다).
///  - 열기: 오른쪽 위 미니맵 클릭 또는 M 키
///  - 닫기: 아무 곳이나 클릭, M 키, Esc
///  - 미니맵과 같은 규칙으로 보여준다 (가 본 방 + 가 본 방과 붙어 있는 방). 대신 잘리지 않고 층 전체가 한 화면에 들어온다.
///  - 열려 있는 동안 플레이어 이동이 잠긴다 (InputBlock)
/// </summary>
public class FullMapUI : MonoBehaviour
{
    /// <summary>지도에 그릴 방 한 칸 (MinimapUI 가 채운다)</summary>
    public struct Entry
    {
        public Vector2Int Cell;
        public Color Fill;
        public bool Visited;
        public bool Current;
        public Sprite IconSprite;
        public Color IconColor;
        public bool HasIcon;
        public string Label;
    }

    private static readonly Vector2 CellSize = new Vector2(104f, 76f);
    private static readonly Vector2 Gap = new Vector2(26f, 22f);
    private static readonly Vector2 MapArea = new Vector2(1500f, 700f);

    public static bool IsOpen { get; private set; }

    /// <summary>마지막으로 닫힌 프레임 (같은 프레임에 M 키로 다시 열리지 않게)</summary>
    public static int LastClosedFrame { get; private set; } = -1;

    private MinimapUI _source;
    private Font _font;
    private GameObject _root;
    private RectTransform _mapContent;
    private Text _title;
    private readonly List<Entry> _entries = new List<Entry>();
    private readonly List<GameObject> _spawned = new List<GameObject>();
    private int _openedFrame;

    public static FullMapUI Create(MinimapUI source)
    {
        var go = new GameObject("FullMapUI");
        var ui = go.AddComponent<FullMapUI>();
        ui._source = source;
        ui.Build();
        return ui;
    }

    private void OnDestroy()
    {
        if (IsOpen) InputBlock.Release(this);
        IsOpen = false;
    }

    // ───────────────────────── 열기 / 닫기 ─────────────────────────

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public void Open()
    {
        if (_source == null || GameSettingsUI.IsOpen) return;
        _entries.Clear();
        _source.CollectFullMapEntries(_entries);
        Redraw();
        _root.SetActive(true);
        IsOpen = true;
        _openedFrame = Time.frameCount;
        InputBlock.Take(this);
    }

    public void Close()
    {
        if (!IsOpen) return;
        _root.SetActive(false);
        IsOpen = false;
        LastClosedFrame = Time.frameCount;
        InputBlock.Release(this);
    }

    private void Update()
    {
        if (!IsOpen || Time.frameCount == _openedFrame) return;
        if (MinimapUI.ToggleKeyPressed() || EscapePressed()) Close();
    }

    private static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    // ───────────────────────── 화면 만들기 ─────────────────────────

    private void Build()
    {
        try { _font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 32); }
        catch { _font = null; }
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900; // 설정 창(1000) 아래, 게임 화면 위
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        // 화면 전체를 덮는 어두운 배경 (클릭하면 닫힘)
        _root = new GameObject("Overlay", typeof(RectTransform), typeof(Image), typeof(Button));
        _root.transform.SetParent(transform, false);
        Stretch((RectTransform)_root.transform);
        _root.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.05f, 0.82f);
        var bg = _root.GetComponent<Button>();
        bg.transition = Selectable.Transition.None;
        bg.onClick.AddListener(Close);

        // 창
        RectTransform window = Box("Window", _root.transform, Vector2.zero, new Vector2(1640f, 920f),
            new Color(0.09f, 0.08f, 0.12f, 0.97f));
        window.gameObject.AddComponent<Outline>().effectColor = new Color(0.98f, 0.84f, 0.45f, 0.9f);
        window.GetComponent<Outline>().effectDistance = new Vector2(3f, -3f);

        _title = Label("전체 지도", window, new Vector2(0f, 410f), new Vector2(1500f, 60f), 40,
            new Color(1f, 0.9f, 0.62f));
        Label("미니맵 클릭 · M 키로 열기 / 아무 곳이나 클릭 · M · Esc 로 닫기", window, new Vector2(0f, 362f),
            new Vector2(1500f, 34f), 20, new Color(0.75f, 0.72f, 0.82f));

        // 지도 영역 (넘치면 잘림)
        RectTransform area = Box("MapArea", window, new Vector2(0f, -10f), MapArea, new Color(0.05f, 0.05f, 0.08f, 0.9f));
        area.gameObject.AddComponent<RectMask2D>();
        _mapContent = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        _mapContent.SetParent(area, false);
        _mapContent.anchorMin = _mapContent.anchorMax = _mapContent.pivot = new Vector2(0.5f, 0.5f);

        BuildLegend(window);
        _root.SetActive(false);
    }

    private void BuildLegend(RectTransform window)
    {
        var items = new List<(string, Color)>
        {
            ("현재 방", _source.CurrentColor),
            ("클리어", _source.ClearedColor),
            ("아직 안 가 봄", _source.UnknownColor),
        };
        float x = -((items.Count - 1) * 260f) / 2f;
        foreach ((string name, Color color) in items)
        {
            RectTransform chip = Box("Legend", window, new Vector2(x - 70f, -400f), new Vector2(34f, 24f), color);
            var label = Label(name, chip, Vector2.zero, new Vector2(170f, 36f), 22,
                new Color(0.88f, 0.86f, 0.92f), TextAnchor.MiddleLeft).rectTransform;
            label.anchorMin = label.anchorMax = new Vector2(1f, 0.5f);
            label.pivot = new Vector2(0f, 0.5f);
            label.anchoredPosition = new Vector2(14f, 0f);
            x += 260f;
        }
    }

    // ───────────────────────── 그리기 ─────────────────────────

    private void Redraw()
    {
        foreach (GameObject go in _spawned) if (go != null) Destroy(go);
        _spawned.Clear();

        int visited = 0;
        foreach (Entry e in _entries) if (e.Visited) visited++;
        _title.text = $"전체 지도   ·   탐험한 방 {visited}개";

        if (_entries.Count == 0) return;

        // 범위 계산 → 가운데 정렬
        Vector2Int min = _entries[0].Cell, max = _entries[0].Cell;
        var known = new HashSet<Vector2Int>();
        foreach (Entry e in _entries)
        {
            min = Vector2Int.Min(min, e.Cell);
            max = Vector2Int.Max(max, e.Cell);
            known.Add(e.Cell);
        }
        Vector2 step = CellSize + Gap;
        Vector2 center = new Vector2((min.x + max.x) * 0.5f * step.x, (min.y + max.y) * 0.5f * step.y);
        Vector2 size = new Vector2((max.x - min.x) * step.x + CellSize.x, (max.y - min.y) * step.y + CellSize.y);
        float scale = Mathf.Min(1f, (MapArea.x - 60f) / size.x, (MapArea.y - 60f) / size.y);
        _mapContent.localScale = Vector3.one * scale;
        _mapContent.anchoredPosition = Vector2.zero;

        Vector2 Pos(Vector2Int c) => new Vector2(c.x * step.x, c.y * step.y) - center;

        // 통로 (붙어 있는 방끼리는 문으로 이어져 있다)
        foreach (Entry e in _entries)
        {
            foreach (Vector2Int dir in new[] { Vector2Int.right, Vector2Int.up })
            {
                Vector2Int n = e.Cell + dir;
                if (!known.Contains(n)) continue;
                Vector2 a = Pos(e.Cell), b = Pos(n);
                bool horizontal = dir.x != 0;
                Vector2 barSize = horizontal ? new Vector2(Gap.x + 8f, 12f) : new Vector2(14f, Gap.y + 8f);
                RectTransform bar = Box("Path", _mapContent, (a + b) * 0.5f, barSize, new Color(0.55f, 0.5f, 0.42f, 0.9f));
                _spawned.Add(bar.gameObject);
            }
        }

        // 방 칸
        foreach (Entry e in _entries)
        {
            RectTransform tile = Box("Room", _mapContent, Pos(e.Cell), CellSize, e.Fill);
            var outline = tile.gameObject.AddComponent<Outline>();
            outline.effectColor = e.Current ? new Color(1f, 0.95f, 0.55f, 1f) : new Color(0f, 0f, 0f, 0.65f);
            outline.effectDistance = e.Current ? new Vector2(4f, -4f) : new Vector2(2f, -2f);
            _spawned.Add(tile.gameObject);

            if (e.HasIcon)
            {
                RectTransform icon = Box("Icon", tile, new Vector2(0f, 8f), e.IconSprite != null ? new Vector2(46f, 46f) : new Vector2(22f, 22f),
                    e.IconColor);
                Image img = icon.GetComponent<Image>();
                img.sprite = e.IconSprite;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
            else if (!e.Visited)
            {
                Label("?", tile, new Vector2(0f, 6f), CellSize, 34, new Color(1f, 1f, 1f, 0.45f));
            }

            if (!string.IsNullOrEmpty(e.Label))
                Label(e.Label, tile, new Vector2(0f, -26f), new Vector2(CellSize.x, 24f), 17,
                    e.Current ? new Color(0.15f, 0.1f, 0.05f) : new Color(1f, 1f, 1f, e.Visited ? 0.95f : 0.6f));
        }
    }

    // ───────────────────────── 유틸 ─────────────────────────

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static RectTransform Box(string name, Transform parent, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false; // 창 안 어디를 눌러도 배경(닫기 버튼)까지 클릭이 간다
        return rt;
    }

    private Text Label(string value, Transform parent, Vector2 pos, Vector2 size, int fontSize, Color color,
        TextAnchor align = TextAnchor.MiddleCenter)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var text = go.GetComponent<Text>();
        text.font = _font;
        text.text = value;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = align;
        text.raycastTarget = false;
        return text;
    }
}
