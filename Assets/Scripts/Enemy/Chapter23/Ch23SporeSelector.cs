using UnityEngine;

/// <summary>
/// 혈액 포자
///  1. 플레이어가 가까이(주변 2칸) 오면 혈액 분출 (십자 3칸, 혈액 지대)
///  2. 직선 5칸 이내면 혈액 탄환
///  3. 직선 공격이 안 되면 혈액 폭격 (지연 3x3, 연속 사용 불가)
///  (후퇴/접근은 Post Move = KeepDistance)
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Blood Spore Selector", fileName = "BloodSporeSelector")]
public class Ch23SporeSelector : EnemyActionSelector
{
    [SerializeField] private EnemyAction _shot;
    [SerializeField] private EnemyAction _bomb;
    [SerializeField] private EnemyAction _gush;
    [Min(1)][SerializeField] private int _gushDistance = 2;
    [Min(1)][SerializeField] private int _shotRange = 5;

    public override EnemyAction Choose(EnemyController enemy)
    {
        int near = Ch23.Chebyshev(enemy);
        if (_gush != null && near >= 1 && near <= _gushDistance) return _gush;
        if (_shot != null && Ch1Select.IsAligned(enemy, _shotRange)) return _shot;
        if (_bomb != null && enemy.LastAction != _bomb) return _bomb;
        return _shot != null ? _shot : _bomb;
    }
}
