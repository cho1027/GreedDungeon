using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 카드 기획서 7장의 85종 카드 정의. CardData 에셋의 Design Id 가 여기 Id 와 연결된다.
/// 수치를 바꾸려면 이 파일의 V(기본, 강화) 값과 설명을 함께 고친다.
/// </summary>
public static class CardLibrary
{
    private static Dictionary<string, CardDef> _byId;
    private static List<CardDef> _all;

    public static IReadOnlyList<CardDef> All
    {
        get { Ensure(); return _all; }
    }

    public static CardDef Get(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        Ensure();
        return _byId.TryGetValue(id, out CardDef def) ? def : null;
    }

    private static void Ensure()
    {
        if (_all != null) return;
        _all = new List<CardDef>();
        _byId = new Dictionary<string, CardDef>();
        Build();
        foreach (CardDef def in _all) _byId[def.Id] = def;
    }

    // ───────────────────────── 빌더 ─────────────────────────

    private sealed class B
    {
        public readonly CardDef D;
        public B(CardDef d) { D = d; }
        public B T(CardTarget target, int range = 0, int upRange = -1)
        {
            D.Target = target; D.Range = range; D.UpRange = upRange < 0 ? range : upRange; return this;
        }
        public B Desc(string normal, string upgraded) { D.Desc = normal; D.UpDesc = upgraded; return this; }
        public B Ex(bool normal = true, bool upgraded = true) { D.Exhaust = normal; D.UpExhaust = upgraded; return this; }
        public B Area(Func<CardEngine, CardPlay, List<Vector2Int>> area, bool attack = true)
        {
            D.Area = area; D.AreaAttack = attack && D.Kind == CardKind.Attack; return this;
        }
        public B If(Func<CardEngine, CardPlay, bool> check) { D.Check = check; return this; }
        public B Sub(string sub) { D.SubAxis = sub; return this; }
        public B Do(Action<CardEngine, CardPlay> run) { D.Run = run; return this; }
    }

    private static B Card(string id, string name, CardKind kind, CardRarity rarity, CardAxis axis, int cost, int upCost = -1)
    {
        var def = new CardDef
        {
            Id = id, Name = name, Kind = kind, Rarity = rarity, Axis = axis,
            Cost = cost, UpCost = upCost < 0 ? cost : upCost
        };
        _all.Add(def);
        return new B(def);
    }

    private static B XCard(string id, string name, CardKind kind, CardRarity rarity, CardAxis axis)
    {
        B b = Card(id, name, kind, rarity, axis, 0);
        b.D.XCost = true;
        return b;
    }

    private const CardKind A = CardKind.Attack, S = CardKind.Skill, P = CardKind.Power;
    private const CardRarity Basic = CardRarity.Basic, C = CardRarity.Common, U = CardRarity.Uncommon, R = CardRarity.Rare;
    private const CardAxis Rush = CardAxis.Rush, Shield = CardAxis.Shield, Trap = CardAxis.Trap,
        AreaAx = CardAxis.Area, Combo = CardAxis.Combo, Neutral = CardAxis.Neutral;

    // ───────────────────────── 카드 목록 ─────────────────────────

