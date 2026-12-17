using System;
using System.Collections.Generic;
using UnityEngine;

// ─────────────────────────────────────────────────────────────────────────────
// 카드 기획서(85종)를 실제로 실행하는 규칙 엔진.
// Unity 오브젝트에 직접 의존하지 않고 ICardWorld / ICardEnemy 를 통해서만 전장을 읽고 바꾼다.
// (Unity 쪽 연결은 UnityCardWorld, 카드 목록은 CardLibrary)
// ─────────────────────────────────────────────────────────────────────────────

public enum CardKind { Attack, Skill, Power }
public enum CardRarity { Basic, Common, Uncommon, Rare }
public enum CardAxis { Rush, Shield, Trap, Area, Combo, Neutral }

/// <summary>카드를 어디에 놓아야 하는지</summary>
public enum CardTarget
{
    Self,           // 아무 곳에 놓아도 됨
    Melee,          // 인접한 적 (놓은 칸의 인접 적, 없으면 바라보는 칸의 적)
    MeleeOptional,  // Melee 와 같지만 적이 없어도 사용 가능
    Enemy,          // 사거리 안의 적
    Cell,           // 사거리 안의 빈 칸 (함정 등)
    AreaCell,       // 사거리 안의 아무 칸 (그 칸 중심 범위)
    Move,           // 이동 N 으로 갈 수 있는 빈 칸
    MoveOptional,   // Move 와 같지만 이동하지 않고도 사용 가능
    Dash,           // 놓은 방향으로 돌진 N
    Aim,            // 놓은 방향으로 범위 (놓은 칸이 자기 칸이면 바라보는 방향)
    MarkedEnemy,    // 피 표식이 있는 적 (거리 무관)
    ApproachEnemy   // 1칸 이동해서 붙을 수 있는 적
}

public enum CardStatus { Vulnerable, Weak, Root, Bleed, Mark }
public enum TrapKind { Damage, Bleed, Powder }

public sealed class CardTrap
{
    public Vector2Int Cell;
    public TrapKind Kind;
    public int Amount;
    public int Root;
}

/// <summary>엔진이 보는 적 한 명</summary>
public interface ICardEnemy
{
    Vector2Int Cell { get; }
    Vector2Int Facing { get; }
    bool Alive { get; }
    /// <summary>보스, 여러 칸짜리 적: 밀치기·당기기·자리 바꾸기로 움직이지 않는다</summary>
    bool Immovable { get; }
    int Hp { get; }
    bool Occupies(Vector2Int cell);
    /// <summary>피해를 주고 실제로 줄어든 체력을 돌려준다</summary>
    int Damage(int amount, bool isAttack);
    /// <summary>옆 칸으로 강제 이동 (밀치기·당기기). 성공하면 true. 함정 발동은 월드가 OnEnemyEntered 로 알려준다</summary>
    bool StepTo(Vector2Int cell);
    /// <summary>검사 없이 그 칸에 놓는다 (자리 바꾸기)</summary>
    void Place(Vector2Int cell);
    int GetStatus(CardStatus status);
    void SetStatus(CardStatus status, int value);
}

/// <summary>엔진이 보는 전장 (플레이어, 격자, 덱, 자원)</summary>
public interface ICardWorld
{
    Vector2Int PlayerCell { get; }
    Vector2Int Facing { get; }
    void SetFacing(Vector2Int dir);
    bool InBounds(Vector2Int cell);
    /// <summary>벽·장애물 (적·플레이어 칸은 제외)</summary>
    bool IsObstacle(Vector2Int cell);
    /// <summary>장애물을 만들면 안 되는 칸 (문 앞 등)</summary>
    bool IsReserved(Vector2Int cell);
    IReadOnlyList<ICardEnemy> Enemies { get; }
    bool TeleportPlayer(Vector2Int cell);

    int Block { get; }
    void AddBlock(int amount, int turns);
    void MakeBlockPermanent();
    int PlayerHp { get; }
    void LoseHp(int amount);
    int Heal(int amount);
    int ExtraStrength { get; }

    void Draw(int count);
    int HandCount { get; }
    void ChooseDiscard(int count);
    void ChooseFromDrawPile();

    int Energy { get; }
    void GainEnergy(int amount);
    void SpendEnergy(int amount);
    void AddEnergyDebt(int amount);

    void TrapsChanged(IReadOnlyList<CardTrap> traps);
    void StatusChanged(CardEngine engine);
    int RandomRange(int min, int maxExclusive);
    void Log(string message);
}

/// <summary>카드 한 번 사용의 대상 정보</summary>
public sealed class CardPlay
{
    public CardDef Def;
    public bool Up;
    public Vector2Int Drop;
    public Vector2Int Cell;
    public Vector2Int Dir;
    public ICardEnemy Target;
    public Vector2Int TargetCell;
    public List<Vector2Int> Path = new List<Vector2Int>();
    public int X;
    public int Bonus;
    public bool Isolated;

