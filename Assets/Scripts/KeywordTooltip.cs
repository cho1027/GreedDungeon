using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 용어 설명 툴팁. 마우스 근처에 작은 설명 창을 띄운다 (IMGUI 로 그려서 모든 UI 위에 보인다).
/// 매 프레임 Show 를 불러야 보이고, 부르지 않으면 바로 사라진다.
///  - Show("기세")          : 용어 하나 (KeywordLinkHover 가 TMP 글의 밑줄 친 용어 위에서 부른다)
///  - ShowAllIn(카드 설명)  : 글에 들어 있는 용어 전부 (보상/상점 창 카드 버튼 위에서 부른다)
/// 씬에 둘 필요 없이 처음 쓸 때 자동으로 생긴다.
/// </summary>
public class KeywordTooltip : MonoBehaviour
{
    private static KeywordTooltip _instance;

    private readonly List<KeywordGlossary.Entry> _entries = new List<KeywordGlossary.Entry>();
    private int _shownFrame = -10;
    private GUIStyle _box, _title, _body;

    private static KeywordTooltip Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("Keyword Tooltip");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<KeywordTooltip>();
            }
            return _instance;
        }
    }

    /// <summary>용어 하나의 설명을 이번 프레임에 띄운다</summary>
    public static void Show(string term)
    {
        KeywordGlossary.Entry e = KeywordGlossary.Get(term);
        if (e == null) return;
        KeywordTooltip t = Instance;
        t.Begin();
        if (!t._entries.Contains(e)) t._entries.Add(e);
    }

    /// <summary>글에 들어 있는 용어 전부의 설명을 이번 프레임에 띄운다</summary>
    public static void ShowAllIn(string text)
    {
        List<KeywordGlossary.Entry> found = KeywordGlossary.FindIn(text);
        if (found.Count == 0) return;
        KeywordTooltip t = Instance;
        t.Begin();
        foreach (var e in found) if (!t._entries.Contains(e)) t._entries.Add(e);
    }

    private static readonly Dictionary<string, KeywordGlossary.Entry> Custom = new Dictionary<string, KeywordGlossary.Entry>();

    /// <summary>용어집에 없는 제목 + 설명을 이번 프레임에 띄운다 (유물 아이콘 위 등)</summary>
    public static void ShowText(string title, string description)
    {
        if (string.IsNullOrEmpty(title) && string.IsNullOrEmpty(description)) return;
        string key = (title ?? "") + "\u0001" + (description ?? "");
        if (!Custom.TryGetValue(key, out KeywordGlossary.Entry e))
        {
            e = new KeywordGlossary.Entry { Term = title ?? "", Description = description ?? "" };
            Custom[key] = e;
        }
        KeywordTooltip t = Instance;
        t.Begin();
        if (!t._entries.Contains(e)) t._entries.Add(e);
    }

    private void Begin()
    {
        // 같은 프레임(또는 바로 이어진 OnGUI)에서는 쌓고, 새 프레임이면 비우고 시작
        if (_shownFrame != Time.frameCount) _entries.Clear();
        _shownFrame = Time.frameCount;
    }

    private void OnGUI()
    {
        if (_entries.Count == 0 || Time.frameCount - _shownFrame > 1) return;

        Matrix4x4 previous = GameGUI.Begin();
        GUI.depth = -1000;
        EnsureStyles();

        const float width = 460f;
        const float pad = 18f;
        float height = pad;
        var heights = new List<float>();
        foreach (var e in _entries)
        {
            float h = 34f + _body.CalcHeight(new GUIContent(e.Description), width - pad * 2f) + 10f;
            heights.Add(h);
            height += h;
        }
        height += pad - 10f;

        Vector2 mouse = Event.current.mousePosition;
        Vector2 v = GameGUI.VirtualSize;
        float x = mouse.x + 24f;
        float y = mouse.y + 24f;
        if (x + width > v.x - 8f) x = mouse.x - width - 16f;
        if (y + height > v.y - 8f) y = v.y - height - 8f;
        x = Mathf.Max(8f, x);
        y = Mathf.Max(8f, y);

        GUI.Box(new Rect(x, y, width, height), GUIContent.none, _box);
        float cy = y + pad;
        for (int i = 0; i < _entries.Count; i++)
        {
            KeywordGlossary.Entry e = _entries[i];
            GUI.Label(new Rect(x + pad, cy, width - pad * 2f, 32f), e.Term, _title);
            GUI.Label(new Rect(x + pad, cy + 34f, width - pad * 2f, heights[i] - 44f), e.Description, _body);
            cy += heights[i];
        }

        GameGUI.End(previous);
    }

    private void EnsureStyles()
    {
        if (_box != null && _box.normal.background != null) return;

        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        tex.SetPixel(0, 0, new Color(0.05f, 0.04f, 0.05f, 0.96f));
        tex.Apply();

        _box = new GUIStyle(GUI.skin.box) { normal = { background = tex } };
        _title = new GUIStyle(GameGUI.Title)
        {
            fontSize = 26, alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(0.94f, 0.78f, 0.48f) }
        };
        _body = new GUIStyle(GameGUI.Label)
        {
            fontSize = 22, alignment = TextAnchor.UpperLeft, wordWrap = true,
            normal = { textColor = new Color(0.88f, 0.84f, 0.79f) }
        };
    }
}
