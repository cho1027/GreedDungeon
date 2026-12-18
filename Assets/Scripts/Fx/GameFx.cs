using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 다크 판타지 전투 연출. CardEngineHost 가 자동으로 붙인다 (씬 수정 불필요).
///  - 피격: 핏빛 번쩍임, 움찔(스케일), 피 튀김, 베기 궤적, 피해 숫자, 화면 흔들림, 큰 타격에 타격 정지
///  - 사망: 몸이 붉게 타며 가라앉는 잔상 + 피 분출
///  - 플레이어 피격: 붉은 비네트, 강한 흔들림, 체력이 낮으면 비네트가 맥박처럼 뜀
///  - 카드: 범위 칸 섬광, 이동 잔상, 방어도 획득, 파워 사용 표시, 상태이상 글자
///  - 충돌 / 함정 / 화약 통 폭발 전용 연출
///  - 턴 배너: 전투 개시 · 당신의 차례 · 적의 차례 · 적 섬멸 · 사망
/// 모든 그림은 FxSprites 가 코드로 만든다.
/// </summary>
public class GameFx : MonoBehaviour
{
    // ── 색 (다크 판타지 팔레트) ──
    private static readonly Color Blood = new Color(0.55f, 0.03f, 0.05f, 1f);
    private static readonly Color BloodBright = new Color(0.85f, 0.1f, 0.08f, 1f);
    private static readonly Color Bone = new Color(0.86f, 0.82f, 0.72f, 1f);
    private static readonly Color Ember = new Color(1f, 0.55f, 0.15f, 1f);
    private static readonly Color Steel = new Color(0.62f, 0.66f, 0.72f, 1f);
    private static readonly Color Rust = new Color(0.45f, 0.3f, 0.18f, 1f);
    private static readonly Color Ward = new Color(0.45f, 0.65f, 0.95f, 1f);
    private static readonly Color Gold = new Color(0.95f, 0.78f, 0.35f, 1f);
    private static readonly Color Rot = new Color(0.45f, 0.62f, 0.3f, 1f);

    public static GameFx Instance { get; private set; }

    private BattleTurnManager _battle;
    private CardEngineHost _host;
    private GridPlayer _player;
    private PlayerHealth _playerHealth;
    private DamageShield _playerShield;
    private TMP_FontAsset _font;
    private int _turn;
    private int _lastShield;

    // ── 파티클 / 글자 / 잔상 ──
    private sealed class Particle
    {
        public Transform T;
        public SpriteRenderer R;
        public Vector3 Velocity;
        public float Life, Max, Gravity, Spin, Grow, Drag;
        public Vector3 Scale;
        public Color Color;
        public bool FadeIn;
    }

    private sealed class FloatText
    {
        public TextMeshPro T;
        public float Life, Max, Pop;
        public Vector3 Start, Drift;
        public Color Color;
    }

    private readonly List<Particle> _particles = new List<Particle>();
    private readonly Stack<Particle> _particlePool = new Stack<Particle>();
    private readonly List<FloatText> _texts = new List<FloatText>();
    private readonly Stack<FloatText> _textPool = new Stack<FloatText>();
    private Transform _root;

    // ── 흔들림 / 타격 정지 ──
    private Camera _cam;
    private Vector3 _camBase;
    private bool _shaking;
    private float _shakeTime, _shakeDuration, _shakeAmplitude;
    private float _hitstopUntil;
    private float _fxSpeed = 1f; // F8: 연출 슬로모션 (확인용)
    private float _savedTimeScale = 1f;

    // ── 번쩍임 ──
    private readonly Dictionary<SpriteRenderer, Color> _flashOriginal = new Dictionary<SpriteRenderer, Color>();
    private readonly Dictionary<Transform, Vector3> _punchOriginal = new Dictionary<Transform, Vector3>();

    // ── 화면 UI ──
    private SpriteRenderer _vignette;
    private float _vignetteFlash;
    private Color _vignetteFlashColor;
    private RectTransform _bannerBand;
    private Image _bannerBandImage;
    private TextMeshProUGUI _bannerText;
    private TextMeshProUGUI _bannerSub;
    private readonly Queue<(string title, string sub, Color color, float hold)> _banners = new Queue<(string, string, Color, float)>();
    private Coroutine _bannerRoutine;

    // ───────────────────────── 연결 ─────────────────────────

    public void Init(BattleTurnManager battle, CardEngineHost host)
    {
        Instance = this;
        _battle = battle;
        _host = host;
        _player = battle.Player;
        _playerHealth = battle.PlayerHealth;
        _root = new GameObject("FX").transform;
        _root.SetParent(transform, false);

        EnemyHealth.AnyDamaged += OnEnemyDamaged;
        EnemyHealth.AnyDied += OnEnemyDied;
        _battle.CombatStarted += OnCombatStarted;
        _battle.CombatEnded += OnCombatEnded;
        _battle.PlayerTurnStarted += OnPlayerTurnStarted;
        _battle.EnemyTurnStarted += OnEnemyTurnStarted;
        if (_playerHealth != null)
        {
            _playerHealth.Damaged += OnPlayerDamaged;
            _playerHealth.Healed += OnPlayerHealed;
            _playerHealth.Died += OnPlayerDied;
        }
        if (host != null && host.Engine != null)
        {
            host.Engine.CardResolved += OnCardResolved;
            host.Engine.Collided += OnCollided;
            host.Engine.TrapTriggered += OnTrapTriggered;
            host.Engine.Exploded += OnExploded;
            host.Engine.StatusApplied += OnStatusApplied;
        }
        BuildScreenUI();
    }

