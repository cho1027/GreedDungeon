using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// ───────────────────────── 지연 범위 공격 ─────────────────────────

/// <summary>
/// 시체왕 대지 붕괴: 행동을 예고할 때 플레이어와 가장 가까운 시체 타일 기준 3x3 을 바닥에 표시하고,
/// 다음 적 턴에 그 범위가 터진다 (그 사이 플레이어 턴에 피할 수 있다). 10
///
/// ※ 예고 = 범위 표시이므로 한 번의 행동으로 끝난다 (1턴에 1행동).
///   예전에는 실행할 때 경고를 깔고 그다음 적 턴에 터져서, 다음 행동과 같은 턴에 겹쳐 터졌다.
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch1/Delayed Area", fileName = "DelayedArea")]
public class Ch1DelayedArea : EnemyAction
{
    [Min(0)][SerializeField] private int _damage = 10;
    [Min(1)][SerializeField] private int _radius = 1;
    [SerializeField] private Ch1AreaCenter _center = Ch1AreaCenter.NearestBodyTile;
    [SerializeField] private bool _addStrength = true;

    public override void Plan(EnemyController enemy, EnemyIntent intent)
    {
        intent.Cells.Clear();
        intent.Facing = enemy.Facing;
        intent.Value = Mathf.Max(0, _damage + (_addStrength ? enemy.Strength : 0));
        intent.ValueLabel = $"{intent.Value}!";
        if (enemy.Room == null) return;

        Vector2Int center;
        switch (_center)
        {
            case Ch1AreaCenter.Player: center = enemy.IsPlayerInRoom ? enemy.AimCell : enemy.Cell; break;
            case Ch1AreaCenter.Self: center = enemy.Cell; break;
            default: center = Ch1.NearestCorpseTile(enemy); break;
        }

        // 벽·장애물만 빼고 몬스터 칸은 포함 (몬스터가 비켜서도 그 칸이 안전지대가 되지 않게)
        Ch23.AddDelayedArea(enemy.Room, center, _radius, false, true, intent.Cells);
        intent.PlanData = center;
    }

    public override IEnumerator Execute(EnemyController enemy, EnemyIntent intent)
    {
        if (enemy.ActionDelay > 0f) yield return new WaitForSeconds(enemy.ActionDelay);
        if (enemy.Room == null || !Ch1.PlayerReachable(enemy)) yield break;

        bool hit = intent.Cells.Contains(enemy.Player.Cell);
        Debug.Log($"[Enemy] {enemy.name} {DisplayName} 발동 ({intent.Cells.Count}칸) → {(hit ? "적중" : "빗나감")}", enemy);
        if (hit) Ch1.HitPlayer(enemy, intent.Value);
    }

    /// <summary>바닥에 표시한 범위는 시체왕이 밀려도 그 자리에 남는다</summary>
    public override void OnOwnerDisplaced(EnemyController enemy, EnemyIntent intent, Vector2Int delta)
    {
        if (_center == Ch1AreaCenter.Self) ShiftCells(enemy, intent.Cells, delta);
    }
}
