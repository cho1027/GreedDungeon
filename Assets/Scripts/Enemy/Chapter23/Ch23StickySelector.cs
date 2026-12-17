using UnityEngine;

/// <summary>
/// 점착 슬라임
///  1. 플레이어가 직선 4칸 이내에 있으면 점액 사슬 우선 (연속 사용 불가, 바로 붙어 있으면 쓰지 않음)
///  2. 그 외에는 점액 분출 (주변 3x3) — 범위에 없으면 다가간다 (Post Move = Chase)
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Sticky Slime Selector", fileName = "StickySlimeSelector")]
public class Ch23StickySelector : EnemyActionSelector
{
    [SerializeField] private EnemyAction _chain;
    [SerializeField] private EnemyAction _spew;
    [Min(1)][SerializeField] private int _chainRange = 4;

    public override EnemyAction Choose(EnemyController enemy)
    {
        bool chainReady = _chain != null && enemy.LastAction != _chain;
        if (chainReady && Ch1Select.IsAligned(enemy, _chainRange) && enemy.DistanceToPlayer() > 1) return _chain;
        return _spew != null ? _spew : _chain;
    }
}
