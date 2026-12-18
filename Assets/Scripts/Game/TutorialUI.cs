using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 튜토리얼 훈련방. 씬에 둘 필요 없다.
///  - 게임을 맨 처음 시작했을 때 한 번만 저절로 뜬다 (PlayerPrefs "gd.tutorialDone").
///    한 번 본 뒤에는 '처음부터' 로 새로 시작해도 다시 뜨지 않는다.
///  - 설정 → '튜토리얼 다시 보기' 로만 다시 볼 수 있다 (TutorialUI.Show()).
///  - 넘기기: 다음/이전 버튼, → ← 키, Enter / Space.  Esc 또는 '건너뛰기' 로 닫기
/// </summary>
public class TutorialUI : MonoBehaviour
{
    private const string DoneKey = "gd.tutorialDone";
    private const float AutoShowDelay = 0.7f;

    private static readonly Color Dim = new Color(0f, 0f, 0f, 0.64f);
    private static readonly Color BorderColor = new Color(.55f, .4f, .2f, 1f);
    private static readonly Color PanelColor = new Color(.07f, .055f, .045f, .98f);
    private static readonly Color ButtonColor = new Color(.2f, .13f, .08f, 1f);
    private static readonly Color AccentButton = new Color(.42f, .26f, .1f, 1f);
    private static readonly Color TitleColor = new Color(1f, .82f, .5f);
    private static readonly Color TextColor = new Color(.95f, .89f, .8f);
    private static readonly Color DimText = new Color(.7f, .62f, .5f);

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

    private enum Step { Welcome, Move, Cost, Attack, Danger, EndTurn, Health, Deck, Map, Duel, Portal, Records, Wardrobe, Farewell }
    private struct Page
    {
        public string Title, Body, Target;
        public Page(string title, string body, string target = null)
        {
            Title = title;
            Body = body;
            Target = target;
        }
    }

    private static readonly Page[] Pages =
    {
        new Page("훈련방에 오신 것을 환영합니다", "가운데는 <b>망자의 병사</b>, 아래는 내 캐릭터입니다.\n\n이곳에서 한 턴을 연습해 보세요. 훈련 중에 입은 피해는 본편에 남지 않습니다."),
        new Page("한 칸 다가가기", "병사가 바로 앞에 있어야 공격할 수 있습니다.\n\n<color=#FFD47A>W 또는 ↑</color>를 눌러 한 칸 다가가세요. 매 턴 첫 이동은 무료입니다."),
        new Page("코스트 확인하기", "왼쪽 마름모의 <b>3 / 3</b>은 남은 코스트와 최대 코스트입니다.\n\n첫 이동은 무료라서 아직 3이 남았습니다. 추가 이동은 한 칸에 1씩 듭니다.", "Cost"),
        new Page("베기 사용하기", "아래 <b>베기</b> 카드를 병사에게 끌어 놓으세요.\n\n카드 왼쪽 위의 숫자만큼 코스트를 씁니다. 이 카드는 1을 씁니다.", "Hand"),
        new Page("공격 예고 피하기", "병사 머리 위의 검과 숫자는 다음 공격과 피해량입니다. 붉은 칸에 있으면 맞습니다.\n\n<color=#FFD47A>A 또는 D</color>로 옆 칸으로 피하세요. 이번 이동은 코스트 1을 씁니다."),
        new Page("턴 넘기기", "이제 공격 범위 밖입니다. 왼쪽 아래 <b>턴 종료</b>를 눌러 보세요.\n\n적이 예고한 행동을 마치면 내 코스트가 다시 채워집니다.", "TurnB"),
        new Page("체력과 방어도", "체력이 0이 되면 모험이 끝납니다. 방어 카드를 쓰면 방어도가 먼저 피해를 막습니다.\n\n체력 아래에서 상태 효과와 유물을 확인할 수 있습니다.", "PlayerStatus"),
        new Page("덱과 버린 카드", "왼쪽은 뽑을 카드, 오른쪽은 버린 카드입니다. 덱이 비면 버린 카드를 섞어 다시 뽑습니다.\n\n실전에서는 더미를 눌러 내용을 확인하세요.", "DeckPile"),
        new Page("던전 탐색", "오른쪽 위 <b>미니맵을 클릭</b>해 전체 지도를 열어 보세요.\n\n현재 위치와 연결된 방을 확인한 뒤, 화면을 클릭하거나 <b>M 또는 Esc</b>로 지도를 닫으세요.", "Minimap"),
        new Page("망자의 병사 처치", "병사 옆으로 이동해 <b>베기</b>를 사용하세요. 코스트가 부족하면 턴을 종료하세요."),
        new Page("포탈로 돌아가기", "병사를 처치해 포탈이 열렸습니다."),
        new Page("탐험 전적", "위쪽 벽의 <b>전적</b> 두루마리 바로 아래에 서서 <color=#FFD47A>F 키</color>를 누르면 탐험 기록이 열립니다.\n\n▶ 버튼으로 최근 탐험도 살펴볼 수 있습니다."),
        new Page("옷장에서 스킨 바꾸기", "오른쪽 아래 <b>옷장</b> 바로 옆에 서서 <color=#FFD47A>F 키</color>를 누르면 스킨을 바꿀 수 있습니다.\n\n왼쪽에서 스킨을 고르고 오른쪽에서 모습을 확인한 뒤 착용하세요."),
        new Page("모험가님의 건투를 빕니다!", "훈련을 모두 마쳤습니다.\n\n준비가 되면 <color=#FFD47A>중앙 포탈</color>로 걸어 들어가세요. 던전 탐험이 시작됩니다.")
    };

