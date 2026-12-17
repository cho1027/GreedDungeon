using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 기생충 도약 공격: 플레이어 쪽으로 최대 N칸 도약한 뒤 착지 지점 주변 3x3 공격. 5
///  - 예고할 때 착지 지점과 범위를 정한다 (그 범위 그대로 판정)
///  - 도약 경로에 장애물이 있으면 그 앞에서 멈춘다
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Leap Attack", fileName = "Ch23LeapAttack")]
public class Ch23LeapAttack : Ch23AttackAction
{
    [Header("도약")]
    [Min(1)][SerializeField] private int _maxJump = 3;
    [Tooltip("착지 지점 주변 범위 (1 = 3x3)")]
    [Min(1)][SerializeField] private int _radius = 1;

    protected override void BuildCells(EnemyController enemy, EnemyIntent intent)
    {
        Ch1.FaceTarget(enemy);
        RoomGrid grid = enemy.Room.Grid;

        // 조준 칸(플레이어)까지 A* 경로의 앞쪽 N칸 (조준 칸 제외)
        var path = new List<Vector2Int>();
        Vector2Int aim = enemy.AimCell;
        if (enemy.IsPlayerInRoom &&
            GridPathfinder.TryFindPath(grid, enemy.Cell, aim, out List<Vector2Int> route))
        {
            for (int i = 0; i < route.Count && path.Count < _maxJump; i++)
            {
                if (route[i] == aim) break;
                path.Add(route[i]);
            }
        }

        Vector2Int landing = path.Count > 0 ? path[path.Count - 1] : enemy.Cell;
        intent.PlanData = path;

        Ch1.AddSquare(grid, landing, _radius, false, false, false, intent.Cells);
        intent.Cells.RemoveAll(c => !grid.IsTerrainWalkable(c)); // 벽 칸은 표시하지 않는다
    }

    public override IEnumerator Execute(EnemyController enemy, EnemyIntent intent)
    {
        if (enemy.ActionDelay > 0f) yield return new WaitForSeconds(enemy.ActionDelay);

        // 도약 (막히면 거기서 멈춤)
        if (intent.PlanData is List<Vector2Int> path)
        {
            foreach (Vector2Int c in path)
            {
                if (!enemy.IsAlive) yield break;
                if (!enemy.CanEnter(c)) break;
                yield return enemy.StartCoroutine(enemy.StepTo(c));
            }
        }

        if (!enemy.IsAlive) yield break;
        enemy.Face(intent.Facing);

        if (Ch1.PlayerReachable(enemy))
        {
            bool hit = intent.Cells.Contains(enemy.Player.Cell);
            Debug.Log($"[Enemy] {enemy.name} {DisplayName} → {(hit ? "적중" : "빗나감")}", enemy);
            if (hit) OnHit(enemy, intent, Ch1.HitPlayer(enemy, intent.Value));
        }

        yield return AfterAttack(enemy, intent);
    }

    /// <summary>예고한 착지 범위는 바닥에 남는다 (밀려나도 옮기지 않음)</summary>
    public override void OnOwnerDisplaced(EnemyController enemy, EnemyIntent intent, Vector2Int delta)
    {
    }
}
