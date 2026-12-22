using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 상점방 전용 화면 (휴식·보물방 SpecialRoomUI 와 같은 모양).
///  - 상품 카드 5장 + 가격 버튼 (팔린 칸은 '판매 완료')
///  - 카드 제거: 덱 보기 창(CardPileViewer)을 '고르기 모드'로 열어 덱 전체에서 클릭해 고른다
///    (창을 못 찾으면 CardChoiceUI 로 대신한다)
///  - 나가기: 화면을 닫고 이동 잠금을 푼다. 다시 들어오면 같은 상품으로 열린다
/// 상품과 가격은 RoomEconomy 에 저장되고, 이 화면은 그 상태를 그리기만 한다.
/// </summary>
public class ShopRoomUI : MonoBehaviour
{
    public bool Closed { get; private set; }

    private static readonly Color TextColor = new Color(1f, .9f, .73f);
    private static readonly Color ButtonColor = new Color(.2f, .13f, .08f, 1f);
    private static readonly Color SoldColor = new Color(.08f, .08f, .08f, 1f);
    private const float CardScale = 1.3f;
    private const float CardSpacing = 310f;

    private ShopRoomTrigger config;
    private RoomContext context;
    private RoomEconomy economy;
    private RectTransform panel;
    private Image merchant;
    private Canvas canvas;
    private CanvasGroup group;
    private bool picking;
    private string notice;
    private bool choiceWasOpen;

    public void Initialize(ShopRoomTrigger settings, RoomContext ctx, RoomEconomy shop)
    {
        config = settings; context = ctx; economy = shop;
        RoomRunData.RunReset += CloseForNewRun;

        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 300;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();

        panel = Element("Black background", transform, Vector2.zero, new Vector2(1920, 1080));
        panel.anchorMin = Vector2.zero; panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        panel.gameObject.AddComponent<Image>().color = Color.black;
        Render();
        GameSfx.Play(Sfx.UiOpen);
    }

    private void CloseForNewRun()
    {
        Closed = true;
        Destroy(gameObject);
    }

    private void OnDestroy() => RoomRunData.RunReset -= CloseForNewRun;

    // (대체 경로) 카드 고르는 창(CardChoiceUI)이 떠 있는 동안 뒤의 버튼을 막고, 닫히면 다시 그린다
    private void Update()
    {
        var frame = ShopMerchant.Portrait;
        if (merchant && merchant.sprite != frame) merchant.sprite = frame;
        if (picking) return;
        bool open = CardChoiceUI.IsOpen;
        if (group != null) group.interactable = group.blocksRaycasts = !open;
        if (choiceWasOpen && !open) Render();
        choiceWasOpen = open;
    }

    private void Render()
    {
        // 이전 버튼은 즉시 비활성화하여 같은 프레임의 중복 클릭을 막습니다.
        foreach (Transform child in panel) { child.gameObject.SetActive(false); Destroy(child.gameObject); }

        var portrait = Element("Merchant", panel, Vector2.zero, new Vector2(240, 240));
        portrait.anchorMin = portrait.anchorMax = portrait.pivot = Vector2.zero;
        portrait.anchoredPosition = new Vector2(48, 32);
        merchant = portrait.gameObject.AddComponent<Image>();
        merchant.sprite = ShopMerchant.Portrait;
        merchant.raycastTarget = false;

        GameManager game = GameManager.Instance;
        Text("상점", new Vector2(0, 450), new Vector2(1300, 80), 42);
        Text($"보유 골드  <color=#e8c25a>{game.Gold}</color>", new Vector2(0, 385), new Vector2(1000, 50), 30);

        IReadOnlyList<RoomEconomy.ShopOffer> offers = economy.GetShopOffers(context.Room);
        if (offers.Count == 0)
            Text("판매할 카드가 없습니다.", new Vector2(0, 110), new Vector2(1300, 100), 30);

        for (int i = 0; i < offers.Count; i++)
        {
            int index = i;
            RoomEconomy.ShopOffer offer = offers[i];
            float x = (i - (offers.Count - 1) * 0.5f) * CardSpacing;

            ShowCard(offer.Card, new Vector2(x, 110), offer.Sold);

            string label = offer.Sold ? "판매 완료" : $"{offer.Price} 골드";
            Button buy = Button(label, new Vector2(x, -110), new Vector2(240, 64), () =>
            {
                if (economy.TryBuy(context.Room, index)) notice = $"{offer.Card.CardName} 획득";
                Render();
            });
            buy.interactable = !offer.Sold && game.CanAfford(offer.Price);
            if (offer.Sold) buy.GetComponent<Image>().color = SoldColor;
        }

        Text(notice ?? "카드를 사거나, 골드를 내고 덱의 카드를 제거할 수 있습니다.",
            new Vector2(0, -205), new Vector2(1600, 80), 28);

        Button remove = Button($"카드 제거 ({economy.RemovePrice} 골드)", new Vector2(0, -310), new Vector2(560, 90), OpenRemovePicker);
        remove.interactable = economy.CanRemove;

        Button("나가기", new Vector2(0, -470), new Vector2(650, 70), () => Closed = true);
    }