    private Font _font;
    private GameObject _root;
    private Text _title, _body, _pageLabel, _nextLabel;
    private Button _prevButton;
    private int _page;
    private float _prevTimeScale = 1f;
    private float _autoTimer = -1f;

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
        if (IsOpen && _instance == this) EndTraining();
        if (_instance == this) { _instance = null; IsOpen = false; }
        InputBlock.Release(this);
    }

    private void Update()
    {
        if (IsOpen)
        {
            if (InLobbyGuide)
            {
                if (!_lobbyPlayer || !_wardrobe || !_settings || !_lobbyPlayer.CurrentRoom)
                {
                    CloseTutorial();
                    return;
                }
                HandleKeys();
                return;
            }
            if (_viewingMap)
            {
                if (FullMapUI.IsOpen) return;
                RestoreGuide();
                Complete("전체 지도를 확인했습니다. 실전에서도 미니맵을 누르거나 M 키로 지도를 열 수 있습니다.");
                return;
            }
            if (FullMapUI.LastClosedFrame == Time.frameCount) return;
            if (!_room || !_camera) { CloseTutorial(); return; }
            PracticeInput();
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
        _autoTimer = -1f;
        if (GameSettingsUI.IsOpen) GameSettingsUI.Close();

        if (!IsOpen)
        {
            // CardView.Init은 Awake에서 캐시한 RectTransform을 사용한다.
            _root.SetActive(true);
            try
            {
                if (!BeginTraining()) { EndTraining(); _autoTimer = 4; return; }
            }
            catch (System.Exception error)
            {
                Debug.LogException(error);
                EndTraining();
                _autoTimer = 4;
                return;
            }
            Done = true;
            IsOpen = true;
            _prevTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            InputBlock.Take(this);
            GameSfx.Play(Sfx.UiOpen);
        }
        SetPage(0);
    }

    private void CloseTutorial()
    {
        if (!IsOpen) return;
        IsOpen = false;
        EndTraining();
        Time.timeScale = _prevTimeScale;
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
        if (Waiting || _continueAt > 0 || (_actor && _actor.IsMoving)) return;
        if (_page >= Pages.Length - 1) { CloseTutorial(); return; }
        GameSfx.Play(Sfx.CardHover);
        SetPage(_page + 1);
    }

    private void Prev()
    {
        if (!_prevButton.interactable || _actor.IsMoving || _continueAt > 0) return;
        GameSfx.Play(Sfx.CardHover);
        SetPage(_page - 1);
    }

    private void HandleKeys()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (kb.escapeKey.wasPressedThisFrame) CloseTutorial();
        else if ((Current != Step.Danger && kb.rightArrowKey.wasPressedThisFrame) ||
                 kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Next();
        else if (Current != Step.Danger && kb.leftArrowKey.wasPressedThisFrame) Prev();
#else
        if (Input.GetKeyDown(KeyCode.Escape)) CloseTutorial();
        else if ((Current != Step.Danger && Input.GetKeyDown(KeyCode.RightArrow)) ||
                 Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) Next();
        else if (Current != Step.Danger && Input.GetKeyDown(KeyCode.LeftArrow)) Prev();
#endif
    }

    // 별도 방을 던전 맵이나 전투 이벤트에 등록하지 않는다.
    private DungeonRoom _room;
    private Camera _camera;
    private Vector3 _cameraPosition;
    private float _cameraSize;
    private GridPlayer _actor;
    private BattleTurnManager _battle;
    private EnemyController _enemy;
    private HandUI _hand;
    private CanvasGroup _handInput;
    private Button _nextButton;
    private bool _turnStarted, _hasFocus;
    private Rect _focusBox;
    private float _focusStarted;
    private const float FocusDuration = .46f;
    private readonly Image[] _edgeImages = new Image[4];
    private int _completedThrough;
    private float _continueAt;
    private bool Practical => Current == Step.Move || Current == Step.Attack ||
                              Current == Step.Danger || Current == Step.EndTurn ||
                              Current == Step.Map || Current == Step.Duel || Current == Step.Portal;
    private int _hpBeforeHit;
    private RectTransform _sourceHand;
    private CardData _strike;
    private StagePortal _portal;
    private bool Waiting => Practical && _completedThrough < _page;
    private TutorialRoomData _data;
    private Transform _hud;
    private TMPro.TMP_Text _cost;
    private string _savedCost;
    private RectTransform _turn;
    private Vector2 _turnSize;
    private CanvasGroup _handMask;
    private bool _ownMask;
    private float _oldAlpha;
    private Step Current => (Step)_page;

    private PlayerHealthUI _healthUI;
    private PlayerHealth _savedHealth;

    private bool BeginTraining()
    {
        var player = FindAnyObjectByType<GridPlayer>();
        var map = FindAnyObjectByType<MinimapUI>();
        _data = Resources.Load<TutorialRoomData>("GreedDungeon/TutorialRoom");
        if (!player || !player.Camera || !map || !_data || !_data.RoomPrefab) return false;
        _lobbyPlayer = player;
        _minimap = map;
        _hud = map.transform.parent;
        var state = Random.state;
        try
        {
            _room = Instantiate(_data.RoomPrefab, new Vector3(-1000, -1000, 0), Quaternion.identity);
            _room.name = "TutorialRoom";
            _room.SetData(_data);
            _room.SetDoor(false, false, false, false);
            FindAnyObjectByType<RoomSkin>()?.Apply(_room);
            _room.Visit();
        }
        finally { Random.state = state; }

        _enemy = _room.GetComponentInChildren<EnemyController>();
        _camera = player.Camera;
        _cameraPosition = _camera.transform.position;
        _cameraSize = _camera.orthographicSize;
        player.SnapCameraTo(_room.Grid);

        // 훈련방은 본편 BackGround의 월드 범위 밖이므로 같은 배경을 방과 함께 배치한다.
        var background = GameObject.Find("/BackGround");
        if (background)
        {
            var backdrop = Instantiate(background, _room.Grid.WorldCenter, Quaternion.identity);
            backdrop.name = "TrainingBackdrop";
            backdrop.transform.SetParent(_room.transform, true);
        }

        var body = player.transform.Find("Body");
        var sprite = body ? body.GetComponent<SpriteRenderer>() : player.GetComponentInChildren<SpriteRenderer>();
        var unit = new GameObject("TrainingPlayer");
        unit.SetActive(false);
        unit.transform.SetParent(_room.transform, true);
        var avatar = unit.AddComponent<SpriteRenderer>();
        avatar.sprite = sprite.sprite;
        avatar.sharedMaterial = sprite.sharedMaterial;
        avatar.sortingLayerID = sprite.sortingLayerID;
        avatar.sortingOrder = sprite.sortingOrder;
        _actor = unit.AddComponent<GridPlayer>();
        _actor.ConfigureTraining(_camera);
        unit.AddComponent<PlayerHealth>();
        _battle = unit.AddComponent<BattleTurnManager>();

        _cost = _hud.Find("Cost/CostText").GetComponent<TMPro.TMP_Text>();
        _savedCost = _cost.text;
        var hand = _hud.Find("Hand");
        _handMask = hand.GetComponent<CanvasGroup>();
        _ownMask = !_handMask;
        if (_ownMask) _handMask = hand.gameObject.AddComponent<CanvasGroup>();
        _oldAlpha = _handMask.alpha;
        _handMask.alpha = 0;
        var area = Element("TrainingHand", _root.transform, Vector2.zero, Vector2.zero);
        area.SetSiblingIndex(_frame.GetSiblingIndex());
        _handInput = area.gameObject.AddComponent<CanvasGroup>();
        _hand = area.gameObject.AddComponent<HandUI>();
        _sourceHand = (RectTransform)hand;
        SyncHandLayout();
        _hand.ConfigureTraining(hand.GetComponent<HandUI>());
        // 본편 CardSystem처럼 월드 배율 1을 유지해 캐릭터 크기가 조준 표시에 곱해지지 않게 한다.
        var cards = new GameObject("TrainingCardSystem");
        cards.SetActive(false);
        cards.transform.position = _room.transform.position;
        cards.transform.SetParent(_room.transform, true);
        cards.AddComponent<CardEffectRunner>().ConfigureTraining(_battle, _hand, _actor);
        _battle.ConfigureTraining(_actor, _hand, _data.Attack);
        unit.SetActive(true);
        _healthUI = _hud.GetComponentInChildren<PlayerHealthUI>(true);
        if (_healthUI)
        {
            _savedHealth = _healthUI.Health;
            _healthUI.BindHealth(_battle.PlayerHealth);
        }
        cards.SetActive(true);
        SkillVfx.AttachTraining(cards.GetComponent<CardEngineHost>(), _battle);
        _actor.EnterRoom(_room.Grid, _room.Grid.Center + Vector2Int.down * 2, false);
        _actor.Face(Vector2Int.up);
        _actor.Moved += OnArrived;
        // 사용과 피해 처리는 본편 러너가 담당하고, 훈련에서는 목표와 결과만 확인한다.
        var canTarget = _hand.CanTargetCard;
        _hand.CanTargetCard = (card, screen) => CanAttack(screen) && canTarget(card, screen);
        _hand.CardUseStarted += _ => _hpBeforeHit = _enemy.Health.CurrentHealth;
        _hand.CardUsed += OnAttackResolved;
        _strike = _data.Strike;
        _portal = null;
        _battle.StartTraining(_room);
        if (GameFx.Instance) GameFx.Instance.SetTrainingBattle(_battle);
        _battle.PlayerTurnStarted += OnNewTurn;
        _hand.AddCard(_strike);
        _completedThrough = 0;
        _continueAt = 0;
        _turnStarted = _hasFocus = false;
        _turn = Instantiate((RectTransform)_hud.Find("TurnB"), _root.transform);
        var button = _turn.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(PlayTurn);
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        _turn.anchorMin = _turn.anchorMax = _turn.pivot = Vector2.one * .5f;
        _turnSize = _turn.rect.size;
        _turn.SetSiblingIndex(_frame.GetSiblingIndex());
        return true;
    }

    private MinimapUI _minimap;
    private RectTransform _mapClick;
    private CanvasGroup _guideGroup;
    private bool _viewingMap;

    private void OpenTrainingMap()
    {
        if (Current != Step.Map || !Waiting || _viewingMap || !_minimap) return;
        _minimap.OpenFullMap();
        if (!FullMapUI.IsOpen) return;
        _viewingMap = true;
        _guideGroup.alpha = 0f;
        _guideGroup.blocksRaycasts = false;
        _guideGroup.interactable = false;
    }

    private void RestoreGuide()
    {
        _viewingMap = false;
        _guideGroup.alpha = 1f;
        _guideGroup.blocksRaycasts = true;
        _guideGroup.interactable = true;
        _mapClick.gameObject.SetActive(false);
    }

    private void EndTraining()
    {
        if (GameFx.Instance) GameFx.Instance.SetTrainingBattle(null);
        if (_healthUI) _healthUI.BindHealth(_savedHealth);
        _healthUI = null;
        _savedHealth = null;
        if (_viewingMap)
        {
            if (FullMapUI.IsOpen) FindAnyObjectByType<FullMapUI>()?.Close();
            RestoreGuide();
        }
        if (_root) _root.SetActive(false);
        if (_handMask)
        {
            _handMask.alpha = _oldAlpha;
            if (_ownMask) Destroy(_handMask);
            _handMask = null;
        }
        if (_camera)
        {
            _camera.transform.position = _cameraPosition;
            _camera.orthographicSize = _cameraSize;
        }
        if (_cost) _cost.text = _savedCost;
        if (_room) { _room.gameObject.SetActive(false); Destroy(_room.gameObject); }
        if (_hand) Destroy(_hand.gameObject);
        _strike = null;
        if (_turn) Destroy(_turn.gameObject);
        _camera = null;
        _cost = null;
    }

    private GridPlayer _lobbyPlayer;
    private GameSettingsUI _settings;
    private GreedDungeon.YeJun.LobbyWardrobe _wardrobe;
    private bool InLobbyGuide => _page >= (int)Step.Records;
    private bool ReturnsToLobby => GameManager.HasInstance && GameManager.Instance.InLobby;

    private void ReturnFromTraining()
    {
        if (!ReturnsToLobby) { CloseTutorial(); return; }
        _settings = FindAnyObjectByType<GameSettingsUI>();
        _wardrobe = FindAnyObjectByType<GreedDungeon.YeJun.LobbyWardrobe>();
        if (!_settings || !_wardrobe || !_lobbyPlayer) { CloseTutorial(); return; }
        EndTraining();
        SetPage((int)Step.Records);
    }

    private void FocusLobby()
    {
        var screen = ((RectTransform)_root.transform).rect;
        Rect box;
        if (Current == Step.Records)
        {
            if (!_settings.RecordsSign) return;
            box = BoundsOf(_settings.RecordsSign);
        }
        else
        {
            var grid = _lobbyPlayer.CurrentRoom;
            var cam = _lobbyPlayer.Camera;
            var world = Current == Step.Wardrobe ? _wardrobe.transform.position : grid.GridToWorld(grid.Center);
            Vector2 Local(Vector3 position)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_root.transform,
                    cam.WorldToScreenPoint(position), null, out var local);
                return local;
            }
            var center = Local(world);
            float size = Vector2.Distance(center, Local(world + Vector3.right * grid.WorldCellSize)) * 1.15f;
            box = new Rect(center - Vector2.one * (size / 2), Vector2.one * size);
        }
        _mapClick.gameObject.SetActive(false);
        DrawFocus(screen, box);
    }

    private void SetPage(int index)
    {
        _page = Mathf.Clamp(index, 0, Pages.Length - 1);
        _focusStarted = Time.unscaledTime;
        if (Current == Step.Health) _hasFocus = false;
        _continueAt = 0;
        var p = Pages[_page];
        _title.text = p.Title;
        _body.text = p.Body;
        int total = ReturnsToLobby ? Pages.Length : (int)Step.Portal + 1;
        _pageLabel.text = $"{(InLobbyGuide ? "대기실" : "훈련방")}    {_page + 1:00} / {total:00}";
        if (InLobbyGuide)
        {
            _root.SetActive(true);
            _hasFocus = false;
            _prevButton.interactable = false;
            _nextButton.interactable = true;
            _nextLabel.text = Current == Step.Farewell ? "훈련 마치기" : "다음  ▶";
            FocusLobby();
            return;
        }
        _target = p.Target == null ? null : _hud.Find(p.Target) as RectTransform;
        _second = Current == Step.Deck ? _hud.Find("DiscardPile") as RectTransform : null;
        _nextButton.interactable = !Waiting;
        _nextLabel.text = Waiting ? "직접 해보기" : "다음  ▶";
        _prevButton.interactable = _page > _completedThrough + 1 || (_page == 1 && _completedThrough == 0);
        _handInput.blocksRaycasts = Current == Step.Attack && Waiting;
        _turn.GetComponent<Button>().interactable = Current == Step.EndTurn && Waiting;
        if (Current == Step.Duel)
        {
            _prevButton.interactable = false;
            DrawTrainingHand();
        }
        if (Current == Step.Portal)
        {
            _prevButton.interactable = false;
            _nextLabel.text = "포탈로 이동";
            string destination = GameManager.HasInstance && GameManager.Instance.InLobby ? "대기실" : "원래 방";
            _body.text = $"<b>병사를 처치했습니다!</b> 보라색 포탈 칸으로 걸어가면 {destination}로 돌아갑니다.\n\n본편에서는 보스를 쓰러뜨린 뒤 포탈에 들어가 다음 스테이지로 이동합니다.";
        }
        UpdateFocus();
    }

    private void DrawTrainingHand()
    {
        _hand.ClearHand();
        for (int i = 0; i < 3; i++) _hand.AddCard(_strike);
        _handInput.blocksRaycasts = true;
        _turn.GetComponent<Button>().interactable = true;
        UpdateDuelHint();
    }

    private void UpdateDuelHint()
    {
        if (!_enemy || _turnStarted || Current != Step.Duel) return;
        int hp = _enemy.GetComponent<EnemyHealth>().CurrentHealth;
        var delta = _enemy.Cell - _actor.Cell;
        string hint = _battle.CurrentCost < _strike.Cost ? "코스트가 부족합니다. <b>턴 종료</b>를 누르세요."
            : Mathf.Abs(delta.x) + Mathf.Abs(delta.y) == 1 ? "병사 위에 <b>베기</b>를 끌어 놓으세요. 한 장당 피해 6을 줍니다."
            : "<b>WASD</b>로 병사 바로 옆까지 이동하세요. 대각선에서는 공격할 수 없습니다.";
        _body.text = $"병사 체력 <color=#FFD47A>{hp}</color>    내 체력 {_battle.PlayerHealth.CurrentHealth}\n\n{hint}";
    }

    private void Complete(string result)
    {
        if (!Waiting) return;
        _completedThrough = _page;
        _body.text = "<b><color=#FFD47A>성공!</color></b>  " + result;
        _nextLabel.text = "완료";
        _continueAt = Time.unscaledTime + 1.15f;
        GameSfx.Play(Sfx.CardHover);
    }

    private void OnArrived(Vector2Int cell)
    {
        if (Current == Step.Duel) UpdateDuelHint();
        if (Current == Step.Move && cell == _enemy.Cell + Vector2Int.down)
            Complete("병사 앞에 도착했습니다. 첫 이동이라 코스트가 그대로입니다.");
        else if (Current == Step.Danger && _enemy.CurrentIntent != null && !_enemy.CurrentIntent.Cells.Contains(cell))
            Complete($"공격 범위를 벗어났습니다. 남은 코스트는 {_battle.CurrentCost}입니다.");
    }

    private bool CanAttack(Vector2 screen)
    {
        if ((Current != Step.Attack && Current != Step.Duel) || !Waiting || _actor.IsMoving || !_enemy) return false;
        var ray = _camera.ScreenPointToRay(screen);
        var plane = new Plane(Vector3.forward, _room.Grid.WorldCenter);
        return plane.Raycast(ray, out var distance) &&
               _room.Grid.WorldToGrid(ray.GetPoint(distance)) == _enemy.Cell;
    }

    private void OnAttackResolved(CardData card)
    {
        var health = _enemy.GetComponent<EnemyHealth>();
        int before = _hpBeforeHit;
        var cell = _enemy.Cell;
        if (health.IsDead)
        {
            _handInput.blocksRaycasts = false;
            _hand.ClearHand();
            _portal = StagePortal.Create(_room, cell, _actor, ReturnFromTraining);
            SetPage((int)Step.Portal);
        }
        else if (Current == Step.Duel) UpdateDuelHint();
        else if (health.CurrentHealth < before)
            Complete($"병사에게 {before - health.CurrentHealth} 피해를 줬습니다. 코스트가 {_battle.CurrentCost} 남았습니다.");
        else
        {
            _battle.GainCost(card.Cost);
            _hand.AddCard(card);
            _body.text = "병사 바로 앞에서 베기 카드를 병사 위에 놓아 보세요.";
        }
    }

    private void PlayTurn()
    {
        if (!Waiting || (Current != Step.EndTurn && Current != Step.Duel) || _turnStarted || !_battle.IsPlayerTurn) return;
        _battle.EndPlayerTurn();
        _turnStarted = _battle.IsEnemyTurn;
        if (!_turnStarted) return;
        // 적 행동과 성공 안내 동안에는 전장을 계속 보여 준다.
        if (Current == Step.EndTurn)
        {
            _target = null;
            _focusStarted = Time.unscaledTime;
        }
        _turn.GetComponent<Button>().interactable = false;
        _body.text = "병사가 예고한 칸을 공격합니다. 움직임을 지켜보세요.";
    }

    private void OnNewTurn()
    {
        if (!_turnStarted) return;
        _turnStarted = false;
        if (Current == Step.Duel) { DrawTrainingHand(); return; }
        _hand.AddCard(_strike);
        Complete($"병사의 공격을 피했습니다. 새 턴이 시작되어 코스트가 {_battle.CurrentCost}으로 회복됐습니다.");
    }

    private Vector2 BoardPoint(Vector2Int offset)
    {
        var grid = _room.Grid;
        var pixel = _camera.WorldToScreenPoint(grid.GridToWorld(grid.Center + offset));
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_root.transform, pixel, null, out var pos);
        return pos;
    }

    private void PracticeInput()
    {
        if (_continueAt > 0 && Time.unscaledTime >= _continueAt)
        {
            SetPage(_page + 1);
            return;
        }
        if (!Waiting || _actor.IsMoving) return;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb == null) return;
        bool down = kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame;
        bool up = kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame;
        bool left = kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame;
        bool right = kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame;
