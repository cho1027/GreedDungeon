using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 2·3챕터 몬스터 행동 공통 (기획서: 제2스테이지 대왕 슬라임 / 제3스테이지 피구더기).
// 1챕터 행동(Ch1AttackAction, Ch1LineAttack, Ch1AreaAttack ...)을 그대로 상속해서 쓰고,
// 기획서에 새로 나온 효과만 여기 모았다.
//  - 산성 지대 / 혈액 지대 남기기 (공격 범위 전체 또는 마지막 칸)
//  - 점착(이동 비용 +1) / 기생 표식(턴 종료 피해) 부여
//  - 끌어당기기 (점착 슬라임 점액 사슬)
//  - 혈액 지대 위에서 피해 증가 (피구더기)
//  - 피해의 일부만 흡혈 (피구더기 포식 50%)
// 메뉴 GreedDungeon → 2·3챕터 몬스터 만들기 를 누르면 기획서 수치로 전부 자동 생성된다.

/// <summary>공격이 맞았을 때/끝났을 때 추가로 일어나는 일 (행동 에셋마다 설정)</summary>
[Serializable]
public class Ch23HitExtras
{
    [Header("바닥 지대")]
    [Tooltip("공격 범위에 남길 지대 (None = 없음)")]
    public HazardZoneKind zone = HazardZoneKind.None;
    [Min(0)] public int zoneTurns = 2;
    [Min(0)] public int zoneDamage = 2;
    [Tooltip("켜면 공격 경로의 마지막 칸에만 지대를 남긴다 (산성 탄환)")]
    public bool zoneOnlyLastCell = false;

    [Header("적중 시 상태 이상")]
    [Tooltip("점착: 이동에 필요한 행동 비용 +1 (턴 수)")]
    [Min(0)] public int stickyTurns = 0;
    [Tooltip("기생 표식: 플레이어 턴 종료마다 피해 (턴 수)")]
    [Min(0)] public int markTurns = 0;
    [Min(0)] public int markDamage = 2;

    [Header("특수")]
    [Tooltip("맞으면 플레이어를 이 적 쪽으로 끌어당기는 칸 수 (벽/몬스터에 막히면 멈춤)")]
    [Min(0)] public int pullCells = 0;
    [Tooltip("이 적이 혈액 지대 위에 있으면 피해 +N")]
    [Min(0)] public int bonusOnBloodZone = 0;
    [Tooltip("체력에 들어간 피해 중 이 비율만큼 회복 (0 = 없음, 0.5 = 50%, 1 = 전부)")]
    [Range(0f, 1f)] public float lifeStealRatio = 0f;
}

/// <summary>2·3챕터 행동들이 같이 쓰는 계산</summary>
public static class Ch23
{
    private const string PullKey = "Ch23PullPending";

    /// <summary>Ch1Summon 과 같은 키 (KillMinionsOnDeath 의 '소환한 몬스터만' 이 그대로 동작)</summary>
    public const string SummonKey = "Ch1Summoned";

    // ───────────────────────── 거리 ─────────────────────────

