using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 직선 공격 (1챕터 직선 공격 + 2·3챕터 추가 효과).
///  - 산성 슬라임 산성 탄환: 직선 5, 6, 마지막 칸 산성 지대 / 산성 관통포: 직선 5 관통, 9
///  - 점착 슬라임 점액 사슬: 직선 4, 4, 2칸 끌어당김
///  - 응고된 슬라임 몸체 강타: 직선 2, 11 / 대왕 슬라임 점액 강타: 직선 3, 10
///  - 흡혈 구더기 포식 돌진: 직선 3, 7, 공격 후 2칸 전진 / 흡혈: 직선 2, 5, 흡혈
///  - 기생충 기생 부착: 직선 2, 3, 기생 표식
///  - 거대 구더기 난폭한 돌진: 직선 5 관통, 12, 공격 후 3칸 이동
///  - 피구더기 물어뜯기(혈액 지대 위 +3) / 흡혈 돌진 / 난폭한 돌진
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Line Attack", fileName = "Ch23LineAttack")]
public class Ch23LineAttack : Ch1LineAttack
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
