using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 기생 숙주 기생 강화: 자기가 소환한 몬스터의 공격력 +N (M턴). 광폭화(Rage) 상태로 건다 (중복 적용 X, 갱신).
/// 소환한 몬스터가 없으면 CanUse = false.
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Buff Summons", fileName = "Ch23BuffSummons")]
public class Ch23BuffSummons : EnemyAction
{
    [SerializeField] private int _amount = 2;
    [Min(1)][SerializeField] private int _turns = 2;

    public override bool CanUse(EnemyController enemy) => Ch23.Summoned(enemy).Count > 0;

    public override void Plan(EnemyController enemy, EnemyIntent intent)
    {
        intent.Facing = enemy.Facing;
        intent.Value = _amount;
        intent.ValueLabel = $"+{_amount}";
    }

    public override IEnumerator Execute(EnemyController enemy, EnemyIntent intent)
    {
        if (enemy.ActionDelay > 0f) yield return new WaitForSeconds(enemy.ActionDelay);

        foreach (GameObject go in Ch23.Summoned(enemy))
        {
            EnemyController minion = go.GetComponentInChildren<EnemyController>();
            if (minion == null || !minion.IsAlive || minion.Status == null) continue;
            minion.Status.Apply(StatusType.Rage, _turns, _amount, StatusStackRule.Refresh);
            minion.RefreshIntent(); // 예고 피해 수치도 갱신
            Debug.Log($"[Enemy] {enemy.name} {DisplayName} → {minion.name} 공격력 +{_amount} ({_turns}턴)", enemy);
        }
    }
}
