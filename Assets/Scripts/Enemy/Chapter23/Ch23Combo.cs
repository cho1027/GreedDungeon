using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 두 행동을 한 턴에 이어서 한다 (예고는 첫 행동 기준, 두 번째 행동은 실행할 때 계획).
///  - 대왕 슬라임: 세 번째 행동마다 원래 행동 + 점액 낙하(지연 3x3)를 함께 쓴다
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Combo", fileName = "Ch23Combo")]
public class Ch23Combo : EnemyAction
{
    [SerializeField] private EnemyAction _main;
    [SerializeField] private EnemyAction _followUp;

    public EnemyAction Main => _main;

    public override bool CanUse(EnemyController enemy) => _main != null && _main.CanUse(enemy);

    public override void Plan(EnemyController enemy, EnemyIntent intent)
    {
        if (_main != null) _main.Plan(enemy, intent);
        else intent.Facing = enemy.Facing;
    }

    public override IEnumerator Execute(EnemyController enemy, EnemyIntent intent)
    {
        if (_main != null)
        {
            IEnumerator first = _main.Execute(enemy, intent);
            if (first != null) yield return enemy.StartCoroutine(first);
        }

        if (_followUp == null || !enemy.IsAlive) yield break;
        if (enemy.Manager != null && enemy.Manager.IsPlayerDead) yield break;

        // 범위 지정 공격은 예고 없이 바로 터지면 안 되므로 바닥 경고를 깔고 다음 적 턴에 터뜨린다
        if (_followUp is Ch23DelayedArea delayed)
        {
            if (enemy.ActionDelay > 0f) yield return new WaitForSeconds(enemy.ActionDelay);
            delayed.PlaceDelayedStrike(enemy);
            yield break;
        }

        var follow = new EnemyIntent(_followUp);
        _followUp.Plan(enemy, follow);
        IEnumerator second = _followUp.Execute(enemy, follow);
        if (second != null) yield return enemy.StartCoroutine(second);
    }

    public override void OnOwnerDisplaced(EnemyController enemy, EnemyIntent intent, Vector2Int delta)
    {
        if (_main != null) _main.OnOwnerDisplaced(enemy, intent, delta);
    }
}