    private BattleTurnManager _training;
    private BattleTurnManager ActiveBattle => _training ? _training : _battle;

    internal void SetTrainingBattle(BattleTurnManager training)
    {
        if (_training == training) return;
        if (_training && _training.PlayerHealth)
        {
            _training.PlayerHealth.Damaged -= OnPlayerDamaged;
            _training.PlayerHealth.Damaged -= GameSfx.OnPlayerDamaged;
        }
        // 방 전환 후 흔들림 종료 시 이전 방의 카메라 위치로 돌아가지 않도록 한다.
        if (_shaking && _cam) _cam.transform.position = _camBase;
        _shaking = false;
        _vignetteFlash = 0f;
        _training = training;
        if (_training && _training.PlayerHealth)
        {
            _training.PlayerHealth.Damaged += OnPlayerDamaged;
            _training.PlayerHealth.Damaged += GameSfx.OnPlayerDamaged;
        }
    }

    private void OnDestroy()
    {
        SetTrainingBattle(null);
        if (Instance == this) Instance = null;
        if (_hitstopUntil > 0f) Time.timeScale = _savedTimeScale;
        EnemyHealth.AnyDamaged -= OnEnemyDamaged;
        EnemyHealth.AnyDied -= OnEnemyDied;
        if (_battle == null) return;
        _battle.CombatStarted -= OnCombatStarted;
        _battle.CombatEnded -= OnCombatEnded;
        _battle.PlayerTurnStarted -= OnPlayerTurnStarted;
        _battle.EnemyTurnStarted -= OnEnemyTurnStarted;
        if (_playerHealth != null)
        {
            _playerHealth.Damaged -= OnPlayerDamaged;
            _playerHealth.Healed -= OnPlayerHealed;
            _playerHealth.Died -= OnPlayerDied;
        }
        if (_playerShield != null) _playerShield.Changed -= OnShieldChanged;
    }

    private void Start()
    {
        // 방어도 컴포넌트는 BattleTurnManager.Awake 에서 붙으므로 Start 에서 연결
        _playerShield = _battle != null ? _battle.PlayerShield : null;
        if (_playerShield != null)
        {
            _lastShield = _playerShield.Amount;
            _playerShield.Changed += OnShieldChanged;
        }
    }

    // ───────────────────────── 전투 흐름 / 배너 ─────────────────────────

    private void OnCombatStarted(DungeonRoom room)
    {
        _turn = 0;
        RoomType type = room != null && room.Data != null ? room.Data.RoomType : RoomType.Normal;
        if (type == RoomType.Boss) Banner("보스 출현", "죽음의 기운이 짙어진다", BloodBright, 1.1f);
        else if (type == RoomType.Elite) Banner("정예의 적", "쉽게 쓰러지지 않는다", Ember, 0.8f);
        else Banner("전투 개시", null, Bone, 0.55f);
        Shake(0.12f, 0.25f);
    }

    private void OnPlayerTurnStarted()
    {
        _turn++;
        Banner("당신의 차례", $"제 {_turn} 턴", Bone, 0.45f);
    }

    private void OnEnemyTurnStarted()
    {
        Banner("적의 차례", null, BloodBright, 0.4f);
    }

    private void OnCombatEnded(DungeonRoom room)
    {
        // 보스방은 ClearCinematic 이 클리어 연출을 따로 한다
        if (room != null && room.Data != null && room.Data.RoomType == RoomType.Boss) return;
        Banner("적 섬멸", "피비린내만이 남았다", Gold, 0.9f);
    }

    private void OnPlayerDied()
    {
        _banners.Clear();
        Banner("사망", "어둠이 당신을 삼켰다", BloodBright, 99f);
        FlashVignette(new Color(0.5f, 0f, 0f, 1f), 3f);
        HitStop(0.25f);
        Shake(0.5f, 0.6f);
    }

    // ───────────────────────── 피격 ─────────────────────────

    private void OnEnemyDamaged(EnemyHealth health, DamageInfo info, DamageResult result)
    {
        if (health == null) return;
        Transform t = health.transform;
        Vector3 pos = t.position;
        float c = Cell;

        if (result.HealthLost > 0)
        {
            int dmg = result.HealthLost;
            FlashSprites(t, BloodBright, 0.12f);
            Punch(t, 0.82f, 0.12f);
            Text(pos + Vector3.up * 0.55f * c, dmg.ToString(), dmg >= 12 ? Ember : BloodBright, 1f + Mathf.Min(dmg, 30) / 30f);
            BloodBurst(pos, Mathf.Clamp(4 + dmg / 2, 4, 22), 1f);

            bool fromPlayer = info.Source != null && _player != null && info.Source == _player.gameObject;
            if (info.Type == DamageType.Attack && fromPlayer)
            {
                Vector3 dir = (pos - _player.transform.position);
                SlashAt(pos, dir.sqrMagnitude > 0.0001f ? (Vector2)dir.normalized : (Vector2)(Vector2)_player.Facing, dmg >= 12);
            }
            Shake(0.035f + 0.012f * Mathf.Min(dmg, 20), 0.14f);
            if (dmg >= 12) HitStop(0.06f);
        }
        if (result.Absorbed > 0)
        {
            Text(pos + Vector3.up * 0.25f * c, $"막음 {result.Absorbed}", Steel, 0.7f);
            Sparks(pos, 6, Steel);
        }
    }

