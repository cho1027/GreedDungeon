using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 휴식방 '강화' 연결 지점 (IRestRoomUpgrade). CardEngineHost 가 플레이어에 자동으로 붙인다.
/// 덱에서 강화할 수 있는 카드 한 장을 골라 강화(+) 버전으로 바꾼다.
/// </summary>
public class CardUpgradeStation : MonoBehaviour, IRestRoomUpgrade
{
    public bool TryUpgrade(GridPlayer player, out string message)
    {
        if (!GameManager.HasInstance)
        {
            message = "GameManager 가 없습니다.";
            return false;
        }
        List<CardData> candidates = UpgradeCandidates();
        if (candidates.Count == 0)
        {
            message = "강화할 수 있는 카드가 없습니다.";
            return false;
        }
        CardChoiceUI.Open("강화할 카드를 고르세요", candidates, false, card => Upgrade(card));
        message = "강화할 카드를 고르세요.";
        return true;
    }

    /// <summary>덱에서 강화할 수 있는 카드 목록 (같은 카드는 한 번만)</summary>
    public static List<CardData> UpgradeCandidates()
    {
        var list = new List<CardData>();
        foreach (CardData card in GameManager.Instance.Deck)
            if (card != null && card.CanUpgrade && !list.Contains(card)) list.Add(card);
        return list;
    }

    /// <summary>덱의 그 카드 한 장을 강화 버전으로 바꾼다</summary>
    public static bool Upgrade(CardData card)
    {
        if (card == null || !card.CanUpgrade) return false;
        CardData upgraded = card.GetUpgraded();
        if (upgraded == null || !GameManager.Instance.RemoveCard(card, false)) return false;
        GameManager.Instance.AddCard(upgraded);
        Debug.Log($"[Card] {card.CardName} → {upgraded.CardName} 강화");
        GameSfx.Play(Sfx.Anvil);
        return true;
    }
}
