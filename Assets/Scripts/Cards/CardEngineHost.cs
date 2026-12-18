using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 기획서 카드(CardData.Design Id)를 실제 전투에 연결하는 컴포넌트.
/// CardEffectRunner 가 자동으로 붙이므로 씬에 따로 둘 필요는 없다.
///  - CardEngine(규칙) ↔ BattleTurnManager / DeckManager / GridPlayer / EnemyController(실제 오브젝트)
///  - 카드를 끄는 동안 사거리·범위를 바닥에 표시하고, 함정·장애물 표시를 관리한다.
/// </summary>
public class CardEngineHost : MonoBehaviour, ICardWorld
{
    private BattleTurnManager _battle;
    private HandUI _hand;
    private DeckManager _deck;
    private GridPlayer _player;

    private CardEngine _engine;
    private readonly Dictionary<EnemyController, UnityCardEnemy> _wrappers = new Dictionary<EnemyController, UnityCardEnemy>();
    private readonly List<ICardEnemy> _enemyBuffer = new List<ICardEnemy>();

    private readonly List<SpriteRenderer> _previewPool = new List<SpriteRenderer>();
    private readonly List<SpriteRenderer> _framePool = new List<SpriteRenderer>();
    private static Sprite _frame;

    // 카드 사용 위치 표시 색
    private static readonly Color RangeColor = new Color(1f, 0.82f, 0.45f, 0.16f);      // 닿는 거리 (엷은 금빛)
    private static readonly Color AttackColor = new Color(1f, 0.16f, 0.1f, 0.55f);      // 공격이 들어가는 칸 (핏빛)
    private static readonly Color SkillColor = new Color(0.25f, 0.75f, 1f, 0.5f);       // 이동·기술이 적용되는 칸 (푸른빛)
    private static readonly Color InvalidColor = new Color(0.45f, 0.45f, 0.45f, 0.45f); // 쓸 수 없는 곳 (회색)
    private readonly List<GameObject> _trapMarkers = new List<GameObject>();
    private Transform _markerRoot;
    private static Sprite _square;

    public CardEngine Engine => _engine;
    public bool IsBound => _battle != null;

    // ───────────────────────── 연결 ─────────────────────────

    public void Bind(BattleTurnManager battle, HandUI hand, DeckManager deck, GridPlayer player)
    {
        if (IsBound) return;
        _battle = battle;
        _hand = hand;
        _deck = deck;
        _player = player != null ? player : battle != null ? battle.Player : null;
        if (_battle == null || _player == null)
        {
            Debug.LogWarning("CardEngineHost: BattleTurnManager / GridPlayer 를 찾지 못해 기획서 카드를 쓸 수 없습니다.", this);
            _battle = null;
            return;
        }

        _engine = new CardEngine(this);
        _battle.CombatStarted += OnCombatStarted;
        _battle.PlayerTurnStarted += OnPlayerTurnStarted;
        _battle.PlayerTurnEnded += OnPlayerTurnEnded;
        _battle.PhaseChanged += OnPhaseChanged;
        _battle.EnemyActorTurnStarting += OnEnemyTurnStarting;
        _battle.EnemyActorTurnEnded += OnEnemyTurnEnded;
        _battle.MoveBlocked = () => _battle.IsInCombat && !_engine.CanPlayerMove;
        _player.ManualMoveStarted += OnManualMove;
        EnemyController.AnyEnteredCell += OnEnemyEntered;

        if (_player.GetComponent<IRestRoomUpgrade>() == null)
            _player.gameObject.AddComponent<CardUpgradeStation>();

        // 전투 연출 (다크 판타지 이펙트, 배너, 비네트)
        if (!_battle.Training && GetComponent<GameFx>() == null) gameObject.AddComponent<GameFx>().Init(_battle, this);
    }

    private void OnDestroy()
    {
        EnemyController.AnyEnteredCell -= OnEnemyEntered;
        if (_battle == null) return;
        _battle.CombatStarted -= OnCombatStarted;
        _battle.PlayerTurnStarted -= OnPlayerTurnStarted;
        _battle.PlayerTurnEnded -= OnPlayerTurnEnded;
        _battle.PhaseChanged -= OnPhaseChanged;
        _battle.EnemyActorTurnStarting -= OnEnemyTurnStarting;
        _battle.EnemyActorTurnEnded -= OnEnemyTurnEnded;
        if (_player != null) _player.ManualMoveStarted -= OnManualMove;
    }

    // ───────────────────────── 카드 사용 ─────────────────────────

