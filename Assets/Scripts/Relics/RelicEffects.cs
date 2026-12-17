using UnityEngine;

/// <summary>
/// 보스 유물 효과를 한곳에서 판단한다. 다른 시스템은 여기 값을 물어보기만 한다.
///  - 행동 자원 +1 (6종): 주인 잃은 금관, 흡혈귀의 성배, 깨진 모루, 눈먼 투구, 납 장화, 썩은 심장
///  - 각 유물의 대가: 골드 획득 불가 / 휴식방 회복 불가 / 휴식방 강화 불가 / 적 예고 숨김 / 무료 이동 없음 / 전투 시작 부패
///  - 빈 새장: 얻을 때 카드 2장 제거 (BossRelicUI 가 처리)
///  - 탐욕의 화신: 전투 시작 시 골드 100당 힘 +1, 상점 가격 +50%
///  2차:
///  - 폭주하는 박차: 기세가 턴 끝에 줄지 않음 / 이동 안 한 턴은 기세 0 (CardEngine.OnTurnEnd)
///  - 뿌리박힌 발: 이동 안 한 턴 끝에 방어도 8 / 무료 이동 없음 (CardEngine.OnTurnEnd, BattleTurnManager)
///  - 광인의 눈: 매 턴 2장 더 뽑음 / 뽑은 카드 코스트 0~3 무작위 (DeckManager)
///  - 봉인된 손: 턴 끝에 손패를 버리지 않음 (DeckManager)
///  - 도굴꾼의 자루 / 연금술사의 도가니: 얻을 때 덱을 바꾼다 (BossRelicUI)
/// 유물 ID 는 RoomFeatures/BossRelics 의 RelicData 에셋 relicId 와 같아야 한다.
/// </summary>
public static class RelicEffects
{
    public const string GoldCrown = "boss.gold_crown";           // 주인 잃은 금관
    public const string VampireChalice = "boss.vampire_chalice"; // 흡혈귀의 성배
    public const string BrokenAnvil = "boss.broken_anvil";       // 깨진 모루
    public const string BlindHelm = "boss.blind_helm";           // 눈먼 투구
    public const string LeadBoots = "boss.lead_boots";           // 납 장화
    public const string RottenHeart = "boss.rotten_heart";       // 썩은 심장
    public const string EmptyCage = "boss.empty_cage";           // 빈 새장
    public const string GreedAvatar = "boss.greed_avatar";       // 탐욕의 화신
    public const string RushingSpur = "boss.rushing_spur";       // 폭주하는 박차
    public const string RootedFoot = "boss.rooted_foot";         // 뿌리박힌 발
    public const string MadEye = "boss.mad_eye";                 // 광인의 눈
    public const string SealedHand = "boss.sealed_hand";         // 봉인된 손
    public const string RobberSack = "boss.robber_sack";         // 도굴꾼의 자루
    public const string AlchemistCrucible = "boss.alchemist_crucible"; // 연금술사의 도가니

    // 수치 (기획서 기준, 회의에서 바꾸면 여기만 고친다)
    public const int RottenHeartDecayDamage = 2;
    public const int RottenHeartDecayTurns = 2;
    public const int GreedGoldPerStrength = 100;
    public const float GreedShopPriceMultiplier = 1.5f;
    public const int EmptyCageRemoveCount = 2;
    public const int RootedFootBlock = 8;
    public const int MadEyeBonusDraw = 2;
    public const int MadEyeMaxCost = 3;
    public const int CrucibleTransformCount = 3;

    private static readonly string[] CostRelics =
    {
        GoldCrown, VampireChalice, BrokenAnvil, BlindHelm, LeadBoots, RottenHeart
    };

    public static bool Has(string relicId) => RoomRunData.Relics != null && RoomRunData.Relics.Has(relicId);

    /// <summary>매 턴 추가 행동 자원 (행동 자원 +1 유물 개수)</summary>
    public static int BonusCost
    {
        get
        {
            int bonus = 0;
            foreach (string id in CostRelics) if (Has(id)) bonus++;
            return bonus;
        }
    }

    public static bool BlocksGold => Has(GoldCrown);
    public static bool BlocksRestHeal => Has(VampireChalice);
    public static bool BlocksRestUpgrade => Has(BrokenAnvil);
    public static bool HidesEnemyIntent => Has(BlindHelm);
    public static bool RemovesFreeMove => Has(LeadBoots) || Has(RootedFoot);
    public static bool KeepsMomentum => Has(RushingSpur);
    public static bool BlocksWhenHolding => Has(RootedFoot);
    public static int BonusDraw => Has(MadEye) ? MadEyeBonusDraw : 0;
    public static bool RandomizesDrawnCost => Has(MadEye);
    public static bool KeepsHand => Has(SealedHand);

    /// <summary>상점 가격 배율 (탐욕의 화신이면 1.5)</summary>
    public static float ShopPriceMultiplier => Has(GreedAvatar) ? GreedShopPriceMultiplier : 1f;

    public static int ApplyShopPrice(int price) => Mathf.RoundToInt(price * ShopPriceMultiplier);

    /// <summary>전투 시작 직후 (BattleTurnManager.StartCombat 이 부른다)</summary>
    public static void OnCombatStarted(BattleTurnManager battle)
    {
        if (battle == null) return;

        if (Has(GreedAvatar) && GameManager.HasInstance)
        {
            int strength = GameManager.Instance.Gold / GreedGoldPerStrength;
            if (strength > 0)
            {
                battle.AddCardStrength(strength);
                Debug.Log($"[Relic] 탐욕의 화신: 골드 {GameManager.Instance.Gold} → 힘 +{strength}");
            }
        }

        if (Has(RottenHeart) && battle.PlayerStatus != null)
        {
            battle.PlayerStatus.Apply(StatusType.Decay, RottenHeartDecayTurns, RottenHeartDecayDamage, StatusStackRule.AddTurns);
            Debug.Log($"[Relic] 썩은 심장: 부패 {RottenHeartDecayDamage} ({RottenHeartDecayTurns}턴)");
        }
    }
}