    /// <summary>대각선 포함 거리 (주변 3x3 = 1). 같은 방이 아니면 -1</summary>
    public static int Chebyshev(EnemyController e)
    {
        if (!e.IsPlayerInRoom) return -1;
        Vector2Int d = e.Player.Cell - e.Cell;
        return Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y));
    }

    public static bool PlayerHas(EnemyController e, StatusType type)
    {
        if (e.Player == null) return false;
        StatusEffectHolder s = e.Player.GetComponent<StatusEffectHolder>();
        return s != null && s.Has(type);
    }

    // ───────────────────────── 범위 ─────────────────────────

    /// <summary>
    /// 움직이지 않는 벽인지 (바닥 밖, 벽 타일, RoomData 의 장애물). 몬스터가 서 있는 칸은 벽이 아니다.
    /// 지연 공격은 바닥에 남는 경고라서, 몬스터 칸도 포함해야 그 몬스터가 비켜선 뒤에도 안전지대가 생기지 않는다.
    /// </summary>
    public static bool IsStaticWall(DungeonRoom room, Vector2Int cell)
    {
        if (room == null) return true;
        RoomGrid grid = room.Grid;
        if (!grid.InBounds(cell) || !grid.IsTerrainWalkable(cell)) return true;
        foreach (SpawnedEntity s in room.Spawned)
            if (s != null && s.Entry != null && s.Entry.kind == RoomSpawnKind.Obstacle && s.Entry.blocksMovement && s.Cell == cell)
                return true;
        return false;
    }

    /// <summary>지연 공격 범위: 사각형/십자에서 벽·장애물만 빼고 몬스터 칸은 남긴다</summary>
    public static void AddDelayedArea(DungeonRoom room, Vector2Int center, int radius, bool cross, bool includeCenter,
                                      List<Vector2Int> result)
    {
        RoomGrid grid = room.Grid;
        var raw = new List<Vector2Int>();
        if (cross)
        {
            if (includeCenter) raw.Add(center);
            foreach (Vector2Int dir in EnemyPathfinding.FourDirections)
            {
                for (int i = 1; i <= radius; i++)
                {
                    Vector2Int c = center + dir * i;
                    if (IsStaticWall(room, c)) break; // 벽 뒤로는 번지지 않는다
                    raw.Add(c);
                }
            }
        }
        else
        {
            Ch1.AddSquare(grid, center, radius, includeCenter, false, false, raw);
        }

        foreach (Vector2Int c in raw)
            if (!IsStaticWall(room, c) && !result.Contains(c)) result.Add(c);
    }

    /// <summary>center 에서 상하좌우로 n 칸 (십자). stopAtObstacles 면 막힌 칸에서 그 방향은 멈춘다</summary>
    public static void AddCross(RoomGrid grid, Vector2Int center, int n, bool includeCenter, bool stopAtObstacles,
                                List<Vector2Int> result)
    {
        if (includeCenter && grid.InBounds(center) && !result.Contains(center)) result.Add(center);
        foreach (Vector2Int dir in EnemyPathfinding.FourDirections)
            Ch1.AddLine(grid, center, dir, 1, n, stopAtObstacles, result);
    }

    /// <summary>
    /// 전방 부채꼴 (length 칸). 줄마다 폭: 1칸째 3, 2칸째 3, 3칸째 5, 4칸째 5 ...
    /// 막힌 칸(장애물, 다른 몬스터)은 빠진다.
    /// </summary>
    public static void AddCone(RoomGrid grid, Vector2Int origin, Vector2Int dir, int length, List<Vector2Int> result)
    {
        Vector2Int side = new Vector2Int(-dir.y, dir.x);
        for (int d = 1; d <= length; d++)
        {
            int half = (d + 1) / 2;
            for (int k = -half; k <= half; k++)
            {
                Vector2Int c = origin + dir * d + side * k;
                if (!grid.InBounds(c) || !grid.IsWalkable(c) || result.Contains(c)) continue;
                result.Add(c);
            }
        }
    }

    /// <summary>center 주변의 빈 칸 (상하좌우 먼저, 그다음 대각선). 플레이어 칸, 막힌 칸 제외</summary>
    public static List<Vector2Int> FreeNeighbors(DungeonRoom room, Vector2Int center, GridPlayer player)
    {
        var result = new List<Vector2Int>();
        if (room == null) return result;

        RoomGrid grid = room.Grid;
        PlayerHealth ph = player != null ? player.GetComponent<PlayerHealth>() : null;
        Vector2Int[] order =
        {
            Vector2Int.up, Vector2Int.down, Vector2Int.right, Vector2Int.left,
            new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1)
        };

        foreach (Vector2Int d in order)
        {
            Vector2Int c = center + d;
            if (!grid.InBounds(c) || !grid.IsWalkable(c)) continue;
            if (player != null && player.CurrentRoom == grid && player.Cell == c) continue;
            if (ph != null && ph.CardState != null && ph.CardState.Occupies(c)) continue;
            result.Add(c);
        }
        return result;
    }

    /// <summary>방에 몬스터를 만들고 바로 첫 행동을 예고하게 한다 (이번 적 턴에는 행동하지 않는다)</summary>
    public static GameObject SpawnMinion(DungeonRoom room, GameObject prefab, Vector2Int cell, BattleTurnManager manager, float fill)
    {
        GameObject go = RoomSpawnUtil.SpawnMonster(room, prefab, cell, fill);
        if (go == null) return null;

        if (manager != null)
            foreach (IEnemyCombatListener l in go.GetComponentsInChildren<IEnemyCombatListener>())
                l.OnCombatStarted(manager);
        return go;
    }

    /// <summary>이 적이 소환해서 아직 살아 있는 몬스터 목록 (Ch1Summon 과 공유)</summary>
    public static List<GameObject> Summoned(EnemyController enemy)
    {
        if (!enemy.Memory.TryGetValue(SummonKey, out object o) || !(o is List<GameObject> list))
        {
            list = new List<GameObject>();
            enemy.Memory[SummonKey] = list;
        }
        list.RemoveAll(g => g == null || !g.activeInHierarchy);
        return list;
    }

    // ───────────────────────── 추가 효과 ─────────────────────────

    /// <summary>혈액 지대 위면 추가 피해</summary>
    public static int BloodBonus(EnemyController e, Ch23HitExtras x)
    {
        if (x == null || x.bonusOnBloodZone <= 0 || e.Room == null) return 0;
        HazardZones zones = HazardZones.Find(e.Room);
        return zones != null && zones.IsZone(e.Cell, HazardZoneKind.Blood) ? x.bonusOnBloodZone : 0;
    }

    /// <summary>맞힌 직후: 상태 이상, 흡혈, 끌어당기기 예약</summary>
    public static void OnHit(EnemyController e, Ch23HitExtras x, DamageResult result)
    {
        if (x == null) return;

        GridPlayer player = e.Player;
        if (player != null)
        {
            StatusEffectHolder s = StatusEffectHolder.GetOrAdd(player.gameObject);
            if (x.stickyTurns > 0) s.Apply(StatusType.Sticky, x.stickyTurns);
            if (x.markTurns > 0) s.Apply(StatusType.ParasiteMark, x.markTurns, x.markDamage); // 중복 적용 X (Refresh)
        }

        if (x.lifeStealRatio > 0f && result.HealthLost > 0 && e.Health != null)
        {
            int heal = Mathf.FloorToInt(result.HealthLost * x.lifeStealRatio + 0.0001f);
            if (heal > 0) e.Health.Heal(heal);
        }

        if (x.pullCells > 0) e.Memory[PullKey] = true;
    }

    /// <summary>공격이 끝난 뒤: 바닥 지대, 끌어당기기</summary>
    public static IEnumerator AfterAttack(EnemyController e, EnemyIntent intent, Ch23HitExtras x)
    {
        if (x == null || e.Room == null) yield break;

        if (x.zone != HazardZoneKind.None && x.zoneTurns > 0 && intent.Cells.Count > 0)
        {
            HazardZones zones = HazardZones.Get(e.Room);
            if (x.zoneOnlyLastCell)
                zones.AddZone(intent.Cells[intent.Cells.Count - 1], x.zoneTurns, x.zoneDamage, x.zone);
            else
                foreach (Vector2Int c in intent.Cells) zones.AddZone(c, x.zoneTurns, x.zoneDamage, x.zone);
        }

        if (x.pullCells > 0 && e.Memory.TryGetValue(PullKey, out object o) && o is bool pending && pending)
        {
            e.Memory.Remove(PullKey);
            yield return Pull(e, x.pullCells);
        }
    }

    /// <summary>플레이어를 이 적 쪽으로 cells 칸 끌어당긴다 (막히면 멈춤)</summary>
    public static IEnumerator Pull(EnemyController e, int cells)
    {
        GridPlayer p = e.Player;
        if (p == null || !e.IsPlayerInRoom) yield break;

        Vector2Int dir = AttackArea.DirectionTowards(p.Cell, e.Cell);
        for (int i = 0; i < cells; i++)
        {
            while (p.IsMoving) yield return null;
            Vector2Int next = p.Cell + dir;
            if (next == e.Cell) break;
            if (!p.ForceMove(next)) break;
            Debug.Log($"[Enemy] {e.name} 끌어당기기 → {next}", e);
        }
        while (p.IsMoving) yield return null;
    }
}