    public bool CanPlay(CardData card, Vector2Int cell)
    {
        if (!IsBound || card == null || card.Def == null || _battle.CurrentRoom == null) return false;
        if (!_battle.IsPlayerTurn || _player.IsMoving) return false;
        return _engine.TryPlan(card.Def, card.Upgraded, cell, out _);
    }

    public void Play(CardData card, Vector2Int cell)
    {
        if (!IsBound || card == null || card.Def == null) return;
        if (!_engine.TryPlan(card.Def, card.Upgraded, cell, out CardPlay play))
        {
            Debug.LogWarning($"[Card] {card.CardName}: 대상이 사라져 효과 없이 사용됨", this);
            return;
        }
        Debug.Log($"[Card] {card.CardName} 사용 (칸 {cell})");
        _engine.Play(play);
    }

    // ───────────────────────── 전투 흐름 ─────────────────────────

    private void OnCombatStarted(DungeonRoom room)
    {
        _wrappers.Clear();
        _enemyFrame = -1;
        _engine.ResetCombat();
    }

    private void OnPlayerTurnStarted() => _engine.OnTurnStart();
    private void OnPlayerTurnEnded() => _engine.OnTurnEnd();

    private void OnPhaseChanged(BattlePhase phase)
    {
        if (phase != BattlePhase.Exploration) return;
        _wrappers.Clear();
        _enemyFrame = -1;
        _engine.ResetCombat();
        HidePreview();
    }

    private void OnEnemyTurnStarting(GameObject enemy)
    {
        UnityCardEnemy wrapper = Wrap(enemy != null ? enemy.GetComponentInChildren<EnemyController>() : null);
        if (wrapper != null) _engine.OnEnemyTurnStart(wrapper);
    }

    private void OnEnemyTurnEnded(GameObject enemy)
    {
        UnityCardEnemy wrapper = Wrap(enemy != null ? enemy.GetComponentInChildren<EnemyController>() : null);
        if (wrapper != null) _engine.OnEnemyTurnEnd(wrapper);
    }

    private void OnManualMove()
    {
        if (_battle.IsPlayerTurn) _engine.OnManualMove(_player.Cell);
    }

    private void OnEnemyEntered(EnemyController enemy)
    {
        if (!IsBound || !_battle.IsInCombat || enemy == null || enemy.Room != _battle.CurrentRoom) return;
        _engine.OnEnemyEntered(Wrap(enemy));
    }

    private UnityCardEnemy Wrap(EnemyController enemy)
    {
        if (enemy == null) return null;
        if (!_wrappers.TryGetValue(enemy, out UnityCardEnemy wrapper))
        {
            wrapper = new UnityCardEnemy(enemy, this);
            _wrappers.Add(enemy, wrapper);
        }
        return wrapper;
    }

    // ───────────────────────── 끄는 동안 범위 표시 ─────────────────────────

    private void Update()
    {
        if (!IsBound) return;
        CardData dragging = _hand != null ? _hand.DraggingCard : null;
        if (dragging == null || dragging.Def == null || !_battle.IsPlayerTurn || _battle.CurrentRoom == null ||
            _player.Camera == null)
        {
            HidePreview();
            return;
        }

        Vector2 screen = PointerPosition();
        if (_hand.IsInsideHand(screen))
        {
            HidePreview();
            return;
        }

        Vector2Int pointerCell = ScreenToCell(screen);

        // 카드를 대는 쪽으로 플레이어가 돈다 (WASD 로 돌 필요 없음). 근접 공격의 '전방'도 이 방향이 된다
        if (dragging.Def.Target != CardTarget.Self && pointerCell != _player.Cell && _battle.CurrentRoom.Grid.InBounds(pointerCell))
            _player.Face(CardEngine.DirTowards(_player.Cell, pointerCell));

        CardPreview preview = _engine.Preview(dragging.Def, dragging.Upgraded, pointerCell);
        int used = 0, frames = 0;
        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 7f);
        Color effect = !preview.Valid ? InvalidColor : dragging.Def.Kind == CardKind.Attack ? AttackColor : SkillColor;
        Color effectFill = new Color(effect.r, effect.g, effect.b, effect.a * pulse);
        Color effectFrame = new Color(Mathf.Min(1f, effect.r + 0.3f), Mathf.Min(1f, effect.g + 0.3f), Mathf.Min(1f, effect.b + 0.3f), 0.95f);

        foreach (Vector2Int c in preview.Range)
            if (!preview.Effect.Contains(c)) ShowPreviewCell(used++, c, RangeColor);
        foreach (Vector2Int c in preview.Effect)
        {
            ShowPreviewCell(used++, c, effectFill);
            ShowFrame(frames++, c, effectFrame, 0.96f);
        }
        // 마우스가 가리키는 칸은 흰 테두리로 한 번 더
        if (_battle.CurrentRoom.Grid.InBounds(pointerCell))
            ShowFrame(frames++, pointerCell, new Color(1f, 1f, 1f, preview.Valid ? 0.9f : 0.5f), 0.78f);

