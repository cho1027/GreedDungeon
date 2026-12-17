using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 튜토리얼 (여러 장을 넘겨 보는 설명 창). 씬에 둘 필요 없다.
///  - 게임을 맨 처음 시작했을 때 한 번만 저절로 뜬다 (PlayerPrefs "gd.tutorialDone").
///    한 번 본 뒤에는 '처음부터' 로 새로 시작해도 다시 뜨지 않는다.
///  - 설정 → '튜토리얼 다시 보기' 로만 다시 볼 수 있다 (TutorialUI.Show()).
///  - 넘기기: 다음/이전 버튼, → ← (D A) 키, Enter / Space.  Esc 또는 '건너뛰기' 로 닫기
/// </summary>
public class TutorialUI : MonoBehaviour
{
    private const string DoneKey = "gd.tutorialDone";
    private const float AutoShowDelay = 0.7f;

    private static readonly Color Dim = new Color(0f, 0f, 0f, 0.78f);
    private static readonly Color BorderColor = new Color(.55f, .4f, .2f, 1f);
    private static readonly Color PanelColor = new Color(.07f, .055f, .045f, .98f);
    private static readonly Color ButtonColor = new Color(.2f, .13f, .08f, 1f);
    private static readonly Color AccentButton = new Color(.42f, .26f, .1f, 1f);
    private static readonly Color TitleColor = new Color(1f, .82f, .5f);
    private static readonly Color TextColor = new Color(.95f, .89f, .8f);
    private static readonly Color DimText = new Color(.7f, .62f, .5f);

    // 그림 칸 색
    private static readonly Color FloorColor = new Color(.18f, .15f, .13f, 1f);
    private static readonly Color PlayerColor = new Color(.95f, .78f, .35f, 1f);
    private static readonly Color AttackColor = new Color(.78f, .16f, .12f, 1f);
    private static readonly Color RangeColor = new Color(.62f, .5f, .22f, 1f);
    private static readonly Color SkillColor = new Color(.25f, .45f, .8f, 1f);
    private static readonly Color EnemyColor = new Color(.45f, .1f, .28f, 1f);
    private static readonly Color RoomColor = new Color(.35f, .3f, .26f, 1f);
    private static readonly Color BossColor = new Color(.6f, .08f, .08f, 1f);

    private static TutorialUI _instance;

    /// <summary>튜토리얼 창이 열려 있는지</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>시연 모드(F5) 동안에는 저절로 뜨지 않는다 (본 기록도 남기지 않음)</summary>
    public static bool SuppressAuto { get; set; }

    /// <summary>열려 있으면 닫는다</summary>
    public static void Hide()
    {
        if (_instance != null) _instance.CloseTutorial();
    }

