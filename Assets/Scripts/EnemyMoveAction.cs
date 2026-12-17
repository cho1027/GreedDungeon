using System.Collections;
using UnityEngine;

/// <summary>
/// "이동" 행동: 그 턴에는 공격하지 않고 플레이어 쪽으로 다가가기만 한다 (1턴에 1행동).
/// EnemyController 의 Move When Out Of Range 가 켜진 적(보스)이, 고른 공격이 지금 위치에서 플레이어에게 닿지 않을 때
/// 그 공격 대신 이 행동을 예고한다. 행동 순번(교대 패턴)에는 세지 않는다.
/// 에셋 없이 코드에서 하나만 만들어 같이 쓴다 (EnemyMoveAction.Shared).
/// </summary>
public class EnemyMoveAction : EnemyAction
{
    private static EnemyMoveAction _shared;

    public static EnemyMoveAction Shared
    {
        get
        {
            if (_shared == null)
            {
                _shared = CreateInstance<EnemyMoveAction>();
                _shared.name = "이동";
                _shared.hideFlags = HideFlags.DontSave;
                _shared.SetLabel("이동");
            }
            return _shared;
        }
    }

    public override void Plan(EnemyController enemy, EnemyIntent intent)
    {
        intent.Facing = enemy.Facing;
        intent.Value = enemy.ChaseSteps;
        intent.ValueLabel = $"{enemy.ChaseSteps}칸";
    }

    public override IEnumerator Execute(EnemyController enemy, EnemyIntent intent)
    {
        if (enemy.ActionDelay > 0f) yield return new WaitForSeconds(enemy.ActionDelay);
        Debug.Log($"[Enemy] {enemy.name} 이동 ({enemy.ChaseSteps}칸)", enemy);
        yield return enemy.StartCoroutine(enemy.MoveTowardPlayer(enemy.ChaseSteps));
    }
}
