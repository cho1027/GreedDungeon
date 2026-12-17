using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 기생 숙주
///  1. 첫 행동은 반드시 기생충 소환
///  2. 이후 육체 휩쓸기 / 부패 분출 중 무작위
///  3. 공격을 두 번 하면 기생충 소환 (못 하면 기생 강화, 둘 다 못 하면 공격 계속)
///  4. 소환할 칸이 없거나 제한(2마리)에 걸리면 소환을 건너뛴다
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Parasite Host Selector", fileName = "ParasiteHostSelector")]
public class Ch23HostSelector : EnemyActionSelector
{
    [SerializeField] private EnemyAction _summon;
    [SerializeField] private EnemyAction _buff;
    [SerializeField] private List<EnemyAction> _attacks = new List<EnemyAction>();
    [Min(1)][SerializeField] private int _attacksBeforeSupport = 2;

    private class State
    {
        public bool Started;
        public int Attacks;
    }

    private const string Key = "Ch23HostState";

    public override EnemyAction Choose(EnemyController enemy)
    {
        State s = GetState(enemy);

        if (!s.Started)
        {
            s.Started = true;
            if (_summon != null && _summon.CanUse(enemy)) return _summon;
        }

        if (s.Attacks >= _attacksBeforeSupport)
        {
            s.Attacks = 0;
            if (_summon != null && _summon.CanUse(enemy)) return _summon;
            if (_buff != null && _buff.CanUse(enemy)) return _buff;
        }

        EnemyAction attack = Ch1Select.RandomUsable(enemy, _attacks);
        if (attack != null) s.Attacks++;
        return attack;
    }

    private static State GetState(EnemyController enemy)
    {
        if (enemy.Memory.TryGetValue(Key, out object o) && o is State s) return s;
        s = new State();
        enemy.Memory[Key] = s;
        return s;
    }
}
