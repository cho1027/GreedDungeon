using UnityEngine;

/// <summary>
/// 피구더기
///  - 1페이즈 "굶주린 포식자": Phase 1 선택기 (물어뜯기/몸통 휩쓸기 → 혈액 분출/흡혈 돌진)
///  - 체력 50% 이하 → 다음 행동으로 폭주(페이즈 전환: 혈액 지대 + 이동 속도 증가) 한 번
///  - 2페이즈 "피의 폭식자": Phase 2 선택기 (난폭한 돌진/기생 분출 → 혈액 폭발/포식)
///  - 2페이즈에서 체력 25% 이하 → 광폭화 한 번 (공격력 +3, 2턴)
/// 페이즈가 바뀌면 행동 순번을 처음부터 다시 센다.
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Blood Grub Selector", fileName = "BloodGrubSelector")]
public class Ch23BloodGrubSelector : EnemyActionSelector
{
    [SerializeField] private EnemyActionSelector _phase1;
    [SerializeField] private EnemyActionSelector _phase2;
    [SerializeField] private EnemyAction _frenzy;
    [SerializeField] private EnemyAction _rage;
    [Range(0f, 1f)][SerializeField] private float _phase2HealthRatio = 0.5f;
    [Range(0f, 1f)][SerializeField] private float _rageHealthRatio = 0.25f;

    private class State
    {
        public bool Frenzied;
        public bool Raged;
    }

    private const string Key = "Ch23BloodGrubState";

    /// <summary>2페이즈인지 (표시용)</summary>
    public static bool IsPhase2(EnemyController enemy) =>
        enemy.Memory.TryGetValue(Key, out object o) && o is State s && s.Frenzied;

    public override EnemyAction Choose(EnemyController enemy)
    {
        State s = GetState(enemy);
        float ratio = enemy.Health != null && enemy.Health.MaxHealth > 0
            ? (float)enemy.Health.CurrentHealth / enemy.Health.MaxHealth
            : 1f;

        if (!s.Frenzied && ratio <= _phase2HealthRatio)
        {
            s.Frenzied = true;
            enemy.EnterSelectorPhase(2, _frenzy != null);
            Debug.Log($"[Enemy] {enemy.name} → 2페이즈 (피의 폭식자)", enemy);
            if (_frenzy != null) return _frenzy;
        }

        if (s.Frenzied && !s.Raged && ratio <= _rageHealthRatio)
        {
            s.Raged = true;
            enemy.EnterSelectorPhase(3, _rage != null);
            if (_rage != null) return _rage;
        }

        EnemyActionSelector selector = s.Frenzied ? _phase2 : _phase1;
        if (selector == null || selector == this) return null;
        return selector.Choose(enemy);
    }

    private static State GetState(EnemyController enemy)
    {
        if (enemy.Memory.TryGetValue(Key, out object o) && o is State s) return s;
        s = new State();
        enemy.Memory[Key] = s;
        return s;
    }
}