    /// <summary>이미 한 번 봤는지 (저절로 뜨는 것은 처음 한 번뿐)</summary>
    public static bool Done
    {
        get => PlayerPrefs.GetInt(DoneKey, 0) == 1;
        private set { PlayerPrefs.SetInt(DoneKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    private struct Page
    {
        public string Title;
        public string Body;
        public string[] Diagram; // 한 줄 = 한 행. 글자 뜻은 CellColor 참고 (null 이면 그림 없음)
        public string Legend;
    }

    private static readonly Page[] Pages =
    {
        new Page
        {
            Title = "탐욕의 던전에 온 것을 환영한다",
            Body = "방을 하나씩 지나며 각 스테이지 끝에 있는 <color=#FF8A70>보스</color>를 쓰러뜨려라.\n\n" +
                   "보스를 잡으면 포탈이 열리고 다음 스테이지로 간다. " +
                   "<b>마지막 스테이지의 보스</b>를 잡으면 던전 정복.\n\n" +
                   "체력이 0 이 되면 판이 끝나고, 처음부터 다시 시작해야 한다.",
            Diagram = new[] { ".RRK", "RSR.", ".R.." },
            Legend = "<color=#F2C75A>■</color> 시작방   <color=#9A1414>■</color> 보스방   <color=#5A4D42>■</color> 다른 방",
        },
        new Page
        {
            Title = "이동",
            Body = "<b>W A S D</b> 또는 <b>방향키</b>로 한 칸씩 움직인다.\n\n" +
                   "전투 중에는 <color=#F2C75A>매 턴 첫 이동은 무료</color>, 그다음부터는 한 칸마다 <b>코스트 1</b>을 쓴다.\n\n" +
                   "적이 없는 방에서는 마음껏 걸어 다닐 수 있다. 열린 문으로 걸어 나가면 옆 방으로 간다.",
            Diagram = new[] { "00000", "00#00", "0#^#0", "00#00", "00000" },
            Legend = "<color=#F2C75A>■</color> 나   <color=#9E8038>■</color> 갈 수 있는 칸",
        },
        new Page
        {
            Title = "카드 쓰기",
            Body = "아래 손패의 카드를 <b>끌어서 게임판 위에 놓으면</b> 사용된다.\n\n" +
                   "카드 왼쪽 위 숫자가 <b>코스트</b>. 매 턴 코스트가 다시 채워지고 카드를 새로 뽑는다.\n\n" +
                   "카드를 끄는 동안 쓸 수 있는 칸이 <color=#C9A24A>금색</color>으로, 맞을 칸이 <color=#E0443A>붉은색</color>(공격) 또는 " +
                   "<color=#5C8DE0>푸른색</color>(방어·보조)으로 보인다. 카드는 작고 투명해져서 뒤쪽 칸을 가리지 않는다.",
            Diagram = new[] { "00E00", "0#$#0", "0###0", "00^00", "00000" },
            Legend = "<color=#F2C75A>■</color> 나   <color=#9E8038>■</color> 쓸 수 있는 칸   <color=#C72A1F>■</color> 맞을 칸   <color=#721747>■</color> 적",
        },
        new Page
        {
            Title = "적의 예고",
            Body = "적 머리 위에는 <b>다음에 할 행동</b>이 미리 보이고, 바닥의 <color=#E0443A>붉은 칸</color>이 곧 공격받을 곳이다.\n\n" +
                   "적은 예고한 행동을 그대로 한 다음 움직이고, 다시 새 행동을 예고한다. " +
                   "붉은 칸에서 벗어나거나 방어도를 쌓아 막아라.\n\n" +
                   "여러 적이 나를 노리면 오른쪽 <b>지도 아래 창</b>에 누가 때리는지와 받을 피해 합계가 나온다.",
            Diagram = new[] { "00E00", "0$$$0", "00$00", "0000^" },
            Legend = "<color=#721747>■</color> 적   <color=#C72A1F>■</color> 예고된 공격 칸   <color=#F2C75A>■</color> 나 (피했다!)",
        },
        new Page
        {
            Title = "방어도 · 상태 이상 · 유물",
            Body = "<color=#5C8DE0>방어도</color>는 받는 피해를 먼저 막아 준다. 방어 카드로 쌓는다.\n\n" +
                   "왼쪽 위 <b>체력 바로 아래</b>에 방어도와 기세·부패 같은 <b>상태 이상</b>이 표시된다. " +
                   "밑줄 친 이름에 마우스를 올리면 설명이 나온다.\n\n" +
                   "그 아래에는 가진 <b>유물</b> 아이콘이 놓인다. 아이콘에 마우스를 올리면 바로 능력이 보인다.",
        },
        new Page
        {
            Title = "턴 종료와 덱",
            Body = "할 일을 마쳤으면 <b>턴 종료</b> 버튼을 눌러 적에게 차례를 넘긴다.\n\n" +
                   "쓴 카드는 <b>버린 카드</b> 더미로 간다. 뽑을 카드가 떨어지면 버린 카드를 섞어 다시 덱으로 만든다.\n\n" +
                   "화면 아래쪽 카드 더미를 누르면 안에 든 카드를 볼 수 있다.",
        },
        new Page
        {
            Title = "방과 보상",
            Body = "오른쪽 위 <b>지도</b>에서 가 본 방과 이어진 방을 확인할 수 있다.\n\n" +
                   "전투에서 이기면 <b>카드 보상</b>과 골드를 얻는다. 엘리트 방은 더 강하지만 보상도 좋다.\n" +
                   "모닥불(휴식) · 상점 · 보물 방도 있다.\n\n" +
                   "보스를 쓰러뜨리면 <color=#F2C75A>보스 유물</color> 하나를 고를 수 있다. 강력하지만 대가가 따른다.",
            Diagram = new[] { "RRR.", "R.RK", "SR.." },
            Legend = "<color=#F2C75A>■</color> 시작방   <color=#9A1414>■</color> 보스방",
        },
        new Page
        {
            Title = "저장과 설정",
            Body = "방에 들어갈 때와 전투가 끝날 때 <b>자동으로 저장</b>된다.\n\n" +
                   "<b>Esc</b> 또는 오른쪽 위 <b>설정</b> 버튼 → <b>저장 후 종료</b>로 그만두고, 타이틀의 <b>이어하기</b>로 계속할 수 있다.\n\n" +
                   "이 튜토리얼은 처음 한 번만 나온다. 다시 보고 싶으면 설정의 <b>튜토리얼 다시 보기</b>를 누르자.\n\n" +
                   "<color=#F2C75A>행운을 빈다, 모험가.</color>",
        },
    };

    private Font _font;
    private GameObject _root;
    private Text _title, _body, _legend, _pageLabel, _nextLabel;
    private RectTransform _diagram;
    private Button _prevButton;
    private int _page;
    private float _prevTimeScale = 1f;
    private float _autoTimer = -1f;
    private readonly List<GameObject> _cells = new List<GameObject>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;
        var go = new GameObject("Tutorial UI");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<TutorialUI>();
    }

    /// <summary>튜토리얼을 처음 장부터 연다 (설정의 '다시 보기')</summary>
    private System.Action _afterClose;

    public static void Show(System.Action afterClose = null)
    {
        if (_instance == null) Bootstrap();
        _instance._afterClose = afterClose;
        _instance.Open();
    }

    private void Awake()
    {
        try { _font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 32); }
        catch { _font = null; }
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1100; // 설정(1000) 위, 화면 어둡게(5000) 아래
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        Build();
        _root.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_instance == this) { _instance = null; IsOpen = false; }
        InputBlock.Release(this);
    }