        for (int i = used; i < _previewPool.Count; i++) _previewPool[i].enabled = false;
        for (int i = frames; i < _framePool.Count; i++) _framePool[i].enabled = false;
    }

    private void ShowFrame(int index, Vector2Int cell, Color color, float fill)
    {
        while (_framePool.Count <= index)
        {
            SpriteRenderer sr = CreateMarker("Card Target Frame", 201).GetComponent<SpriteRenderer>();
            sr.sprite = Frame;
            _framePool.Add(sr);
        }
        SpriteRenderer f = _framePool[index];
        PlaceMarker(f.transform, cell, fill, 0f);
        f.color = color;
        f.enabled = true;
    }

    // 칸 테두리 그림 (가운데가 빈 사각형)
    private static Sprite Frame
    {
        get
        {
            if (_frame != null) return _frame;
            const int size = 32, border = 3;
            var tex = new Texture2D(size, size) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool edge = x < border || y < border || x >= size - border || y >= size - border;
                pixels[y * size + x] = edge ? Color.white : Color.clear;
            }
            tex.SetPixels(pixels);
            tex.Apply();
            _frame = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return _frame;
        }
    }

    private static Vector2 PointerPosition()
    {
        if (ShowcasePointer.Active) return ShowcasePointer.Position; // 시연 모드의 가상 커서
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null) return Mouse.current.position.ReadValue();
        if (Touchscreen.current != null) return Touchscreen.current.primaryTouch.position.ReadValue();
        return Vector2.zero;
#else
        return Input.mousePosition;
