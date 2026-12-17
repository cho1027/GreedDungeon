using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>한 판(런)이 어떻게 끝났는지</summary>
public enum RunOutcome
{
    None = 0,
    Cleared,  // 보스 처치
    GameOver  // 플레이어 사망
}

/// <summary>결과 화면에 넘겨줄 정보</summary>
[Serializable]
public struct RunResult
{
    public RunOutcome Outcome;
    public int KillCount;
    public int Gold;
    public int Stage;
    public float PlayTime; // 초

    public bool IsCleared => Outcome == RunOutcome.Cleared;
}

/// <summary>
/// 한 판 동안 유지되는 데이터(체력, 덱, 골드, 처치 수)와 런의 시작/끝을 관리한다. 씬이 바뀌어도 사라지지 않는다.
///
/// 다른 사람이 쓰는 방법 (전부 GameManager.Instance 로 접근, 씬에 없으면 자동 생성)
///  - 골드:   AddGold(n), TrySpendGold(n)                 → 전투 보상, 상점, 보물방
///  - 덱:     AddCard(card), RemoveCard(card), Deck      → 카드 보상, 카드 제거
///  - 체력:   Heal(n), HealPercent(30), IncreaseMaxHealth(n) → 휴식방
///  - 결과:   RunEnded 이벤트 / LastResult               → 결과 화면 (클리어/게임오버, 처치 수)
///  - 버튼:   StartGame(), RestartRun(), GoToTitle(), QuitGame() → 시작, 다시하기, 타이틀로, 종료
///
/// 자동으로 처리하는 것
///  - 적 사망 → 처치 수 +1 (EnemyHealth.AnyDied)
///  - 플레이어 사망 → 게임 오버
///  - 보스방(RoomType.Boss) 전투 종료 또는 Is Boss 인 적 사망 → 스테이지 클리어
///    · 마지막 스테이지(Final Stage, 기본 3)가 아니면 StageCleared 이벤트 → 보스방에 포탈이 생기고,
///      포탈에 들어가면 AdvanceStage() → StageStarted 이벤트 → DungeonGenerator2D 가 다음 스테이지 던전을 만든다
///    · 마지막 스테이지면 판 클리어 (결과 화면)
///  - 체력, 덱, 골드, 처치 수는 스테이지가 바뀌어도 그대로 이어진다
/// </summary>
[DefaultExecutionOrder(-1000)]
public class GameManager : MonoBehaviour
{
    private static GameManager _instance;
    private static bool _quitting;

    /// <summary>씬에 GameManager 가 없으면 기본값으로 하나 만든다</summary>
    public static GameManager Instance
    {
        get
        {
            if (_instance == null && !_quitting)
            {
                _instance = FindAnyObjectByType<GameManager>();
                if (_instance == null)
                {
                    var go = new GameObject("GameManager");
                    _instance = go.AddComponent<GameManager>();
                }
            }
            return _instance;
        }
    }

    /// <summary>Instance 를 만들지 않고 있는지만 확인할 때</summary>
    public static bool HasInstance => _instance != null;

    [Header("시작 상태 (다시하기 하면 이 값으로 돌아간다)")]
    [Tooltip("0 이면 씬의 PlayerHealth 설정값(Max/Start Health)을 그대로 쓴다")]
    [Min(0)][SerializeField] private int _startMaxHealth = 0;
    [Tooltip("0 이면 최대 체력으로 시작")]
    [Min(0)][SerializeField] private int _startHealth = 0;
    [Min(0)][SerializeField] private int _startGold = 0;
    [Tooltip("시작 덱. 비워두면 씬의 DeckManager 시작 덱을 그대로 가져온다")]
    [SerializeField] private List<DeckEntry> _startingDeck = new List<DeckEntry>();