    private void Update()
    {
        if (IsOpen)
        {
            HandleKeys();
            return;
        }

        // 맨 처음 게임 화면에 들어왔을 때 한 번만 저절로
        if (Done || SuppressAuto) return;
        if (!InGameplayReady())
        {
            _autoTimer = -1f;
            return;
        }
        if (_autoTimer < 0f) _autoTimer = AutoShowDelay;
        _autoTimer -= Time.unscaledDeltaTime;
        if (_autoTimer <= 0f) Open();
    }

    private static bool InGameplayReady()
    {
        if (GameSettingsUI.IsOpen || ScreenFader.IsBusy || ClearCinematic.IsPlaying) return false;
        var rooms = FindAnyObjectByType<RoomTransitionController>();
        return rooms != null && rooms.CurrentRoom != null && !rooms.IsTransitioning;
    }

    // ───────────────────────── 열기 / 닫기 ─────────────────────────

    private void Open()
    {
        Done = true; // 한 번 보여 주면 끝 (처음부터 다시 해도 저절로 뜨지 않는다)
        _autoTimer = -1f;
        if (GameSettingsUI.IsOpen) GameSettingsUI.Close();

        if (!IsOpen)
        {
            IsOpen = true;
            _prevTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            InputBlock.Take(this);
            _root.SetActive(true);
            GameSfx.Play(Sfx.UiOpen);
        }
        SetPage(0);
    }

    private void CloseTutorial()
    {
        if (!IsOpen) return;
        IsOpen = false;
        _root.SetActive(false);
        Time.timeScale = _prevTimeScale <= 0f ? 0f : 1f;
        GameSfx.Play(Sfx.UiClick);
        StartCoroutine(ReleaseInputNextFrame()); // 닫는 Esc 가 같은 순간 설정을 열지 않게
        var callback = _afterClose;
        _afterClose = null;
        callback?.Invoke();
    }