    public int V(int normal, int upgraded) => Up ? upgraded : normal;
    public int Range => Up ? Def.UpRange : Def.Range;
}

/// <summary>카드 정의 (CardLibrary 에서 만든다)</summary>
public sealed class CardDef
{
    public string Id;
    public string Name;
    public CardKind Kind;
    public CardRarity Rarity;
    public CardAxis Axis;
    public string SubAxis = "";
    public int Cost;
    public int UpCost;
    public bool XCost;
    public CardTarget Target = CardTarget.Self;
    public int Range;
    public int UpRange;
    public bool Exhaust;
    public bool UpExhaust;
    public bool AreaAttack;
    public string Desc = "";
    public string UpDesc = "";
    public Func<CardEngine, CardPlay, List<Vector2Int>> Area;
    public Func<CardEngine, CardPlay, bool> Check;
    public Action<CardEngine, CardPlay> Run;

    public int CostFor(bool up) => up ? UpCost : Cost;
    public bool ExhaustFor(bool up) => up ? UpExhaust : Exhaust;
    public string DescFor(bool up) => up ? UpDesc : Desc;
}

public sealed class CardPreview
{
    public bool Valid;
    public readonly List<Vector2Int> Range = new List<Vector2Int>();
    public readonly List<Vector2Int> Effect = new List<Vector2Int>();
}

public sealed class CardEngine
{
    public static readonly Vector2Int[] Dirs4 = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
    public const int MaxTraps = 4;

    public ICardWorld W;

    // ── 연출용 이벤트 (규칙에는 영향 없음) ──
    /// <summary>카드 효과가 끝났을 때 (카드, 범위 칸, 사용 전 플레이어 칸)</summary>
    public event Action<CardPlay, List<Vector2Int>, Vector2Int> CardResolved;
    /// <summary>충돌이 일어난 칸</summary>
    public event Action<Vector2Int> Collided;
    public event Action<CardTrap> TrapTriggered;
    /// <summary>화약 통 폭발 중심 칸</summary>
    public event Action<Vector2Int> Exploded;
    public event Action<ICardEnemy, CardStatus> StatusApplied;

    // 전투 내내 유지
    public int Strength;
    public readonly Dictionary<string, int> Powers = new Dictionary<string, int>();
    public readonly Dictionary<string, int> UseCounts = new Dictionary<string, int>();
    public readonly List<CardTrap> Traps = new List<CardTrap>();
    private readonly HashSet<ICardEnemy> _movedSinceTick = new HashSet<ICardEnemy>();

    // 턴 단위
    public int Momentum;
    public int TempStrength;
    public bool MovedThisTurn;
    public bool CollidedThisTurn;
    public bool CantMoveThisTurn;
    public int QuickHandsLeft;
    public int SplashDamage;
    public int CondenseBonus;
    public bool Enlarged;
    public int RepeatAttacks;
    public bool SlaughterUsed;
    public ICardEnemy FlankTarget;
    private CardPlay _flankPlay;
    private bool _flankUsed;
    private CardPlay _current;

    public CardEngine(ICardWorld world)
    {
        W = world;
    }

    // ───────────────────────── 전투 / 턴 ─────────────────────────

    public void ResetCombat()
    {
        Strength = 0;
        Powers.Clear();
        UseCounts.Clear();
        Traps.Clear();
        _movedSinceTick.Clear();
        Momentum = 0;
        ResetTurnFlags();
        W.TrapsChanged(Traps);
        Sync();
    }

    private void ResetTurnFlags()
    {
        TempStrength = 0;
        MovedThisTurn = false;
        CollidedThisTurn = false;
        CantMoveThisTurn = false;
        QuickHandsLeft = 0;
        SplashDamage = 0;
        CondenseBonus = 0;
        Enlarged = false;
        RepeatAttacks = 0;
        SlaughterUsed = false;
        FlankTarget = null;
        _flankPlay = null;
        _flankUsed = false;
    }

    public void OnTurnStart()
    {
        ResetTurnFlags();
        int beast = Power("beast_blood");
        if (beast > 0)
        {
            Strength += beast;
            W.Log($"짐승의 피: 힘 +{beast}");
        }
        Sync();
    }

    public void OnTurnEnd()
    {
        // 보스 유물 '뿌리박힌 발': 이동하지 않은 턴이 끝나면 방어도
        if (RelicEffects.BlocksWhenHolding && !MovedThisTurn)
        {
            W.AddBlock(RelicEffects.RootedFootBlock, 1);
            W.Log($"뿌리박힌 발: 방어도 +{RelicEffects.RootedFootBlock}");
        }

        // 보스 유물 '폭주하는 박차': 기세가 줄지 않는 대신, 이동 안 한 턴은 0
        if (RelicEffects.KeepsMomentum)
        {
            if (!MovedThisTurn) Momentum = 0;
        }
        else
        {
            Momentum /= 2;
        }
        ResetTurnFlags();
        Sync();
    }

