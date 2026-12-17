using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 전투 보상과 상점 (카드 기획서 9장 기준).
///  - 일반 전투: 골드 10~20, 카드 3장 중 1장 (일반 60% / 특수 35% / 희귀 5%, 희귀가 안 나올 때마다 희귀 +1%)
///  - 엘리트 전투: 골드 25~35, 카드 3장 중 1장 (특수 70% / 희귀 30%)
///  - 보스: 처치하면 판 클리어 (카드 보상 없음)
///  - 상점: 카드 5장 (일반 2, 특수 2, 희귀 1), 가격 50 / 75 / 150 (±10%)
///          카드 제거 75골드 (사용할 때마다 +25). 카드 강화는 상점에서 빠짐 (휴식방에서만)
/// 카드 보상은 언제든 건너뛸 수 있다. 기본 카드(베기, 막기 등)는 보상에 나오지 않는다.
/// 상점 화면은 ShopRoomUI (상점방 입장 트리거 ShopRoomTrigger) 가 그리고, 여기는 상품·가격·구매 규칙만 맡는다.
/// </summary>
public class RoomEconomy : MonoBehaviour
{
    [SerializeField] private BattleTurnManager _battle;
    [Tooltip("보상/상점에 나올 수 있는 카드 (기획서 카드는 희귀도에 따라, 예전 카드는 '일반'으로 취급)")]
    [SerializeField] private List<CardData> _pool = new List<CardData>();

    [Header("골드")]
    [SerializeField] private Vector2Int _normalGold = new Vector2Int(10, 20);
    [SerializeField] private Vector2Int _eliteGold = new Vector2Int(25, 35);

    [Header("상점 가격")]
    [Min(0)][SerializeField] private int _commonPrice = 50;
    [Min(0)][SerializeField] private int _uncommonPrice = 75;
    [Min(0)][SerializeField] private int _rarePrice = 150;
    [Min(0)][SerializeField] private int _removePrice = 75;
    [Tooltip("카드 제거를 한 번 쓸 때마다 오르는 가격")]
    [Min(0)][SerializeField] private int _servicePriceStep = 25;

    /// <summary>상점 상품 한 칸. 팔린 뒤에도 칸은 남겨둔다 (Sold)</summary>
    public sealed class ShopOffer
    {
        public CardData Card;
        public int Price;
        public bool Sold;
    }

    private readonly Dictionary<DungeonRoom, List<ShopOffer>> _shops = new Dictionary<DungeonRoom, List<ShopOffer>>();
    private readonly HashSet<DungeonRoom> _rewarded = new HashSet<DungeonRoom>();
    private List<CardData> _reward;
    private int _rewardGold;
    private bool _eliteReward;
    private int _removeCount;
    private int _rareBonus;

    public bool BlocksAction => _reward != null;
    public int RemovePrice => RelicEffects.ApplyShopPrice(_removePrice + _servicePriceStep * _removeCount); // 탐욕의 화신 +50%

    private void Awake()
    {
        _battle.Economy = this;
    }

    private void OnEnable() => _battle.CombatEnded += OnCombatEnded;
    private void OnDisable()
    {
        _battle.CombatEnded -= OnCombatEnded;
    }

    // ───────────────────────── 카드 뽑기 ─────────────────────────

    private List<CardData> Candidates(CardRarity rarity, ICollection<CardData> exclude)
    {
        var list = new List<CardData>();
        foreach (CardData card in _pool)
        {
            if (card == null || card.Upgraded || exclude.Contains(card) || list.Contains(card)) continue;
            if (card.IsDesigned && card.Rarity == CardRarity.Basic) continue;
            if (card.Rarity == rarity) list.Add(card);
        }
        return list;
    }

    private CardData Pick(CardRarity rarity, ICollection<CardData> exclude)
    {
        // 원하는 등급이 비어 있으면 가까운 등급에서
        CardRarity[] order = rarity switch
        {
            CardRarity.Rare => new[] { CardRarity.Rare, CardRarity.Uncommon, CardRarity.Common },
            CardRarity.Uncommon => new[] { CardRarity.Uncommon, CardRarity.Common, CardRarity.Rare },
            _ => new[] { CardRarity.Common, CardRarity.Uncommon, CardRarity.Rare }
        };
        foreach (CardRarity r in order)
        {
            List<CardData> list = Candidates(r, exclude);
            if (list.Count > 0) return list[Random.Range(0, list.Count)];
        }
        return null;
    }

    private CardRarity RollRarity(bool elite)
    {
        float roll = Random.value * 100f;
        if (elite) return roll < 30f ? CardRarity.Rare : CardRarity.Uncommon;
        float rare = 5f + _rareBonus;
        if (roll < rare) return CardRarity.Rare;
        if (roll < rare + 35f) return CardRarity.Uncommon;
        return CardRarity.Common;
    }

    private List<CardData> RollReward(bool elite)
    {
        var result = new List<CardData>();
        bool gotRare = false;
        for (int i = 0; i < 3; i++)
        {
            CardRarity rarity = RollRarity(elite);
            CardData card = Pick(rarity, result);
            if (card == null) break;
            gotRare |= card.Rarity == CardRarity.Rare;
            result.Add(card);
        }
        if (!elite) _rareBonus = gotRare ? 0 : _rareBonus + 1;
        return result;
    }

