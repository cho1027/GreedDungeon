using System.Collections.Generic;
using UnityEngine;

/// <summary>효과음 종류. 파일은 Resources/GreedDungeon/Sfx/sfx_{이름}.wav</summary>
public enum Sfx
{
    // 전투
    CardUse,
    HitLight, HitHeavy, HitBlocked,
    PlayerHurt, PlayerBlock, ShieldGain,
    EnemyDeath, PlayerDeath, Heal,
    Collision, TrapSpike, TrapOil, Explosion,
    StatusCurse, Bleed,
    Footstep,
    CombatStart, BossAppear, TurnPlayer, TurnEnemy, Victory,
    // 카드 / 화면
    CardDraw, CardHover, CardPick, UiClick, UiOpen,
    // 던전 / 방
    Door, ChestOpen, BonfireLight, Anvil, Gold, CardBurn, RelicGet, Portal, StageClear, RunClear,
    ChestReveal
}

/// <summary>
/// 다크 판타지 효과음 (날카로우면서 둔탁한 타격, 금속 울림, 넓은 석실 잔향).
///  - 씬에 둘 필요 없다: 게임이 시작되면 스스로 만들어지고(DontDestroyOnLoad) 소리 파일을 Resources 에서 읽는다
///  - 전투·이동·골드·스테이지 이벤트는 여기서 직접 구독한다 (BattleTurnManager, GridPlayer, HandUI, GameManager ...)
///  - 화면 버튼·상자·모닥불·강화·유물 등은 각 스크립트에서 GameSfx.Play(Sfx.xxx) 로 부른다
///  - 음량: GameSettings.SfxVolume (효과음) × GameSettings.MasterVolume (AudioListener.volume) — 설정 화면에서 바꾼다
/// </summary>
public class GameSfx : MonoBehaviour
{
    public const string ResourceFolder = "GreedDungeon/Sfx/";

    private sealed class Spec
    {
        public float Volume = 1f;
        public float PitchJitter = 0.03f; // ±
        public float Cooldown = 0.03f;    // 같은 소리를 이 시간 안에 다시 부르면 무시 (겹침 방지)
    }

