using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 왼쪽 위 체력 칸 바로 아래에 붙는 줄:
///  1) 방어도 · 상태 이상 (기세, 힘, 부패 ...) — 이름 위에 마우스를 올리면 설명
///  2) 가지고 있는 유물 아이콘 — 마우스를 올리면 바로 이름과 능력이 뜬다
/// PlayerHealthUI 가 Create 로 만든다 (씬에 따로 둘 필요 없음).
/// </summary>
public class PlayerHudExtras : MonoBehaviour
{
    private const float Pad = 8f;
    private const float IconSize = 46f;
    private const float IconGap = 6f;

    private static readonly Color BackColor = new Color(0.05f, 0.04f, 0.05f, 0.72f);
    private static readonly Color IconBack = new Color(0.16f, 0.12f, 0.1f, 0.95f);
    private static readonly Color IconFrame = new Color(0.86f, 0.68f, 0.36f, 1f);
    private static readonly Color IconHover = new Color(1f, 0.9f, 0.55f, 1f);

    private RectTransform _rect;
    private Image _back;
    private TextMeshProUGUI _status;
    private TextMeshProUGUI _gold;
    private GameManager _game;
    private RectTransform _relicRow;
    private Canvas _canvas;

    private readonly List<Icon> _icons = new List<Icon>();
    private string _relicKey = null;

    private class Icon
    {
        public RectTransform Rect;
        public Image Frame;
        public RelicData Data;
        public string Id;
    }

    /// <summary>상태 이상 줄 (PlayerHealthUI 가 글을 넣는다)</summary>
    public TMP_Text StatusText => _status;

