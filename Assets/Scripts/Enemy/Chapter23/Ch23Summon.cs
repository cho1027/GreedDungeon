using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 소환: 빈 인접 칸에 몬스터 N마리 (목록 중 무작위). 이 적이 소환한 몬스터는 동시에 최대 M마리.
/// 빈 칸이 없거나 제한에 걸리면 CanUse = false (선택기가 건너뛴다). 칸이 모자라면 들어가는 만큼만 소환.
///  - 변이 슬라임 분열 형태: 작은 슬라임(8) 1마리, 최대 2
///  - 대왕 슬라임 슬라임 분열: 작은 슬라임(12) 2마리, 최대 2
///  - 기생 숙주 기생충 소환: 기생충 1마리, 최대 2
/// 소환 목록은 Ch1Summon 과 같은 곳에 저장하므로 KillMinionsOnDeath(소환한 몬스터만) 가 그대로 동작한다.
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Summon", fileName = "Ch23Summon")]
public class Ch23Summon : EnemyAction
{
    [Tooltip("소환할 몬스터 프리팹 (무작위로 하나씩)")]
    [SerializeField] private List<GameObject> _prefabs = new List<GameObject>();
    [Tooltip("한 번에 소환하는 수")]
    [Min(1)][SerializeField] private int _count = 1;
    [Tooltip("이 적이 소환한 몬스터가 동시에 존재할 수 있는 최대 수")]
    [Min(1)][SerializeField] private int _maxAlive = 2;
    [Range(0.3f, 1f)][SerializeField] private float _fill = 0.8f;

    public override bool CanUse(EnemyController enemy)
    {
        if (!_prefabs.Exists(p => p != null) || enemy.Room == null) return false;
        if (Ch23.Summoned(enemy).Count >= _maxAlive) return false;
        return Ch23.FreeNeighbors(enemy.Room, enemy.Cell, enemy.Player).Count > 0;
    }

    public override void Plan(EnemyController enemy, EnemyIntent intent)
    {
        intent.Facing = enemy.Facing;
        intent.Value = _count;
        intent.ValueLabel = $"{Ch23.Summoned(enemy).Count}/{_maxAlive}";
    }

    public override IEnumerator Execute(EnemyController enemy, EnemyIntent intent)
    {
        if (enemy.ActionDelay > 0f) yield return new WaitForSeconds(enemy.ActionDelay);
        if (!CanUse(enemy))
        {
            Debug.Log($"[Enemy] {enemy.name} {DisplayName} → 소환할 칸이 없거나 제한에 걸려 건너뜀", enemy);
            yield break;
        }

        List<GameObject> list = Ch23.Summoned(enemy);
        List<Vector2Int> cells = Ch23.FreeNeighbors(enemy.Room, enemy.Cell, enemy.Player);
        int n = Mathf.Min(_count, _maxAlive - list.Count, cells.Count);

        var valid = _prefabs.FindAll(p => p != null);
        for (int i = 0; i < n; i++)
        {
            GameObject prefab = valid[Random.Range(0, valid.Count)];
            GameObject go = Ch23.SpawnMinion(enemy.Room, prefab, cells[i], enemy.Manager, _fill);
            if (go == null) continue;
            list.Add(go);
            Debug.Log($"[Enemy] {enemy.name} {DisplayName} → {go.name} ({cells[i]})", enemy);
        }
    }
}