#endif
    }

    public Vector2Int ScreenToCell(Vector2 screen)
    {
        RoomGrid grid = _battle.CurrentRoom.Grid;
        Ray ray = _player.Camera.ScreenPointToRay(screen);
        var plane = new Plane(Vector3.forward, grid.WorldCenter);
        return plane.Raycast(ray, out float distance) ? grid.WorldToGrid(ray.GetPoint(distance)) : new Vector2Int(-99, -99);
    }

    private void ShowPreviewCell(int index, Vector2Int cell, Color color)
    {
        while (_previewPool.Count <= index)
            _previewPool.Add(CreateMarker("Card Preview", 200).GetComponent<SpriteRenderer>());
        SpriteRenderer sr = _previewPool[index];
        PlaceMarker(sr.transform, cell, 0.92f, 0f);
        sr.color = color;
        sr.enabled = true;
    }

    private void HidePreview()
    {
        foreach (SpriteRenderer sr in _previewPool)
            if (sr != null) sr.enabled = false;
        foreach (SpriteRenderer sr in _framePool)
            if (sr != null) sr.enabled = false;
    }

    // ───────────────────────── 표시 오브젝트 ─────────────────────────

    private static Sprite Square
    {
        get
        {
            if (_square != null) return _square;
            var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point };
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.Apply();
            _square = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            return _square;
        }
    }

    private GameObject CreateMarker(string name, int order)
    {
        if (_markerRoot == null)
        {
            _markerRoot = new GameObject("Card Markers").transform;
            _markerRoot.SetParent(transform, false);
        }
        var go = new GameObject(name);
        go.transform.SetParent(_markerRoot, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Square;
        sr.sortingOrder = order;
        return go;
    }

    private void PlaceMarker(Transform t, Vector2Int cell, float fill, float rotation)
    {
        RoomGrid grid = _battle.CurrentRoom != null ? _battle.CurrentRoom.Grid : _player.CurrentRoom;
        if (grid == null) return;
        Vector3 world = grid.GridToWorld(cell);
        t.position = new Vector3(world.x, world.y, grid.transform.position.z);
        t.localScale = Vector3.one * grid.WorldCellSize * fill;
        t.rotation = Quaternion.Euler(0f, 0f, rotation);
    }

    // ───────────────────────── ICardWorld ─────────────────────────

    private RoomGrid Grid => _battle.CurrentRoom != null ? _battle.CurrentRoom.Grid : null;

    public Vector2Int PlayerCell => _player.Cell;
    public Vector2Int Facing => _player.Facing;
    public void SetFacing(Vector2Int dir) { if (dir != Vector2Int.zero) _player.Face(dir); }
    public bool InBounds(Vector2Int cell) => Grid != null && Grid.InBounds(cell);

    public bool IsObstacle(Vector2Int cell)
    {
        RoomGrid grid = Grid;
        if (grid == null || !grid.InBounds(cell)) return false;
        if (_battle.CardState.Occupies(cell)) return true;
        if (grid.IsWalkable(cell)) return false;
        if (cell == _player.Cell) return false;
        foreach (ICardEnemy e in Enemies)
            if (e.Alive && e.Occupies(cell)) return false;
        return true;
    }

    public bool IsReserved(Vector2Int cell)
    {
        RoomGrid grid = Grid;
        if (grid == null) return true;
        for (int i = 0; i < 4; i++)
        {
            Vector2Int front = grid.GetDoorFrontCell((DoorDirection)i);
            if (CardEngine.Manhattan(front, cell) <= 1) return true;
        }
        return false;
    }

    private int _enemyFrame = -1;
    private DungeonRoom _enemyRoom;

    /// <summary>현재 방의 살아 있는 적 (한 프레임 안에서는 목록을 재사용한다. 죽은 적은 Alive 로 걸러진다)</summary>
    public IReadOnlyList<ICardEnemy> Enemies
    {
        get
        {
            if (_enemyFrame == Time.frameCount && _enemyRoom == _battle.CurrentRoom) return _enemyBuffer;
            _enemyFrame = Time.frameCount;
            _enemyRoom = _battle.CurrentRoom;
            _enemyBuffer.Clear();
            if (_battle.CurrentRoom == null) return _enemyBuffer;
            foreach (EnemyController enemy in BattleCardState.Enemies(_battle.CurrentRoom))
                _enemyBuffer.Add(Wrap(enemy));
            return _enemyBuffer;
        }
    }

    public bool TeleportPlayer(Vector2Int cell) => _player.ForceMove(cell);

    public int Block => _battle.PlayerShield != null ? _battle.PlayerShield.Amount : 0;

    public void AddBlock(int amount, int turns)
    {
        if (_battle.PlayerShield == null) return;
        _battle.PlayerShield.Add(Mathf.Max(0, amount + _battle.CardDexterity), turns);
    }

    public void MakeBlockPermanent()
    {
        if (_battle.PlayerShield != null) _battle.PlayerShield.MakeAllPermanent();
    }

    public int PlayerHp => _battle.PlayerHealth != null ? _battle.PlayerHealth.CurrentHealth : 0;
    public void LoseHp(int amount) => _battle.PlayerHealth?.TrySpendHealth(amount);
    public int Heal(int amount) => _battle.PlayerHealth != null ? _battle.PlayerHealth.Heal(amount) : 0;
    public int ExtraStrength => _battle.CardStrength;

    public void Draw(int count) { if (_deck != null) _deck.Draw(count); }
    public int HandCount => _deck != null ? _deck.HandCards.Count : 0;

    public void ChooseDiscard(int count)
    {
        if (_deck == null || _deck.HandCards.Count == 0) return;
        var cards = new List<CardData>(_deck.HandCards);
        CardChoiceUI.Open("버릴 카드를 고르세요", cards, false, picked =>
        {
            _deck.DiscardFromHand(picked);
            if (count > 1) ChooseDiscard(count - 1);
        });
    }

    public void ChooseFromDrawPile()
    {
        if (_deck == null) return;
        var cards = new List<CardData>();
        _deck.CopyDrawPile(cards);
        if (cards.Count == 0)
        {
            Debug.Log("[Card] 뽑기 더미가 비어 있습니다.");
            return;
        }
        CardChoiceUI.Open("손으로 가져올 카드를 고르세요", cards, false, picked => _deck.TakeFromDrawPile(picked));
    }

    public int Energy => _battle.CurrentCost;
    public void GainEnergy(int amount) => _battle.GainCost(amount);
    public void SpendEnergy(int amount) { if (amount > 0) _battle.TrySpend(amount); }
    public void AddEnergyDebt(int amount) => _battle.AddNextTurnCostPenalty(amount);

    public void TrapsChanged(IReadOnlyList<CardTrap> traps)
    {
        foreach (GameObject marker in _trapMarkers)
            if (marker != null) Destroy(marker);
        _trapMarkers.Clear();
        if (Grid == null) return;
        foreach (CardTrap trap in traps)
        {
            GameObject marker = CreateMarker("Trap", 40);
            PlaceMarker(marker.transform, trap.Cell, 0.42f, 45f);
            marker.GetComponent<SpriteRenderer>().color = trap.Kind switch
            {
                TrapKind.Bleed => new Color(0.85f, 0.4f, 0.05f, 0.95f),
                TrapKind.Powder => new Color(0.9f, 0.1f, 0.1f, 0.95f),
                _ => trap.Root > 0 ? new Color(0.5f, 0.32f, 0.15f, 0.95f) : new Color(0.65f, 0.65f, 0.7f, 0.95f)
            };
            _trapMarkers.Add(marker);
        }
    }

    public void StatusChanged(CardEngine engine)
    {
        StatusEffectHolder status = _battle.PlayerStatus;
        if (status == null) return;
        status.SetStack(StatusType.Momentum, engine.Momentum);
        status.SetStack(StatusType.Strength, engine.Strength + engine.TempStrength);
    }

    public int RandomRange(int min, int maxExclusive) => Random.Range(min, maxExclusive);
    public void Log(string message) => Debug.Log("[Card] " + message);

    public GameObject PlayerObject => _player.gameObject;
}

