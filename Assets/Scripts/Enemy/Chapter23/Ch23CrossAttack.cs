using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 자기 칸 기준 십자형 공격 (상하좌우 N칸).
///  - 분열 슬라임 몸체 튀기기: 십자 2칸, 6
///  - 응고된 슬라임 응고 충격파: 십자 3칸, 9
///  - 변이 슬라임 가시 분출: 십자 2칸, 9
///  - 혈액 포자 혈액 분출: 십자 3칸, 6, 혈액 지대
///  - 피구더기 기생 분출: 십자 3칸, 8, 기생 표식
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Cross Attack", fileName = "Ch23CrossAttack")]
public class Ch23CrossAttack : Ch23AttackAction
{
    [Header("십자 범위")]
    [Min(1)][SerializeField] private int _radius = 2;
    [Tooltip("장애물/다른 몬스터에서 그 방향은 멈춘다")]
    [SerializeField] private bool _stopAtObstacles = true;

    protected override void BuildCells(EnemyController enemy, EnemyIntent intent)
    {
        Ch1.FaceTarget(enemy);
        Ch23.AddCross(enemy.Room.Grid, enemy.Cell, _radius, false, _stopAtObstacles, intent.Cells);
    }
}