    private List<ShopOffer> RollShop()
    {
        var offers = new List<ShopOffer>();
        var taken = new List<CardData>();
        foreach (CardRarity rarity in new[] { CardRarity.Common, CardRarity.Common, CardRarity.Uncommon, CardRarity.Uncommon, CardRarity.Rare })
        {
            CardData card = Pick(rarity, taken);
            if (card == null) break;
            taken.Add(card);
            int basePrice = card.Rarity == CardRarity.Rare ? _rarePrice : card.Rarity == CardRarity.Uncommon ? _uncommonPrice : _commonPrice;
            int price = Mathf.RoundToInt(basePrice * Random.Range(0.9f, 1.1f));
            offers.Add(new ShopOffer { Card = card, Price = RelicEffects.ApplyShopPrice(price) }); // 탐욕의 화신 +50%
        }
        return offers;
    }

    /// <summary>보물방 카드 후보 3장 (엘리트 보상과 같은 확률: 특수 70% / 희귀 30%)</summary>
    public List<CardData> RollTreasureCards() => RollReward(true);

    /// <summary>
    /// 무작위 카드 한 장 (일반 전투 보상과 같은 희귀도 확률, 기본 카드 제외).
    /// 보스 유물 '도굴꾼의 자루', '연금술사의 도가니' 가 쓴다. 후보가 없으면 null
    /// </summary>
    public CardData RandomCard(ICollection<CardData> exclude = null)
    {
        return Pick(RollRarity(false), exclude ?? new List<CardData>());
    }

    // ───────────────────────── 전투 보상 ─────────────────────────

    private void OnCombatEnded(DungeonRoom room)
    {
        if (!_rewarded.Add(room)) return;
        RoomType type = room.Data != null ? room.Data.RoomType : RoomType.Normal;
        if (type == RoomType.Boss) return; // 보스 처치 = 판 클리어 (GameManager)

        _eliteReward = type == RoomType.Elite;
        Vector2Int range = _eliteReward ? _eliteGold : _normalGold;
        _rewardGold = Random.Range(range.x, range.y + 1);
        GameManager.Instance.AddGold(_rewardGold);
        _reward = RollReward(_eliteReward);
    }

    /// <summary>전투 보상 창이 떠 있는지</summary>
    public bool HasPendingReward => _reward != null;

    /// <summary>시연 모드: 보상 카드 중 index 번째를 고른다 (없으면 건너뛰기)</summary>
    public void ShowcaseClaim(int index)
    {
        if (_reward == null) return;
        ClaimReward(index >= 0 && index < _reward.Count ? _reward[index] : null);
    }

    private void ClaimReward(CardData card)
    {
        _reward = null;
        if (card != null) GameManager.Instance.AddCard(card);
    }

    // ───────────────────────── 상점 (ShopRoomUI 가 호출) ─────────────────────────

    /// <summary>그 상점방의 상품 (처음 열 때 정하고, 다시 들어와도 같은 상품)</summary>
    public IReadOnlyList<ShopOffer> GetShopOffers(DungeonRoom room)
    {
        if (room == null) return new List<ShopOffer>();
        if (!_shops.TryGetValue(room, out List<ShopOffer> offers))
        {
            offers = RollShop();
            _shops.Add(room, offers);
        }
        return offers;
    }

    /// <summary>상품 구매. 골드가 모자라거나 이미 팔렸으면 false</summary>
    public bool TryBuy(DungeonRoom room, int index)
    {
        IReadOnlyList<ShopOffer> offers = GetShopOffers(room);
        if (index < 0 || index >= offers.Count) return false;
        ShopOffer offer = offers[index];
        if (offer.Sold || offer.Card == null) return false;
        if (!GameManager.Instance.TrySpendGold(offer.Price)) return false;
        offer.Sold = true;
        GameManager.Instance.AddCard(offer.Card);
        return true;
    }

    public bool CanRemove => GameManager.Instance.Deck.Count > 0 && GameManager.Instance.CanAfford(RemovePrice);

    /// <summary>골드를 내고 덱에서 그 카드 한 장을 뺀다</summary>
    public bool TryRemoveCard(CardData card)
    {
        GameManager game = GameManager.Instance;
        if (card == null || !game.CanAfford(RemovePrice)) return false;
        if (!game.RemoveCard(card)) return false;
        game.TrySpendGold(RemovePrice);
        _removeCount++;
        return true;
    }

    // ───────────────────────── 화면 (전투 보상) ─────────────────────────

    private void OnGUI()
    {
        if (GameManager.Instance.IsRunOver || CardChoiceUI.IsOpen) return;
        if (_reward == null) return;
        Matrix4x4 previous = GameGUI.Begin();
        try
        {
            DrawReward();
        }
        finally
        {
            GameGUI.End(previous);
        }
    }

    private const float PanelWidth = 980f;
    private const float CardButtonHeight = 120f;

    private void DrawReward()
    {
        // 내용 높이에 맞춘 창을 화면 정중앙에
        float height = 60f + 56f + 44f + _reward.Count * (CardButtonHeight + 20f) + 90f;
        GUILayout.BeginArea(GameGUI.CenterRect(PanelWidth, height), GameGUI.Panel);
        GUILayout.Label($"{(_eliteReward ? "엘리트 " : "")}전투 보상   <color=#e8c25a>+{_rewardGold} 골드</color>", GameGUI.Title, GUILayout.Height(56));
        GUILayout.Label("카드 한 장을 선택하세요.", GameGUI.Label, GUILayout.Height(44));
        foreach (CardData card in _reward)
        {
            if (GameGUI.CardButtonWithTips(GameGUI.CardText(card), card, GUILayout.Height(CardButtonHeight)))
            {
                ClaimReward(card);
                break;
            }
        }
        if (_reward != null && GUILayout.Button("건너뛰기", GameGUI.Button, GUILayout.Height(64))) ClaimReward(null);
        GUILayout.EndArea();
    }
}