    private static void Build()
    {
        // ── 기본 (4) ──
        Card("strike", "베기", A, Basic, Neutral, 1).T(CardTarget.Melee)
            .Desc("근접. 피해 6.", "근접. 피해 9.")
            .Do((e, p) => e.Hit(p.Target, p.V(6, 9)));
        Card("defend", "막기", S, Basic, Neutral, 1)
            .Desc("방어도 5.", "방어도 8.")
            .Do((e, p) => e.GainBlock(p.V(5, 8)));
        Card("backstep", "뒷걸음", S, Basic, Rush, 0).T(CardTarget.Move, 1, 2)
            .Desc("이동 1.", "이동 2.")
            .Do((e, p) => e.MoveAlong(p.Path));
        Card("shoulder_bash", "어깨치기", A, Basic, Shield, 1).T(CardTarget.Melee).Sub("밀치기")
            .Desc("근접. 피해 4, 밀치기 1.", "근접. 피해 6, 밀치기 1.")
            .Do((e, p) => { e.Hit(p.Target, p.V(4, 6)); e.Push(p.Target, p.Dir, 1); });

        // ── 일반 (26) ──
        Card("fugitive_step", "도망자의 걸음", S, C, Rush, 1).T(CardTarget.Move, 3)
            .Desc("이동 3.", "이동 3. 기세 2.")
            .Do((e, p) => { e.MoveAlong(p.Path); if (p.Up) e.GainMomentum(2); });
        Card("crouch_low", "몸 낮추기", S, C, Rush, 1).T(CardTarget.MoveOptional, 1)
            .Desc("이동 1(선택), 방어도 3.", "이동 1(선택), 방어도 5.")
            .Do((e, p) => { e.MoveAlong(p.Path); e.GainBlock(p.V(3, 5)); });
        Card("grave_dash", "도굴꾼의 돌진", A, C, Rush, 1).T(CardTarget.Dash, 2)
            .Desc("돌진 2. 멈춘 칸 앞의 적에게 피해 4.", "돌진 2. 멈춘 칸 앞의 적에게 피해 7.")
            .Do((e, p) => { e.MoveAlong(p.Path); e.Hit(p.Target, p.V(4, 7)); });
        Card("passing_cut", "스쳐 긋기", A, C, Rush, 1).T(CardTarget.ApproachEnemy)
            .Desc("적 옆으로 이동 1 후 피해 4.", "적 옆으로 이동 1 후 피해 6.")
            .Do((e, p) => { e.MoveAlong(p.Path); e.W.SetFacing(p.Dir); e.Hit(p.Target, p.V(4, 6)); });
        Card("kick", "걷어차기", A, C, Shield, 1).T(CardTarget.Melee).Sub("밀치기")
            .Desc("근접. 피해 3, 밀치기 2.", "근접. 피해 5, 밀치기 2.")
            .Do((e, p) => { e.Hit(p.Target, p.V(3, 5)); e.Push(p.Target, p.Dir, 2); });
        Card("tower_charge", "대방패 돌진", A, C, Shield, 2).T(CardTarget.Melee).Sub("밀치기")
            .Desc("근접. 피해 8, 밀치기 1. 충돌하면 피해 3 추가.", "근접. 피해 11, 밀치기 1. 충돌하면 피해 3 추가.")
            .Do((e, p) =>
            {
                e.Hit(p.Target, p.V(8, 11));
                if (e.Push(p.Target, p.Dir, 1)) e.Pure(p.Target, 3);
            });
        Card("steady_feet", "버티는 발", S, C, Shield, 1).Sub("방어")
            .Desc("방어도 5. 버티기: 방어도 4 추가.", "방어도 7. 버티기: 방어도 4 추가.")
            .Do((e, p) => e.GainBlock(p.V(5, 7) + (e.Hold ? 4 : 0)));
        Card("shield_shove", "방패 밀어내기", S, C, Shield, 1).T(CardTarget.MeleeOptional).Sub("방어")
            .Desc("방어도 4. 인접한 적 1명 밀치기 1.", "방어도 6. 인접한 적 1명 밀치기 1.")
            .Do((e, p) => { e.GainBlock(p.V(4, 6)); if (p.Target != null) e.Push(p.Target, p.Dir, 1); });
        Card("back_to_wall", "벽 등지기", S, C, Shield, 1).Sub("방어")
            .Desc("방어도 4. 벽·장애물에 붙어 있으면 방어도 8.", "방어도 6. 벽·장애물에 붙어 있으면 방어도 11.")
            .Do((e, p) => e.GainBlock(e.WallAdjacent(e.W.PlayerCell) ? p.V(8, 11) : p.V(4, 6)));
        Card("bear_trap", "곰 덫", S, C, Trap, 1).T(CardTarget.Cell, 3).Sub("설치")
            .Desc("사거리 3 빈 칸에 함정: 피해 4 + 속박 1.", "사거리 3 빈 칸에 함정: 피해 7 + 속박 1.")
            .Do((e, p) => e.PlaceTrap(p.Cell, TrapKind.Damage, p.V(4, 7), 1));
        Card("caltrops", "마름쇠 뿌리기", S, C, Trap, 1).T(CardTarget.Cell, 2).Sub("설치")
            .Desc("사거리 2. 놓은 칸과 옆 빈 칸에 함정 2개: 각 피해 3.", "사거리 2. 놓은 칸과 옆 빈 칸에 함정 2개: 각 피해 5.")
            .Do((e, p) =>
            {
                e.PlaceTrap(p.Cell, TrapKind.Damage, p.V(3, 5));
                Vector2Int side = new Vector2Int(-p.Dir.y, p.Dir.x);
                foreach (Vector2Int c in new[] { p.Cell + side, p.Cell - side, p.Cell + p.Dir, p.Cell - p.Dir })
                    if (e.IsFree(c) && e.TrapAt(c) == null) { e.PlaceTrap(c, TrapKind.Damage, p.V(3, 5)); break; }
            });
        Card("boiling_oil", "끓는 기름", S, C, Trap, 1).T(CardTarget.Cell, 3).Sub("상태이상")
            .Desc("사거리 3 빈 칸에 함정: 출혈 4.", "사거리 3 빈 칸에 함정: 출혈 6.")
            .Do((e, p) => e.PlaceTrap(p.Cell, TrapKind.Bleed, p.V(4, 6)));
        Card("poison_dagger", "독 바른 단도", A, C, Trap, 1).T(CardTarget.Melee).Sub("상태이상")
            .Desc("근접. 피해 3, 약화 1, 출혈 2.", "근접. 피해 5, 약화 1, 출혈 2.")
            .Do((e, p) =>
            {
                e.Hit(p.Target, p.V(3, 5));
                e.AddStatus(p.Target, CardStatus.Weak, 1);
                e.AddStatus(p.Target, CardStatus.Bleed, 2);
            });
        Card("blood_etch", "핏자국 새기기", A, C, Trap, 1).T(CardTarget.Enemy, 2).Sub("상태이상")
            .Desc("사거리 2. 피해 3 + 피 표식.", "사거리 2. 피해 5 + 피 표식.")
            .Do((e, p) => { e.Hit(p.Target, p.V(3, 5)); e.AddStatus(p.Target, CardStatus.Mark, 1); });
        Card("scythe", "낫질", A, C, AreaAx, 1).T(CardTarget.Aim).Sub("고립")
            .Area((e, p) => e.Fan(e.W.PlayerCell, p.Dir))
            .Desc("부채꼴. 피해 4. 고립: 피해 2배.", "부채꼴. 피해 6. 고립: 피해 2배.")
            .Do((e, p) =>
            {
                List<ICardEnemy> hit = e.AreaTargets(p);
                foreach (ICardEnemy t in hit) e.Hit(t, p.V(4, 6) + p.Bonus, 1, p.Isolated ? 2 : 1);
            });
        Card("pike_thrust", "장창 꿰뚫기", A, C, AreaAx, 1).T(CardTarget.Aim)
            .Area((e, p) => e.Line(e.W.PlayerCell, p.Dir, 3))
            .Desc("직선 3칸. 피해 4. 고립: 취약 2.", "직선 3칸. 피해 6. 고립: 취약 2.")
            .Do((e, p) =>
            {
                List<ICardEnemy> hit = e.AreaTargets(p);
                foreach (ICardEnemy t in hit) e.Hit(t, p.V(4, 6) + p.Bonus);
                if (p.Isolated) e.AddStatus(hit[0], CardStatus.Vulnerable, 2);
            });
        Card("flail_swing", "도리깨 휘두르기", A, C, AreaAx, 2).T(CardTarget.Aim)
            .Area((e, p) => e.Ring(e.W.PlayerCell))
            .Desc("주변 8칸. 피해 6.", "주변 8칸. 피해 8.")
            .Do((e, p) => { foreach (ICardEnemy t in e.AreaTargets(p)) e.Hit(t, p.V(6, 8) + p.Bonus); });
        Card("snare_net", "올가미 그물", S, C, AreaAx, 1)
            .Area((e, p) => Diamond(e, 3), false)
            .Desc("사거리 3 안의 모든 적 당기기 1. 방어도 3.", "사거리 3 안의 모든 적 당기기 1. 방어도 5.")
            .Do((e, p) =>
            {
                List<ICardEnemy> targets = e.EnemiesIn(Diamond(e, 3));
                targets.Sort((a, b) => CardEngine.Manhattan(a.Cell, e.W.PlayerCell).CompareTo(CardEngine.Manhattan(b.Cell, e.W.PlayerCell)));
                foreach (ICardEnemy t in targets) e.Pull(t, 1);
                e.GainBlock(p.V(3, 5));
            });
        Card("splash_ooze", "튀는 점액", S, C, AreaAx, 1, 0)
            .Desc("이번 턴 다음 단일 공격이 맞힌 적의 옆에 있는 다른 적 1명에게 피해 3.",
                  "이번 턴 다음 단일 공격이 맞힌 적의 옆에 있는 다른 적 1명에게 피해 5.")
            .Do((e, p) => e.SplashDamage = p.V(3, 5));
        Card("twin_daggers", "쌍단검", A, C, Combo, 1).T(CardTarget.Melee)
            .Desc("근접. 피해 3×2.", "근접. 피해 4×2.")
            .Do((e, p) => e.Hit(p.Target, p.V(3, 4), 2));
        Card("awl_jab", "송곳 찌르기", A, C, Combo, 0).T(CardTarget.Melee)
            .Desc("근접. 피해 2×2. 첫 타에 피 표식.", "근접. 피해 3×2. 첫 타에 피 표식.")
            .Do((e, p) =>
            {
                e.Hit(p.Target, p.V(2, 3));
                e.AddStatus(p.Target, CardStatus.Mark, 1);
                e.Hit(p.Target, p.V(2, 3));
            });
        Card("hack", "난도질", A, C, Combo, 1).T(CardTarget.Melee)
            .Desc("근접. 피해 2×3.", "근접. 피해 2×4.")
            .Do((e, p) => e.Hit(p.Target, 2, p.V(3, 4)));
        Card("howl", "울부짖음", S, C, Combo, 1, 0).Sub("깡딜")
            .Desc("이번 턴 힘 +3.", "이번 턴 힘 +3.")
            .Do((e, p) => { e.TempStrength += 3; e.Sync(); });
        Card("throwing_knife", "투척 단검", A, C, Neutral, 1).T(CardTarget.Enemy, 4)
            .Desc("사거리 4. 피해 4 + 피 표식.", "사거리 4. 피해 6 + 피 표식.")
            .Do((e, p) => { e.Hit(p.Target, p.V(4, 6)); e.AddStatus(p.Target, CardStatus.Mark, 1); });
        Card("hook_chain", "갈고리 사슬", A, C, Neutral, 1).T(CardTarget.Enemy, 3)
            .Desc("사거리 3. 피해 4, 당기기 2.", "사거리 3. 피해 6, 당기기 2.")
            .Do((e, p) => { e.Hit(p.Target, p.V(4, 6)); e.Pull(p.Target, 2); });
        Card("flank", "측면 파고들기", S, C, Neutral, 1, 0).T(CardTarget.Melee)
            .If((e, p) => e.CanMove() && FlankCell(e, p.Target, out _))
            .Desc("인접한 적의 옆이나 뒤 빈 칸으로 이동. 이번 턴 그 적에게 쓰는 첫 공격 피해 2배.",
                  "인접한 적의 옆이나 뒤 빈 칸으로 이동. 이번 턴 그 적에게 쓰는 첫 공격 피해 2배.")
            .Do((e, p) =>
            {
                if (!FlankCell(e, p.Target, out Vector2Int cell)) return;
                e.MoveTo(cell);
                e.W.SetFacing(CardEngine.DirTowards(cell, p.Target.Cell));
                e.FlankTarget = p.Target;
            });

        // ── 특수 (43) ──
        Card("rat_steps", "쥐의 발걸음", P, U, Rush, 1, 0)
            .Desc("파워. 매 턴 처음 이동할 때 기세 +2.", "파워. 매 턴 처음 이동할 때 기세 +2.")
            .Do((e, p) => e.AddPower("rat_steps", 2));
        Card("reckless_charge", "무모한 돌격", A, U, Rush, 2).T(CardTarget.Dash, 3)
            .Desc("돌진 3. 피해 6 + 기세×2. 기세를 모두 소모.", "돌진 3. 피해 6 + 기세×3. 기세를 모두 소모.")
            .Do((e, p) =>
            {
                e.MoveAlong(p.Path);
                int damage = 6 + e.Momentum * p.V(2, 3);
                e.Momentum = 0;
                e.Hit(p.Target, damage);
            });
        Card("bloody_footprints", "피 묻은 발자국", S, U, Rush, 1).T(CardTarget.Move, 2)
            .Desc("이동 2. 지나온 칸에 인접한 적에게 피해 2.", "이동 2. 지나온 칸에 인접한 적에게 피해 3.")
            .Do((e, p) =>
            {
                var cells = new List<Vector2Int> { e.W.PlayerCell };
                cells.AddRange(p.Path);
                e.MoveAlong(p.Path);
                var done = new List<ICardEnemy>();
                foreach (Vector2Int c in cells)
                foreach (ICardEnemy t in e.AliveEnemies())
                    if (!done.Contains(t) && e.AdjacentTo(t, c)) { done.Add(t); e.Pure(t, p.V(2, 3)); }
            });
        Card("check_exit", "퇴로 확인", S, U, Rush, 1)
            .Desc("기세 3. 카드 1장 드로우.", "기세 5. 카드 1장 드로우.")
            .Do((e, p) => { e.GainMomentum(p.V(3, 5)); e.W.Draw(1); });
        Card("quick_hands", "날랜 손버릇", S, U, Rush, 1, 0)
            .Desc("이번 턴 이동할 때마다 카드 1장 드로우 (최대 3장).", "이번 턴 이동할 때마다 카드 1장 드로우 (최대 3장).")
            .Do((e, p) => e.QuickHandsLeft = 3);
        Card("drive_back", "몰아붙이기", A, U, Shield, 2).T(CardTarget.Melee).Sub("밀치기")
            .Desc("근접. 피해 6, 밀치기 3. 이 카드의 충돌 피해 2배.", "근접. 피해 9, 밀치기 3. 이 카드의 충돌 피해 2배.")
            .Do((e, p) => { e.Hit(p.Target, p.V(6, 9)); e.Push(p.Target, p.Dir, 3, 2); });
        Card("wall_slam", "벽에 처박기", A, U, Shield, 1).T(CardTarget.Melee).Sub("밀치기")
            .Desc("근접. 피해 6. 대상이 벽·장애물에 붙어 있으면 12.", "근접. 피해 8. 대상이 벽·장애물에 붙어 있으면 15.")
            .Do((e, p) => e.Hit(p.Target, e.WallAdjacent(p.Target.Cell) ? p.V(12, 15) : p.V(6, 8)));
        Card("riposte_stance", "되받아치기 자세", P, U, Shield, 1).Sub("밀치기")
            .Desc("파워. 적이 밀리거나 당겨질 때마다 방어도 +2.", "파워. 적이 밀리거나 당겨질 때마다 방어도 +3.")
            .Do((e, p) => e.AddPower("riposte_stance", p.V(2, 3)));
        Card("rock_throw", "돌덩이 투척", A, U, Shield, 1).T(CardTarget.Aim).Sub("밀치기")
            .Area((e, p) => e.Line(e.W.PlayerCell, p.Dir, 4, false), false)
            .If((e, p) => e.FirstInLine(e.W.PlayerCell, p.Dir, 4, out _) != null)
            .Desc("직선 4칸의 첫 적에게 피해 6. 대상이 벽·장애물에 붙어 있으면 12.",
                  "직선 4칸의 첫 적에게 피해 8. 대상이 벽·장애물에 붙어 있으면 16.")
            .Do((e, p) =>
            {
                ICardEnemy t = e.FirstInLine(e.W.PlayerCell, p.Dir, 4, out Vector2Int cell);
                if (t == null) return;
                p.Target = t;
                e.Hit(t, e.WallAdjacent(t.Cell) ? p.V(12, 16) : p.V(6, 8));
            });
        Card("salvage", "잔해 수거", S, U, Shield, 0).Sub("밀치기")
            .If((e, p) => e.CollidedThisTurn)
            .Desc("이번 턴에 충돌을 일으켰다면 카드 2장 드로우.", "이번 턴에 충돌을 일으켰다면 카드 3장 드로우.")
            .Do((e, p) => e.W.Draw(p.V(2, 3)));
        Card("shield_edge", "방패 모서리", A, U, Shield, 1).T(CardTarget.Melee).Sub("방어")
            .Desc("근접. 현재 방어도만큼 피해, 밀치기 1.", "근접. 현재 방어도+3 만큼 피해, 밀치기 1.")
            .Do((e, p) => { e.Hit(p.Target, e.W.Block + p.V(0, 3)); e.Push(p.Target, p.Dir, 1); });
        Card("dig_trench", "참호 파기", S, U, Shield, 2).Sub("방어")
            .Desc("방어도 12. 버티기: 그중 6은 다음 턴까지 유지.", "방어도 16. 버티기: 그중 6은 다음 턴까지 유지.")
            .Do((e, p) =>
            {
                int total = p.V(12, 16);
                if (e.Hold && e.Power("rust_wall") <= 0)
                {
                    e.W.AddBlock(total - 6, 1);
                    e.W.AddBlock(6, 2);
                }
                else e.GainBlock(total);
            });
        Card("still_breath", "제자리 호흡", S, U, Shield, 0).Sub("방어")
            .If((e, p) => e.Hold)
            .Desc("버티기: 이번 턴에 이동하지 않았다면 행동 자원 +1.", "버티기: 이번 턴에 이동하지 않았다면 행동 자원 +1, 방어도 3.")
            .Do((e, p) => { e.W.GainEnergy(1); if (p.Up) e.GainBlock(3); });
        Card("trapper_hand", "덫사냥꾼의 손", P, U, Trap, 1, 0).Sub("설치")
            .Desc("파워. 함정 피해 +3.", "파워. 함정 피해 +3.")
            .Do((e, p) => e.AddPower("trapper_hand", 3));
        Card("bait_meat", "미끼 고기", S, U, Trap, 1, 0).T(CardTarget.Enemy, 4).Sub("설치")
            .Desc("사거리 4. 당기기 3. 대상이 함정을 밟으면 카드 1장 드로우.", "사거리 4. 당기기 3. 대상이 함정을 밟으면 카드 1장 드로우.")
            .Do((e, p) => { if (e.Pull(p.Target, 3)) e.W.Draw(1); });
        Card("powder_keg", "화약 통", S, U, Trap, 2).T(CardTarget.Cell, 3).Sub("설치")
            .Desc("사거리 3 빈 칸에 함정: 밟거나 범위 공격에 맞으면 주변 8칸에 피해 10.",
                  "사거리 3 빈 칸에 함정: 밟거나 범위 공격에 맞으면 주변 8칸에 피해 14.")
            .Do((e, p) => e.PlaceTrap(p.Cell, TrapKind.Powder, p.V(10, 14)));
        Card("gouge_wound", "상처 후벼파기", A, U, Trap, 1).T(CardTarget.Melee).Sub("상태이상")
            .Desc("근접. 피해 4. 대상의 상태이상 종류마다 피해 +4.", "근접. 피해 4. 대상의 상태이상 종류마다 피해 +5.")
            .Do((e, p) => e.Hit(p.Target, 4 + e.StatusKinds(p.Target) * p.V(4, 5)));
        Card("plague_dust", "역병 가루", S, U, Trap, 1).T(CardTarget.AreaCell, 2).Sub("상태이상")
            .Area((e, p) => e.Cross(p.Drop, true, false), false)
            .Desc("사거리 2, 십자. 범위 안 적에게 취약 1, 약화 1.", "사거리 2, 십자. 범위 안 적에게 취약 2, 약화 2.")
            .Do((e, p) =>
            {
                foreach (ICardEnemy t in e.EnemiesIn(e.Cross(p.Drop, true, false)))
                {
                    e.AddStatus(t, CardStatus.Vulnerable, p.V(1, 2));
                    e.AddStatus(t, CardStatus.Weak, p.V(1, 2));
                }
            });
        Card("sticky_throw", "끈적이 투척", S, U, Trap, 1).T(CardTarget.AreaCell, 3).Sub("상태이상")
            .Area((e, p) => e.Square2(p.Drop), false)
            .Desc("사거리 3, 2×2. 범위 안 적에게 속박 1.", "사거리 3, 2×2. 범위 안 적에게 속박 1, 약화 1.")
            .Do((e, p) =>
            {
                foreach (ICardEnemy t in e.EnemiesIn(e.Square2(p.Drop)))
                {
                    e.AddStatus(t, CardStatus.Root, 1);
                    if (p.Up) e.AddStatus(t, CardStatus.Weak, 1);
                }
            });
        Card("blood_brand", "핏빛 낙인", S, U, Trap, 0).T(CardTarget.Enemy, 4).Sub("상태이상")
            .Desc("사거리 4. 피 표식. 카드 1장 드로우.", "사거리 4. 피 표식. 카드 1장 드로우. 방어도 3.")
            .Do((e, p) => { e.AddStatus(p.Target, CardStatus.Mark, 1); e.W.Draw(1); if (p.Up) e.GainBlock(3); });
        Card("mark_transfer", "핏자국 전이", S, U, Trap, 0).T(CardTarget.Enemy, 2, 3).Sub("상태이상")
            .If((e, p) => p.Target.GetStatus(CardStatus.Mark) > 0 && MarkNeighbor(e, p.Target) != null)
            .Desc("사거리 2의 표식 있는 적. 그 피 표식을 옆의 다른 적에게 옮기고 카드 1장 드로우.",
                  "사거리 3의 표식 있는 적. 그 피 표식을 옆의 다른 적에게 옮기고 카드 1장 드로우.")
            .Do((e, p) =>
            {
                ICardEnemy other = MarkNeighbor(e, p.Target);
                int left = p.Target.GetStatus(CardStatus.Mark);
                p.Target.SetStatus(CardStatus.Mark, 0);
                if (other != null) other.SetStatus(CardStatus.Mark, left);
                e.W.Draw(1);
            });
        Card("make_straggler", "낙오자 만들기", A, U, AreaAx, 1).T(CardTarget.Melee).Sub("고립")
            .Desc("근접. 피해 5, 밀치기 2. 밀린 적 주변 8칸에 다른 적이 없으면 약화 1.",
                  "근접. 피해 7, 밀치기 2. 밀린 적 주변 8칸에 다른 적이 없으면 약화 1.")
            .Do((e, p) =>
            {
                e.Hit(p.Target, p.V(5, 7));
                e.Push(p.Target, p.Dir, 2);
                if (!p.Target.Alive) return;
                List<ICardEnemy> near = e.EnemiesIn(e.Ring(p.Target.Cell, false));
                near.Remove(p.Target);
                if (near.Count == 0) e.AddStatus(p.Target, CardStatus.Weak, 1);
            });
        Card("straggler_hunter", "낙오자 사냥꾼", P, U, AreaAx, 1, 0).Sub("고립")
            .Desc("파워. 고립이 발동할 때마다 대상에게 취약 1과 피 표식.", "파워. 고립이 발동할 때마다 대상에게 취약 1과 피 표식.")
            .Do((e, p) => e.AddPower("straggler_hunter", 1));
        Card("condense_ooze", "점액 응축", S, U, AreaAx, 0).Sub("고립")
            .Desc("이번 턴 다음 범위 공격이 대상 1명으로 줄고 피해 +5. 고립으로 판정.",
                  "이번 턴 다음 범위 공격이 대상 1명으로 줄고 피해 +8. 고립으로 판정.")
            .Do((e, p) => e.CondenseBonus = p.V(5, 8));
        Card("mace_slam", "철퇴 내리찍기", A, U, AreaAx, 1).T(CardTarget.Aim)
            .Area((e, p) => e.Cross(e.W.PlayerCell, false))
            .Desc("십자. 피해 4. 맞은 적 1명당 방어도 2.", "십자. 피해 6. 맞은 적 1명당 방어도 2.")
            .Do((e, p) =>
            {
                List<ICardEnemy> hit = e.AreaTargets(p);
                foreach (ICardEnemy t in hit) e.Hit(t, p.V(4, 6) + p.Bonus);
                e.GainBlock(hit.Count * 2);
            });
        Card("halberd_thrust", "미늘창 찌르기", A, U, AreaAx, 2).T(CardTarget.Aim)
            .Area((e, p) => e.Line(e.W.PlayerCell, p.Dir, 4))
            .Desc("직선 4칸. 피해 8, 밀치기 1.", "직선 4칸. 피해 11, 밀치기 1.")
            .Do((e, p) =>
            {
                List<ICardEnemy> hit = e.AreaTargets(p);
                foreach (ICardEnemy t in hit) e.Hit(t, p.V(8, 11) + p.Bonus);
                Vector2Int origin = e.W.PlayerCell;
                hit.Sort((a, b) => CardEngine.Manhattan(b.Cell, origin).CompareTo(CardEngine.Manhattan(a.Cell, origin)));
                foreach (ICardEnemy t in hit) e.Push(t, p.Dir, 1);
            });
        Card("slaughter_order", "도살장의 질서", P, U, AreaAx, 2, 1)
            .Desc("파워. 범위 공격이 적을 2명 이상 맞히면 카드 1장 드로우 (턴당 1회).",
                  "파워. 범위 공격이 적을 2명 이상 맞히면 카드 1장 드로우 (턴당 1회).")
            .Do((e, p) => e.AddPower("slaughter_order", 1));
        Card("swollen_flesh", "부풀어 오른 살", S, U, AreaAx, 1, 0)
            .Desc("이번 턴 범위 공격의 범위 1칸 확장 (직선 +1칸, 주변 8칸 → 5×5).",
                  "이번 턴 범위 공격의 범위 1칸 확장 (직선 +1칸, 주변 8칸 → 5×5).")
            .Do((e, p) => e.Enlarged = true);
        Card("callus", "굳은살", P, U, Combo, 1).Sub("깡딜")
            .Desc("파워. 힘 +2.", "파워. 힘 +3.")
            .Do((e, p) => { e.Strength += p.V(2, 3); e.Sync(); });
        Card("blood_oath", "피의 맹세", S, U, Combo, 0).Sub("깡딜")
            .If((e, p) => e.W.PlayerHp > 4)
            .Desc("체력 4를 잃고 이번 턴 힘 +4.", "체력 4를 잃고 이번 턴 힘 +6.")
            .Do((e, p) => { e.W.LoseHp(4); e.TempStrength += p.V(4, 6); e.Sync(); });
        Card("grudge", "원한 쌓기", A, U, Combo, 1).T(CardTarget.Melee).Sub("깡딜")
            .Desc("근접. 피해 5. 이번 전투에서 쓸 때마다 이 카드 피해 +3.", "근접. 피해 7. 이번 전투에서 쓸 때마다 이 카드 피해 +3.")
            .Do((e, p) => e.Hit(p.Target, p.V(5, 7) + 3 * e.UseCount("grudge")));
        Card("frenzy", "광란", A, U, Combo, 2).T(CardTarget.Melee)
            .Desc("근접. 피해 3×4.", "근접. 피해 4×4.")
            .Do((e, p) => e.Hit(p.Target, p.V(3, 4), 4));
        Card("no_respite", "숨 돌릴 틈 없이", S, U, Combo, 1, 0)
            .Desc("이번 턴 다음 공격 카드를 한 번 더 사용.", "이번 턴 다음 공격 카드를 한 번 더 사용.")
            .Do((e, p) => e.RepeatAttacks++);
        Card("blood_step", "핏자국 밟기", S, U, Combo, 0).T(CardTarget.MarkedEnemy)
            .Desc("피 표식이 있는 적 옆 빈 칸으로 이동 (거리 무관).", "피 표식이 있는 적 옆 빈 칸으로 이동 (거리 무관). 방어도 3.")
            .Do((e, p) =>
            {
                if (p.Cell != e.W.PlayerCell) e.MoveTo(p.Cell);
                e.W.SetFacing(CardEngine.DirTowards(e.W.PlayerCell, e.NearestOccupied(p.Target, e.W.PlayerCell)));
                if (p.Up) e.GainBlock(3);
            });
        Card("leech", "피 빨기", A, U, Combo, 1).T(CardTarget.Melee)
            .Desc("근접. 피해 5. 피 표식이 있으면 표식을 지우고 입힌 피해만큼 회복.",
                  "근접. 피해 7. 피 표식이 있으면 표식을 지우고 입힌 피해만큼 회복.")
            .Do((e, p) =>
            {
                bool marked = p.Target.GetStatus(CardStatus.Mark) > 0;
                int dealt = e.Hit(p.Target, p.V(5, 7));
                if (!marked) return;
                if (p.Target.Alive) p.Target.SetStatus(CardStatus.Mark, 0);
                e.W.Heal(dealt);
            });
        Card("catch_breath", "숨 고르기", S, U, Neutral, 0)
            .Desc("카드 1장 드로우.", "카드 1장 드로우. 방어도 3.")
            .Do((e, p) => { e.W.Draw(1); if (p.Up) e.GainBlock(3); });
        Card("hunker_down", "웅크리기", S, U, Neutral, 1)
            .Desc("방어도 8. 이번 턴 이동 불가.", "방어도 11. 이번 턴 이동 불가.")
            .Do((e, p) => { e.GainBlock(p.V(8, 11)); e.CantMoveThisTurn = true; });
        Card("backstab", "뒷통수 치기", A, U, Neutral, 1).T(CardTarget.Melee)
            .Desc("근접. 피해 7. 적이 바라보는 방향의 반대편(등 뒤)에서 쓰면 14.",
                  "근접. 피해 9. 적이 바라보는 방향의 반대편(등 뒤)에서 쓰면 18.")
            .Do((e, p) =>
            {
                bool behind = e.W.PlayerCell == p.Target.Cell - p.Target.Facing;
                e.Hit(p.Target, behind ? p.V(14, 18) : p.V(7, 9));
            });
        Card("ash_throw", "잿가루 뿌리기", S, U, Neutral, 1)
            .Area((e, p) => e.Ring(e.W.PlayerCell, false), false)
            .Desc("방어도 6. 주변 8칸의 적에게 약화 1.", "방어도 9. 주변 8칸의 적에게 약화 1.")
            .Do((e, p) =>
            {
                e.GainBlock(p.V(6, 9));
                foreach (ICardEnemy t in e.EnemiesIn(e.Ring(e.W.PlayerCell, false))) e.AddStatus(t, CardStatus.Weak, 1);
            });
        Card("smell_of_gold", "금 냄새", S, U, Neutral, 1).Ex(true, false)
            .Desc("카드 3장 드로우 후 1장 버림. 소멸.", "카드 3장 드로우 후 1장 버림.")
            .Do((e, p) => { e.W.Draw(3); e.W.ChooseDiscard(1); });
        Card("switcheroo", "자리 바꿔치기", S, U, Neutral, 0).T(CardTarget.Enemy, 3)
            .If((e, p) => !p.Target.Immovable && e.CanMove())
            .Desc("사거리 3의 적 1명과 자리를 바꿈.", "사거리 3의 적 1명과 자리를 바꿈. 방어도 4.")
            .Do((e, p) =>
            {
                Vector2Int mine = e.W.PlayerCell;
                Vector2Int theirs = p.Target.Cell;
                p.Target.Place(mine);
                e.MoveTo(theirs);
                e.OnEnemyEntered(p.Target);
                if (p.Up) e.GainBlock(4);
            });
        Card("flight_instinct", "도주 본능", S, U, Neutral, 0).T(CardTarget.Move, 2, 3)
            .Desc("이동 2. 손패 1장을 버림.", "이동 3. 손패 1장을 버림.")
            .Do((e, p) => { e.MoveAlong(p.Path); if (e.W.HandCount > 0) e.W.ChooseDiscard(1); });
        Card("borrowed_breath", "빚진 숨", S, U, Neutral, 0)
            .Desc("행동 자원 +2. 다음 턴 행동 자원 −1.", "행동 자원 +2. 다음 턴 행동 자원 −1. 카드 1장 드로우.")
            .Do((e, p) => { e.W.GainEnergy(2); e.W.AddEnergyDebt(1); if (p.Up) e.W.Draw(1); });

        // ── 희귀 (11) ──
        Card("hunted_blade", "쫓기는 자의 칼날", P, R, Rush, 2)
            .Desc("파워. 이동한 칸마다 가장 가까운 적에게 피해 2.", "파워. 이동한 칸마다 가장 가까운 적에게 피해 3.")
            .Do((e, p) => e.AddPower("hunted_blade", p.V(2, 3)));
        Card("mad_dash", "광기의 질주", A, R, Rush, 3, 2).T(CardTarget.Move, 6).Ex()
            .Desc("이동 6. 지나간 칸에 인접한 모든 적에게 (이동한 칸×2) 피해. 소멸.",
                  "이동 6. 지나간 칸에 인접한 모든 적에게 (이동한 칸×2) 피해. 소멸.")
            .Do((e, p) =>
            {
                var cells = new List<Vector2Int> { e.W.PlayerCell };
                cells.AddRange(p.Path);
                int damage = p.Path.Count * 2;
                e.MoveAlong(p.Path);
                var done = new List<ICardEnemy>();
                foreach (Vector2Int c in cells)
                foreach (ICardEnemy t in e.AliveEnemies())
                    if (!done.Contains(t) && e.AdjacentTo(t, c)) done.Add(t);
                foreach (ICardEnemy t in done) e.Hit(t, damage);
            });
        Card("siege_ram", "공성 망치", P, R, Shield, 2, 1).Sub("밀치기")
            .Desc("파워. 충돌 피해 3 → 8.", "파워. 충돌 피해 3 → 8.")
            .Do((e, p) => e.AddPower("siege_ram", 1));
        Card("rusted_rampart", "녹슨 성벽", P, R, Shield, 2, 1).Sub("방어")
            .Desc("파워. 턴이 바뀌어도 방어도가 사라지지 않음.", "파워. 턴이 바뀌어도 방어도가 사라지지 않음.")
            .Do((e, p) => { e.AddPower("rust_wall", 1); e.W.MakeBlockPermanent(); });
        Card("tripwire", "덫줄 당기기", S, R, Trap, 1).Ex(true, false).Sub("설치")
            .If((e, p) => e.Traps.Count > 0)
            .Desc("모든 함정을 즉시 터뜨림: 각 함정 주변 8칸에 그 함정의 효과. 소멸.",
                  "모든 함정을 즉시 터뜨림: 각 함정 주변 8칸에 그 함정의 효과.")
            .Do((e, p) => e.DetonateAll());
        Card("torturer", "고문관의 손길", P, R, Trap, 2, 1).Sub("상태이상")
            .Desc("파워. 적이 상태이상을 얻을 때마다 그 적에게 피해 3.", "파워. 적이 상태이상을 얻을 때마다 그 적에게 피해 3.")
            .Do((e, p) => e.AddPower("torturer", 3));
        Card("executioners_circle", "처형인의 원", A, R, AreaAx, 2).T(CardTarget.Aim).Sub("고립")
            .Area((e, p) => e.Ring(e.W.PlayerCell))
            .Desc("주변 8칸. 피해 6. 고립: 피해 4배.", "주변 8칸. 피해 8. 고립: 피해 4배.")
            .Do((e, p) =>
            {
                List<ICardEnemy> hit = e.AreaTargets(p);
                foreach (ICardEnemy t in hit) e.Hit(t, p.V(6, 8) + p.Bonus, 1, p.Isolated ? 4 : 1);
            });
        Card("beast_blood", "짐승의 피", P, R, Combo, 3, 2).Sub("깡딜")
            .Desc("파워. 매 턴 시작에 힘 +2.", "파워. 매 턴 시작에 힘 +2.")
            .Do((e, p) => e.AddPower("beast_blood", 2));
        XCard("thousand_cuts", "천 번의 칼질", A, R, Combo).T(CardTarget.Melee)
            .Desc("근접. 남은 행동 자원 X를 모두 쓰고 피해 3을 X×2번.", "근접. 남은 행동 자원 X를 모두 쓰고 피해 3을 X×2+1번.")
            .Do((e, p) => e.Hit(p.Target, 3, p.X * 2 + (p.Up ? 1 : 0)));
        Card("grave_instinct", "도굴꾼의 직감", S, R, Neutral, 1, 0).Ex()
            .Desc("뽑기 더미에서 원하는 카드 1장을 손으로. 소멸.", "뽑기 더미에서 원하는 카드 1장을 손으로. 소멸.")
            .Do((e, p) => e.W.ChooseFromDrawPile());
        Card("last_coin", "마지막 금화", S, R, Neutral, 1, 0).Ex()
            .Desc("행동 자원 2 회복. 소멸.", "행동 자원 2 회복. 소멸.")
            .Do((e, p) => e.W.GainEnergy(2));
    }

