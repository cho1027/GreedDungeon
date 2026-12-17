using UnityEngine;

/// <summary>
/// 기생충
///  1. 플레이어에게 기생 표식이 없고 직선 2칸 이내면 기생 부착 (연속 사용 불가)
///  2. 그 외(표식이 이미 있으면 우선)에는 도약 공격 — 멀면 도약 후 다시 2칸 다가간다 (Post Move = Chase, 2칸)
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Parasite Selector", fileName = "ParasiteSelector")]
public class Ch23ParasiteSelector : EnemyActionSelector
{
    [SerializeField] private EnemyAction _leap;
    [SerializeField] private EnemyAction _attach;
    [Min(1)][SerializeField] private int _attachRange = 2;

    public override EnemyAction Choose(EnemyController enemy)
    {
        bool marked = Ch23.PlayerHas(enemy, StatusType.ParasiteMark);
        bool attachReady = _attach != null && enemy.LastAction != _attach;

        if (!marked && attachReady && Ch1Select.IsAligned(enemy, _attachRange)) return _attach;
        return _leap != null ? _leap : _attach;
    }
}
