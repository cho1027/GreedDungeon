using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 유물 ID → RelicData 찾기 (화면 표시, 세이브 불러오기용).
/// 보스 유물 목록(Resources) + 지금 메모리에 올라와 있는 모든 RelicData 에서 찾는다.
/// </summary>
public static class RelicCatalog
{
    private static readonly Dictionary<string, RelicData> Cache = new Dictionary<string, RelicData>();

    public static RelicData Find(string relicId)
    {
        if (string.IsNullOrEmpty(relicId)) return null;
        if (Cache.TryGetValue(relicId, out RelicData hit) && hit != null) return hit;

        Rebuild();
        Cache.TryGetValue(relicId, out hit);
        return hit;
    }

    private static void Rebuild()
    {
        BossRelicPool pool = BossRelicPool.LoadDefault();
        if (pool != null)
            foreach (RelicData r in pool.Relics) Add(r);

        foreach (RelicData r in Resources.FindObjectsOfTypeAll<RelicData>()) Add(r);
    }

    private static void Add(RelicData r)
    {
        if (r == null || string.IsNullOrWhiteSpace(r.relicId)) return;
        Cache[r.relicId] = r;
    }
}