    // 소리별 음량 / 음높이 흔들림 / 재사용 대기 (수정은 여기서)
    private static readonly Dictionary<Sfx, Spec> Specs = new Dictionary<Sfx, Spec>
    {
        // 소리 파일끼리의 크기 균형은 파일에 이미 맞춰 두었다. 여기서는 겹침 방지·음높이 흔들림만 (음높이는 낮게만 흔든다 = 무겁게)
        { Sfx.CardUse,     new Spec { PitchJitter = 0.04f, Cooldown = 0.06f } },
        { Sfx.HitLight,    new Spec { PitchJitter = 0.05f, Cooldown = 0.05f } },
        { Sfx.HitHeavy,    new Spec { PitchJitter = 0.04f, Cooldown = 0.08f } },
        { Sfx.HitBlocked,  new Spec { PitchJitter = 0.04f, Cooldown = 0.06f } },
        { Sfx.PlayerHurt,  new Spec { PitchJitter = 0.04f, Cooldown = 0.08f } },
        { Sfx.PlayerBlock, new Spec { PitchJitter = 0.04f, Cooldown = 0.08f } },
        { Sfx.ShieldGain,  new Spec { PitchJitter = 0.04f, Cooldown = 0.12f } },
        { Sfx.EnemyDeath,  new Spec { PitchJitter = 0.04f, Cooldown = 0.1f } },
        { Sfx.PlayerDeath, new Spec { PitchJitter = 0f } },
        { Sfx.Heal,        new Spec { PitchJitter = 0.02f, Cooldown = 0.3f } },
        { Sfx.Collision,   new Spec { PitchJitter = 0.04f, Cooldown = 0.08f } },
        { Sfx.TrapSpike,   new Spec { PitchJitter = 0.04f } },
        { Sfx.TrapOil,     new Spec { PitchJitter = 0.04f } },
        { Sfx.Explosion,   new Spec { PitchJitter = 0.03f, Cooldown = 0.1f } },
        { Sfx.StatusCurse, new Spec { PitchJitter = 0.04f, Cooldown = 0.15f } },
        { Sfx.Bleed,       new Spec { PitchJitter = 0.05f, Cooldown = 0.08f } },
        { Sfx.Footstep,    new Spec { PitchJitter = 0.06f, Cooldown = 0.09f } },
        { Sfx.CombatStart, new Spec { PitchJitter = 0f } },
        { Sfx.BossAppear,  new Spec { PitchJitter = 0f } },
        { Sfx.TurnPlayer,  new Spec { PitchJitter = 0f, Cooldown = 0.3f } },
        { Sfx.TurnEnemy,   new Spec { PitchJitter = 0.02f, Cooldown = 0.3f } },
        { Sfx.Victory,     new Spec { PitchJitter = 0f } },
        { Sfx.CardDraw,    new Spec { PitchJitter = 0.06f, Cooldown = 0.05f } },
        { Sfx.CardHover,   new Spec { PitchJitter = 0.06f, Cooldown = 0.05f } },
        { Sfx.CardPick,    new Spec { PitchJitter = 0.03f } },
        { Sfx.UiClick,     new Spec { PitchJitter = 0.04f, Cooldown = 0.05f } },
        { Sfx.UiOpen,      new Spec { PitchJitter = 0.03f, Cooldown = 0.2f } },
        { Sfx.Door,        new Spec { PitchJitter = 0.04f, Cooldown = 0.3f } },
        { Sfx.ChestOpen,   new Spec { PitchJitter = 0.03f } },
        { Sfx.ChestReveal, new Spec { PitchJitter = 0f } },
        { Sfx.BonfireLight,new Spec { PitchJitter = 0.02f } },
        { Sfx.Anvil,       new Spec { PitchJitter = 0.02f } },
        { Sfx.Gold,        new Spec { PitchJitter = 0.04f, Cooldown = 0.15f } },
        { Sfx.CardBurn,    new Spec { PitchJitter = 0.03f } },
        { Sfx.RelicGet,    new Spec { PitchJitter = 0f } },
        { Sfx.Portal,      new Spec { PitchJitter = 0f } },
        { Sfx.StageClear,  new Spec { PitchJitter = 0f } },
        { Sfx.RunClear,    new Spec { PitchJitter = 0f } },
    };

    private const int Voices = 16;

    private static GameSfx _instance;
    private readonly Dictionary<Sfx, AudioClip> _clips = new Dictionary<Sfx, AudioClip>();
    private readonly Dictionary<Sfx, float> _lastPlayed = new Dictionary<Sfx, float>();
    private readonly List<AudioSource> _sources = new List<AudioSource>();
    private int _next;
    private AudioListener _fallbackListener;
    private bool _warnedMissing;

    // 구독 대상 (씬이 바뀌면 다시 찾는다)
    private BattleTurnManager _battle;
    private CardEngine _engine;
    private PlayerHealth _playerHealth;
    private DamageShield _shield;
    private GridPlayer _player;
    private HandUI _hand;
    private GameManager _game;
    private int _lastShield;
    private int _lastGold = -1;
    private float _nextBindCheck;

    // ───────────────────────── 재생 ─────────────────────────

    /// <summary>효과음 한 번 재생 (volumeScale 로 이번만 크게/작게)</summary>
    public static void Play(Sfx id, float volumeScale = 1f)
    {
        if (_instance == null) Bootstrap();
        if (_instance != null) _instance.PlayInternal(id, volumeScale);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;
        var go = new GameObject("Game Sfx");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<GameSfx>();
    }