    private void OnEnemyDied(EnemyHealth health)
    {
        if (health == null) return;
        Vector3 pos = health.transform.position;
        DeathGhost(health.gameObject);
        BloodBurst(pos, 28, 1.6f);
        Ring(pos, Blood, 0.2f, 2.2f, 0.35f);
        Text(pos + Vector3.up * 0.9f * Cell, "처치", Bone, 0.9f);
        Shake(0.18f, 0.22f);
        HitStop(0.08f);
    }

    private void OnPlayerDamaged(DamageInfo info, DamageResult result)
    {
        var target = _training ? _training.Player : _player;
        if (!target) return;
        Vector3 pos = target.transform.position;
        if (result.HealthLost > 0)
        {
            FlashSprites(target.transform, BloodBright, 0.18f);
            Punch(target.transform, 0.85f, 0.14f);
            Text(pos + Vector3.up * 0.6f * Cell, $"-{result.HealthLost}", BloodBright, 1.25f);
            BloodBurst(pos, 10 + result.HealthLost, 1.2f);
            FlashVignette(new Color(0.6f, 0f, 0f, 1f), 0.5f);
            Shake(0.12f + 0.02f * Mathf.Min(result.HealthLost, 15), 0.25f);
            HitStop(0.05f);
        }
        if (result.Absorbed > 0)
        {
            Text(pos + Vector3.up * 0.3f * Cell, $"방어 {result.Absorbed}", Ward, 0.8f);
            Sparks(pos, 8, Ward);
        }
    }

    private void OnPlayerHealed(int amount)
    {
        if (_player == null || amount <= 0) return;
        Text(_player.transform.position + Vector3.up * 0.6f * Cell, $"+{amount}", Rot, 1f);
        Rise(_player.transform.position, 10, Rot);
    }

    private void OnShieldChanged(int amount)
    {
        int gained = amount - _lastShield;
        _lastShield = amount;
        if (gained <= 0 || _player == null || _battle == null || !_battle.IsPlayerTurn) return;
        Vector3 pos = _player.transform.position;
        Text(pos + Vector3.up * 0.45f * Cell, $"+{gained} 방어", Ward, 0.8f);
        Ring(pos, Ward, 0.4f, 1.3f, 0.3f);
    }

    // ───────────────────────── 카드 엔진 이벤트 ─────────────────────────

    private void OnCardResolved(CardPlay play, List<Vector2Int> cells, Vector2Int start)
    {
        RoomGrid grid = Grid;
        if (grid == null || play == null) return;
        CardDef def = play.Def;

        // 범위 칸 섬광 (공격 = 핏빛, 기술 = 잿빛)
        Color flash = def.Kind == CardKind.Attack ? new Color(0.75f, 0.08f, 0.06f, 0.55f) : new Color(0.75f, 0.7f, 0.55f, 0.35f);
        foreach (Vector2Int c in cells) CellFlash(grid.GridToWorld(c), flash, 0.28f);

        // 이동 잔상
        if (play.Path != null && play.Path.Count > 0 && _player != null)
        {
            Vector3 from = grid.GridToWorld(start);
            var points = new List<Vector3> { from };
            foreach (Vector2Int c in play.Path) points.Add(grid.GridToWorld(c));
            StartCoroutine(Afterimages(points));
        }

        if (def.Kind == CardKind.Power && _player != null)
        {
            Text(_player.transform.position + Vector3.up * 0.8f * Cell, def.Name, Gold, 0.9f);
            Ring(_player.transform.position, Gold, 0.3f, 1.8f, 0.45f);
            Rise(_player.transform.position, 14, Gold);
        }
    }

    private void OnCollided(Vector2Int cell)
    {
        RoomGrid grid = Grid;
        if (grid == null) return;
        Vector3 p = grid.GridToWorld(cell);
        Text(p + Vector3.up * 0.9f * Cell, "충돌!", Ember, 1.15f);
        for (int i = 0; i < 14; i++)
            Spawn(FxSprites.Shard, p, Random.insideUnitCircle.normalized * Random.Range(2.5f, 5f) * Cell, Rust,
                Random.Range(0.35f, 0.6f), 0.18f * Cell, gravity: 9f * Cell, spin: Random.Range(-720f, 720f), order: 255);
        for (int i = 0; i < 10; i++)
            Spawn(FxSprites.Soft, p, Random.insideUnitCircle * 1.2f * Cell, new Color(0.35f, 0.3f, 0.27f, 0.7f),
                Random.Range(0.5f, 0.8f), 0.45f * Cell, grow: 1.4f, drag: 3f, order: 240);
        Shake(0.22f, 0.25f);
        HitStop(0.07f);
    }