#else
        bool down = Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow);
        bool up = Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow);
        bool left = Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);
        bool right = Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow);
#endif
        if ((Current == Step.Duel || Current == Step.Portal) && !_turnStarted)
        {
            var dir = up ? Vector2Int.up : down ? Vector2Int.down : left ? Vector2Int.left : right ? Vector2Int.right : Vector2Int.zero;
            if (dir != Vector2Int.zero) _actor.ScriptedMove(dir);
        }
        if (Current == Step.Move && up) _actor.ScriptedMove(Vector2Int.up);
        if (Current == Step.Danger && (left || right))
            _actor.ScriptedMove(left ? Vector2Int.left : Vector2Int.right);
    }

    private void LateUpdate()
    {
        if (!IsOpen) return;
        if (InLobbyGuide)
        {
            if (_root.activeSelf && _settings && _wardrobe && _lobbyPlayer && _lobbyPlayer.CurrentRoom)
                FocusLobby();
            return;
        }
        if (Current == Step.Duel && _battle && _battle.IsPlayerDead)
        {
            _battle.PlayerHealth.ResetHealth();
            _actor.InputLocked = false;
            _turnStarted = false;
            _battle.StartTraining(_room);
            DrawTrainingHand();
        }
        if (!_room || !_camera || !_hud) { CloseTutorial(); return; }
        UpdateFocus();
    }

    private readonly RectTransform[] _shade = new RectTransform[4];
    private readonly RectTransform[] _edges = new RectTransform[4];
    private RectTransform _frame, _target, _second;
    private readonly Vector3[] _corners = new Vector3[4];

    // 회전된 코스트 아이콘도 네 꼭짓점을 튜토리얼 캔버스 좌표로 변환한다.
    private Rect BoundsOf(RectTransform target)
    {
        var canvas = target.GetComponentInParent<Canvas>(true).rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        target.GetWorldCorners(_corners);
        var min = Vector2.positiveInfinity;
        var max = Vector2.negativeInfinity;
        foreach (var corner in _corners)
        {
            var screen = RectTransformUtility.WorldToScreenPoint(camera, corner);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_root.transform, screen, null, out var point);
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private static void Place(RectTransform rect, float x0, float y0, float x1, float y1)
    {
        rect.sizeDelta = new Vector2(x1 - x0, y1 - y0);
        rect.anchoredPosition = new Vector2((x0 + x1) / 2, (y0 + y1) / 2);
    }

    private void SyncHandLayout()
    {
        var bounds = BoundsOf(_sourceHand);
        var area = (RectTransform)_hand.transform;
        area.sizeDelta = _sourceHand.rect.size;
        area.anchoredPosition = bounds.center;
        area.localScale = Vector3.one * (bounds.width / Mathf.Max(1f, area.rect.width));
    }

    private void UpdateFocus()
    {
        var screen = ((RectTransform)_root.transform).rect;
        if (screen.width < 1 || screen.height < 1) return;
        string cost = $"{_battle.CurrentCost} / {_battle.MaxCost}";
        if (_battle.FreeMoveAvailable) cost += "\n<size=50%>무료 이동</size>";
        if (_cost.text != cost) _cost.text = cost;
        var center = BoardPoint(Vector2Int.zero);
        float cell = BoardPoint(Vector2Int.right).x - center.x;
        SyncHandLayout();
        var button = BoundsOf((RectTransform)_hud.Find("TurnB"));
        _turn.anchoredPosition = button.center;
        _turn.localScale = new Vector3(button.width / _turnSize.x, button.height / _turnSize.y, 1);
        _turn.gameObject.SetActive(Current != Step.Portal);
        bool mapStep = Current == Step.Map && Waiting && !_viewingMap;
        _mapClick.gameObject.SetActive(mapStep);
        if (mapStep)
        {
            var mapRect = BoundsOf(_target);
            Place(_mapClick, mapRect.xMin, mapRect.yMin, mapRect.xMax, mapRect.yMax);
        }
        bool duel = Current == Step.Duel;
        for (int i = 0; i < 4; ++i)
        {
            _shade[i].gameObject.SetActive(!duel);
            _edges[i].gameObject.SetActive(!duel);
        }
        if (duel)
        {
            _hasFocus = false;
            _frame.localScale = Vector3.one * .78f;
            _frame.anchoredPosition = new Vector2(screen.xMax - 214, 0);
            return;
        }
        Rect box;
        if (Current == Step.Portal && _portal)
        {
            var point = BoardPoint(_portal.Cell - _room.Grid.Center);
            var size = Vector2.one * cell * 1.12f;
            box = new Rect(point - size * .5f, size);
        }
        else if (_target && Current != Step.Attack && !_turnStarted)
        {
            box = BoundsOf(_target);
            if (_second)
            {
                var other = BoundsOf(_second);
                box.min = Vector2.Min(box.min, other.min);
                box.max = Vector2.Max(box.max, other.max);
            }
        }
        else
        {
            float bottom = Current == Step.Attack ? screen.yMin : center.y - 3.1f * cell;
            box = Rect.MinMaxRect(center.x - cell * 2.4f, bottom, center.x + cell * 2.4f, center.y + cell * 2);
        }
        DrawFocus(screen, box);
    }

    private void DrawFocus(Rect screen, Rect box)
    {
        float blend = _hasFocus ? 1 - Mathf.Exp(-12f * Time.unscaledDeltaTime) : 1;
        // 새 대상의 중심은 고정하고 테두리만 좁힌다. 설명창은 최종 크기를 기준으로 배치한다.
        _focusBox = box;
        float progress = Mathf.Clamp01((Time.unscaledTime - _focusStarted) / FocusDuration);
        float open = 1f - Mathf.SmoothStep(0f, 1f, progress);
        float padding = 10f + open * Mathf.Clamp(Mathf.Max(box.width, box.height) * .22f, 38f, 84f);
        float l = Mathf.Clamp(box.xMin - padding, screen.xMin, screen.xMax);
        float r = Mathf.Clamp(box.xMax + padding, screen.xMin, screen.xMax);
        float b = Mathf.Clamp(box.yMin - padding, screen.yMin, screen.yMax);
        float t = Mathf.Clamp(box.yMax + padding, screen.yMin, screen.yMax);
        float glow = Mathf.Sin(progress * Mathf.PI);
        float thickness = 4f + glow * 2f;
        Color edgeColor = Color.Lerp(TitleColor, Color.white, glow * .55f);
        foreach (var edge in _edgeImages) edge.color = edgeColor;
        Place(_shade[0], screen.xMin, t, screen.xMax, screen.yMax);
        Place(_shade[1], screen.xMin, screen.yMin, screen.xMax, b);
        Place(_shade[2], screen.xMin, b, l, t);
        Place(_shade[3], r, b, screen.xMax, t);
        Place(_edges[0], l, t-thickness, r, t);
        Place(_edges[1], l, b, r, b+thickness);
        Place(_edges[2], l, b, l+thickness, t);
        Place(_edges[3], r-thickness, b, r, t);

        l = Mathf.Max(screen.xMin, box.xMin - 10);
        r = Mathf.Min(screen.xMax, box.xMax + 10);
        bool right = screen.xMax - r >= l - screen.xMin;
        float space = right ? screen.xMax - r : l - screen.xMin;
        float scale = Mathf.Clamp(Mathf.Min((space-48)/520, (screen.height-48)/390), .1f, 1f);
        _frame.localScale = Vector3.one * scale;
        float x = right ? r + 24 + 260*scale : l - 24 - 260*scale;
        float y = Mathf.Clamp(box.center.y, screen.yMin + 195*scale + 20, screen.yMax - 195*scale - 20);
        _frame.anchoredPosition = Vector2.Lerp(_frame.anchoredPosition, new Vector2(x,y), blend);
        _hasFocus = true;
    }

    private void Build()
    {
        RectTransform blocker = Element("Tutorial", transform, Vector2.zero, Vector2.zero);
        blocker.anchorMin = Vector2.zero; blocker.anchorMax = Vector2.one;
        blocker.offsetMin = blocker.offsetMax = Vector2.zero;
        blocker.gameObject.AddComponent<Image>().color = Color.clear;
        _root = blocker.gameObject;
        _guideGroup = blocker.gameObject.AddComponent<CanvasGroup>();
        for (int i = 0; i < 4; i++)
        {
            _shade[i] = Element("Shade", blocker, Vector2.zero, Vector2.zero);
            _shade[i].gameObject.AddComponent<Image>().color = Dim;
            _edges[i] = Element("Highlight", blocker, Vector2.zero, Vector2.zero);
            _edgeImages[i] = _edges[i].gameObject.AddComponent<Image>();
            _edgeImages[i].color = TitleColor;
        }
        _mapClick = Element("OpenFullMap", blocker, Vector2.zero, Vector2.zero);
        _mapClick.gameObject.AddComponent<Image>().color = Color.clear;
        var openMap = _mapClick.gameObject.AddComponent<Button>();
        openMap.transition = Selectable.Transition.None;
        openMap.navigation = new Navigation { mode = Navigation.Mode.None };
        openMap.onClick.AddListener(OpenTrainingMap);
        _mapClick.gameObject.SetActive(false);
        _frame = Element("Guide", blocker, Vector2.zero, new Vector2(520,390));
        _frame.gameObject.AddComponent<Image>().color = BorderColor;
        var panel = Element("Panel", _frame, Vector2.zero, new Vector2(514,384));
        panel.gameObject.AddComponent<Image>().color = PanelColor;
        _pageLabel = Label("",panel,new Vector2(-112,153),new Vector2(230,36),20,DimText,FontStyle.Bold,TextAnchor.MiddleLeft);
        MakeButton(panel,new Vector2(158,153),new Vector2(140,42),ButtonColor,CloseTutorial,"건너뛰기").fontSize = 20;
        _title = Label("",panel,new Vector2(0,98),new Vector2(456,48),30,TitleColor,FontStyle.Bold,TextAnchor.MiddleLeft);
        _body = Label("",panel,new Vector2(0,-19),new Vector2(456,174),23,TextColor,FontStyle.Normal,TextAnchor.UpperLeft);
        _body.horizontalOverflow = HorizontalWrapMode.Wrap;
        _body.resizeTextForBestFit = true;
        _body.resizeTextMinSize = 18;
        _body.resizeTextMaxSize = 23;
        _body.lineSpacing = 1.1f;
        _prevButton = MakeButton(panel,new Vector2(-142,-144),new Vector2(172,56),ButtonColor,Prev,"◀  이전").GetComponentInParent<Button>();
        _nextLabel = MakeButton(panel,new Vector2(102,-144),new Vector2(252,56),AccentButton,Next,"다음  ▶");
        _nextButton = _nextLabel.GetComponentInParent<Button>();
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
