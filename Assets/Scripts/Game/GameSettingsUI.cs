using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// 설정 화면. 씬에 둘 필요 없다 (게임 시작 시 스스로 만들어진다).
///  - 열기: Esc 키 또는 화면 오른쪽 위 '설정' 버튼 (타이틀·게임 씬 모두)
///  - 열려 있는 동안 게임 시간이 멈추고 플레이어 이동이 잠긴다
///  - 항목: 전체 음량, 효과음 음량, 화면 흔들림, 타격 멈춤, 전체 화면, 소리 테스트, 기본값,
///          튜토리얼 다시 보기, 저장 후 종료(게임 중에만)
/// </summary>
public class GameSettingsUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    private static readonly Color PanelColor = new Color(.07f, .055f, .045f, .98f);
    private static readonly Color BorderColor = new Color(.45f, .33f, .18f, 1f);
    private static readonly Color ButtonColor = new Color(.2f, .13f, .08f, 1f);
    private static readonly Color TextColor = new Color(1f, .9f, .73f);
    private static readonly Color DimText = new Color(.75f, .66f, .52f);
    private static readonly Color FillColor = new Color(.78f, .55f, .25f, 1f);

    private static GameSettingsUI _instance;

    private Font _font;
    private Canvas _canvas;
    private GameObject _window;
    private GameObject _recordsPanel;
    private Text _recordValues;
    private Text _masterValue, _sfxValue, _bgmValue;
    private Slider _master, _sfx, _bgm;
    private Text _shakeLabel, _hitStopLabel, _fullscreenLabel;
    private Button _saveQuitButton;
    private Text _saveQuitLabel;
    private float _prevTimeScale = 1f;
    private float _nextPreview;
    private bool _viewerWasOpen;
    private bool _inputBlockWasActive; // 치트 창이 Esc 로 닫히는 같은 순간에는 설정을 열지 않는다
    private bool _refreshing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;
        var go = new GameObject("Game Settings UI");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<GameSettingsUI>();
    }

    public static void Open() { if (_instance != null) _instance.SetOpen(true); }
    public static void Close() { if (_instance != null) _instance.SetOpen(false); }

    private void Awake()
    {
        try { _font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 32); }
        catch { _font = null; }
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 1000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        BuildCornerButton();
        BuildRecords();
        BuildWindow();
        _window.SetActive(false);
        GameSettings.Changed += Refresh;
    }

    private void OnDestroy()
    {
        GameSettings.Changed -= Refresh;
        if (_instance == this) { _instance = null; IsOpen = false; }
    }

    private void Update()
    {
        EnsureEventSystem();
        if (_recordsPanel.activeSelf)
        {
            if (!GameManager.HasInstance || !GameManager.Instance.InLobby || ScreenFader.IsBusy ||
                (EscapePressed() && !ClearCinematic.CloseRecordDetails()))
                SetRecords(false);
            return;
        }

        // 덱 보기 창이 Esc 로 닫히는 같은 순간에는 설정을 열지 않는다
        CardPileViewer viewer = IsOpen ? null : FindFirstObjectByType<CardPileViewer>();
        bool viewerOpen = viewer != null && viewer.IsOpen;

        if (EscapePressed() && !viewerOpen && !_viewerWasOpen && !InputBlock.Active && !_inputBlockWasActive) SetOpen(!IsOpen);
        _inputBlockWasActive = InputBlock.Active;
        _viewerWasOpen = viewerOpen;
    }

    private static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    // 씬에 EventSystem 이 없으면 버튼이 눌리지 않으므로 하나 만든다
    private float _nextEventSystemCheck;
    private void EnsureEventSystem()
    {
        if (Time.unscaledTime < _nextEventSystemCheck) return;
        _nextEventSystemCheck = Time.unscaledTime + 1f;
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    private void SetOpen(bool open)
    {
        if (IsOpen == open) return;
        IsOpen = open;
        _window.SetActive(open);
        if (open)
        {
            _prevTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            Refresh();
            GameSfx.Play(Sfx.UiOpen);
        }
        else
        {
            // 타격 멈춤(0.05배) 도중에 열었더라도 닫을 때는 정상 속도로 돌린다. 원래 멈춰 있었다면 그대로 둔다
            Time.timeScale = _prevTimeScale <= 0f ? 0f : 1f;
            GameSfx.Play(Sfx.UiClick);
        }
    }

    // ───────────────────────── 화면 만들기 ─────────────────────────

    private void BuildCornerButton()
    {
        RectTransform rect = Element("Settings Button", transform, Vector2.zero, new Vector2(130, 52));
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-18, -18);
        rect.gameObject.AddComponent<Image>().color = new Color(.12f, .08f, .05f, .85f);
        var button = rect.gameObject.AddComponent<Button>();
        button.onClick.AddListener(() => SetOpen(!IsOpen));
        Label("설정", rect, Vector2.zero, rect.sizeDelta, 24, TextColor);
    }

    private RectTransform _wallScroll;
    private GridPlayer _lobbyPlayer;

    private void LateUpdate()
    {
        bool lobby = GameManager.HasInstance && GameManager.Instance.InLobby;
        if (lobby && _lobbyPlayer == null) _lobbyPlayer = FindAnyObjectByType<GridPlayer>();
        RoomGrid grid = lobby && _lobbyPlayer != null ? _lobbyPlayer.CurrentRoom : null;
        Camera cam = grid != null ? _lobbyPlayer.Camera : null;
        if (grid == null || cam == null)
        {
            if (_wallScroll != null && _wallScroll.gameObject.activeSelf) _wallScroll.gameObject.SetActive(false);
            return;
        }

        // 북쪽 벽의 64px 중 아래 42px가 벽돌 면이다. 카메라 이동과 창 크기 변경을 반영한다.
        const float face = 42f, tile = 64f;
        if (_wallScroll == null)
        {
            _wallScroll = Element("Records Scroll", transform, Vector2.zero, new Vector2(104, face) * 4f);
            _wallScroll.SetAsFirstSibling();
            DrawScroll(_wallScroll);
        }
        var floorEdge = grid.WorldCenter + Vector3.up * (grid.FloorWorldSize.y * .5f);
        var wallTop = floorEdge + Vector3.up * (grid.WorldCellSize * face / tile);
        var root = (RectTransform)_canvas.transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, cam.WorldToScreenPoint(floorEdge), null, out var bottom);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, cam.WorldToScreenPoint(wallTop), null, out var top);
        _wallScroll.anchoredPosition = (bottom + top) * .5f;
        _wallScroll.localScale = Vector3.one * (Vector2.Distance(top, bottom) / (face * 4f));
        if (!_wallScroll.gameObject.activeSelf) _wallScroll.gameObject.SetActive(true);
    }

    private void DrawScroll(RectTransform sign)
    {
        // 벽 타일 픽셀 기준으로 그리되 글자는 4배 해상도로 렌더링한다.
        var edge = new Color32(43, 27, 26, 255);
        var fold = new Color32(151, 99, 54, 255);
        var parchment = new Color32(226, 186, 118, 255);
        var shadow = new Color32(10, 6, 12, 155);
        Image Strip(float x, float y, float width, float height, Color color)
        {
            var strip = Element("Scroll detail", sign, new Vector2(x, y) * 4, new Vector2(width, height) * 4);
            var image = strip.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // 양쪽 모서리가 바닥 쪽으로 좁아지는 벽돌 면의 원근을 따른다.
        Strip(1, -2, 88, 36, shadow);
        for (int row = 0; row < 4; row++)
        {
            int width = 90 - 2 * row;
            int y = 11 - 8 * row;
            Strip(0, y, width, 8, edge);
            Strip(0, y, width - 4, 8, fold);
            Strip(0, y, width - 8, 8, parchment);
        }
        Strip(0, 13, 82, 4, fold);
        Strip(0, 10, 80, 2, new Color32(245, 207, 140, 255));
        Strip(0, -16, 84, 4, edge);
        Strip(0, -14, 80, 4, fold);
        Strip(0, -12, 76, 2, new Color32(246, 206, 132, 255));
        Strip(0, 16, 100, 8, edge);
        Strip(0, 16, 96, 4, new Color32(109, 62, 37, 255));
        Strip(0, 17, 94, 2, fold);
        foreach (int side in new[] { -1, 1 })
        {
            Strip(45 * side, 16, 8, 10, edge);
            Strip(45 * side, 16, 4, 6, new Color32(204, 148, 73, 255));
        }
        // 붉은 인장
        Strip(25, -2, 14, 14, new Color32(121, 38, 26, 255));
        var seal = Strip(25, -1, 10, 8, Color.white);
        Strip(25, 0, 4, 4, parchment);
        var title = Label("전적", sign, new Vector2(-34, -4), new Vector2(200, 88), 62, edge);
        title.fontStyle = FontStyle.Bold;
        var paper = Strip(0, 0, 104, 42, Color.clear);
        paper.raycastTarget = true;
        var read = sign.gameObject.AddComponent<Button>();
        read.targetGraphic = seal;
        read.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = read.colors;
        colors.normalColor = new Color32(177, 63, 36, 255);
        colors.highlightedColor = new Color32(255, 155, 54, 255);
        colors.pressedColor = new Color32(115, 35, 22, 255);
        colors.selectedColor = colors.normalColor;
        read.colors = colors;
        read.onClick.AddListener(() =>
        {
            if (IsOpen || InputBlock.Active || ScreenFader.IsBusy) return;
            GameSfx.Play(Sfx.UiOpen);
            SetRecords(true);
        });
    }

    private void BuildRecords()
    {
        var shade = Element("Records", transform, Vector2.zero, Vector2.zero);
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = Vector2.one;
        shade.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .72f);
        _recordsPanel = shade.gameObject;
        var frame = Element("Border", shade, Vector2.zero, new Vector2(728, 568));
        frame.gameObject.AddComponent<Image>().color = BorderColor;
        var panel = Element("Panel", frame, Vector2.zero, new Vector2(720, 560));
        panel.gameObject.AddComponent<Image>().color = PanelColor;
        _summary = Element("Summary", panel, Vector2.zero, panel.sizeDelta).gameObject;
        _recentPage = Element("Recent run", panel, Vector2.zero, panel.sizeDelta).gameObject;
        Label("탐험 전적", _summary.transform, new Vector2(0, 201), new Vector2(480, 66), 44, TextColor);
        Button(_summary.transform, new Vector2(282, 201), new Vector2(84, 66), () => ShowRecent(true)).text = "▶";
        var size = new Vector2(564, 300);
        var names = Label("누적 플레이 시간\n던전 클리어\n처치한 적\n사망 횟수\n최단 클리어 시간",
            _summary.transform, Vector2.zero, size, 30, DimText, TextAnchor.MiddleLeft);
        _recordValues = Label("", _summary.transform, Vector2.zero, size, 30, TextColor, TextAnchor.MiddleRight);
        names.lineSpacing = _recordValues.lineSpacing = 1.35f;

        var page = _recentPage.transform;
        Label("최근 플레이", page, new Vector2(0, 201), new Vector2(480, 66), 44, TextColor);
        Button(page, new Vector2(-282, 201), new Vector2(84, 66), () => ShowRecent(false)).text = "◀";
        _empty = Label("아직 끝까지 플레이한 판이 없습니다.", page, Vector2.zero, size, 28, DimText).gameObject;
        _rows = Element("Result", page, Vector2.zero, size).gameObject;
        string[] captions = { "클리어 여부", "도달한 스테이지", "쓰러뜨린 적", "남은 금화", "덱", "유물", "플레이 시간" };
        for (int i = 0; i < captions.Length; i++)
        {
            var pos = new Vector2(0, 135 - 45 * i);
            var rowSize = new Vector2(564, 44);
            var caption = Label(captions[i], _rows.transform, pos, rowSize, 27, DimText, TextAnchor.MiddleLeft);
            if (i == 1) _stageCaption = caption;
            bool deck = i == 4;
            if (deck || i == 5)
            {
                _values[i] = Button(_rows.transform, new Vector2(174, pos.y), new Vector2(216, 40),
                    () => ClearCinematic.OpenRecordDetails(_recordsPanel.transform, _recent, deck));
            }
            else _values[i] = Label("", _rows.transform, pos, rowSize, 27, TextColor, TextAnchor.MiddleRight);
        }
        Button(panel, new Vector2(0, -214), new Vector2(222, 62), () => SetRecords(false)).text = "닫기";
        _pageNumber = Label("", panel, new Vector2(246, -214), new Vector2(120, 50), 24, DimText);
        _recordsPanel.SetActive(false);
    }

    private GameObject _summary, _recentPage, _empty, _rows;
    private Text _stageCaption, _pageNumber;
    private readonly Text[] _values = new Text[7];
    private DungeonRecords.RecentRun _recent;

    private void ShowRecent(bool recent)
    {
        _summary.SetActive(!recent);
        _recentPage.SetActive(recent);
        _pageNumber.text = recent ? "2 / 2" : "1 / 2";
        if (!recent) return;
        _recent = DungeonRecords.LoadRecent();
        _empty.SetActive(_recent == null);
        _rows.SetActive(_recent != null);
        if (_recent == null) return;
        var result = _recent.result;
        _values[0].text = result.IsCleared ? "클리어 성공" : "클리어 실패 · 사망";
        _values[0].color = result.IsCleared ? new Color32(249, 200, 96, 255) : new Color32(255, 136, 117, 255);
        _stageCaption.text = result.IsCleared ? "정복한 스테이지" : "도달한 스테이지";
        _values[1].text = $"제{result.Stage}스테이지";
        _values[2].text = $"{result.KillCount}마리";
        _values[3].text = result.Gold.ToString();
        _values[4].text = $"{_recent.deck.Count}장   보기 ▶";
        _values[5].text = $"{_recent.relics.Count}개   보기 ▶";
        _values[6].text = ClearCinematic.FormatTime(result.PlayTime);
    }

    private void SetRecords(bool open)
    {
        _recordsPanel.SetActive(open);
        if (open)
        {
            InputBlock.Take(_recordsPanel);
            ShowRecent(false);
            _recordValues.text = $"{DungeonRecords.Total}\n{DungeonRecords.Clears}회\n{DungeonRecords.Kills:N0}마리\n{DungeonRecords.Deaths}회\n{DungeonRecords.Best}";
        }
        else
        {
            ClearCinematic.CloseRecordDetails();
            InputBlock.Release(_recordsPanel);
        }
    }

    private void BuildWindow()
    {
        // 화면 전체를 덮어 뒤쪽 클릭을 막는다
        RectTransform blocker = Element("Settings Blocker", transform, Vector2.zero, Vector2.zero);
        blocker.anchorMin = Vector2.zero; blocker.anchorMax = Vector2.one;
        blocker.offsetMin = blocker.offsetMax = Vector2.zero;
        blocker.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, .7f);
        _window = blocker.gameObject;

        RectTransform border = Element("Border", blocker, Vector2.zero, new Vector2(820, 880));
        border.gameObject.AddComponent<Image>().color = BorderColor;
        RectTransform panel = Element("Panel", border, Vector2.zero, new Vector2(812, 872));
        panel.gameObject.AddComponent<Image>().color = PanelColor;

        Label("설정", panel, new Vector2(0, 380), new Vector2(700, 70), 46, TextColor);
        Label("Esc 로 닫기", panel, new Vector2(0, 335), new Vector2(700, 30), 20, DimText);

        float y = 265f;
        Label("전체 음량", panel, new Vector2(-250, y), new Vector2(240, 50), 28, TextColor, TextAnchor.MiddleLeft);
        _master = MakeSlider(panel, new Vector2(70, y), 360, v => { GameSettings.MasterVolume = v; Preview(); });
        _masterValue = Label("", panel, new Vector2(320, y), new Vector2(100, 50), 26, DimText);

        y -= 80f;
        Label("효과음 음량", panel, new Vector2(-250, y), new Vector2(240, 50), 28, TextColor, TextAnchor.MiddleLeft);
        _sfx = MakeSlider(panel, new Vector2(70, y), 360, v => { GameSettings.SfxVolume = v; Preview(); });
        _sfxValue = Label("", panel, new Vector2(320, y), new Vector2(100, 50), 26, DimText);

        y -= 75f;
        Label("배경음 음량", panel, new Vector2(-250, y), new Vector2(240, 50), 28, TextColor, TextAnchor.MiddleLeft);
        _bgm = MakeSlider(panel, new Vector2(70, y), 360, v => GameSettings.BgmVolume = v);
        _bgmValue = Label("", panel, new Vector2(320, y), new Vector2(100, 50), 26, DimText);

        y -= 75f;
        Label("화면 흔들림", panel, new Vector2(-250, y), new Vector2(240, 50), 28, TextColor, TextAnchor.MiddleLeft);
        _shakeLabel = Button(panel, new Vector2(120, y), new Vector2(260, 58), () => GameSettings.ScreenShake = !GameSettings.ScreenShake);

        y -= 80f;
        Label("타격 멈춤", panel, new Vector2(-250, y), new Vector2(240, 50), 28, TextColor, TextAnchor.MiddleLeft);
        _hitStopLabel = Button(panel, new Vector2(120, y), new Vector2(260, 58), () => GameSettings.HitStop = !GameSettings.HitStop);

        y -= 80f;
        Label("전체 화면", panel, new Vector2(-250, y), new Vector2(240, 50), 28, TextColor, TextAnchor.MiddleLeft);
        _fullscreenLabel = Button(panel, new Vector2(120, y), new Vector2(260, 58), () => GameSettings.Fullscreen = !GameSettings.Fullscreen);

        y -= 110f;
        Button(panel, new Vector2(-250, y), new Vector2(220, 66), TestSound).text = "소리 테스트";
        Button(panel, new Vector2(0, y), new Vector2(220, 66), GameSettings.ResetToDefault).text = "기본값";
        Button(panel, new Vector2(250, y), new Vector2(220, 66), () => SetOpen(false)).text = "닫기";

        y -= 90f;
        Button(panel, new Vector2(-170, y), new Vector2(310, 66), ReplayTutorial).text = "튜토리얼 다시 보기";
        _saveQuitLabel = Button(panel, new Vector2(170, y), new Vector2(310, 66), SaveAndQuit);
        _saveQuitLabel.text = "저장 후 종료";
        _saveQuitButton = _saveQuitLabel.GetComponentInParent<Button>();
    }

    /// <summary>게임 화면(던전)에서 판이 진행 중일 때만 저장할 수 있다</summary>
    private static bool CanSave =>
        GameManager.HasInstance && !GameManager.Instance.IsRunOver && !ScreenFader.IsBusy &&
        FindAnyObjectByType<DungeonGenerator2D>() != null;

    private void SaveAndQuit()
    {
        if (!CanSave) return;
        SetOpen(false);
        GameManager.Instance.SaveAndQuitToTitle();
    }

    private void ReplayTutorial()
    {
        SetOpen(false);
        TutorialUI.Show();
    }

    private void Refresh()
    {
        if (_master == null) return;
        _refreshing = true;
        _master.SetValueWithoutNotify(GameSettings.MasterVolume);
        _sfx.SetValueWithoutNotify(GameSettings.SfxVolume);
        _bgm.SetValueWithoutNotify(GameSettings.BgmVolume);
        _refreshing = false;
        _masterValue.text = Mathf.RoundToInt(GameSettings.MasterVolume * 100) + "%";
        _sfxValue.text = Mathf.RoundToInt(GameSettings.SfxVolume * 100) + "%";
        _bgmValue.text = Mathf.RoundToInt(GameSettings.BgmVolume * 100) + "%";
        _shakeLabel.text = GameSettings.ScreenShake ? "켜짐" : "꺼짐";
        _hitStopLabel.text = GameSettings.HitStop ? "켜짐" : "꺼짐";
        _fullscreenLabel.text = GameSettings.Fullscreen ? "켜짐" : "꺼짐";

        if (_saveQuitButton != null)
        {
            bool canSave = CanSave;
            _saveQuitLabel.text = GameManager.HasInstance && GameManager.Instance.InLobby
                ? "타이틀로 돌아가기" : "저장 후 종료";
            _saveQuitButton.interactable = canSave;
            _saveQuitLabel.color = canSave ? TextColor : new Color(TextColor.r, TextColor.g, TextColor.b, 0.35f);
        }
    }

    // 음량을 움직이는 동안 짧게 들려준다
    private void Preview()
    {
        if (_refreshing || Time.unscaledTime < _nextPreview) return;
        _nextPreview = Time.unscaledTime + 0.15f;
        GameSfx.Play(Sfx.HitLight);
    }

    private void TestSound()
    {
        GameSfx.Play(Sfx.HitHeavy);
        Debug.Log(GameSfx.Diagnose());
    }

    // ───────────────────────── 부품 ─────────────────────────

    private RectTransform Element(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.sizeDelta = size; rect.anchoredPosition = pos;
        return rect;
    }

    private Text Label(string value, Transform parent, Vector2 pos, Vector2 size, int fontSize, Color color, TextAnchor align = TextAnchor.MiddleCenter)
    {
        RectTransform rect = Element("Text", parent, pos, size);
        var text = rect.gameObject.AddComponent<Text>();
        text.font = _font; text.text = value; text.fontSize = fontSize; text.color = color;
        text.alignment = align; text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        return text;
    }

    private Text Button(Transform parent, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction action)
    {
        RectTransform rect = Element("Button", parent, pos, size);
        rect.gameObject.AddComponent<Image>().color = ButtonColor;
        var button = rect.gameObject.AddComponent<Button>();
        button.onClick.AddListener(() => GameSfx.Play(Sfx.UiClick));
        button.onClick.AddListener(action);
        return Label("", rect, Vector2.zero, size, 26, TextColor);
    }

    private Slider MakeSlider(Transform parent, Vector2 pos, float width, UnityEngine.Events.UnityAction<float> onChange)
    {
        RectTransform root = Element("Slider", parent, pos, new Vector2(width, 22));
        var slider = root.gameObject.AddComponent<Slider>();

        RectTransform bg = Element("Background", root, Vector2.zero, Vector2.zero);
        bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one; bg.offsetMin = bg.offsetMax = Vector2.zero;
        bg.gameObject.AddComponent<Image>().color = new Color(.16f, .12f, .09f, 1f);

        RectTransform fillArea = Element("Fill Area", root, Vector2.zero, Vector2.zero);
        fillArea.anchorMin = Vector2.zero; fillArea.anchorMax = Vector2.one; fillArea.offsetMin = fillArea.offsetMax = Vector2.zero;
        RectTransform fill = Element("Fill", fillArea, Vector2.zero, Vector2.zero);
        fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0f, 1f); fill.sizeDelta = Vector2.zero;
        fill.gameObject.AddComponent<Image>().color = FillColor;

        RectTransform handleArea = Element("Handle Area", root, Vector2.zero, Vector2.zero);
        handleArea.anchorMin = Vector2.zero; handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(12, 0); handleArea.offsetMax = new Vector2(-12, 0);
        RectTransform handle = Element("Handle", handleArea, Vector2.zero, Vector2.zero);
        handle.anchorMin = new Vector2(0f, 0f); handle.anchorMax = new Vector2(0f, 1f);
        handle.sizeDelta = new Vector2(24, 22);
        var handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = TextColor;

        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f; slider.maxValue = 1f;
        slider.onValueChanged.AddListener(onChange);
        return slider;
    }
}