    /// <summary>적 행동 직전: 출혈</summary>
    public void OnEnemyTurnStart(ICardEnemy e)
    {
        if (e == null || !e.Alive) return;
        int bleed = e.GetStatus(CardStatus.Bleed);
        bool moved = _movedSinceTick.Remove(e);
        if (bleed <= 0) return;
        int damage = moved ? bleed * 2 : bleed;
        W.Log($"출혈 피해 {damage}{(moved ? " (이동해서 2배)" : "")}");
        e.Damage(damage, false);
        if (e.Alive) e.SetStatus(CardStatus.Bleed, bleed - 1);
    }

    /// <summary>적 행동 직후: 취약·약화·피 표식 감소 (속박은 월드가 처리)</summary>
    public void OnEnemyTurnEnd(ICardEnemy e)
    {
        if (e == null || !e.Alive) return;
        Decrease(e, CardStatus.Vulnerable);
        Decrease(e, CardStatus.Weak);
        Decrease(e, CardStatus.Mark);
    }

    private static void Decrease(ICardEnemy e, CardStatus s)
    {
        int v = e.GetStatus(s);
        if (v > 0) e.SetStatus(s, v - 1);
    }

    /// <summary>플레이어가 직접(무료 이동 / 자원 이동) 한 칸 움직였을 때</summary>
    public void OnManualMove(Vector2Int to)
    {
        OnPlayerMoved(new List<Vector2Int> { to });
    }

    /// <summary>적이 어떤 칸에 들어갔을 때 (밀치기·당기기·자기 이동 모두). 함정 발동 + 출혈 이동 기록</summary>
    public bool OnEnemyEntered(ICardEnemy e)
    {
        if (e == null) return false;
        _movedSinceTick.Add(e);
        if (!e.Alive) return false;
        CardTrap trap = Traps.Find(t => e.Occupies(t.Cell));
        if (trap == null) return false;
        TriggerTrap(trap, e);
        return true;
    }

    public int Power(string id) => Powers.TryGetValue(id, out int v) ? v : 0;

    public void AddPower(string id, int value)
    {
        Powers[id] = Power(id) + value;
    }

    public bool CanPlayerMove => !CantMoveThisTurn;
    public bool Hold => !MovedThisTurn;

    // ───────────────────────── 대상 판정 ─────────────────────────

    public bool TryPlan(CardDef def, bool up, Vector2Int drop, out CardPlay play)
    {
        play = new CardPlay { Def = def, Up = up, Drop = drop, Cell = drop, Dir = W.Facing };
        Vector2Int p = W.PlayerCell;
        int range = play.Range;

        switch (def.Target)
        {
            case CardTarget.Self:
                break;

            case CardTarget.Melee:
            case CardTarget.MeleeOptional:
            {
                ICardEnemy e = EnemyAt(drop);
                Vector2Int cell = drop;
                if (e == null || Manhattan(p, drop) != 1)
                {
                    cell = p + W.Facing;
                    e = EnemyAt(cell);
                }
                if (e != null)
                {
                    play.Target = e;
                    play.TargetCell = cell;
                    play.Dir = cell - p;
                }
                else if (def.Target == CardTarget.Melee) return false;
                break;
            }

            case CardTarget.Enemy:
            {
                ICardEnemy e = EnemyAt(drop);
                if (e == null || Manhattan(p, drop) > range) return false;
                play.Target = e;
                play.TargetCell = drop;
                play.Dir = DirTowards(p, drop);
                break;
            }

            case CardTarget.Cell:
                if (!IsFree(drop) || Manhattan(p, drop) > range || TrapAt(drop) != null) return false;
                play.Dir = DirTowards(p, drop);
                break;

            case CardTarget.AreaCell:
                if (!W.InBounds(drop) || Manhattan(p, drop) > range) return false;
                play.Dir = DirTowards(p, drop);
                break;

            case CardTarget.Move:
            case CardTarget.MoveOptional:
            {
                List<Vector2Int> path = drop != p && CanMove() ? FindPath(p, drop, range) : null;
                if (path == null)
                {
                    if (def.Target == CardTarget.Move) return false;
                    play.Cell = p;
                }
                else
                {
                    play.Path = path;
                    play.Dir = DirTowards(path.Count > 1 ? path[path.Count - 2] : p, drop);
                }
                break;
            }

            case CardTarget.Dash:
            {
                if (drop == p) return false;
                Vector2Int dir = DirTowards(p, drop);
                Vector2Int cur = p;
                if (CanMove())
                {
                    for (int i = 0; i < range; i++)
                    {
                        Vector2Int next = cur + dir;
                        if (!IsFree(next)) break;
                        cur = next;
                        play.Path.Add(cur);
                    }
                }
                play.Dir = dir;
                play.Cell = cur;
                play.TargetCell = cur + dir;
                play.Target = EnemyAt(cur + dir);
                if (play.Path.Count == 0 && play.Target == null) return false;
                break;
            }

            case CardTarget.Aim:
                if (drop != p && W.InBounds(drop)) play.Dir = DirTowards(p, drop);
                break;

            case CardTarget.MarkedEnemy:
            {
                ICardEnemy e = EnemyAt(drop);
                if (e == null || e.GetStatus(CardStatus.Mark) <= 0 || !CanMove()) return false;
                if (!TryFreeCellNear(e, out Vector2Int dest)) return false;
                play.Target = e;
                play.TargetCell = drop;
                play.Cell = dest;
                break;
            }

            case CardTarget.ApproachEnemy:
            {
                ICardEnemy e = EnemyAt(drop);
                if (e == null) return false;
                play.Target = e;
                play.TargetCell = drop;
                if (Manhattan(p, drop) == 1)
                {
                    play.Cell = p;
                }
                else
                {
                    if (!CanMove() || Manhattan(p, drop) != 2) return false;
                    Vector2Int best = p;
                    foreach (Vector2Int d in Dirs4)
                    {
                        Vector2Int c = p + d;
                        if (IsFree(c) && AdjacentTo(e, c)) { best = c; break; }
                    }
                    if (best == p) return false;
                    play.Cell = best;
                    play.Path.Add(best);
                }
                play.Dir = DirTowards(play.Cell, NearestOccupied(e, play.Cell));
                break;
            }
        }

        return def.Check == null || def.Check(this, play);
    }

