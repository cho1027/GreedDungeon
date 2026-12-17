using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 몬스터 프리팹 이름(영문 파일명) → 화면에 보일 한글 이름.
/// (Chapter1Builder / Chapter23Builder 에서 만든 몬스터 이름과 같다. 새 몬스터를 만들면 여기에 한 줄 추가)
/// </summary>
public static class EnemyNames
{
    private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
    {
        // 1부
        { "UndeadSoldier", "망자의 병사" },
        { "RottenArcher", "부패한 사수" },
        { "PlagueGhoul", "역병 구울" },
        { "GraveyardGuardian", "묘지의 수호자" },
        { "Necromancer", "사령술사" },
        { "CorpseKing", "시체왕" },
        // 2부
        { "SmallSlime", "작은 슬라임" },
        { "MutantBit", "변이 조각" },
        { "KingSlimeBit", "분리된 점액" },
        { "SplitSlime", "분열 슬라임" },
        { "AcidSlime", "산성 슬라임" },
        { "StickySlime", "점착 슬라임" },
        { "HardenedSlime", "응고된 슬라임" },
        { "MutantSlime", "변이 슬라임" },
        { "KingSlime", "대왕 슬라임" },
        // 3부
        { "BloodMaggot", "흡혈 구더기" },
        { "Parasite", "기생충" },
        { "BloodSpore", "혈액 포자" },
        { "ParasiteHost", "기생 숙주" },
        { "GiantMaggot", "거대 구더기" },
        { "BloodGrub", "피구더기" },
    };

    public static string Get(GameObject go)
    {
        if (go == null) return "적";
        string raw = go.name;
        int cut = raw.IndexOf('(');
        if (cut > 0) raw = raw.Substring(0, cut);
        raw = raw.Trim();
        return Names.TryGetValue(raw, out string name) ? name : raw;
    }
}