    [Header("씬 이름 (Build Settings 에 등록된 이름)")]
    [Tooltip("다시하기 때 불러올 게임 씬. 비워두면 지금 씬을 다시 불러온다")]
    [SerializeField] private string _gameplayScene = "Main";
    [Tooltip("타이틀 씬. 비워두면 GoToTitle 은 게임 씬을 다시 불러온다")]
    [SerializeField] private string _titleScene = "GD_YeJun_Title";
    [Tooltip("결과 씬. 비워두면 씬을 바꾸지 않고 RunEnded 이벤트만 보낸다 (결과 패널을 같은 씬에 둘 때)")]
    [SerializeField] private string _resultScene = "";

    [Header("스테이지")]
    [Tooltip("이 스테이지의 보스를 잡으면 판 클리어. 그 전 스테이지는 보스를 잡으면 다음 스테이지로 간다")]
    [Min(1)][SerializeField] private int _finalStage = 3;
    [Tooltip("다음 스테이지로 넘어갈 때 회복할 최대 체력 비율 (%). 0 = 회복 없음")]
    [Range(0f, 100f)][SerializeField] private float _stageHealPercent = 0f;

    [Header("런 종료")]
    [Tooltip("보스 처치/사망 후 결과 화면을 띄우기까지 기다리는 시간 (초, 일시정지 영향 없음)")]
    [Min(0f)][SerializeField] private float _resultDelay = 1.0f;
    [Tooltip("사망 후 결과를 알리고 나서, 화면이 어두워지기 시작할 때까지 기다리는 시간 (초). '사망' 글자를 보여 주는 시간")]
    [Min(0f)][SerializeField] private float _deathHold = 1.6f;
    [Tooltip("사망 후 화면이 검게 어두워지는 시간 / 타이틀에서 다시 밝아지는 시간 (초)")]
    [Min(0.05f)][SerializeField] private float _deathFadeOut = 1.8f;
    [Min(0.05f)][SerializeField] private float _deathFadeIn = 1.4f;
    [SerializeField] private UnityEvent _onStageCleared = new UnityEvent();
    [SerializeField] private UnityEvent _onGameOver = new UnityEvent();

    [Header("디버그")]
    [SerializeField] private bool _log = true;

    private readonly List<CardData> _deck = new List<CardData>();
    private readonly List<CardData> _removedCards = new List<CardData>(); // 이번 판에서 덱에서 뺀 카드 (상점 제거 등)
    private bool _healthInitialized;
    private float _runStartTime;
    private readonly DungeonRecords _records = new DungeonRecords();
    private Coroutine _endRoutine;

    // 지금 씬의 연결 대상
    private PlayerHealth _playerHealth;
    private BattleTurnManager _battle;
    private GridPlayer _player;
    private RoomTransitionController _roomController;

    // 이어하기: 게임 화면이 열리면 카드 에셋을 찾아 덱을 채운다 (타이틀에는 카드 에셋이 없다)
    private List<string> _pendingDeckKeys;
    private List<string> _pendingRemovedKeys;

    // ───────────────────────── 상태 ─────────────────────────

    public int MaxHealth { get; private set; }
    public int CurrentHealth { get; private set; }
    public int Gold { get; private set; }
    public int KillCount { get; private set; }
    public int Stage { get; private set; } = 1;
    public int FinalStage => _finalStage;
    public bool IsFinalStage => Stage >= _finalStage;

    /// <summary>이번 스테이지 보스를 잡아 다음 스테이지로 갈 수 있는 상태 (포탈 대기)</summary>
    public bool IsStageCleared { get; private set; }
    public IReadOnlyList<CardData> Deck => _deck;
    /// <summary>이번 판에서 덱에서 제거한 카드 (클리어 화면에 보여 준다)</summary>
    public IReadOnlyList<CardData> RemovedCards => _removedCards;

    public bool IsRunOver { get; private set; }
    public RunResult LastResult { get; private set; }
    public bool InLobby { get; private set; }
    public float PlayTime => InLobby ? 0f : Time.time - _runStartTime;

    public void PrepareLobby()
    {
        StartNewRun();
        InLobby = true;
    }