    public CardPreview Preview(CardDef def, bool up, Vector2Int drop)
    {
        var preview = new CardPreview();
        Vector2Int p = W.PlayerCell;
        int range = up ? def.UpRange : def.Range;
        if (def.Target == CardTarget.Enemy || def.Target == CardTarget.Cell || def.Target == CardTarget.AreaCell ||
            def.Target == CardTarget.Move || def.Target == CardTarget.MoveOptional)
        {
            for (int dx = -range; dx <= range; dx++)
            for (int dy = -range; dy <= range; dy++)
            {
                var c = new Vector2Int(p.x + dx, p.y + dy);
                if (c != p && Math.Abs(dx) + Math.Abs(dy) <= range && W.InBounds(c)) preview.Range.Add(c);
            }
        }

        preview.Valid = TryPlan(def, up, drop, out CardPlay play);
        if (!preview.Valid)
        {
            if (W.InBounds(drop)) preview.Effect.Add(drop);
            return preview;
        }

        if (def.Area != null)
        {
            preview.Effect.AddRange(def.Area(this, play));
            if (CondenseBonus > 0 && def.AreaAttack)
            {
                List<ICardEnemy> hit = EnemiesIn(preview.Effect);
                if (hit.Count > 0)
                {
                    preview.Effect.Clear();
                    preview.Effect.Add(NearestOccupied(hit[0], p));
                }
            }
        }
        preview.Effect.AddRange(play.Path);
        if (play.Target != null) preview.Effect.Add(play.TargetCell);
        if (def.Target == CardTarget.Cell || def.Target == CardTarget.MarkedEnemy) preview.Effect.Add(play.Cell);
        if (preview.Effect.Count == 0) preview.Effect.Add(p);
        return preview;
    }

    // ───────────────────────── 사용 ─────────────────────────

    public void Play(CardPlay play)
    {
        CardDef def = play.Def;
        _current = play;
        if (def.XCost)
        {
            play.X = W.Energy;
            W.SpendEnergy(play.X);
        }
        if (def.Target != CardTarget.Self && play.Dir != Vector2Int.zero) W.SetFacing(play.Dir);

        Vector2Int fxStart = W.PlayerCell;
        List<Vector2Int> fxCells = def.Area != null ? def.Area(this, play) : new List<Vector2Int>();
        CardPlay fxPlay = play;

        def.Run?.Invoke(this, play);
        AfterAttack(play);

        if (def.Kind == CardKind.Attack && RepeatAttacks > 0)
        {
            RepeatAttacks--;
            W.Log($"숨 돌릴 틈 없이: {def.Name} 한 번 더");
            if (play.Target != null && !play.Target.Alive || def.Target == CardTarget.Dash)
            {
                if (TryPlan(def, play.Up, play.Drop, out CardPlay again)) { again.X = play.X; play = again; }
                else play = null;
            }
            if (play != null)
            {
                _current = play;
                def.Run?.Invoke(this, play);
                AfterAttack(play);
            }
        }

        UseCounts[def.Id] = UseCount(def.Id) + 1;
        _current = null;
        Sync();
        CardResolved?.Invoke(fxPlay, fxCells, fxStart);
    }

    public int UseCount(string id) => UseCounts.TryGetValue(id, out int v) ? v : 0;

