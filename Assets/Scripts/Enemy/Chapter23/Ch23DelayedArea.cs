using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum Ch23AreaShape
{
    Square = 0, // 사각형 (반지름 1 = 3x3, 2 = 5x5)
    Cross       // 십자 (상하좌우 N칸)
}

/// <summary>
/// 범위 지정 공격 (기획서의 "다음 적의 턴에 발동"):
/// 행동을 예고할 때 범위를 바닥에 표시하고(플레이어 칸 또는 자기 칸 기준), 다음 적 턴에 그 범위가 터진다.
/// 플레이어는 그 사이 자기 턴에 범위 밖으로 피하면 된다. 터질 때 범위 칸에 산성/혈액 지대를 남길 수 있다.
///
/// ※ 예고 = 범위 표시이므로 한 번의 행동으로 끝난다 (다음 행동과 같은 턴에 겹쳐 터지지 않는다).
///   Ch23Combo 의 두 번째 행동(대왕 슬라임 점액 낙하)으로 쓰일 때만, 실행할 때 바닥 경고를 깔고 그다음 적 턴에 터진다.
///
///  - 분열 슬라임 점액 던지기: 플레이어 칸 3x3, 5
///  - 산성 슬라임 산성 폭발: 플레이어 칸 3x3, 5, 산성 지대
///  - 응고된 슬라임 지면 진동: 자기 주변 3x3, 7
///  - 변이 슬라임 점액 포격: 플레이어 칸 3x3, 7
///  - 대왕 슬라임 점액 폭발: 자기 주변 5x5, 12 / 점액 낙하: 플레이어 칸 3x3, 10 (콤보 → 바닥 경고)
///  - 혈액 포자 혈액 폭격: 플레이어 칸 3x3, 8
///  - 기생 숙주 부패 분출: 자기 주변 5x5, 6
///  - 피구더기 혈액 폭발: 플레이어 칸 3x3, 12
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Delayed Area", fileName = "Ch23DelayedArea")]
public class Ch23DelayedArea : EnemyAction
{
    [Min(0)][SerializeField] private int _damage = 5;
    [SerializeField] private Ch1AreaCenter _center = Ch1AreaCenter.Player;
    [SerializeField] private Ch23AreaShape _shape = Ch23AreaShape.Square;
    [Tooltip("사각형: 1 = 3x3, 2 = 5x5 / 십자: 팔 길이")]
    [Min(1)][SerializeField] private int _radius = 1;
    [Tooltip("중심 칸 포함 (중심이 자기 칸이면 의미 없음)")]
    [SerializeField] private bool _includeCenter = true;
    [SerializeField] private bool _addStrength = true;

    [Header("터질 때 남길 지대")]
    [SerializeField] private HazardZoneKind _zone = HazardZoneKind.None;
    [Min(0)][SerializeField] private int _zoneTurns = 2;
    [Min(0)][SerializeField] private int _zoneDamage = 2;

    private int Damage(EnemyController enemy) => Mathf.Max(0, _damage + (_addStrength ? enemy.Strength : 0));

    public override void Plan(EnemyController enemy, EnemyIntent intent)
    {
        intent.Cells.Clear();
        intent.Facing = enemy.Facing;
        intent.Value = Damage(enemy);
        intent.ValueLabel = $"{intent.Value}!";

        if (enemy.Room == null) return;
        Vector2Int center = Center(enemy);
        Ch1.FaceTarget(enemy);
        intent.Facing = enemy.Facing;
        intent.PlanData = center;
        BuildCells(enemy, center, intent.Cells);
    }

    public override IEnumerator Execute(EnemyController enemy, EnemyIntent intent)
    {
        if (enemy.ActionDelay > 0f) yield return new WaitForSeconds(enemy.ActionDelay);
        if (enemy.Room == null) yield break;

        // 예고 없이 실행된 경우(다른 행동이 직접 부른 경우)는 바닥 경고로 처리
        if (intent.Cells.Count == 0)
        {
            PlaceDelayedStrike(enemy);
            yield break;
        }

        enemy.Face(intent.Facing);
        if (Ch1.PlayerReachable(enemy))
        {
            bool hit = intent.Cells.Contains(enemy.Player.Cell);
            Debug.Log($"[Enemy] {enemy.name} {DisplayName} 발동 ({intent.Cells.Count}칸) → {(hit ? "적중" : "빗나감")}", enemy);
            if (hit) Ch1.HitPlayer(enemy, intent.Value);
        }

        if (_zone != HazardZoneKind.None && _zoneTurns > 0)
        {
            HazardZones zones = HazardZones.Get(enemy.Room);
            foreach (Vector2Int c in intent.Cells) zones.AddZone(c, _zoneTurns, _zoneDamage, _zone);
        }
    }

    /// <summary>
    /// 바닥에 경고를 깔고 다음 적 턴이 시작될 때 터뜨린다 (Ch23Combo 의 두 번째 행동용).
    /// 범위는 지금 플레이어/자기 칸 기준.
    /// </summary>
    public void PlaceDelayedStrike(EnemyController enemy)
    {
        if (enemy == null || enemy.Room == null) return;

        var cells = new List<Vector2Int>();
        BuildCells(enemy, Center(enemy), cells);
        HazardZones.Get(enemy.Room).AddDelayedStrike(cells, Damage(enemy), enemy.gameObject, 0, 0, _zone, _zoneTurns, _zoneDamage);
        Debug.Log($"[Enemy] {enemy.name} {DisplayName} 바닥 경고 ({cells.Count}칸) → 다음 적 턴에 발동", enemy);
    }

    /// <summary>플레이어 위치를 노린 범위는 적이 밀려도 그 자리에 남는다. 자기 기준 범위만 같이 옮긴다</summary>
    public override void OnOwnerDisplaced(EnemyController enemy, EnemyIntent intent, Vector2Int delta)
    {
        if (_center == Ch1AreaCenter.Player) return;
        ShiftCells(enemy, intent.Cells, delta);
    }

    private Vector2Int Center(EnemyController enemy)
    {
        switch (_center)
        {
            case Ch1AreaCenter.Player: return enemy.IsPlayerInRoom ? enemy.AimCell : enemy.Cell;
            case Ch1AreaCenter.NearestBodyTile: return Ch1.NearestBodyCell(enemy);
            default: return enemy.Cell;
        }
    }

    private void BuildCells(EnemyController enemy, Vector2Int center, List<Vector2Int> cells)
    {
        bool includeCenter = _includeCenter && center != enemy.Cell;
        // 벽·장애물만 빼고 몬스터 칸은 포함 (몬스터가 비켜서도 그 칸이 안전지대가 되지 않게)
        Ch23.AddDelayedArea(enemy.Room, center, _radius, _shape == Ch23AreaShape.Cross, includeCenter, cells);
        cells.Remove(enemy.Cell);
    }
}