/// <summary>EnemyController 를 CardEngine 이 쓰는 ICardEnemy 로 감싼다</summary>
public class UnityCardEnemy : ICardEnemy
{
    private readonly EnemyController _enemy;
    private readonly CardEngineHost _host;
    private readonly IGridFootprint _footprint;
    private Vector2Int _lastCell;
    private Vector2Int _lastFacing;

    public UnityCardEnemy(EnemyController enemy, CardEngineHost host)
    {
        _enemy = enemy;
        _host = host;
        _footprint = enemy.GetComponentInChildren<IGridFootprint>();
        _lastCell = enemy.Cell;
        _lastFacing = enemy.Facing;
    }

    private bool Exists => _enemy != null && _enemy.gameObject.activeInHierarchy;

    /// <summary>연출 위치용 (없어졌으면 null)</summary>
    public Transform Transform => _enemy != null ? _enemy.transform : null;

    public Vector2Int Cell
    {
        get { if (Exists) _lastCell = _enemy.Cell; return _lastCell; }
    }

    public Vector2Int Facing
    {
        get { if (Exists) _lastFacing = _enemy.Facing; return _lastFacing; }
    }

    public bool Alive => Exists && _enemy.IsAlive && _enemy.Health != null;
    public bool Immovable => !Exists || _enemy.IsImmovable;
    public int Hp => Alive ? _enemy.Health.CurrentHealth : 0;

    public bool Occupies(Vector2Int cell)
    {
        if (!Exists) return false;
        if (_footprint != null && (!(_footprint is Object o) || o != null)) return _footprint.Occupies(cell);
        return _enemy.Cell == cell;
    }

    public int Damage(int amount, bool isAttack)
    {
        if (!Alive || amount <= 0) return 0;
        DamageInfo info = isAttack
            ? DamageInfo.Attack(amount, _host.PlayerObject)
            : new DamageInfo(amount, DamageType.Trap, _host.PlayerObject);
        return _enemy.Health.TakeDamage(info).HealthLost;
    }

    public bool StepTo(Vector2Int cell)
    {
        if (!Alive || Immovable) return false;
        Vector2Int dir = cell - _enemy.Cell;
        if (Mathf.Abs(dir.x) + Mathf.Abs(dir.y) != 1) return false;
        Vector2Int facing = _enemy.Facing;
        bool moved = _enemy.TryPush(dir);
        if (moved && Exists) _enemy.Face(facing); // 밀려도 바라보는 방향은 그대로
        return moved;
    }

    public void Place(Vector2Int cell)
    {
        if (Alive) _enemy.PlaceAt(cell, moveIntent: true); // 자리 바꾸기: 예고 범위도 같이 이동
    }

    private StatusEffectHolder Holder => Exists ? _enemy.Status : null;

    public int GetStatus(CardStatus status)
    {
        StatusEffectHolder h = Holder;
        if (h == null) return 0;
        return status == CardStatus.Root ? h.GetTurns(StatusType.Root) : h.GetValue(Map(status));
    }

    public void SetStatus(CardStatus status, int value)
    {
        StatusEffectHolder h = Holder;
        if (h == null) return;
        if (status == CardStatus.Root)
        {
            h.Remove(StatusType.Root);
            if (value > 0) h.Apply(StatusType.Root, value);
            if (Alive && _enemy.CurrentIntent != null) _enemy.RefreshIntent();
            return;
        }
        h.SetStack(Map(status), value);
        if (Alive && _enemy.CurrentIntent != null && status == CardStatus.Weak) _enemy.RefreshIntent();
    }

    private static StatusType Map(CardStatus status) => status switch
    {
        CardStatus.Vulnerable => StatusType.Vulnerable,
        CardStatus.Weak => StatusType.Weak,
        CardStatus.Bleed => StatusType.Bleed,
        CardStatus.Mark => StatusType.BloodMark,
        _ => StatusType.Root
    };
}
