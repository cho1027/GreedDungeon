using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 대왕 슬라임 (1턴에 1행동)
///  1. (점액 강타 / 점액 폭발) 중 무작위 → (산성 분출 / 슬라임 분열) 중 무작위 → 반복
///  2. 소환할 칸이 없거나 제한(2마리)에 걸리면 슬라임 분열 대신 산성 분출
///  3. 점액 낙하(플레이어 칸 3x3)는 별도 패턴: N번째 행동마다 그 턴은 점액 낙하만 쓴다
///     예) 3 → A, B, 낙하, A, B, 낙하 ...
///  4. 보스는 이동하지 않는다 (Post Move = None)
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/King Slime Selector", fileName = "KingSlimeSelector")]
public class Ch23KingSlimeSelector : EnemyActionSelector
{
    [SerializeField] private List<EnemyAction> _groupA = new List<EnemyAction>();
    [SerializeField] private List<EnemyAction> _groupB = new List<EnemyAction>();
    [Tooltip("점액 낙하 (별도 패턴)")]
    [SerializeField] private EnemyAction _drop;
    [Tooltip("이 횟수마다 그 턴은 점액 낙하를 쓴다 (3 = 3, 6, 9 번째 행동). 0 = 쓰지 않음")]
    [Min(0)][SerializeField] private int _dropInterval = 3;

    public override EnemyAction Choose(EnemyController enemy)
    {
        int count = Mathf.Max(0, enemy.PhaseActionCount);

        if (_drop != null && _dropInterval > 0 && (count + 1) % _dropInterval == 0 && _drop.CanUse(enemy))
            return _drop;

        // 낙하 턴을 뺀 순번으로 A / B 를 번갈아 쓴다
        int mainCount = _dropInterval > 0 && _drop != null ? count - (count + 1) / _dropInterval : count;
        bool first = mainCount % 2 == 0;
        List<EnemyAction> main = first ? _groupA : _groupB;
        List<EnemyAction> other = first ? _groupB : _groupA;
        return Ch1Select.RandomUsable(enemy, main) ?? Ch1Select.RandomUsable(enemy, other);
    }
}
