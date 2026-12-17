using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// ───────────────────────── 직선 ─────────────────────────

/// <summary>
/// 직선 공격 (플레이어 쪽으로 돈 뒤 정면 min~max 칸).
///  - 망자의 병사 공격: 1~2칸, 5 / 역병 구울 할퀴기: 1칸, 6
///  - 부패한 사수 일반 사격: 3~5칸, 5 / 관통 사격: 1~5칸, 8, 장애물 무시
///  - 사령술사 생명력 흡수: 1~3칸, 5, 흡수
///  - 시체왕 2페이즈 육체 돌진 (돌진 켬): 전방 직선 3칸, 12.
///    예고한 3칸을 실제로 돌진해 지나간다. 길에 플레이어가 있으면 바로 앞에서 멈춰 때리고 1칸 밀친다.
///    플레이어가 없으면 막힐 때까지 끝까지 돌진만 한다.
///  - 시체왕 1페이즈 육체 강타: 플레이어와 가장 가까운 신체 타일에서 1~3칸, 10
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch1/Line Attack", fileName = "LineAttack")]
public class Ch1LineAttack : Ch1AttackAction
{
    [Header("직선 범위")]
    [Min(1)][SerializeField] private int _minRange = 1;
    [Min(1)][SerializeField] private int _maxRange = 2;
    [Tooltip("장애물/다른 몬스터에서 막힌다. 끄면 관통 (경로의 모든 칸 공격)")]
    [SerializeField] private bool _stopAtObstacles = true;
    [Tooltip("다칸 몬스터면 플레이어와 가장 가까운 신체 타일에서 쏜다 (시체왕 육체 강타)")]
    [SerializeField] private bool _fromNearestBodyTile = false;

    [Header("돌진 (육체 돌진)")]
    [Tooltip("켜면 예고한 직선을 실제로 돌진한다. 길에 플레이어가 있으면 바로 앞에서 멈춰 때리고, 없으면 끝까지 달린다.\n" +
             "돌진 행동은 '공격이 닿지 않으면 대신 이동'으로 바뀌지 않는다")]
    [FormerlySerializedAs("_dashToTargetOnHit")]
    [SerializeField] private bool _charge = false;
    [Tooltip("돌진으로 때렸을 때 플레이어를 밀치는 칸 수 (밀릴 칸이 막혔으면 밀리지 않는다)")]
    [Min(0)][SerializeField] private int _knockbackOnHit = 0;

    public int MinRange => _minRange;
    public int MaxRange => Mathf.Max(_minRange, _maxRange);

    public override bool MovesByItself => _charge;

    protected override void BuildCells(EnemyController enemy, EnemyIntent intent)
    {
        Vector2Int origin = _fromNearestBodyTile ? Ch1.NearestBodyCell(enemy) : enemy.Cell;
        Vector2Int dir = enemy.IsPlayerInRoom ? enemy.AimDirectionFrom(origin) : enemy.Facing;
        enemy.Face(dir);

        Ch1.AddLine(enemy.Room.Grid, origin, dir, _minRange, MaxRange, _stopAtObstacles, intent.Cells);
    }

    // 돌진: 예고한 칸을 앞에서부터 한 칸씩 달린다. 다음 칸에 플레이어가 있거나 막히면 멈춘다
    protected override IEnumerator BeforeHits(EnemyController enemy, EnemyIntent intent, bool willHit)
    {
        if (!_charge) yield break;

        Vector2Int dir = intent.Facing;
        if (dir == Vector2Int.zero) yield break;

        int guard = 0;
        while (enemy.IsAlive && guard++ < MaxRange)
        {
            Vector2Int next = enemy.Cell + dir;
            if (!intent.Cells.Contains(next)) break;                                  // 예고 범위 끝
            if (enemy.Player != null && enemy.IsPlayerInRoom && enemy.Player.Cell == next) break; // 플레이어 바로 앞
            if (!enemy.CanEnter(next)) break;                                         // 막힘
            yield return enemy.StartCoroutine(enemy.StepTo(next));
        }
        enemy.Face(dir);
    }

    // 돌진으로 때렸으면 밀치기
    protected override void OnHit(EnemyController enemy, EnemyIntent intent, DamageResult result)
    {
        base.OnHit(enemy, intent, result);
        if (!_charge || _knockbackOnHit <= 0 || enemy.Player == null) return;

        GridPlayer player = enemy.Player;
        Vector2Int dir = intent.Facing;
        for (int k = _knockbackOnHit; k >= 1; k--)
        {
            if (player.ForceMove(player.Cell + dir * k)) break; // 끝까지 못 밀면 갈 수 있는 만큼만
        }
    }

    // 돌진은 그 자체가 이동이므로 '공격 후 이동'을 따로 하지 않는다
    protected override bool SkipMoveAfter(EnemyController enemy) => _charge;

    protected override IEnumerator AfterAttack(EnemyController enemy, EnemyIntent intent)
    {
        // 밀려나는 연출이 끝날 때까지 잠깐
        if (_charge && _hitThisAction && _knockbackOnHit > 0) yield return new WaitForSeconds(enemy.MoveTime);
    }
}
