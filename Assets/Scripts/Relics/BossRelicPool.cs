using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 보스를 잡았을 때 나올 수 있는 보스 유물 목록.
/// Resources/GreedDungeon/BossRelicPool 에 두면 BossRelicReward 가 불러온다. 유물을 더하거나 빼려면 여기 목록만 고친다.
/// (새 유물의 효과는 RelicEffects 에 코드로 추가해야 한다)
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Boss Relic Pool", fileName = "BossRelicPool")]
public class BossRelicPool : ScriptableObject
{
    public const string ResourcePath = "GreedDungeon/BossRelicPool";

    [SerializeField] private List<RelicData> _relics = new List<RelicData>();

    public IReadOnlyList<RelicData> Relics => _relics;

    private static BossRelicPool _cached;

    public static BossRelicPool LoadDefault()
    {
        if (_cached == null) _cached = Resources.Load<BossRelicPool>(ResourcePath);
        return _cached;
    }

    /// <summary>아직 없는 유물 중 무작위로 count 개 (모자라면 있는 만큼)</summary>
    public List<RelicData> RollOffers(int count, RelicManager owned)
    {
        var candidates = new List<RelicData>();
        foreach (RelicData relic in _relics)
            if (relic != null && (owned == null || owned.CanAcquire(relic)) && !candidates.Contains(relic))
                candidates.Add(relic);

        var result = new List<RelicData>();
        while (result.Count < count && candidates.Count > 0)
        {
            int i = Random.Range(0, candidates.Count);
            result.Add(candidates[i]);
            candidates.RemoveAt(i);
        }
        return result;
    }
}