    // 카드 제거: 덱 보기 창에서 고른다. 고르는 동안 상점 화면은 잠깐 숨긴다
    private void OpenRemovePicker()
    {
        int price = economy.RemovePrice;
        string title = $"제거할 카드를 고르세요 · {price} 골드";
        var deck = new List<CardData>(GameManager.Instance.Deck);

        void OnPicked(CardData card)
        {
            picking = false;
            if (canvas != null) canvas.enabled = true;
            if (card != null && economy.TryRemoveCard(card))
            {
                notice = $"{card.CardName} 제거 (-{price} 골드)";
                GameSfx.Play(Sfx.CardBurn);
            }
            if (this != null) Render();
        }

        CardPileViewer viewer = FindFirstObjectByType<CardPileViewer>();
        if (viewer != null)
        {
            picking = true;
            canvas.enabled = false;
            viewer.OpenPicker(title, deck, OnPicked);
        }
        else
        {
            CardChoiceUI.Open(title, deck, true, OnPicked);
        }
    }

    // 상품 카드: card_preview 프리팹이 있으면 실제 카드 모양으로, 없으면 글자로
    private void ShowCard(CardData card, Vector2 pos, bool sold)
    {
        if (card == null) return;
        if (config.cardPreview != null)
        {
            CardDisplay view = Instantiate(config.cardPreview, panel);
            var rect = (RectTransform)view.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.anchoredPosition = pos;
            rect.localScale = Vector3.one * CardScale;
            view.Show(card);
            if (sold)
            {
                var dim = view.gameObject.AddComponent<CanvasGroup>();
                dim.alpha = .35f;
            }
            return;
        }
        Text($"<b>{card.CardName}</b> ({card.CostLabel})\n<size=20>{card.Description}</size>",
            pos, new Vector2(280, 300), 26);
    }

    private RectTransform Element(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform)); var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.sizeDelta = size; rect.anchoredPosition = pos; return rect;
    }

    private void Text(string value, Vector2 pos, Vector2 size, int fontSize, Transform parent = null)
    {
        var label = Element("Label", parent ?? panel, pos, size).gameObject.AddComponent<TextMeshProUGUI>();
        label.text = value; label.font = config.font != null ? config.font : TMP_Settings.defaultFontAsset;
        label.fontSize = fontSize; label.alignment = TextAlignmentOptions.Center; label.color = TextColor; label.raycastTarget = false;
    }

    private Button Button(string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction action)
    {
        var rect = Element(label, panel, pos, size); rect.gameObject.AddComponent<Image>().color = ButtonColor;
        var button = rect.gameObject.AddComponent<Button>();
        button.onClick.AddListener(() => GameSfx.Play(Sfx.UiClick));
        button.onClick.AddListener(action);
        Text(label, Vector2.zero, size - new Vector2(35, 15), 25, rect); return button;
    }
}
