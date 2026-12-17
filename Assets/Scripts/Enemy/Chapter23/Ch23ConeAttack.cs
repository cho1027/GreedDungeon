using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 전방 부채꼴 공격 (플레이어 쪽으로 돈 뒤 N칸, 줄마다 폭 3 / 3 / 5).
///  - 기생 숙주 육체 휩쓸기: 3칸, 10
///  - 거대 구더기 몸통 휩쓸기: 3칸, 11
///  - 피구더기 몸통 휩쓸기: 3칸, 12 / 포식: 2칸, 15, 피해의 50% 회복 (혈액 지대 위 +3)
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Cone Attack", fileName = "Ch23ConeAttack")]
public class Ch23ConeAttack : Ch23AttackAction
{
    [Header("부채꼴 범위")]
    [Min(1)][SerializeField] private int _length = 3;

    protected override void BuildCells(EnemyController enemy, EnemyIntent intent)
    {
        Ch1.FaceTarget(enemy);
        Ch23.AddCone(enemy.Room.Grid, enemy.Cell, enemy.Facing, _length, intent.Cells);
    }
}