    private void AfterAttack(CardPlay play)
    {
        if (play.Def.Kind != CardKind.Attack || play.Def.AreaAttack || SplashDamage <= 0) return;
        if (play.Target == null) return;
        int splash = SplashDamage;
        SplashDamage = 0;
        Vector2Int center = play.Target.Cell;
        foreach (ICardEnemy other in AliveEnemies())
        {
            if (other == play.Target) continue;
            if (Manhattan(other.Cell, center) == 1 || AdjacentTo(other, center))
            {
                W.Log($"튀는 점액: 옆의 적에게 피해 {splash}");
                Hit(other, splash);
                break;
            }
        }
    }

    // ───────────────────────── 공격 / 피해 ─────────────────────────

    /// <summary>공격 피해 (힘, 피 표식, 취약, 측면 파고들기 적용). 실제로 줄어든 체력 합계</summary>
    public int Hit(ICardEnemy e, int baseDamage, int hits = 1, int multiplier = 1)
    {
        int total = 0;
        for (int i = 0; i < hits; i++)
        {
            if (e == null || !e.Alive) break;
            int damage = baseDamage + Strength + TempStrength + W.ExtraStrength;
            if (e.GetStatus(CardStatus.Mark) > 0) damage += 1;
            damage *= multiplier;
            if (FlankTarget == e && _current != null)
            {
                if (!_flankUsed) { _flankUsed = true; _flankPlay = _current; }
                if (_flankPlay == _current) damage *= 2;
            }
            if (e.GetStatus(CardStatus.Vulnerable) > 0) damage = damage * 3 / 2;
            total += e.Damage(Math.Max(0, damage), true);
        }
        return total;
    }

    /// <summary>힘·표식과 무관한 고정 피해 (함정, 충돌, 출혈 등)</summary>
    public int Pure(ICardEnemy e, int amount)
    {
        if (e == null || !e.Alive || amount <= 0) return 0;
        return e.Damage(amount, false);
    }

    public void AddStatus(ICardEnemy e, CardStatus status, int amount)
    {
        if (e == null || !e.Alive || amount <= 0) return;
        if (status == CardStatus.Mark) e.SetStatus(CardStatus.Mark, 2);
        else e.SetStatus(status, e.GetStatus(status) + amount);
        StatusApplied?.Invoke(e, status);
        int torture = Power("torturer");
        if (torture > 0)
        {
            W.Log($"고문관의 손길: 피해 {torture}");
            Pure(e, torture);
        }
    }

    public int StatusKinds(ICardEnemy e)
    {
        int n = 0;
        foreach (CardStatus s in new[] { CardStatus.Vulnerable, CardStatus.Weak, CardStatus.Root, CardStatus.Bleed, CardStatus.Mark })
            if (e.GetStatus(s) > 0) n++;
        return n;
    }

    // ───────────────────────── 밀치기 / 당기기 ─────────────────────────

    public int CollisionDamage => Power("siege_ram") > 0 ? 8 : 3;

    /// <summary>밀치기. 반환: 충돌했는지</summary>
    public bool Push(ICardEnemy e, Vector2Int dir, int distance, int collisionMultiplier = 1)
    {
        if (e == null || !e.Alive || distance <= 0 || dir == Vector2Int.zero) return false;
        int moved = 0;
        bool collided = false;
        for (int i = 0; i < distance && e.Alive; i++)
        {
            Vector2Int next = e.Cell + dir;
            if (!e.Immovable && CanEnemyEnter(e, next) && e.StepTo(next))
            {
                moved++;
                continue;
            }
            Collide(e, EnemyAt(next, e), collisionMultiplier);
            collided = true;
            break;
        }
        if (moved > 0) OnEnemyDisplaced();
        return collided;
    }

    /// <summary>플레이어 쪽으로 당기기. 반환: 함정을 밟았는지</summary>
    public bool Pull(ICardEnemy e, int distance)
    {
        if (e == null || !e.Alive || distance <= 0) return false;
        int moved = 0;
        int trapsBefore = _trapTriggers;
        for (int i = 0; i < distance && e.Alive; i++)
        {
            Vector2Int p = W.PlayerCell;
            if (Manhattan(e.Cell, p) <= 1) break;
            Vector2Int dir = DirTowards(e.Cell, p);
            Vector2Int next = e.Cell + dir;
            if (next == p) break;
            if (!e.Immovable && CanEnemyEnter(e, next) && e.StepTo(next))
            {
                moved++;
                continue;
            }
            Collide(e, EnemyAt(next, e), 1);
            break;
        }
        if (moved > 0) OnEnemyDisplaced();
        return _trapTriggers > trapsBefore;
    }

    private void Collide(ICardEnemy e, ICardEnemy blocker, int multiplier)
    {
        int damage = CollisionDamage * multiplier;
        CollidedThisTurn = true;
        W.Log($"충돌! 피해 {damage}");
        Collided?.Invoke(e.Cell);
        Pure(e, damage);
        if (blocker != null && blocker != e) Pure(blocker, damage);
    }

    private void OnEnemyDisplaced()
    {
        int block = Power("riposte_stance");
        if (block > 0) GainBlock(block);
    }

    // ───────────────────────── 함정 ─────────────────────────

    private int _trapTriggers;

