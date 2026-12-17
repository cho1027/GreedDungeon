using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 2·3챕터 공격 공통: 1챕터 공격(피해, 힘, 다단 히트, 부패/속박, 흡혈, 공격 후 이동) +
/// 지대 남기기, 점착/기생 표식, 끌어당기기, 혈액 지대 강화, 비율 흡혈 (Ch23HitExtras).
/// 범위는 자식 클래스가 BuildCells 에서 정한다.
/// </summary>
public abstract class Ch23AttackAction : Ch1AttackAction
{
    [Header("2·3챕터 추가 효과")]
    [SerializeField] protected Ch23HitExtras _extras = new Ch23HitExtras();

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