    // ───────────────────────── 카드 도우미 ─────────────────────────

    private static List<Vector2Int> Diamond(CardEngine e, int range)
    {
        var cells = new List<Vector2Int>();
        Vector2Int p = e.W.PlayerCell;
        for (int dx = -range; dx <= range; dx++)
        for (int dy = -range; dy <= range; dy++)
        {
            var c = new Vector2Int(p.x + dx, p.y + dy);
            if (c != p && Math.Abs(dx) + Math.Abs(dy) <= range && e.W.InBounds(c)) cells.Add(c);
        }
        return cells;
    }

    /// <summary>측면 파고들기: 적의 등 뒤 → 옆 순서로 빈 칸</summary>
    private static bool FlankCell(CardEngine e, ICardEnemy target, out Vector2Int cell)
    {
        cell = default;
        if (target == null) return false;
        Vector2Int f = target.Facing == Vector2Int.zero ? Vector2Int.down : target.Facing;
        Vector2Int side = new Vector2Int(-f.y, f.x);
        Vector2Int p = e.W.PlayerCell;
        Vector2Int[] options = { target.Cell - f, target.Cell + side, target.Cell - side };
        int best = int.MaxValue;
        for (int i = 0; i < options.Length; i++)
        {
            Vector2Int c = options[i];
            if (!e.IsFree(c)) continue;
            int score = i * 10 + CardEngine.Manhattan(c, p);
            if (score < best) { best = score; cell = c; }
        }
        return best != int.MaxValue;
    }

    private static ICardEnemy MarkNeighbor(CardEngine e, ICardEnemy from)
    {
        foreach (ICardEnemy other in e.AliveEnemies())
        {
            if (other == from) continue;
            foreach (Vector2Int d in CardEngine.Dirs4)
                if (from.Occupies(other.Cell + d)) return other;
        }
        return null;
    }
}