    public void PlaceTrap(Vector2Int cell, TrapKind kind, int amount, int root = 0)
    {
        Traps.RemoveAll(t => t.Cell == cell);
        while (Traps.Count >= MaxTraps) Traps.RemoveAt(0);
        Traps.Add(new CardTrap { Cell = cell, Kind = kind, Amount = amount, Root = root });
        W.TrapsChanged(Traps);
        // 이미 적이 서 있는 칸이면 바로 발동하지 않는다 (빈 칸에만 설치 가능)
    }

    public CardTrap TrapAt(Vector2Int cell) => Traps.Find(t => t.Cell == cell);

    public int TrapBonus => Power("trapper_hand");

    private void TriggerTrap(CardTrap trap, ICardEnemy e)
    {
        Traps.Remove(trap);
        _trapTriggers++;
        W.TrapsChanged(Traps);
        if (trap.Kind != TrapKind.Powder) TrapTriggered?.Invoke(trap);
        switch (trap.Kind)
        {
            case TrapKind.Damage:
                W.Log($"함정 발동: 피해 {trap.Amount + TrapBonus}");
                Pure(e, trap.Amount + TrapBonus);
                if (trap.Root > 0) AddStatus(e, CardStatus.Root, trap.Root);
                break;
            case TrapKind.Bleed:
                W.Log($"끓는 기름: 출혈 {trap.Amount}");
                AddStatus(e, CardStatus.Bleed, trap.Amount);
                break;
            case TrapKind.Powder:
                Explode(trap);
                break;
        }
    }

    public void Explode(CardTrap trap)
    {
        Traps.Remove(trap);
        W.TrapsChanged(Traps);
        int damage = trap.Amount + TrapBonus;
        W.Log($"화약 통 폭발: 피해 {damage}");
        Exploded?.Invoke(trap.Cell);
        List<Vector2Int> cells = Ring(trap.Cell, false);
        cells.Add(trap.Cell);
        foreach (ICardEnemy e in EnemiesIn(cells)) Pure(e, damage);
        foreach (CardTrap other in Traps.FindAll(t => t.Kind == TrapKind.Powder && cells.Contains(t.Cell)))
            Explode(other);
    }

    /// <summary>덫줄 당기기: 모든 함정을 그 자리에서 터뜨린다</summary>
    public void DetonateAll()
    {
        var all = new List<CardTrap>(Traps);
        foreach (CardTrap trap in all)
        {
            if (!Traps.Contains(trap)) continue;
            if (trap.Kind == TrapKind.Powder) { Explode(trap); continue; }
            Traps.Remove(trap);
            TrapTriggered?.Invoke(trap);
            List<Vector2Int> cells = Ring(trap.Cell, false);
            cells.Add(trap.Cell);
            foreach (ICardEnemy e in EnemiesIn(cells))
            {
                if (trap.Kind == TrapKind.Bleed) AddStatus(e, CardStatus.Bleed, trap.Amount);
                else
                {
                    Pure(e, trap.Amount + TrapBonus);
                    if (trap.Root > 0) AddStatus(e, CardStatus.Root, trap.Root);
                }
            }
        }
        W.TrapsChanged(Traps);
    }

    // ───────────────────────── 범위 공격 ─────────────────────────

    /// <summary>범위 공격의 대상 결정 (점액 응축, 고립, 화약 통, 도살장의 질서, 낙오자 사냥꾼 처리)</summary>
    public List<ICardEnemy> AreaTargets(CardPlay play)
    {
        List<Vector2Int> cells = play.Def.Area(this, play);
        foreach (CardTrap powder in Traps.FindAll(t => t.Kind == TrapKind.Powder && cells.Contains(t.Cell)))
            if (Traps.Contains(powder)) Explode(powder);

        List<ICardEnemy> hit = EnemiesIn(cells);
        if (CondenseBonus > 0 && play.Def.AreaAttack)
        {
            play.Bonus += CondenseBonus;
            CondenseBonus = 0;
            if (hit.Count > 1)
            {
                Vector2Int p = W.PlayerCell;
                hit.Sort((a, b) => Manhattan(NearestOccupied(a, p), p).CompareTo(Manhattan(NearestOccupied(b, p), p)));
                hit.RemoveRange(1, hit.Count - 1);
            }
            play.Isolated = hit.Count == 1;
            if (play.Isolated) W.Log("점액 응축: 한 칸에 집중 (고립)");
        }
        else play.Isolated = hit.Count == 1;

        if (play.Isolated && Power("straggler_hunter") > 0)
        {
            AddStatus(hit[0], CardStatus.Vulnerable, Power("straggler_hunter"));
            AddStatus(hit[0], CardStatus.Mark, 1);
        }
        if (hit.Count >= 2 && Power("slaughter_order") > 0 && !SlaughterUsed)
        {
            SlaughterUsed = true;
            W.Draw(Power("slaughter_order"));
        }
        return hit;
    }