    public void EnterDungeon()
    {
        if (!InLobby) return;
        SaveSystem.Delete();
        RestartRun();
        StartCoroutine(ShowDungeonEntrance());
    }

    private IEnumerator ShowDungeonEntrance()
    {
        // 대기실 포탈의 페이드가 끝난 뒤 새 씬에서 안내를 온전히 보여 준다.
        while (ScreenFader.IsBusy) yield return null;
        if (InLobby || IsRunOver || Stage != 1) yield break;
        var dungeon = FindAnyObjectByType<DungeonGenerator2D>();
        if (dungeon != null) dungeon.ShowStageBanner(Stage);
    }

    // ───────────────────────── 이벤트 ─────────────────────────

    public event Action<int, int> HealthChanged; // 현재, 최대
    public event Action<int> GoldChanged;
    public event Action<int> KillCountChanged;
    public event Action DeckChanged;

    /// <summary>새 판 시작 (게임 시작, 다시하기)</summary>
    public event Action RunStarted;

    /// <summary>마지막이 아닌 스테이지의 보스를 잡았을 때 (인자: 클리어한 스테이지). 보스방에 포탈을 띄운다</summary>
    public event Action<int> StageCleared;

    /// <summary>다음 스테이지가 시작될 때 (인자: 새 스테이지 번호). 던전을 새로 만든다</summary>
    public event Action<int> StageStarted;

    /// <summary>
    /// 판이 끝났을 때 (클리어/게임오버). 결과 화면은 여기에 연결한다.
    /// Result Delay 만큼 기다린 뒤 호출된다.
    /// </summary>
    public event Action<RunResult> RunEnded;

