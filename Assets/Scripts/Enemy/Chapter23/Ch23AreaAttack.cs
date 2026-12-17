using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 사각형 범위 공격 (1챕터 범위 공격 + 2·3챕터 추가 효과).
///  - 점착 슬라임 점액 분출: 자기 주변 3x3, 5, 점착
///  - 대왕 슬라임 산성 분출: 자기 중심 마름모 (5x5 안 다이아몬드, 12칸), 6, 맞은 칸에 산성 지대
///  - 흡혈 구더기 몸부림: 자기 주변 3x3, 5 / 거대 구더기 몸부림: 3x3, 8
///  - 피구더기 혈액 분출: 자기 주변 5x5, 6, 혈액 지대
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Area Attack", fileName = "Ch23AreaAttack")]
public class Ch23AreaAttack : Ch1AreaAttack
{
    [Header("2·3챕터 추가 효과")]
    [SerializeField] private Ch23HitExtras _extras = new Ch23HitExtras();

    public override void Plan(EnemyController enemy, EnemyIntent intent)
    {
        base.Plan(enemy, intent);
        int bonus = Ch23.BloodBonus(enemy, _extras);
        if (bonus > 0) intent.Value += bonus;
    }

    protected override void OnHit(EnemyController enemy, EnemyIntent intent, DamageResult result)
    {
        base.OnHit(enemy, intent, result);
        Ch23.OnHit(enemy, _extras, result);
    }

    protected override IEnumerator AfterAttack(EnemyController enemy, EnemyIntent intent)
    {
        yield return base.AfterAttack(enemy, intent);
        yield return Ch23.AfterAttack(enemy, intent, _extras);
    }
}
