using UnityEngine;

/// <summary>
/// IMGUI(OnGUI) 로 그리는 보상 / 상점 / 카드 선택 창의 공용 크기·스타일.
/// - 1920x1080 기준 좌표로 그리고 GUI.matrix 로 실제 해상도에 맞게 확대/축소한다 (해상도가 높아도 작아지지 않음)
/// - 창은 화면 정중앙에 놓는다
/// 사용법:
///   Matrix4x4 prev = GameGUI.Begin();
///   Rect r = GameGUI.CenterRect(900, 600);
///   GUILayout.BeginArea(r, GameGUI.Panel); ... GUILayout.EndArea();
///   GameGUI.End(prev);
/// </summary>
public static class GameGUI
{
    public const float RefWidth = 1920f;
    public const float RefHeight = 1080f;

    private static Font _font;
    private static Texture2D _panelTex;
    private static Texture2D _buttonTex;
    private static Texture2D _buttonHoverTex;
    private static Texture2D _buttonActiveTex;

    public static GUIStyle Panel { get; private set; }
    public static GUIStyle Title { get; private set; }
    public static GUIStyle Label { get; private set; }
    public static GUIStyle Button { get; private set; }
    public static GUIStyle CardButton { get; private set; }

    /// <summary>기준 해상도 대비 확대 배율</summary>
    public static float Scale => Mathf.Max(0.5f, Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight));

    /// <summary>GUI.matrix 적용 후의 화면 크기 (이 좌표계로 그린다)</summary>
    public static Vector2 VirtualSize => new Vector2(Screen.width / Scale, Screen.height / Scale);

    /// <summary>배율을 적용하고 스타일을 준비한다. 돌려받은 값을 End 에 넘길 것</summary>
    public static Matrix4x4 Begin()
    {
        Matrix4x4 previous = GUI.matrix;
        float s = Scale;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
        EnsureStyles();
        return previous;
    }

    public static void End(Matrix4x4 previous)
    {
        GUI.matrix = previous;
    }

    /// <summary>화면 정중앙에 width x height 창 (화면보다 크면 줄인다)</summary>
    public static Rect CenterRect(float width, float height)
    {
        Vector2 v = VirtualSize;
        width = Mathf.Min(width, v.x - 40f);
        height = Mathf.Min(height, v.y - 40f);
        return new Rect((v.x - width) * 0.5f, (v.y - height) * 0.5f, width, height);
    }

    /// <summary>카드 버튼 글자: 이름(비용) · 희귀도 + 설명</summary>
    public static string CardText(CardData card, string prefix = null)
    {
        if (card == null) return "";
        string rarity;
        string color;
        switch (card.Rarity)
        {
            case CardRarity.Rare: rarity = "희귀"; color = "#e8b04a"; break;
            case CardRarity.Uncommon: rarity = "특수"; color = "#7fb6e8"; break;
            case CardRarity.Basic: rarity = "기본"; color = "#b8aea4"; break;
            default: rarity = "일반"; color = "#d8d0c4"; break;
        }
        string head = $"<b>{card.CardName}</b>  <color=#c9b48a>({card.CostLabel})</color>  ·  <color={color}>{rarity}</color>";
        if (!string.IsNullOrEmpty(prefix)) head = prefix + "   " + head;
        return $"{head}\n<size=22><color=#cfc6bb>{KeywordGlossary.MarkupIMGUI(card.Description)}</color></size>";
    }

    /// <summary>카드 버튼. 마우스를 올리면 카드 설명에 나오는 게임 용어 설명을 툴팁으로 띄운다</summary>
    public static bool CardButtonWithTips(string label, CardData card, params GUILayoutOption[] options)
    {
        bool clicked = GUILayout.Button(label, CardButton, options);
        if (card != null && Event.current.type == EventType.Repaint &&
            GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
            KeywordTooltip.ShowAllIn(card.Description);
        return clicked;
    }

    private static void EnsureStyles()
    {
        if (Panel != null && _panelTex != null && _font != null) return;

        if (_font == null)
            _font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Noto Sans CJK KR", "Arial" }, 24);

        _panelTex = MakeTex(new Color(0.07f, 0.06f, 0.07f, 0.94f));
        _buttonTex = MakeTex(new Color(0.20f, 0.17f, 0.18f, 1f));
        _buttonHoverTex = MakeTex(new Color(0.32f, 0.26f, 0.24f, 1f));
        _buttonActiveTex = MakeTex(new Color(0.45f, 0.35f, 0.28f, 1f));

        Panel = new GUIStyle(GUI.skin.box)
        {
            padding = new RectOffset(36, 36, 30, 30),
            normal = { background = _panelTex }
        };

        Title = new GUIStyle(GUI.skin.label)
        {
            font = _font, fontSize = 36, fontStyle = FontStyle.Bold, richText = true,
            alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.95f, 0.88f, 0.74f) }
        };

        Label = new GUIStyle(GUI.skin.label)
        {
            font = _font, fontSize = 26, richText = true, wordWrap = true,
            alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.86f, 0.82f, 0.76f) }
        };

        Button = new GUIStyle(GUI.skin.button)
        {
            font = _font, fontSize = 26, richText = true, wordWrap = true,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(16, 16, 12, 12),
            margin = new RectOffset(0, 0, 8, 8)
        };
        SetButtonColors(Button);

        CardButton = new GUIStyle(Button)
        {
            fontSize = 28, alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(28, 28, 16, 16),
            margin = new RectOffset(0, 0, 10, 10)
        };
        SetButtonColors(CardButton);
    }

    private static void SetButtonColors(GUIStyle s)
    {
        Color text = new Color(0.96f, 0.92f, 0.86f);
        s.normal.background = _buttonTex; s.normal.textColor = text;
        s.hover.background = _buttonHoverTex; s.hover.textColor = Color.white;
        s.active.background = _buttonActiveTex; s.active.textColor = Color.white;
        s.focused.background = _buttonTex; s.focused.textColor = text;
        s.onNormal.background = _buttonTex; s.onHover.background = _buttonHoverTex;
    }

    private static Texture2D MakeTex(Color c)
    {
        var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }
}