    private System.Collections.IEnumerator ReleaseInputNextFrame()
    {
        yield return null;
        yield return null;
        if (!IsOpen) InputBlock.Release(this);
    }

    private void Next()
    {
        if (_page >= Pages.Length - 1) { CloseTutorial(); return; }
        GameSfx.Play(Sfx.CardHover);
        SetPage(_page + 1);
    }

    private void Prev()
    {
        if (_page <= 0) return;
        GameSfx.Play(Sfx.CardHover);
        SetPage(_page - 1);
    }

    private void HandleKeys()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (kb.escapeKey.wasPressedThisFrame) CloseTutorial();
        else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame ||
                 kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Next();
        else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Prev();
#else
        if (Input.GetKeyDown(KeyCode.Escape)) CloseTutorial();
        else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) ||
                 Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) Next();
        else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Prev();
#endif
    }

    // ───────────────────────── 장 표시 ─────────────────────────

    private void SetPage(int index)
    {
        _page = Mathf.Clamp(index, 0, Pages.Length - 1);
        Page p = Pages[_page];

        _title.text = p.Title;
        _body.text = p.Body;
        _pageLabel.text = $"{_page + 1} / {Pages.Length}";
        _nextLabel.text = _page == Pages.Length - 1 ? "시작하기" : "다음  ▶";
        _prevButton.interactable = _page > 0;
        _prevButton.GetComponentInChildren<Text>().color = _page > 0 ? TextColor : new Color(TextColor.r, TextColor.g, TextColor.b, 0.3f);

        bool hasDiagram = p.Diagram != null && p.Diagram.Length > 0;
        var bodyRect = _body.rectTransform;
        bodyRect.sizeDelta = new Vector2(hasDiagram ? 600f : 980f, 430f);
        bodyRect.anchoredPosition = new Vector2(hasDiagram ? -230f : 0f, 10f);
        DrawDiagram(hasDiagram ? p.Diagram : null);
        _legend.text = hasDiagram ? (p.Legend ?? "") : "";
    }

    private void DrawDiagram(string[] rows)
    {
        foreach (GameObject c in _cells) Destroy(c);
        _cells.Clear();
        _diagram.gameObject.SetActive(rows != null);
        if (rows == null) return;

        int h = rows.Length, w = 0;
        foreach (string r in rows) w = Mathf.Max(w, r.Length);
        const float area = 320f;
        float gap = 5f;
        float size = Mathf.Min(64f, (area - gap * (Mathf.Max(w, h) - 1)) / Mathf.Max(w, h));
        float totalW = w * size + (w - 1) * gap;
        float totalH = h * size + (h - 1) * gap;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                char ch = rows[y][x];
                if (ch == '.') continue;
                var go = new GameObject("Cell", typeof(RectTransform));
                var rect = (RectTransform)go.transform;
                rect.SetParent(_diagram, false);
                rect.sizeDelta = new Vector2(size, size);
                rect.anchoredPosition = new Vector2(-totalW / 2f + size / 2f + x * (size + gap),
                                                    totalH / 2f - size / 2f - y * (size + gap));
                var img = go.AddComponent<Image>();
                img.color = CellColor(ch);
                img.raycastTarget = false;
                string mark = CellMark(ch);
                if (mark != null) Label(mark, rect, Vector2.zero, new Vector2(size, size), Mathf.RoundToInt(size * 0.42f), Color.white, FontStyle.Bold);
                _cells.Add(go);
            }
        }
    }

    // 그림 글자: 0 바닥, ^ 나, $ 공격 칸, # 이동/사용 가능 칸, * 보조 칸, E 적, R 방, S 시작방, K 보스방
    private static Color CellColor(char ch)
    {
        switch (ch)
        {
            case '^': return PlayerColor;
            case '$': return AttackColor;
            case '#': return RangeColor;
            case '*': return SkillColor;
            case 'E': return EnemyColor;
            case 'R': return RoomColor;
            case 'S': return PlayerColor;
            case 'K': return BossColor;
            default: return FloorColor;
        }
    }

    private static string CellMark(char ch)
    {
        switch (ch)
        {
            case '^': return "나";
            case 'E': return "적";
            case 'S': return "시작";
            case 'K': return "보스";
            default: return null;
        }
    }

    // ───────────────────────── 화면 만들기 ─────────────────────────

    private void Build()
    {
        RectTransform blocker = Element("Tutorial", transform, Vector2.zero, Vector2.zero);
        blocker.anchorMin = Vector2.zero; blocker.anchorMax = Vector2.one;
        blocker.offsetMin = blocker.offsetMax = Vector2.zero;
        blocker.gameObject.AddComponent<Image>().color = Dim;
        _root = blocker.gameObject;

        RectTransform border = Element("Border", blocker, Vector2.zero, new Vector2(1148, 708));
        border.gameObject.AddComponent<Image>().color = BorderColor;
        RectTransform panel = Element("Panel", border, Vector2.zero, new Vector2(1140, 700));
        panel.gameObject.AddComponent<Image>().color = PanelColor;

        Label("튜토리얼", panel, new Vector2(-470, 312), new Vector2(200, 36), 22, DimText, FontStyle.Normal, TextAnchor.MiddleLeft);
        _title = Label("", panel, new Vector2(0, 265), new Vector2(1060, 64), 42, TitleColor, FontStyle.Bold);

        RectTransform line = Element("Line", panel, new Vector2(0, 225), new Vector2(1060, 3));
        line.gameObject.AddComponent<Image>().color = new Color(BorderColor.r, BorderColor.g, BorderColor.b, 0.6f);

        _body = Label("", panel, new Vector2(-230, 10), new Vector2(600, 430), 27, TextColor, FontStyle.Normal, TextAnchor.UpperLeft);
        _body.horizontalOverflow = HorizontalWrapMode.Wrap;
        _body.verticalOverflow = VerticalWrapMode.Overflow;
        _body.lineSpacing = 1.15f;
        _body.supportRichText = true;

        _diagram = Element("Diagram", panel, new Vector2(330, 40), new Vector2(340, 340));
        var diagramBack = _diagram.gameObject.AddComponent<Image>();
        diagramBack.color = new Color(0.03f, 0.025f, 0.02f, 1f);
        diagramBack.raycastTarget = false;

        _legend = Label("", panel, new Vector2(330, -160), new Vector2(420, 60), 19, DimText);
        _legend.horizontalOverflow = HorizontalWrapMode.Wrap;
        _legend.supportRichText = true;

        _pageLabel = Label("", panel, new Vector2(0, -295), new Vector2(200, 40), 24, DimText);

        _prevButton = MakeButton(panel, new Vector2(-400, -295), new Vector2(220, 64), ButtonColor, Prev, "◀  이전").GetComponentInParent<Button>();
        _nextLabel = MakeButton(panel, new Vector2(400, -295), new Vector2(220, 64), AccentButton, Next, "다음  ▶");

        Text skip = MakeButton(panel, new Vector2(470, 312), new Vector2(160, 46), ButtonColor, CloseTutorial, "건너뛰기");
        skip.fontSize = 22;
    }

    private RectTransform Element(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = pos;
        return rect;
    }

    private Text Label(string value, Transform parent, Vector2 pos, Vector2 size, int fontSize, Color color,
                       FontStyle style = FontStyle.Normal, TextAnchor align = TextAnchor.MiddleCenter)
    {
        RectTransform rect = Element("Text", parent, pos, size);
        var text = rect.gameObject.AddComponent<Text>();
        text.font = _font; text.text = value; text.fontSize = fontSize; text.color = color;
        text.fontStyle = style; text.alignment = align; text.raycastTarget = false;
        text.supportRichText = true;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        return text;
    }

    private Text MakeButton(Transform parent, Vector2 pos, Vector2 size, Color color, UnityEngine.Events.UnityAction action, string label)
    {
        RectTransform rect = Element("Button", parent, pos, size);
        rect.gameObject.AddComponent<Image>().color = color;
        var button = rect.gameObject.AddComponent<Button>();
        button.onClick.AddListener(action);
        return Label(label, rect, Vector2.zero, size, 26, TextColor);
    }
}
