using System.Collections.Generic;

/// <summary>
/// 보물방 규칙: 상자를 열면 카드 3장 (엘리트 보상과 같은 확률) 중 1장을 고른다. 건너뛸 수도 있다.
/// 유물은 보물방에서 주지 않는다 (보스 처치 보상 → BossRelicReward).
/// 후보는 처음 열 때만 정하고, 다시 들어와도 같은 카드가 나온다 (RoomUsageData 에 저장).
/// </summary>
public static class TreasureRoomController
{
    /// <summary>상자를 연다 (후보가 없을 때만 새로 뽑는다)</summary>
    public static bool Prepare(RoomUsageData data, RoomEconomy economy)
    {
        if (data == null) return false;
        data.activated = true;
        if (data.cardOffers.Count > 0) return true;
        if (economy == null) { data.result = "카드 보상을 만들 수 없습니다 (RoomEconomy 없음)."; return false; }

        List<CardData> cards = economy.RollTreasureCards();
        if (cards == null || cards.Count == 0) { data.result = "보상으로 줄 카드가 없습니다."; return false; }
        data.cardOffers.AddRange(cards);
        return true;
    }

    /// <summary>후보 중 한 장을 덱에 넣는다</summary>
    public static bool Choose(RoomUsageData data, int index)
    {
        if (data == null || !data.activated || data.completed) return false;
        if (index < 0 || index >= data.cardOffers.Count || data.cardOffers[index] == null) return false;

        CardData card = data.cardOffers[index];
        GameManager.Instance.AddCard(card);
        data.pickedCardIndex = index;
        data.completed = true;
        data.result = $"{card.CardName} 획득";
        GameSfx.Play(Sfx.CardPick);
        return true;
    }

    /// <summary>아무것도 받지 않고 끝낸다</summary>
    public static void Skip(RoomUsageData data)
    {
        if (data == null || data.completed) return;
        data.pickedCardIndex = -1;
        data.completed = true;
        data.result = "카드를 받지 않았습니다.";
    }
}