    public int Extend => Enlarged ? 1 : 0;

    public List<Vector2Int> Fan(Vector2Int origin, Vector2Int f)
    {
        Vector2Int l = new Vector2Int(-f.y, f.x);
        var cells = new List<Vector2Int> { origin + f, origin + f * 2, origin + f * 2 + l, origin + f * 2 - l };
        if (Enlarged)
        {
            cells.Add(origin + f * 3);
            cells.Add(origin + f * 3 + l);
            cells.Add(origin + f * 3 - l);
            cells.Add(origin + f * 3 + l * 2);
            cells.Add(origin + f * 3 - l * 2);
        }
        return Clip(cells);
    }

    public List<Vector2Int> Line(Vector2Int origin, Vector2Int f, int length, bool extendable = true)
    {
        var cells = new List<Vector2Int>();
        int n = length + (extendable ? Extend : 0);
        for (int i = 1; i <= n; i++) cells.Add(origin + f * i);
        return Clip(cells);
    }

    public List<Vector2Int> Cross(Vector2Int center, bool includeCenter, bool extendable = true)
    {
        var cells = new List<Vector2Int>();
        if (includeCenter) cells.Add(center);
        int arm = 1 + (extendable ? Extend : 0);
        foreach (Vector2Int d in Dirs4)
            for (int i = 1; i <= arm; i++) cells.Add(center + d * i);
        return Clip(cells);
    }

    public List<Vector2Int> Ring(Vector2Int center, bool extendable = true)
    {
        int r = 1 + (extendable ? Extend : 0);
        var cells = new List<Vector2Int>();
        for (int dx = -r; dx <= r; dx++)
        for (int dy = -r; dy <= r; dy++)
            if (dx != 0 || dy != 0) cells.Add(new Vector2Int(center.x + dx, center.y + dy));
        return Clip(cells);
    }

    public List<Vector2Int> Square2(Vector2Int corner)
    {
        return Clip(new List<Vector2Int>
        {
            corner, corner + Vector2Int.right, corner + Vector2Int.up, corner + Vector2Int.one
        });
    }

    private List<Vector2Int> Clip(List<Vector2Int> cells)
    {
        cells.RemoveAll(c => !W.InBounds(c));
        return cells;
    }

    /// <summary>직선에서 처음 만나는 적 (벽·장애물에서 멈춤)</summary>
    public ICardEnemy FirstInLine(Vector2Int origin, Vector2Int dir, int length, out Vector2Int cell)
    {
        cell = origin;
        for (int i = 1; i <= length; i++)
        {
            Vector2Int c = origin + dir * i;
            if (!W.InBounds(c) || W.IsObstacle(c)) return null;
            ICardEnemy e = EnemyAt(c);
            if (e != null) { cell = c; return e; }
        }
        return null;
    }

    // ───────────────────────── 플레이어 ─────────────────────────

    public void GainBlock(int amount)
    {
        if (amount <= 0) return;
        W.AddBlock(amount, Power("rust_wall") > 0 ? 0 : 1);
    }

    public void GainMomentum(int amount)
    {
        Momentum = Math.Max(0, Momentum + amount);
        Sync();
    }

    public bool CanMove() => !CantMoveThisTurn;

    /// <summary>카드 이동 (경로 끝 칸으로 옮기고 이동 효과 처리)</summary>
    public bool MoveAlong(List<Vector2Int> path)
    {
        if (path == null || path.Count == 0) return false;
        if (!W.TeleportPlayer(path[path.Count - 1])) return false;
        OnPlayerMoved(path);
        return true;
    }

    public bool MoveTo(Vector2Int cell)
    {
        Vector2Int from = W.PlayerCell;
        if (cell == from || !W.TeleportPlayer(cell)) return false;
        var steps = new List<Vector2Int>();
        int n = Math.Max(1, Manhattan(from, cell));
        for (int i = 0; i < n; i++) steps.Add(cell);
        OnPlayerMoved(steps);
        return true;
    }

    private void OnPlayerMoved(List<Vector2Int> cells)
    {
        if (cells.Count == 0) return;
        if (!MovedThisTurn)
        {
            MovedThisTurn = true;
            int rat = Power("rat_steps");
            if (rat > 0) Momentum += rat;
        }
        Momentum += cells.Count;

        if (QuickHandsLeft > 0)
        {
            QuickHandsLeft--;
            W.Draw(1);
        }

        int blade = Power("hunted_blade");
        if (blade > 0)
        {
            foreach (Vector2Int c in cells)
            {
                ICardEnemy nearest = Nearest(W.PlayerCell);
                if (nearest == null) break;
                Pure(nearest, blade);
            }
        }
        Sync();
    }

    // ───────────────────────── 격자 도우미 ─────────────────────────

    public static int Manhattan(Vector2Int a, Vector2Int b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y);