    private void OnTrapTriggered(CardTrap trap)
    {
        RoomGrid grid = Grid;
        if (grid == null) return;
        Vector3 p = grid.GridToWorld(trap.Cell);
        if (trap.Kind == TrapKind.Bleed)
        {
            for (int i = 0; i < 16; i++)
                Spawn(FxSprites.Soft, p, new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(1.5f, 3.5f)) * Cell, Ember,
                    Random.Range(0.4f, 0.7f), 0.2f * Cell, gravity: 8f * Cell, order: 255);
            Text(p + Vector3.up * 0.7f * Cell, "끓는 기름", Ember, 0.85f);
        }
        else
        {
            for (int i = 0; i < 5; i++)
            {
                Vector3 offset = new Vector3((i - 2) * 0.16f * Cell, -0.15f * Cell, 0f);
                Spawn(FxSprites.Spike, p + offset, Vector2.up * 2.2f * Cell, Steel, 0.35f, 0.35f * Cell, gravity: 10f * Cell, drag: 4f, order: 256);
            }
            Text(p + Vector3.up * 0.7f * Cell, trap.Root > 0 ? "덫에 걸림" : "함정", Steel, 0.85f);
        }
        Shake(0.12f, 0.18f);
    }

    private void OnExploded(Vector2Int cell)
    {
        RoomGrid grid = Grid;
        if (grid == null) return;
        Vector3 p = grid.GridToWorld(cell);
        Ring(p, Ember, 0.4f, 3.4f, 0.4f);
        Ring(p, BloodBright, 0.2f, 2.6f, 0.5f);
        for (int i = 0; i < 30; i++)
            Spawn(FxSprites.Soft, p, Random.insideUnitCircle * Random.Range(2f, 6f) * Cell,
                Color.Lerp(Ember, new Color(1f, 0.85f, 0.4f), Random.value), Random.Range(0.35f, 0.7f), 0.35f * Cell,
                grow: 0.8f, drag: 3.5f, order: 258);
        for (int i = 0; i < 14; i++)
            Spawn(FxSprites.Soft, p, Random.insideUnitCircle * 1.5f * Cell, new Color(0.15f, 0.12f, 0.1f, 0.8f),
                Random.Range(0.8f, 1.3f), 0.6f * Cell, grow: 1.5f, drag: 2f, order: 245);
        Text(p + Vector3.up * 1.1f * Cell, "폭발", Ember, 1.4f);
        Shake(0.45f, 0.4f);
        HitStop(0.1f);
    }

    private void OnStatusApplied(ICardEnemy enemy, CardStatus status)
    {
        if (!(enemy is UnityCardEnemy unity) || unity.Transform == null) return;
        Vector3 p = unity.Transform.position;
        string label;
        Color color;
        switch (status)
        {
            case CardStatus.Vulnerable: label = "취약"; color = new Color(0.75f, 0.45f, 0.9f); break;
            case CardStatus.Weak: label = "약화"; color = Rot; break;
            case CardStatus.Root: label = "속박"; color = Rust; break;
            case CardStatus.Bleed: label = "출혈"; color = BloodBright; break;
            default: label = "피 표식"; color = Blood; break;
        }
        Text(p + new Vector3(Random.Range(-0.2f, 0.2f), 1.0f, 0f) * Cell, label, color, 0.75f);
        if (status == CardStatus.Bleed || status == CardStatus.Mark) BloodBurst(p, 6, 0.6f);
        else Rise(p, 6, color);
    }

    // ───────────────────────── 기본 효과 ─────────────────────────

    private float Cell
    {
        get
        {
            RoomGrid grid = Grid;
            return grid != null ? grid.WorldCellSize : 1f;
        }
    }

    private RoomGrid Grid => ActiveBattle != null && ActiveBattle.CurrentRoom != null ? ActiveBattle.CurrentRoom.Grid :
        _player != null ? _player.CurrentRoom : null;

    public void BloodBurst(Vector3 pos, int count, float force)
    {
        float c = Cell;
        for (int i = 0; i < count; i++)
        {
            // 픽셀 핏방울 (각진 사각형)
            Vector2 v = new Vector2(Random.Range(-1f, 1f), Random.Range(0.3f, 1.5f)) * Random.Range(2f, 4.5f) * force * c;
            Color col = Color.Lerp(Blood, BloodBright, Random.value);
            Spawn(FxSprites.Square, pos, v, col, Random.Range(0.4f, 0.8f), Random.Range(0.08f, 0.16f) * c,
                gravity: 10f * c, drag: 0.8f, order: 250);
        }
        // 바닥에 남는 핏자국 (천천히 사라짐)
        int splats = Mathf.Clamp(count / 6, 1, 4);
        for (int i = 0; i < splats; i++)
        {
            Vector3 at = pos + (Vector3)(Random.insideUnitCircle * 0.35f * c) + Vector3.down * 0.25f * c;
            Particle splat = Spawn(FxSprites.Soft, at, Vector2.zero, new Color(0.32f, 0.02f, 0.03f, 0.75f),
                Random.Range(3.5f, 5f), Random.Range(0.35f, 0.6f) * c, order: 6);
            splat.T.localScale = new Vector3(splat.Scale.x * 1.4f, splat.Scale.y * 0.7f, 1f);
            splat.Scale = splat.T.localScale;
        }
    }

    private void Sparks(Vector3 pos, int count, Color color)
    {
        float c = Cell;
        for (int i = 0; i < count; i++)
            Spawn(FxSprites.Shard, pos, Random.insideUnitCircle.normalized * Random.Range(2f, 4f) * c, color,
                Random.Range(0.2f, 0.35f), 0.12f * c, spin: Random.Range(-900f, 900f), drag: 3f, order: 257);
    }

    private void Rise(Vector3 pos, int count, Color color)
    {
        float c = Cell;
        for (int i = 0; i < count; i++)
            Spawn(FxSprites.Soft, pos + (Vector3)(Random.insideUnitCircle * 0.35f * c),
                new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(0.8f, 1.6f)) * c, new Color(color.r, color.g, color.b, 0.8f),
                Random.Range(0.5f, 0.9f), 0.14f * c, gravity: -0.5f * c, order: 252, fadeIn: true);
    }

    private void Ring(Vector3 pos, Color color, float fromScale, float toScale, float life)
    {
        float c = Cell;
        Particle p = Spawn(FxSprites.Ring, pos, Vector2.zero, color, life, fromScale * c, order: 254);
        p.Grow = (toScale - fromScale) / Mathf.Max(0.01f, fromScale) / life;
    }

    private void CellFlash(Vector3 pos, Color color, float life)
    {
        Particle p = Spawn(FxSprites.Square, pos, Vector2.zero, color, life, 0.94f * Cell, order: 60);
        p.Grow = -0.3f;
    }

    private void SlashAt(Vector3 pos, Vector2 dir, bool heavy)
    {
        float c = Cell;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f + Random.Range(-25f, 25f);
        Particle p = Spawn(FxSprites.Slash, pos, Vector2.zero, heavy ? new Color(1f, 0.85f, 0.75f, 1f) : Bone,
            heavy ? 0.3f : 0.24f, (heavy ? 2.0f : 1.6f) * c, order: 262);
        p.T.rotation = Quaternion.Euler(0f, 0f, angle);
        p.Grow = 1.5f;
        if (heavy)
        {
            Particle under = Spawn(FxSprites.Slash, pos, Vector2.zero, BloodBright, 0.26f, 1.8f * c, order: 261);
            under.T.rotation = Quaternion.Euler(0f, 0f, angle + 8f);
            under.Grow = 1.2f;
        }
    }

    private Particle Spawn(Sprite sprite, Vector3 pos, Vector2 velocity, Color color, float life, float size,
        float gravity = 0f, float spin = 0f, float grow = 0f, float drag = 0f, int order = 250, bool fadeIn = false)
    {
        Particle p = _particlePool.Count > 0 ? _particlePool.Pop() : CreateParticle();
        p.T.gameObject.SetActive(true);
        p.R.sprite = sprite;
        p.R.sortingOrder = order;
        p.T.position = new Vector3(pos.x, pos.y, pos.z - 0.1f);
        p.T.rotation = Quaternion.identity;
        p.Scale = Vector3.one * size;
        p.T.localScale = p.Scale;
        p.Velocity = velocity;
        p.Color = color;
        p.R.color = color;
        p.Life = 0f;
        p.Max = Mathf.Max(0.01f, life);
        p.Gravity = gravity;
        p.Spin = spin;
        p.Grow = grow;
        p.Drag = drag;
        p.FadeIn = fadeIn;
        _particles.Add(p);
        return p;
    }

    private Particle CreateParticle()
    {
        var go = new GameObject("FxParticle");
        go.transform.SetParent(_root, false);
        var sr = go.AddComponent<SpriteRenderer>();
        return new Particle { T = go.transform, R = sr };
    }

    public void Text(Vector3 pos, string text, Color color, float scale = 1f)
    {
        FloatText f = _textPool.Count > 0 ? _textPool.Pop() : CreateText();
        if (f == null) return;
        f.T.gameObject.SetActive(true);
        f.T.text = text;
        f.T.color = color;
        f.Color = color;
        f.Start = new Vector3(pos.x, pos.y, pos.z - 0.2f);
        f.Drift = new Vector3(Random.Range(-0.3f, 0.3f), 1.1f, 0f) * Cell;
        f.T.transform.position = f.Start;
        f.Life = 0f;
        f.Max = 1.25f;
        f.Pop = scale;
        f.T.fontSize = 6f * Cell * scale;
        _texts.Add(f);
    }

    private FloatText CreateText()
    {
        if (_font == null) _font = FindKoreanFont();
        var go = new GameObject("FxText");
        go.transform.SetParent(_root, false);
        var tmp = go.AddComponent<TextMeshPro>();
        if (_font != null) tmp.font = _font;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(20f, 5f);
        tmp.sortingOrder = 300;
        tmp.outlineWidth = 0.28f;
        tmp.outlineColor = new Color32(10, 4, 4, 255);
        return new FloatText { T = tmp };
    }

    private static TMP_FontAsset FindKoreanFont()
    {
        foreach (TMP_Text t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t != null && t.font != null && t.font.HasCharacter('체', false, true)) return t.font;
        foreach (TMP_FontAsset f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            if (f != null && f.HasCharacter('체', false, true)) return f;
        return TMP_Settings.defaultFontAsset;
    }

    // ───────────────────────── 번쩍임 / 움찔 / 잔상 ─────────────────────────

    private void FlashSprites(Transform target, Color color, float duration)
    {
        foreach (SpriteRenderer sr in target.GetComponentsInChildren<SpriteRenderer>())
        {
            if (sr == null || !sr.enabled || sr.sortingOrder >= 200) continue;
            if (sr.gameObject.name.Contains("AttackRange")) continue;
            StartCoroutine(FlashRoutine(sr, color, duration));
        }
    }

    private IEnumerator FlashRoutine(SpriteRenderer sr, Color color, float duration)
    {
        if (!_flashOriginal.ContainsKey(sr)) _flashOriginal[sr] = sr.color;
        Color original = _flashOriginal[sr];
        float t = 0f;
        while (t < duration && sr != null)
        {
            t += FxDelta;
            float k = 1f - t / duration;
            sr.color = Color.Lerp(original, new Color(color.r, color.g, color.b, original.a), k);
            yield return null;
        }
        if (sr != null) sr.color = original;
        _flashOriginal.Remove(sr);
    }

    private void Punch(Transform target, float squash, float duration)
    {
        if (target == null) return;
        StartCoroutine(PunchRoutine(target, squash, duration));
    }

    private IEnumerator PunchRoutine(Transform target, float squash, float duration)
    {
        if (!_punchOriginal.ContainsKey(target)) _punchOriginal[target] = target.localScale;
        Vector3 original = _punchOriginal[target];
        float t = 0f;
        while (t < duration && target != null)
        {
            t += FxDelta;
            float k = Mathf.Sin(Mathf.Clamp01(t / duration) * Mathf.PI);
            float sx = Mathf.Lerp(1f, 2f - squash, k), sy = Mathf.Lerp(1f, squash, k);
            target.localScale = new Vector3(original.x * sx, original.y * sy, original.z);
            yield return null;
        }
        if (target != null) target.localScale = original;
        _punchOriginal.Remove(target);
    }

    private void DeathGhost(GameObject enemy)
    {
        foreach (SpriteRenderer sr in enemy.GetComponentsInChildren<SpriteRenderer>())
        {
            if (sr == null || !sr.enabled || sr.sprite == null || sr.sortingOrder >= 200) continue;
            if (sr.gameObject.name.Contains("AttackRange")) continue;
            var go = new GameObject("DeathGhost");
            go.transform.SetParent(_root, false);
            go.transform.SetPositionAndRotation(sr.transform.position, sr.transform.rotation);
            go.transform.localScale = sr.transform.lossyScale;
            var ghost = go.AddComponent<SpriteRenderer>();
            ghost.sprite = sr.sprite;
            ghost.flipX = sr.flipX;
            ghost.flipY = sr.flipY;
            ghost.sortingLayerID = sr.sortingLayerID;
            ghost.sortingOrder = sr.sortingOrder;
            StartCoroutine(DeathRoutine(ghost, _flashOriginal.TryGetValue(sr, out Color c) ? c : sr.color));
        }
    }

    private IEnumerator DeathRoutine(SpriteRenderer ghost, Color baseColor)
    {
        Transform t = ghost.transform;
        Vector3 start = t.position;
        Vector3 scale = t.localScale;
        const float duration = 0.7f;
        float time = 0f;
        while (time < duration && ghost != null)
        {
            time += FxDelta;
            float k = time / duration;
            Color col = k < 0.15f ? Color.Lerp(Color.white, BloodBright, k / 0.15f) : Color.Lerp(BloodBright, new Color(0.1f, 0f, 0f), (k - 0.15f) / 0.85f);
            col.a = baseColor.a * (1f - k * k);
            ghost.color = col;
            t.position = start + new Vector3(Mathf.Sin(time * 60f) * 0.03f * Cell * (1f - k), -0.25f * Cell * k, 0f);
            t.localScale = new Vector3(scale.x * (1f + 0.15f * k), scale.y * (1f - 0.45f * k), scale.z);
            yield return null;
        }
        if (ghost != null) Destroy(ghost.gameObject);
    }

    private IEnumerator Afterimages(List<Vector3> points)
    {
        SpriteRenderer body = _player != null ? _player.GetComponentInChildren<SpriteRenderer>() : null;
        if (body == null || body.sprite == null) yield break;
        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector3 p = points[i];
            Particle a = Spawn(body.sprite, new Vector3(p.x, p.y, body.transform.position.z), Vector2.zero,
                new Color(0.55f, 0.1f, 0.12f, 0.55f), 0.35f, 1f, order: Mathf.Max(0, body.sortingOrder - 1));
            a.T.localScale = body.transform.lossyScale;
            a.Scale = a.T.localScale;
            a.R.flipX = body.flipX;
            for (int s = 0; s < 3; s++)
                Spawn(FxSprites.Soft, p, Random.insideUnitCircle * 0.4f * Cell, new Color(0.3f, 0.27f, 0.25f, 0.6f),
                    0.5f, 0.25f * Cell, grow: 1.2f, drag: 2f, order: 230);
            yield return new WaitForSecondsRealtime(0.03f / _fxSpeed);
        }
    }

    // ───────────────────────── 흔들림 / 타격 정지 ─────────────────────────

    /// <summary>화면 흔들림 (amplitude = 칸 크기 비율)</summary>
    public void Shake(float amplitude, float duration)
    {
        if (!GameSettings.ScreenShake) return;
        if (ActiveBattle != null && ActiveBattle.IsCutscene) return;
        Camera cam = _player != null && _player.Camera != null ? _player.Camera : Camera.main;
        if (cam == null) return;
        if (!_shaking)
        {
            _cam = cam;
            _camBase = cam.transform.position;
            _shaking = true;
            _shakeTime = 0f;
            _shakeDuration = duration;
            _shakeAmplitude = amplitude * Cell;
        }
        else
        {
            _shakeAmplitude = Mathf.Max(_shakeAmplitude * (1f - _shakeTime / Mathf.Max(0.01f, _shakeDuration)), amplitude * Cell);
            _shakeDuration = Mathf.Max(duration, _shakeDuration - _shakeTime);
            _shakeTime = 0f;
        }
    }

    /// <summary>타격 정지: 잠깐 시간을 거의 멈춰 무게감을 준다</summary>
    public void HitStop(float seconds)
    {
        if (!GameSettings.HitStop) return;
        if (GameSettingsUI.IsOpen) return;
        if (Time.timeScale <= 0f && _hitstopUntil <= 0f) return; // 일시정지 중
        if (_hitstopUntil <= 0f) _savedTimeScale = Time.timeScale;
        _hitstopUntil = Mathf.Max(_hitstopUntil, Time.unscaledTime + seconds);
        Time.timeScale = 0.05f;
    }

    private float FxDelta => Time.unscaledDeltaTime * _fxSpeed;

    private DungeonRoom _toneRoom;
    private readonly HashSet<GameObject> _toned = new HashSet<GameObject>();

    /// <summary>방에 들어가면 장애물(벽 기둥)을 어두운 돌색으로 칠한다 (임시 아트를 분위기에 맞춤)</summary>
    private void ToneRoom()
    {
        DungeonRoom room = _battle != null ? _battle.CurrentRoom : null;
        if (room == null || room == _toneRoom) return;
        _toneRoom = room;
        foreach (SpawnedEntity e in room.Spawned)
        {
            if (e == null || e.Object == null || e.Entry == null || e.Entry.kind != RoomSpawnKind.Obstacle) continue;
            if (!_toned.Add(e.Object)) continue;
            foreach (SpriteRenderer sr in e.Object.GetComponentsInChildren<SpriteRenderer>())
                sr.color = new Color(sr.color.r * 0.36f, sr.color.g * 0.33f, sr.color.b * 0.32f, sr.color.a);
        }
    }

    private void Update()
    {
        ToneRoom();
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.f8Key.wasPressedThisFrame) ToggleSlowMotion();
#else
        if (Input.GetKeyDown(KeyCode.F8)) ToggleSlowMotion();