    /// <summary>
    /// 체력 칸(source 글자가 들어 있는, 캔버스 바로 아래 패널) 밑에 붙여 만든다. 못 찾으면 null
    /// </summary>
    public static PlayerHudExtras Create(TMP_Text source)
    {
        if (source == null) return null;

        // 캔버스 바로 아래 자식(= 체력 패널) 찾기
        Transform panel = source.transform;
        Canvas root = source.canvas != null ? source.canvas.rootCanvas : null;
        if (root == null) return null;
        while (panel.parent != null && panel.parent != root.transform) panel = panel.parent;
        if (panel.parent == null) return null;

        var panelRect = panel as RectTransform;
        if (panelRect == null) return null;

        var go = new GameObject("PlayerHudExtras", typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(root.transform, false);
        rect.SetSiblingIndex(panel.GetSiblingIndex() + 1);

        // 패널과 같은 기준점, 패널 아래 끝 가운데에 위쪽을 맞춘다
        rect.anchorMin = panelRect.anchorMin;
        rect.anchorMax = panelRect.anchorMin;
        rect.pivot = new Vector2(0.5f, 1f);
        Vector2 size = panelRect.rect.size;
        Vector2 p = panelRect.anchoredPosition;
        rect.anchoredPosition = new Vector2(
            p.x + (0.5f - panelRect.pivot.x) * size.x,
            p.y - panelRect.pivot.y * size.y - 4f);
        rect.sizeDelta = new Vector2(size.x, 10f);

        var extras = go.AddComponent<PlayerHudExtras>();
        extras.Build(source, size.x);
        extras.BuildGold(panelRect, source);
        return extras;
    }

    private void BuildGold(RectTransform panel, TMP_Text source)
    {
        var header = panel.Find("Title") as RectTransform;
        var go = new GameObject("Gold", typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(header != null ? header : panel, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = header != null ? Vector2.zero : new Vector2(-20f, -15f);
        rect.sizeDelta = new Vector2(240f, 36f);
        _gold = go.AddComponent<TextMeshProUGUI>();
        _gold.font = source.font;
        _gold.color = new Color32(255, 204, 88, 255);
        _gold.alignment = TextAlignmentOptions.MidlineRight;
        _gold.textWrappingMode = TextWrappingModes.NoWrap;
        _gold.enableAutoSizing = true;
        _gold.fontSizeMin = 18f;
        _gold.fontSizeMax = 26f;
        _gold.raycastTarget = false;

        _game = GameManager.Instance;
        _game.GoldChanged += RefreshGold;
        RefreshGold(_game.Gold);
    }

    private void RefreshGold(int gold) => _gold.text = $"{gold:N0} 골드";

    private void OnDestroy()
    {
        if (_game != null) _game.GoldChanged -= RefreshGold;
        if (_gold != null) Destroy(_gold.gameObject);
    }

    private void Build(TMP_Text source, float width)
    {
        _rect = (RectTransform)transform;
        _canvas = GetComponentInParent<Canvas>();

        _back = gameObject.AddComponent<Image>();
        _back.color = BackColor;
        _back.raycastTarget = false;

        var statusGo = new GameObject("Status", typeof(RectTransform));
        var sr = (RectTransform)statusGo.transform;
        sr.SetParent(transform, false);
        sr.anchorMin = new Vector2(0f, 1f);
        sr.anchorMax = new Vector2(1f, 1f);
        sr.pivot = new Vector2(0.5f, 1f);
        _status = statusGo.AddComponent<TextMeshProUGUI>();
        _status.font = source.font;
        _status.fontSize = 22f;
        _status.color = new Color(0.92f, 0.88f, 0.82f);
        _status.alignment = TextAlignmentOptions.TopLeft;
        _status.richText = true;
        _status.textWrappingMode = TextWrappingModes.Normal;
        _status.overflowMode = TextOverflowModes.Overflow;
        _status.raycastTarget = false;
        _status.text = string.Empty;

        var rowGo = new GameObject("Relics", typeof(RectTransform));
        _relicRow = (RectTransform)rowGo.transform;
        _relicRow.SetParent(transform, false);
        _relicRow.anchorMin = new Vector2(0f, 1f);
        _relicRow.anchorMax = new Vector2(1f, 1f);
        _relicRow.pivot = new Vector2(0.5f, 1f);

        Relayout();
    }

    private void LateUpdate()
    {
        RefreshRelics();
        Relayout();
        HoverRelics();
    }

    // ───────────────────────── 배치 ─────────────────────────

    private void Relayout()
    {
        if (_rect == null) return;
        float width = _rect.sizeDelta.x;
        float inner = width - Pad * 2f;
        float y = -Pad;
        bool any = false;

        bool hasStatus = _status != null && !string.IsNullOrEmpty(_status.text);
        _status.gameObject.SetActive(hasStatus);
        if (hasStatus)
        {
            float h = Mathf.Ceil(_status.GetPreferredValues(_status.text, inner, 0f).y);
            var sr = _status.rectTransform;
            sr.offsetMin = new Vector2(Pad, 0f);
            sr.offsetMax = new Vector2(-Pad, 0f);
            sr.anchoredPosition = new Vector2(0f, y);
            sr.sizeDelta = new Vector2(-Pad * 2f, h);
            y -= h + 6f;
            any = true;
        }

        if (_icons.Count > 0)
        {
            int perRow = Mathf.Max(1, Mathf.FloorToInt((inner + IconGap) / (IconSize + IconGap)));
            int rows = Mathf.CeilToInt(_icons.Count / (float)perRow);
            float rowH = rows * IconSize + (rows - 1) * IconGap;
            _relicRow.offsetMin = new Vector2(Pad, 0f);
            _relicRow.offsetMax = new Vector2(-Pad, 0f);
            _relicRow.anchoredPosition = new Vector2(0f, y);
            _relicRow.sizeDelta = new Vector2(-Pad * 2f, rowH);
            for (int i = 0; i < _icons.Count; i++)
            {
                int cx = i % perRow, cy = i / perRow;
                _icons[i].Rect.anchoredPosition = new Vector2(cx * (IconSize + IconGap), -cy * (IconSize + IconGap));
            }
            y -= rowH + 6f;
            any = true;
        }

        _back.enabled = any;
        _rect.sizeDelta = new Vector2(width, any ? -y - 6f + Pad : 0f);
    }

    // ───────────────────────── 유물 ─────────────────────────

    private void RefreshRelics()
    {
        RelicManager relics = RoomRunData.Relics;
        var ids = new List<string>();
        if (relics != null) foreach (string id in relics.OwnedIds) ids.Add(id);
        ids.Sort(System.StringComparer.Ordinal);
        string key = string.Join("|", ids);
        if (key == _relicKey) return;
        _relicKey = key;

        foreach (Icon icon in _icons) if (icon.Rect != null) Destroy(icon.Rect.gameObject);
        _icons.Clear();

        foreach (string id in ids)
        {
            RelicData data = RelicCatalog.Find(id);
            if (data != null && data.developmentOnly) continue;
            _icons.Add(MakeIcon(id, data));
        }
    }

    private Icon MakeIcon(string id, RelicData data)
    {
        var go = new GameObject("Relic " + id, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(_relicRow, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(IconSize, IconSize);

        var frame = go.AddComponent<Image>();
        frame.color = IconFrame;
        frame.raycastTarget = false;

        var backGo = new GameObject("Back", typeof(RectTransform));
        var br = (RectTransform)backGo.transform;
        br.SetParent(rect, false);
        br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one;
        br.offsetMin = new Vector2(2f, 2f); br.offsetMax = new Vector2(-2f, -2f);
        var back = backGo.AddComponent<Image>();
        back.color = IconBack;
        back.raycastTarget = false;

        if (data != null && data.icon != null)
        {
            var artGo = new GameObject("Icon", typeof(RectTransform));
            var ar = (RectTransform)artGo.transform;
            ar.SetParent(rect, false);
            ar.anchorMin = Vector2.zero; ar.anchorMax = Vector2.one;
            ar.offsetMin = new Vector2(5f, 5f); ar.offsetMax = new Vector2(-5f, -5f);
            var art = artGo.AddComponent<Image>();
            art.sprite = data.icon;
            art.preserveAspect = true;
            art.raycastTarget = false;
        }
        else
        {
            // 그림이 없으면 이름 첫 글자
            var txtGo = new GameObject("Letter", typeof(RectTransform));
            var tr = (RectTransform)txtGo.transform;
            tr.SetParent(rect, false);
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            var t = txtGo.AddComponent<TextMeshProUGUI>();
            t.font = _status.font;
            t.fontSize = 24f;
            t.alignment = TextAlignmentOptions.Center;
            t.color = IconFrame;
            t.raycastTarget = false;
            string name = data != null && !string.IsNullOrEmpty(data.relicName) ? data.relicName : id;
            t.text = name.Substring(0, 1);
        }

        return new Icon { Rect = rect, Frame = frame, Data = data, Id = id };
    }

    private void HoverRelics()
    {
        if (_icons.Count == 0) return;
        Vector2 mouse = MousePosition();
        Camera cam = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;

        foreach (Icon icon in _icons)
        {
            bool over = RectTransformUtility.RectangleContainsScreenPoint(icon.Rect, mouse, cam);
            icon.Frame.color = over ? IconHover : IconFrame;
            if (!over) continue;

            RelicData d = icon.Data;
            string title = d != null && !string.IsNullOrEmpty(d.relicName) ? d.relicName : icon.Id;
            var body = new StringBuilder();
            if (d != null && !string.IsNullOrEmpty(d.description)) body.Append(d.description);
            else body.Append("설명이 없는 유물");
            if (d != null && !string.IsNullOrEmpty(d.rarity) && d.rarity == "Boss") body.Append("\n\n[보스 유물]");
            KeywordTooltip.ShowText(title, body.ToString());
        }
    }

    private static Vector2 MousePosition()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null) return Mouse.current.position.ReadValue();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.mousePosition;
#else
        return Vector2.zero;
#endif
    }
}
