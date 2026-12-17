using UnityEngine;

/// <summary>
/// 흡혈 구더기
///  1. 플레이어가 직선 3칸 이내(바로 옆 제외)면 포식 돌진 (연속 사용 불가)
///  2. 플레이어가 주변 3x3 에 있으면 몸부림
///  3. 직선 2칸 이내지만 돌진할 수 없으면 흡혈
///  4. 그 외에는 돌진(못 하면 몸부림)을 예고하고 다가간다 (Post Move = Chase)
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Blood Maggot Selector", fileName = "BloodMaggotSelector")]
public class Ch23MaggotSelector : EnemyActionSelector
{
    [SerializeField] private EnemyAction _charge;
    [SerializeField] private EnemyAction _thrash;
    [SerializeField] private EnemyAction _drain;
    [Min(1)][SerializeField] private int _chargeRange = 3;
    [Min(1)][SerializeField] private int _drainRange = 2;

    public override EnemyAction Choose(EnemyController enemy)
    {
        bool chargeReady = _charge != null && enemy.LastAction != _charge;
        int d = enemy.DistanceToPlayer();

        if (chargeReady && d > 1 && Ch1Select.IsAligned(enemy, _chargeRange)) return _charge;
        if (_thrash != null && Ch23.Chebyshev(enemy) == 1) return _thrash;
        if (_drain != null && Ch1Select.IsAligned(enemy, _drainRange)) return _drain;
        if (chargeReady) return _charge;
        return _thrash != null ? _thrash : _drain;
    }
}