    private void Awake()
    {
        for (int i = 0; i < Voices; i++)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f; // 2D
            _sources.Add(s);
        }
        foreach (Sfx id in System.Enum.GetValues(typeof(Sfx)))
        {
            LoadClip(id);
        }
        EnsureListener();
        Debug.Log(Diagnose());
    }

    private AudioClip LoadClip(Sfx id)
    {
        AudioClip clip = Resources.Load<AudioClip>(ResourceFolder + FileName(id));
        if (clip == null) return null;
        if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
        _clips[id] = clip;
        return clip;
    }

    /// <summary>소리가 안 날 때 원인 확인용 (설정 화면 '소리 테스트' 를 누르면 Console 에 찍힌다)</summary>
    public static string Diagnose()
    {
        int total = System.Enum.GetValues(typeof(Sfx)).Length;
        int loaded = _instance != null ? _instance._clips.Count : 0;
        int listeners = 0;
        foreach (AudioListener l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            if (l.isActiveAndEnabled) listeners++;
        return $"[GameSfx] 소리 파일 {loaded}/{total}개 읽음 · 효과음 음량 {GameSettings.SfxVolume:0.00} · 전체 음량 {AudioListener.volume:0.00} · "
             + $"일시정지 {AudioListener.pause} · 귀(AudioListener) {listeners}개"
             + (loaded < total ? " ← 소리 파일을 못 읽음: Resources/GreedDungeon/Sfx 확인" : "")
             + (listeners == 0 ? " ← AudioListener 없음" : "");
    }

    // 씬에 켜진 AudioListener 가 없으면 아무 소리도 안 들린다 → 없을 때만 자기 것을 켠다 (카메라 것이 있으면 끈다)
    private void EnsureListener()
    {
        bool other = false;
        foreach (AudioListener l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            if (l != _fallbackListener && l.isActiveAndEnabled) { other = true; break; }

        if (!other && _fallbackListener == null) _fallbackListener = gameObject.AddComponent<AudioListener>();
        if (_fallbackListener != null) _fallbackListener.enabled = !other;
        if (AudioListener.pause) AudioListener.pause = false;
    }

    /// <summary>Sfx.HitLight → "sfx_hit_light"</summary>
    public static string FileName(Sfx id)
    {
        string name = id.ToString();
        var sb = new System.Text.StringBuilder("sfx_");
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsUpper(c) && i > 0) sb.Append('_');
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    private void PlayInternal(Sfx id, float volumeScale)
    {
        if (!_clips.TryGetValue(id, out AudioClip clip) || clip == null)
        {
            clip = LoadClip(id); // 가져오기가 늦게 끝난 경우 다시 시도
            if (clip == null)
            {
                if (!_warnedMissing) Debug.LogWarning(Diagnose());
                _warnedMissing = true;
                return;
            }
        }
        Spec spec = Specs.TryGetValue(id, out Spec s) ? s : new Spec();

        float now = Time.unscaledTime;
        if (_lastPlayed.TryGetValue(id, out float last) && now - last < spec.Cooldown) return;
        _lastPlayed[id] = now;

        // 쉬고 있는 소리 칸을 먼저, 없으면 가장 오래된 칸을 덮어쓴다
        AudioSource source = null;
        for (int i = 0; i < _sources.Count; i++)
        {
            AudioSource candidate = _sources[(_next + i) % _sources.Count];
            if (!candidate.isPlaying) { source = candidate; break; }
        }
        if (source == null) source = _sources[_next];
        _next = (_next + 1) % _sources.Count;

        source.clip = clip;
        source.volume = Mathf.Clamp01(spec.Volume * volumeScale * GameSettings.SfxVolume);
        source.pitch = 1f - Random.Range(0f, spec.PitchJitter); // 낮게만 흔든다 (높아지면 가벼워진다)
        source.Play();
    }

    // ───────────────────────── 이벤트 연결 ─────────────────────────

    private void OnEnable()
    {
        EnemyHealth.AnyDamaged += OnEnemyDamaged;
        EnemyHealth.AnyDied += OnEnemyDied;
    }

    private void OnDisable()
    {
        EnemyHealth.AnyDamaged -= OnEnemyDamaged;
        EnemyHealth.AnyDied -= OnEnemyDied;
        Unbind();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    // 게임 씬의 오브젝트들은 씬마다 새로 생기므로, 사라졌으면 다시 찾아 구독한다
    private void Update()
    {
        if (Time.unscaledTime < _nextBindCheck) return;
        _nextBindCheck = Time.unscaledTime + 0.5f;
        EnsureListener();

        if (_battle == null)
        {
            BattleTurnManager battle = FindFirstObjectByType<BattleTurnManager>();
            if (battle != null) BindBattle(battle);
        }
        else if (_shield == null && _battle.PlayerShield != null)
        {
            _shield = _battle.PlayerShield;
            _lastShield = _shield.Amount;
            _shield.Changed += OnShieldChanged;
        }

        if (_engine == null)
        {
            CardEngineHost host = FindFirstObjectByType<CardEngineHost>();
            if (host != null && host.Engine != null)
            {
                _engine = host.Engine;
                _engine.CardResolved += OnCardResolved;
                _engine.Collided += OnCollided;
                _engine.TrapTriggered += OnTrapTriggered;
                _engine.Exploded += OnExploded;
                _engine.StatusApplied += OnStatusApplied;
            }
        }

        if (_player == null)
        {
            _player = FindFirstObjectByType<GridPlayer>();
            if (_player != null)
            {
                _player.Moved += OnPlayerMoved;
                _player.DoorEntered += OnDoorEntered;
            }
        }

        if (_hand == null)
        {
            _hand = FindFirstObjectByType<HandUI>();
            if (_hand != null) _hand.CardAdded += OnCardAdded;
        }

        if (_game == null && GameManager.HasInstance)
        {
            _game = GameManager.Instance;
            _lastGold = _game.Gold;
            _game.GoldChanged += OnGoldChanged;
            _game.StageCleared += OnStageCleared;
            _game.StageStarted += OnStageStarted;
            _game.RunEnded += OnRunEnded;
            _game.RunStarted += OnRunStarted;
        }
    }

    private void BindBattle(BattleTurnManager battle)
    {
        _battle = battle;
        _battle.CombatStarted += OnCombatStarted;
        _battle.CombatEnded += OnCombatEnded;
        _battle.PlayerTurnStarted += OnPlayerTurnStarted;
        _battle.EnemyTurnStarted += OnEnemyTurnStarted;

        _playerHealth = battle.PlayerHealth;
        if (_playerHealth != null)
        {
            _playerHealth.Damaged += OnPlayerDamaged;
            _playerHealth.Healed += OnPlayerHealed;
            _playerHealth.Died += OnPlayerDied;
        }
        _shield = battle.PlayerShield;
        if (_shield != null)
        {
            _lastShield = _shield.Amount;
            _shield.Changed += OnShieldChanged;
        }
    }

    private void Unbind()
    {
        if (_battle != null)
        {
            _battle.CombatStarted -= OnCombatStarted;
            _battle.CombatEnded -= OnCombatEnded;
            _battle.PlayerTurnStarted -= OnPlayerTurnStarted;
            _battle.EnemyTurnStarted -= OnEnemyTurnStarted;
        }
        if (_playerHealth != null)
        {
            _playerHealth.Damaged -= OnPlayerDamaged;
            _playerHealth.Healed -= OnPlayerHealed;
            _playerHealth.Died -= OnPlayerDied;
        }
        if (_shield != null) _shield.Changed -= OnShieldChanged;
        if (_engine != null)
        {
            _engine.CardResolved -= OnCardResolved;
            _engine.Collided -= OnCollided;
            _engine.TrapTriggered -= OnTrapTriggered;
            _engine.Exploded -= OnExploded;
            _engine.StatusApplied -= OnStatusApplied;
        }
        if (_player != null)
        {
            _player.Moved -= OnPlayerMoved;
            _player.DoorEntered -= OnDoorEntered;
        }
        if (_hand != null) _hand.CardAdded -= OnCardAdded;
        if (_game != null)
        {
            _game.GoldChanged -= OnGoldChanged;
            _game.StageCleared -= OnStageCleared;
            _game.StageStarted -= OnStageStarted;
            _game.RunEnded -= OnRunEnded;
            _game.RunStarted -= OnRunStarted;
        }
        _battle = null; _playerHealth = null; _shield = null; _engine = null; _player = null; _hand = null; _game = null;
    }

    // ───────────────────────── 전투 ─────────────────────────

    private void OnCombatStarted(DungeonRoom room)
    {
        RoomType type = room != null && room.Data != null ? room.Data.RoomType : RoomType.Normal;
        Play(type == RoomType.Boss ? Sfx.BossAppear : Sfx.CombatStart);
    }

    private void OnCombatEnded(DungeonRoom room)
    {
        RoomType type = room != null && room.Data != null ? room.Data.RoomType : RoomType.Normal;
        if (type == RoomType.Boss) return; // 보스는 스테이지 클리어 / 판 클리어 소리가 대신한다
        Play(Sfx.Victory);
    }

    private void OnPlayerTurnStarted() => Play(Sfx.TurnPlayer);
    private void OnEnemyTurnStarted() => Play(Sfx.TurnEnemy);

    private void OnEnemyDamaged(EnemyHealth health, DamageInfo info, DamageResult result)
    {
        if (result.HealthLost > 0) Play(result.HealthLost >= 12 ? Sfx.HitHeavy : Sfx.HitLight);
        else if (result.Absorbed > 0) Play(Sfx.HitBlocked);
    }

    private void OnEnemyDied(EnemyHealth health) => Play(Sfx.EnemyDeath);

    internal static void OnPlayerDamaged(DamageInfo info, DamageResult result)
    {
        if (result.HealthLost > 0) Play(Sfx.PlayerHurt);
        else if (result.Absorbed > 0) Play(Sfx.PlayerBlock);
    }

    private void OnPlayerHealed(int amount)
    {
        if (amount > 0) Play(Sfx.Heal);
    }

    private void OnPlayerDied() => Play(Sfx.PlayerDeath);

    private void OnShieldChanged(int amount)
    {
        int gained = amount - _lastShield;
        _lastShield = amount;
        if (gained > 0 && _battle != null && _battle.IsPlayerTurn) Play(Sfx.ShieldGain);
    }

    private void OnCardResolved(CardPlay play, List<Vector2Int> cells, Vector2Int start)
    {
        if (play == null || play.Def == null) return;
        Play(Sfx.CardUse); // 공격·기술·파워 모두 같은 카드 사용 소리
    }

    private void OnCollided(Vector2Int cell) => Play(Sfx.Collision);
    private void OnTrapTriggered(CardTrap trap) => Play(trap.Kind == TrapKind.Bleed ? Sfx.TrapOil : Sfx.TrapSpike);
    private void OnExploded(Vector2Int cell) => Play(Sfx.Explosion);

    private void OnStatusApplied(ICardEnemy enemy, CardStatus status)
    {
        Play(status == CardStatus.Bleed || status == CardStatus.Mark ? Sfx.Bleed : Sfx.StatusCurse);
    }

    // ───────────────────────── 이동 / 카드 / 진행 ─────────────────────────

    private void OnPlayerMoved(Vector2Int cell) => Play(Sfx.Footstep);
    private void OnDoorEntered(DoorDirection dir) => Play(Sfx.Door);
    private void OnCardAdded(CardData card) => Play(Sfx.CardDraw);

    private void OnGoldChanged(int gold)
    {
        if (_lastGold >= 0 && gold != _lastGold) Play(Sfx.Gold);
        _lastGold = gold;
    }

    private void OnRunStarted()
    {
        if (_game != null) _lastGold = _game.Gold;
    }

    private void OnStageCleared(int stage) => Play(Sfx.StageClear);
    private void OnStageStarted(int stage) => Play(Sfx.Portal);

    private void OnRunEnded(RunResult result)
    {
        if (result.IsCleared) Play(Sfx.RunClear);
    }
}
