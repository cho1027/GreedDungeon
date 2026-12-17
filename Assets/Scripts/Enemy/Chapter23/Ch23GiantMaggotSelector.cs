using UnityEngine;

/// <summary>
/// 거대 구더기
///  1. 난폭한 돌진 다음에는 반드시 탈진 (방어도 +5, 공격하지 않음)
///  2. 플레이어가 전방 직선 5칸 이내(바로 옆 제외)면 난폭한 돌진
///  3. 주변 3x3 에 붙어 있으면 몸부림
///  4. 그 외에는 몸통 휩쓸기 (부채꼴 3칸) — 범위에 없으면 다가간다 (Post Move = Chase)
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Giant Maggot Selector", fileName = "GiantMaggotSelector")]
public class Ch23GiantMaggotSelector : EnemyActionSelector
{
    [SerializeField] private EnemyAction _rush;
    [SerializeField] private EnemyAction _exhaust;
    [SerializeField] private EnemyAction _thrash;
    [SerializeField] private EnemyAction _sweep;
    [Min(1)][SerializeField] private int _rushRange = 5;

    public override EnemyAction Choose(EnemyController enemy)
    {
        if (_exhaust != null && _rush != null && enemy.LastAction == _rush) return _exhaust;
        if (_rush != null && enemy.DistanceToPlayer() > 1 && Ch1Select.IsAligned(enemy, _rushRange)) return _rush;
        if (_thrash != null && Ch23.Chebyshev(enemy) == 1) return _thrash;
        return _sweep != null ? _sweep : _thrash;
    }
}