    // ───────────────────────── 생명주기 ─────────────────────────

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            // 이미 이전 씬에서 넘어온 GameManager 가 있다 → 새로 생긴 것은 버린다
            Destroy(gameObject);
            return;
        }

        _instance = this;
        if (transform.parent != null) transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        DungeonRecords.InitializeKills();
        StartNewRun();
    }

    private void OnEnable()
    {
        if (_instance != this) return;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnemyHealth.AnyDied += OnEnemyDied;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        EnemyHealth.AnyDied -= OnEnemyDied;
        UnbindScene();
    }

    private void Start()
    {
        // 처음 씬은 sceneLoaded 보다 늦게 만들어질 수 있어 한 번 더 연결
        BindScene();
    }

    private void OnApplicationQuit()
    {
        if (_instance == this) _records.Stop();
        if (_instance == this) SaveSystem.Save(); // 게임 중에 창을 닫아도 이어할 수 있게
        _quitting = true;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ResolvePendingDeck();
        BindScene();
    }

    // ───────────────────────── 저장 / 이어하기 ─────────────────────────

    /// <summary>타이틀의 이어하기: 저장된 값으로 판을 되돌리고 게임 화면을 불러온다. 저장이 없거나 읽지 못하면 false</summary>
    public bool ContinueRun()
    {
        RunSave save = SaveSystem.Load();
        if (save == null) return false;

        StartNewRun();

        Stage = Mathf.Clamp(save.stage, 1, _finalStage);
        IsStageCleared = save.stageCleared;
        MaxHealth = Mathf.Max(1, save.maxHp);
        CurrentHealth = Mathf.Clamp(save.hp, 1, MaxHealth);
        _healthInitialized = true;
        Gold = Mathf.Max(0, save.gold);
        KillCount = Mathf.Max(0, save.kills);
        _runStartTime = Time.time - Mathf.Max(0f, save.playTime);
        _deck.Clear();
        _pendingDeckKeys = save.deck ?? new List<string>();
        _pendingRemovedKeys = save.removed;

        SaveSystem.SetPending(save);
        if (_log) Debug.Log($"[GameManager] 이어하기: {Stage}스테이지, 체력 {CurrentHealth}/{MaxHealth}, 카드 {save.deck?.Count ?? 0}장", this);

        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        GoldChanged?.Invoke(Gold);
        KillCountChanged?.Invoke(KillCount);

        Time.timeScale = 1f;
        LoadScene(string.IsNullOrEmpty(_gameplayScene) ? SceneManager.GetActiveScene().name : _gameplayScene);
        return true;
    }

    private void ResolvePendingDeck()
    {
        if (_pendingDeckKeys == null) return;
        if (FindAnyObjectByType<DungeonGenerator2D>() == null) return; // 게임 화면이 아니면 기다린다

        _deck.Clear();
        _deck.AddRange(SaveSystem.ResolveDeck(_pendingDeckKeys));
        _pendingDeckKeys = null;
        _removedCards.Clear();
        if (_pendingRemovedKeys != null) _removedCards.AddRange(SaveSystem.ResolveDeck(_pendingRemovedKeys));
        _pendingRemovedKeys = null;
        DeckChanged?.Invoke();
    }

    /// <summary>설정의 '저장 후 종료': 저장하고 화면을 어둡게 하며 타이틀로</summary>
    public bool SaveAndQuitToTitle()
    {
        if (IsRunOver) return false;
        _records.Stop();
        bool saved = SaveSystem.Save();
        Time.timeScale = 1f;
        GameBgm.FadeOutAll(0.8f);
        ScreenFader.Transition(0.8f, 0.9f, GoToTitle);
        return saved;
    }

    private void OnRoomEntered(DungeonRoom room)
    {
        if (!InLobby && !IsRunOver) _records.EnterRoom();
        SaveSystem.Save();
    }

    // ───────────────────────── 런 시작 / 초기화 ─────────────────────────

    /// <summary>모든 값을 시작 상태로 되돌린다 (씬은 다시 불러오지 않는다)</summary>
    public void StartNewRun()
    {
        _records.Stop();
        InLobby = false;
        if (_endRoutine != null)
        {
            StopCoroutine(_endRoutine);
            _endRoutine = null;
        }

        IsRunOver = false;
        LastResult = default;
        Stage = 1;
        IsStageCleared = false;
        KillCount = 0;
        Gold = _startGold;
        _runStartTime = Time.time;

        if (_startMaxHealth > 0)
        {
            MaxHealth = _startMaxHealth;
            CurrentHealth = _startHealth > 0 ? Mathf.Min(_startHealth, MaxHealth) : MaxHealth;
            _healthInitialized = true;
        }
        else
        {
            // 씬의 PlayerHealth 값을 처음 연결할 때 가져온다
            _healthInitialized = false;
        }

        _deck.Clear();
        _removedCards.Clear();
        _pendingDeckKeys = null;
        _pendingRemovedKeys = null;
        AddEntries(_startingDeck);

        if (_log) Debug.Log("[GameManager] 새 판 시작", this);

        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        GoldChanged?.Invoke(Gold);
        KillCountChanged?.Invoke(KillCount);
        DeckChanged?.Invoke();
        RunStarted?.Invoke();
    }

    /// <summary>다시하기: 값을 초기화하고 게임 씬을 처음부터 다시 불러온다</summary>
    public void RestartRun()
    {
        StartNewRun();
        ReloadGameplayScene();
    }

    public void RestartInLobby()
    {
        PrepareLobby();
        ReloadGameplayScene();
    }

    private void ReloadGameplayScene()
    {
        Time.timeScale = 1f; // 일시정지 상태에서 눌러도 풀리도록
        LoadScene(string.IsNullOrEmpty(_gameplayScene) ? SceneManager.GetActiveScene().name : _gameplayScene);
    }

    /// <summary>타이틀로: 값을 초기화하고 타이틀 씬으로 (타이틀 씬이 없으면 게임 씬)</summary>
    public void GoToTitle()
    {
        StartNewRun();
        Time.timeScale = 1f;
        string scene = !string.IsNullOrEmpty(_titleScene) ? _titleScene : _gameplayScene;
        LoadScene(string.IsNullOrEmpty(scene) ? SceneManager.GetActiveScene().name : scene);
    }

    /// <summary>타이틀의 시작 버튼: 새 판으로 게임 씬 불러오기</summary>
    public void StartGame()
    {
        RestartRun();
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void LoadScene(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return;

        UnbindScene();
        SceneManager.LoadScene(sceneName);
    }

    // ───────────────────────── 씬 연결 ─────────────────────────

    /// <summary>지금 씬의 PlayerHealth / BattleTurnManager 를 찾아 연결한다 (여러 번 불러도 안전)</summary>
    public void BindScene()
    {
        PlayerHealth health = FindAnyObjectByType<PlayerHealth>();
        BattleTurnManager battle = FindAnyObjectByType<BattleTurnManager>();
        GridPlayer player = FindAnyObjectByType<GridPlayer>();
        RoomTransitionController roomController = FindAnyObjectByType<RoomTransitionController>();

        if (health == _playerHealth && battle == _battle && player == _player && roomController == _roomController) return;

        UnbindScene();
        _playerHealth = health;
        _battle = battle;
        _player = player;
        _roomController = roomController;
        if (_roomController != null) _roomController.RoomEntered += OnRoomEntered; // 방에 들어갈 때마다 자동 저장

        if (_playerHealth != null)
        {
            if (_healthInitialized)
            {
                // 이전 씬(또는 시작 설정)의 체력을 이 씬의 플레이어에게 적용
                _playerHealth.SetHealth(CurrentHealth, MaxHealth);
            }
            else
            {
                // 처음: 씬에 설정된 체력을 기준으로 삼는다
                MaxHealth = _playerHealth.MaxHealth;
                CurrentHealth = _playerHealth.CurrentHealth;
                _healthInitialized = true;
                HealthChanged?.Invoke(CurrentHealth, MaxHealth);
            }

            _playerHealth.HealthChanged += OnPlayerHealthChanged;
            _playerHealth.Died += OnPlayerDied;
        }

        if (_battle != null)
            _battle.CombatEnded += OnCombatEnded;
    }

    private void UnbindScene()
    {
        if (_playerHealth != null)
        {
            _playerHealth.HealthChanged -= OnPlayerHealthChanged;
            _playerHealth.Died -= OnPlayerDied;
        }

        if (_battle != null)
            _battle.CombatEnded -= OnCombatEnded;
        if (_roomController != null)
            _roomController.RoomEntered -= OnRoomEntered;

        _playerHealth = null;
        _battle = null;
        _player = null;
        _roomController = null;
    }

    private void OnPlayerHealthChanged(int current, int max)
    {
        CurrentHealth = current;
        MaxHealth = max;
        HealthChanged?.Invoke(current, max);
    }

    private void OnPlayerDied()
    {
        CurrentHealth = 0;
        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        EndRun(RunOutcome.GameOver);
    }

    private void OnCombatEnded(DungeonRoom room)
    {
        if (_battle.Economy == null && room != null && room.Data != null && room.Data.RoomType == RoomType.Boss)
            NotifyBossDefeated();
        _records.Checkpoint();
        SaveSystem.Save(); // 전투가 끝날 때마다 자동 저장 (판이 끝났으면 저장하지 않는다)
    }

    private void OnEnemyDied(EnemyHealth enemy)
    {
        if (IsRunOver) return;

        KillCount++;
        _records.RecordKill();
        KillCountChanged?.Invoke(KillCount);
    }

    // ───────────────────────── 체력 ─────────────────────────

    /// <summary>체력 회복 (휴식방 등). 실제 회복량을 반환</summary>
    public int Heal(int amount)
    {
        if (amount <= 0 || IsRunOver) return 0;

        if (_playerHealth != null) return _playerHealth.Heal(amount); // HealthChanged 로 값이 따라온다

        int before = CurrentHealth;
        CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        return CurrentHealth - before;
    }

    /// <summary>최대 체력의 percent% 만큼 회복 (휴식방: HealPercent(30) 등)</summary>
    public int HealPercent(float percent)
    {
        return Heal(Mathf.CeilToInt(MaxHealth * Mathf.Max(0f, percent) / 100f));
    }

    /// <summary>최대 체력 증가. healSameAmount 면 늘어난 만큼 회복도 한다</summary>
    public void IncreaseMaxHealth(int amount, bool healSameAmount = true)
    {
        if (amount <= 0) return;

        if (_playerHealth != null)
        {
            _playerHealth.IncreaseMaxHealth(amount, healSameAmount);
            return;
        }

        MaxHealth += amount;
        if (healSameAmount) CurrentHealth += amount;
        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
    }

    // ───────────────────────── 골드 ─────────────────────────

    public void AddGold(int amount)
    {
        if (amount <= 0) return;
        if (RelicEffects.BlocksGold)
        {
            // 보스 유물 '주인 잃은 금관': 더 이상 골드를 얻지 못한다
            if (_log) Debug.Log($"[GameManager] 골드 +{amount} 무시 (주인 잃은 금관)", this);
            return;
        }
        Gold += amount;
        if (_log) Debug.Log($"[GameManager] 골드 +{amount} → {Gold}", this);
        GoldChanged?.Invoke(Gold);
    }

    public bool CanAfford(int price) => price <= Gold;

    /// <summary>골드를 쓴다. 부족하면 쓰지 않고 false</summary>
    public bool TrySpendGold(int amount)
    {
        if (amount < 0) return false;
        if (amount > Gold) return false;

        Gold -= amount;
        if (_log) Debug.Log($"[GameManager] 골드 -{amount} → {Gold}", this);
        GoldChanged?.Invoke(Gold);
        return true;
    }

    // ───────────────────────── 덱 ─────────────────────────

    /// <summary>덱에 카드 추가 (전투 보상, 상점, 보물방). 다음 전투부터 들어간다</summary>
    public void AddCard(CardData card)
    {
        if (card == null) return;
        _deck.Add(card);
        if (_log) Debug.Log($"[GameManager] 덱에 '{card.CardName}' 추가 ({_deck.Count}장)", this);
        DeckChanged?.Invoke();
    }

    /// <summary>
    /// 덱에서 카드 한 장 제거 (상점 카드 제거). 없으면 false.
    /// recordAsRemoved: 클리어 화면의 '제거한 카드' 에 남길지 (강화·변환처럼 다른 카드로 바꾸는 것은 false)
    /// </summary>
    public bool RemoveCard(CardData card, bool recordAsRemoved = true)
    {
        if (card == null || !_deck.Remove(card)) return false;
        if (recordAsRemoved) _removedCards.Add(card);
        if (_log) Debug.Log($"[GameManager] 덱에서 '{card.CardName}' 제거 ({_deck.Count}장)", this);
        DeckChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// 덱이 비어 있을 때만 시작 덱을 채운다.
    /// DeckManager 가 시작할 때 자기 시작 덱으로 호출한다 (GameManager 에 시작 덱을 넣지 않은 경우용).
    /// </summary>
    public void SeedDeckIfEmpty(IEnumerable<DeckEntry> entries)
    {
        if (_deck.Count > 0 || entries == null) return;
        AddEntries(entries);
        DeckChanged?.Invoke();
    }

    private void AddEntries(IEnumerable<DeckEntry> entries)
    {
        if (entries == null) return;
        foreach (DeckEntry entry in entries)
        {
            if (entry == null || entry.card == null) continue;
            for (int i = 0; i < entry.count; i++) _deck.Add(entry.card);
        }
    }

    // ───────────────────────── 런 종료 ─────────────────────────

    /// <summary>
    /// 보스를 쓰러뜨렸을 때 (중복 호출 안전).
    /// 마지막 스테이지면 판 클리어, 아니면 StageCleared 이벤트 (포탈 → AdvanceStage)
    /// </summary>
    public void NotifyBossDefeated()
    {
        if (IsRunOver) return;

        if (IsFinalStage)
        {
            EndRun(RunOutcome.Cleared);
            return;
        }

        if (IsStageCleared) return;
        IsStageCleared = true;
        if (_log) Debug.Log($"[GameManager] {Stage}스테이지 클리어 → 보스방 포탈로 다음 스테이지", this);
        StageCleared?.Invoke(Stage);
    }

    /// <summary>
    /// 다음 스테이지로 넘어간다 (보스방 포탈). 체력·덱·골드는 그대로고, 던전만 새로 만들어진다.
    /// 보스를 잡지 않았거나 마지막 스테이지면 아무것도 하지 않는다 (디버그는 force).
    /// </summary>
    public void AdvanceStage(bool force = false)
    {
        if (IsRunOver || IsFinalStage) return;
        if (!IsStageCleared && !force) return;

        Stage++;
        IsStageCleared = false;
        if (_stageHealPercent > 0f) HealPercent(_stageHealPercent);

        if (_log) Debug.Log($"[GameManager] {Stage}스테이지 시작", this);
        StageStarted?.Invoke(Stage);
    }

    /// <summary>판을 끝낸다. 플레이어 입력과 턴 진행을 멈추고, 잠시 뒤 결과를 알린다</summary>
    public void EndRun(RunOutcome outcome)
    {
        if (IsRunOver || outcome == RunOutcome.None) return;
        IsRunOver = true;

        LastResult = new RunResult
        {
            Outcome = outcome,
            KillCount = KillCount,
            Gold = Gold,
            Stage = Stage,
            PlayTime = PlayTime
        };
        _records.Stop(LastResult);
        SaveSystem.Delete(); // 죽거나 클리어하면 이어하기는 없다

        if (_log) Debug.Log($"[GameManager] 판 종료: {outcome} (처치 {KillCount}, 골드 {Gold})", this);

        // 더 이상 조작/적 턴이 진행되지 않게
        if (_player != null) _player.InputLocked = true;
        if (_battle != null && outcome == RunOutcome.Cleared) _battle.enabled = false; // 적 턴 코루틴도 멈춘다

        if (_endRoutine != null) StopCoroutine(_endRoutine);
        _endRoutine = StartCoroutine(EndRunRoutine(outcome));
    }

    private IEnumerator EndRunRoutine(RunOutcome outcome)
    {
        if (_resultDelay > 0f) yield return new WaitForSecondsRealtime(_resultDelay);
        _endRoutine = null;

        if (outcome == RunOutcome.Cleared) _onStageCleared?.Invoke();
        else _onGameOver?.Invoke();

        RunEnded?.Invoke(LastResult);

        if (!string.IsNullOrEmpty(_resultScene))
        {
            LoadScene(_resultScene);
        }
        else if (outcome == RunOutcome.GameOver)
        {
            // 사망: '사망' 글자를 잠깐 보여 주고 → 화면·배경음이 서서히 꺼지며 타이틀로 → 타이틀에서 서서히 밝아짐
            if (_deathHold > 0f) yield return new WaitForSecondsRealtime(_deathHold);
            GameBgm.FadeOutAll(_deathFadeOut);
            ScreenFader.Transition(_deathFadeOut, _deathFadeIn, GoToTitle);
        }
    }

    // ───────────────────────── 디버그 (컴포넌트 우클릭) ─────────────────────────

    [ContextMenu("Debug/골드 +50")]
    private void DebugGold() => AddGold(50);

    [ContextMenu("Debug/판 클리어")]
    private void DebugClear() => EndRun(RunOutcome.Cleared);

    [ContextMenu("Debug/다음 스테이지로")]
    private void DebugNextStage() => AdvanceStage(true);

    [ContextMenu("Debug/게임 오버")]
    private void DebugGameOver() => EndRun(RunOutcome.GameOver);

    [ContextMenu("Debug/다시하기")]
    private void DebugRestart() => RestartRun();
}