    public static Vector2Int DirTowards(Vector2Int from, Vector2Int to)
    {
        Vector2Int d = to - from;
        if (d == Vector2Int.zero) return Vector2Int.zero;
        if (Math.Abs(d.x) >= Math.Abs(d.y)) return new Vector2Int(Math.Sign(d.x), 0);
        return new Vector2Int(0, Math.Sign(d.y));
    }

    public List<ICardEnemy> AliveEnemies()
    {
        var list = new List<ICardEnemy>();
        foreach (ICardEnemy e in W.Enemies)
            if (e != null && e.Alive) list.Add(e);
        return list;
    }

    public ICardEnemy EnemyAt(Vector2Int cell, ICardEnemy except = null)
    {
        foreach (ICardEnemy e in W.Enemies)
            if (e != null && e != except && e.Alive && e.Occupies(cell)) return e;
        return null;
    }

    public List<ICardEnemy> EnemiesIn(List<Vector2Int> cells)
    {
        var list = new List<ICardEnemy>();
        foreach (Vector2Int c in cells)
        {
            ICardEnemy e = EnemyAt(c);
            if (e != null && !list.Contains(e)) list.Add(e);
        }
        return list;
    }

    public ICardEnemy Nearest(Vector2Int from)
    {
        ICardEnemy best = null;
        int bestDistance = int.MaxValue;
        foreach (ICardEnemy e in AliveEnemies())
        {
            int d = Manhattan(NearestOccupied(e, from), from);
            if (d < bestDistance) { bestDistance = d; best = e; }
        }
        return best;
    }

    /// <summary>적이 차지한 칸 중 from 에 가장 가까운 칸 (한 칸짜리면 Cell)</summary>
    public Vector2Int NearestOccupied(ICardEnemy e, Vector2Int from)
    {
        Vector2Int best = e.Cell;
        int bestDistance = Manhattan(best, from);
        for (int dx = -2; dx <= 2; dx++)
        for (int dy = -2; dy <= 2; dy++)
        {
            var c = new Vector2Int(e.Cell.x + dx, e.Cell.y + dy);
            if (!e.Occupies(c)) continue;
            int d = Manhattan(c, from);
            if (d < bestDistance) { bestDistance = d; best = c; }
        }
        return best;
    }

    public bool AdjacentTo(ICardEnemy e, Vector2Int cell)
    {
        foreach (Vector2Int d in Dirs4)
            if (e.Occupies(cell + d)) return true;
        return false;
    }

    /// <summary>플레이어가 설 수 있는 빈 칸</summary>
    public bool IsFree(Vector2Int c) =>
        W.InBounds(c) && !W.IsObstacle(c) && EnemyAt(c) == null && c != W.PlayerCell;

    public bool CanEnemyEnter(ICardEnemy e, Vector2Int c) =>
        W.InBounds(c) && !W.IsObstacle(c) && EnemyAt(c, e) == null && c != W.PlayerCell;

    /// <summary>벽·장애물(바닥 바깥 포함)에 상하좌우로 붙어 있는지</summary>
    public bool WallAdjacent(Vector2Int cell)
    {
        foreach (Vector2Int d in Dirs4)
        {
            Vector2Int n = cell + d;
            if (!W.InBounds(n) || W.IsObstacle(n)) return true;
        }
        return false;
    }

    public bool TryFreeCellNear(ICardEnemy e, out Vector2Int cell)
    {
        cell = default;
        int best = int.MaxValue;
        Vector2Int p = W.PlayerCell;
        for (int dx = -3; dx <= 3; dx++)
        for (int dy = -3; dy <= 3; dy++)
        {
            var c = new Vector2Int(e.Cell.x + dx, e.Cell.y + dy);
            if (!AdjacentTo(e, c)) continue;
            if (c != p && !IsFree(c)) continue;
            int d = Manhattan(c, p);
            if (d < best) { best = d; cell = c; }
        }
        return best != int.MaxValue;
    }

    /// <summary>빈 칸만 지나서 to 까지 가는 최단 경로 (시작 칸 제외). maxSteps 보다 길면 null</summary>
    public List<Vector2Int> FindPath(Vector2Int from, Vector2Int to, int maxSteps)
    {
        if (!IsFree(to) || Manhattan(from, to) > maxSteps) return null;
        var prev = new Dictionary<Vector2Int, Vector2Int>();
        var depth = new Dictionary<Vector2Int, int> { [from] = 0 };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            Vector2Int c = queue.Dequeue();
            if (c == to) break;
            if (depth[c] >= maxSteps) continue;
            foreach (Vector2Int d in Dirs4)
            {
                Vector2Int n = c + d;
                if (depth.ContainsKey(n) || !IsFree(n)) continue;
                depth[n] = depth[c] + 1;
                prev[n] = c;
                queue.Enqueue(n);
            }
        }
        if (!depth.ContainsKey(to)) return null;
        var path = new List<Vector2Int>();
        for (Vector2Int c = to; c != from; c = prev[c]) path.Add(c);
        path.Reverse();
        return path;
    }

    public void Sync() => W.StatusChanged(this);
}