#endif
    }

    private void ToggleSlowMotion()
    {
        _fxSpeed = _fxSpeed < 1f ? 1f : 0.15f;
        Debug.Log(_fxSpeed < 1f ? "[FX] 연출 슬로모션 켬 (F8)" : "[FX] 연출 슬로모션 끔 (F8)");
    }

    private void LateUpdate()
    {
        float dt = FxDelta;

        if (_hitstopUntil > 0f && Time.unscaledTime >= _hitstopUntil)
        {
            _hitstopUntil = 0f;
            if (!GameSettingsUI.IsOpen) Time.timeScale = _savedTimeScale; // 설정 화면이 열려 있으면 멈춘 채로 둔다
        }

        if (_shaking)
        {
            _shakeTime += dt;
            bool stop = _cam == null || _shakeTime >= _shakeDuration || (ActiveBattle != null && ActiveBattle.IsCutscene);
            if (stop)
            {
                if (_cam != null && !(ActiveBattle != null && ActiveBattle.IsCutscene)) _cam.transform.position = _camBase;
                _shaking = false;
            }
            else
            {
                float k = 1f - _shakeTime / _shakeDuration;
                Vector2 o = Random.insideUnitCircle * _shakeAmplitude * k * k;
                _cam.transform.position = _camBase + new Vector3(o.x, o.y, 0f);
            }
        }

        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            Particle p = _particles[i];
            p.Life += dt;
            float k = p.Life / p.Max;
            if (k >= 1f || p.T == null)
            {
                _particles.RemoveAt(i);
                if (p.T != null)
                {
                    p.T.gameObject.SetActive(false);
                    _particlePool.Push(p);
                }
                continue;
            }
            p.Velocity += Vector3.down * p.Gravity * dt;
            if (p.Drag > 0f) p.Velocity *= Mathf.Max(0f, 1f - p.Drag * dt);
            p.T.position += p.Velocity * dt;
            if (p.Spin != 0f) p.T.Rotate(0f, 0f, p.Spin * dt);
            if (p.Grow != 0f) p.T.localScale = p.Scale * Mathf.Max(0.05f, 1f + p.Grow * p.Life);
            float alpha = p.FadeIn ? Mathf.Sin(k * Mathf.PI) : 1f - k * k;
            p.R.color = new Color(p.Color.r, p.Color.g, p.Color.b, p.Color.a * alpha);
        }

        for (int i = _texts.Count - 1; i >= 0; i--)
        {
            FloatText f = _texts[i];
            f.Life += dt;
            float k = f.Life / f.Max;
            if (k >= 1f || f.T == null)
            {
                _texts.RemoveAt(i);
                if (f.T != null)
                {
                    f.T.gameObject.SetActive(false);
                    _textPool.Push(f);
                }
                continue;
            }
            float ease = 1f - (1f - k) * (1f - k);
            f.T.transform.position = f.Start + f.Drift * ease;
            float pop = k < 0.12f ? Mathf.Lerp(1.6f, 1f, k / 0.12f) : 1f;
            f.T.transform.localScale = Vector3.one * pop;
            float alpha = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
            f.T.color = new Color(f.Color.r, f.Color.g, f.Color.b, alpha);
        }

        UpdateVignette(dt);
    }

    // ───────────────────────── 화면 UI: 비네트 / 배너 ─────────────────────────

    private void BuildScreenUI()
    {
        if (_font == null) _font = FindKoreanFont();

        // 비네트는 화면이 아니라 '방' 위에 씌운다 (화면 가장자리는 HUD 에 가려지므로)
        _vignette = new GameObject("FX Room Vignette").AddComponent<SpriteRenderer>();
        _vignette.transform.SetParent(transform, false);
        _vignette.sprite = FxSprites.Vignette;
        _vignette.sortingOrder = 150; // 바닥·유닛 위, 이펙트 아래
        _vignette.color = new Color(0f, 0f, 0f, 0.55f);

        var bannerCanvas = new GameObject("FX Banner Canvas").AddComponent<Canvas>();
        bannerCanvas.transform.SetParent(transform, false);
        bannerCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        bannerCanvas.sortingOrder = 60;
        var scaler = bannerCanvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        _bannerBandImage = new GameObject("Banner Band").AddComponent<Image>();
        _bannerBandImage.transform.SetParent(bannerCanvas.transform, false);
        _bannerBandImage.raycastTarget = false;
        _bannerBandImage.color = new Color(0.04f, 0.015f, 0.015f, 0.82f);
        _bannerBand = _bannerBandImage.rectTransform;
        _bannerBand.anchorMin = new Vector2(0f, 0.5f);
        _bannerBand.anchorMax = new Vector2(1f, 0.5f);
        _bannerBand.sizeDelta = new Vector2(0f, 190f);
        _bannerBand.anchoredPosition = new Vector2(0f, 120f);

        foreach (float y in new[] { 95f, -95f })
        {
            Image line = new GameObject("Band Line").AddComponent<Image>();
            line.transform.SetParent(_bannerBand, false);
            line.raycastTarget = false;
            line.color = new Color(0.55f, 0.06f, 0.06f, 0.9f);
            RectTransform r = line.rectTransform;
            r.anchorMin = new Vector2(0f, 0.5f);
            r.anchorMax = new Vector2(1f, 0.5f);
            r.sizeDelta = new Vector2(0f, 3f);
            r.anchoredPosition = new Vector2(0f, y);
        }

        _bannerText = CreateUIText(_bannerBand, 110f, new Vector2(0f, 18f));
        _bannerSub = CreateUIText(_bannerBand, 38f, new Vector2(0f, -58f));
        _bannerBand.gameObject.SetActive(false);
    }

    private TextMeshProUGUI CreateUIText(RectTransform parent, float size, Vector2 pos)
    {
        var text = new GameObject("Banner Text").AddComponent<TextMeshProUGUI>();
        text.transform.SetParent(parent, false);
        if (_font != null) text.font = _font;
        text.fontSize = size;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.rectTransform.sizeDelta = new Vector2(1600f, size * 1.4f);
        text.rectTransform.anchoredPosition = pos;
        return text;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    public void Banner(string title, string sub, Color color, float hold)
    {
        if (_bannerBand == null) return;
        _banners.Enqueue((title, sub, color, hold));
        while (_banners.Count > 3) _banners.Dequeue();
        if (_bannerRoutine == null) _bannerRoutine = StartCoroutine(BannerRoutine());
    }

    private IEnumerator BannerRoutine()
    {
        while (_banners.Count > 0)
        {
            var (title, sub, color, hold) = _banners.Dequeue();
            _bannerBand.gameObject.SetActive(true);
            _bannerText.text = title;
            _bannerSub.text = sub ?? string.Empty;
            _bannerSub.color = new Color(0.75f, 0.7f, 0.62f, 0f);

            const float open = 0.16f;
            float t = 0f;
            while (t < open)
            {
                // 씬 로딩에 걸린 시간이 배너의 첫 프레임을 건너뛰지 않게 한다.
                t += Mathf.Min(FxDelta, 1f / 30f);
                float k = Mathf.Clamp01(t / open);
                _bannerBand.localScale = new Vector3(1f, Mathf.SmoothStep(0f, 1f, k), 1f);
                _bannerText.characterSpacing = Mathf.Lerp(60f, 8f, k);
                _bannerText.color = new Color(color.r, color.g, color.b, k);
                _bannerSub.color = new Color(0.75f, 0.7f, 0.62f, k);
                yield return null;
            }

            float waited = 0f;
            while (waited < hold && (_banners.Count == 0 || waited < hold * 0.5f))
            {
                waited += FxDelta;
                _bannerText.characterSpacing = Mathf.Lerp(8f, 4f, waited / Mathf.Max(0.01f, hold));
                yield return null;
            }

            const float close = 0.22f;
            t = 0f;
            while (t < close)
            {
                t += FxDelta;
                float k = 1f - Mathf.Clamp01(t / close);
                _bannerBand.localScale = new Vector3(1f, Mathf.Lerp(0.6f, 1f, k), 1f);
                _bannerText.color = new Color(color.r, color.g, color.b, k);
                _bannerSub.color = new Color(0.75f, 0.7f, 0.62f, k);
                _bannerBandImage.color = new Color(0.04f, 0.015f, 0.015f, 0.82f * k);
                yield return null;
            }
            _bannerBandImage.color = new Color(0.04f, 0.015f, 0.015f, 0.82f);
            _bannerBand.gameObject.SetActive(false);
        }
        _bannerRoutine = null;
    }

    private void FlashVignette(Color color, float strength)
    {
        _vignetteFlashColor = color;
        _vignetteFlash = Mathf.Max(_vignetteFlash, strength);
    }

    private void UpdateVignette(float dt)
    {
        if (_vignette == null) return;
        RoomGrid grid = Grid;
        _vignette.enabled = grid != null;
        if (grid == null) return;
        Vector3 center = grid.WorldCenter;
        Vector2 size = grid.FloorWorldSize;
        _vignette.transform.position = new Vector3(center.x, center.y, center.z - 0.05f);
        _vignette.transform.localScale = new Vector3(size.x * 1.3f, size.y * 1.45f, 1f);
        bool combat = ActiveBattle != null && ActiveBattle.IsInCombat;
        var health = _training ? _training.PlayerHealth : _playerHealth;
        float baseAlpha = combat ? 0.62f : 0.45f;
        Color col = new Color(0f, 0f, 0f, baseAlpha);

        if (health != null && combat && !health.IsDead && health.MaxHealth > 0 &&
            health.CurrentHealth <= health.MaxHealth * 0.3f)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.5f);
            col = Color.Lerp(col, new Color(0.45f, 0f, 0f, 0.8f), 0.35f + 0.35f * pulse);
        }

        if (_vignetteFlash > 0f)
        {
            col = Color.Lerp(col, new Color(_vignetteFlashColor.r, _vignetteFlashColor.g, _vignetteFlashColor.b, 0.9f), Mathf.Clamp01(_vignetteFlash));
            _vignetteFlash = Mathf.Max(0f, _vignetteFlash - dt * 2.2f);
        }
        _vignette.color = col;
    }
}
