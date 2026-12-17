using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 보스 유물 선택 화면 (휴식·보물방 화면과 같은 모양). 유물 3개 중 1개를 누르거나 건너뛴다.
/// 얻는 순간 발동하는 유물도 여기서 처리한다.
///  - 빈 새장: 덱 보기 화면(CardPileViewer 고르기 모드)에서 카드 2장 무료 제거
///  - 연금술사의 도가니: 같은 화면에서 3장 골라 무작위 카드로 바꾸고 강화
///  - 도굴꾼의 자루: 기본 카드를 전부 무작위 카드로 교체 (고르기 없음)
/// </summary>
public class BossRelicUI : MonoBehaviour
{
    public bool Closed { get; private set; }

    private static readonly Color TextColor = new Color(1f, .9f, .73f);
    private static readonly Color ButtonColor = new Color(.2f, .13f, .08f, 1f);
    private static readonly Color RelicColor = new Color(.16f, .1f, .06f, 1f);
    private const float RelicSpacing = 570f;

    private readonly List<RelicData> offers = new List<RelicData>();
    private Canvas canvas;
    private RectTransform panel;
    private TMP_FontAsset font;

    // 덱에서 카드를 고르는 단계 (빈 새장 / 연금술사의 도가니)
    private int pickTotal;
    private int pickLeft;
    private string pickTitle;
    private System.Action<CardData> pickAction;

    public void Initialize(List<RelicData> relics)
    {
        offers.AddRange(relics);
        RoomRunData.RunReset += CloseForNewRun;

        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 310;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        // 다른 특수방 화면과 같은 폰트 (없으면 TMP 기본)
        SpecialRoomTrigger sample = Resources.FindObjectsOfTypeAll<SpecialRoomTrigger>().Length > 0
            ? Resources.FindObjectsOfTypeAll<SpecialRoomTrigger>()[0] : null;
        font = sample != null && sample.font != null ? sample.font : TMP_Settings.defaultFontAsset;

        panel = Element("Black background", transform, Vector2.zero, new Vector2(1920, 1080));
        panel.anchorMin = Vector2.zero; panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        panel.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, .94f);
        Render();
        GameSfx.Play(Sfx.UiOpen);
    }

    private void CloseForNewRun()
    {
        Closed = true;
        Destroy(gameObject);
    }

    private void OnDestroy() => RoomRunData.RunReset -= CloseForNewRun;

    private void Render()
    {
        foreach (Transform child in panel) { child.gameObject.SetActive(false); Destroy(child.gameObject); }

        Text("보스 유물", new Vector2(0, 430), new Vector2(1300, 80), 46);
        Text("하나를 고르세요. 강하지만 대가가 따릅니다.", new Vector2(0, 365), new Vector2(1400, 50), 28);

        for (int i = 0; i < offers.Count; i++)
        {
            RelicData relic = offers[i];
            float x = (i - (offers.Count - 1) * 0.5f) * RelicSpacing;
            Button card = Button("", new Vector2(x, 20), new Vector2(520, 520), () => Pick(relic), RelicColor);

            float textTop = 170f;
            if (relic.icon != null)
            {
                var icon = Element("Relic icon", card.transform, new Vector2(0, 150), new Vector2(140, 140));
                var image = icon.gameObject.AddComponent<Image>();
                image.sprite = relic.icon; image.preserveAspect = true; image.raycastTarget = false;
                textTop = 40f;
            }
            Text($"<b>{relic.relicName}</b>", new Vector2(0, textTop), new Vector2(460, 70), 36, card.transform);
            Text(relic.description, new Vector2(0, textTop - 170f), new Vector2(460, 260), 26, card.transform);
        }

        Button("건너뛰기", new Vector2(0, -410), new Vector2(420, 70), () => Closed = true);
    }

    private void Pick(RelicData relic)
    {
        if (relic == null || !RoomRunData.Relics.TryAcquire(relic))
        {
            Closed = true;
            return;
        }

        Debug.Log($"[Relic] 보스 유물 획득: {relic.relicName}");
        GameSfx.Play(Sfx.RelicGet);
        if (GameFx.Instance != null)
            GameFx.Instance.Banner(relic.relicName, "보스 유물 획득", new Color(0.95f, 0.78f, 0.35f, 1f), 1.4f);

        switch (relic.relicId)
        {
            case RelicEffects.EmptyCage:
                StartDeckPicks("빈 새장: 제거할 카드를 고르세요", RelicEffects.EmptyCageRemoveCount,
                    card => GameManager.Instance.RemoveCard(card));
                return;
            case RelicEffects.AlchemistCrucible:
                StartDeckPicks("연금술사의 도가니: 바꿀 카드를 고르세요", RelicEffects.CrucibleTransformCount,
                    TransformAndUpgrade);
                return;
            case RelicEffects.RobberSack:
                ReplaceBasicCards();
                break;
        }
        Closed = true;
    }

    // 도굴꾼의 자루: 기본 카드(베기, 막기, 뒷걸음, 어깨치기 … 강화판 포함)를 전부 무작위 카드로
    private static void ReplaceBasicCards()
    {
        RoomEconomy economy = FindFirstObjectByType<RoomEconomy>();
        if (economy == null) { Debug.LogWarning("도굴꾼의 자루: RoomEconomy 가 없어 카드를 바꿀 수 없습니다."); return; }

        GameManager game = GameManager.Instance;
        var basics = new List<CardData>();
        foreach (CardData card in game.Deck)
            if (card != null && card.IsDesigned && card.Rarity == CardRarity.Basic) basics.Add(card);

        int replaced = 0;
        foreach (CardData card in basics)
        {
            CardData next = economy.RandomCard();
            if (next == null || !game.RemoveCard(card, false)) continue;
            game.AddCard(next);
            replaced++;
        }
        Debug.Log($"[Relic] 도굴꾼의 자루: 기본 카드 {replaced}장 교체");
    }

    // 연금술사의 도가니: 고른 카드를 무작위 카드의 강화판으로
    private static void TransformAndUpgrade(CardData card)
    {
        RoomEconomy economy = FindFirstObjectByType<RoomEconomy>();
        CardData next = economy != null ? economy.RandomCard(new List<CardData> { card }) : null;
        if (next == null || !GameManager.Instance.RemoveCard(card, false)) return;
        CardData upgraded = next.GetUpgraded();
        GameManager.Instance.AddCard(upgraded != null ? upgraded : next);
    }

    // 덱 보기 화면에서 count 장을 한 장씩 골라 action 을 적용한다 (닫기/ESC = 남은 선택 포기)
    private void StartDeckPicks(string title, int count, System.Action<CardData> action)
    {
        pickTitle = title;
        pickTotal = count;
        pickLeft = count;
        pickAction = action;
        PickNext();
    }

    private void PickNext()
    {
        if (pickLeft <= 0 || GameManager.Instance.Deck.Count == 0)
        {
            Closed = true;
            return;
        }

        string title = $"{pickTitle} ({pickTotal - pickLeft + 1}/{pickTotal})";
        var deck = new List<CardData>(GameManager.Instance.Deck);

        void OnPicked(CardData card)
        {
            if (card != null) pickAction?.Invoke(card);
            pickLeft = card == null ? 0 : pickLeft - 1;
            if (this == null) return;
            PickNext();
        }

        CardPileViewer viewer = FindFirstObjectByType<CardPileViewer>();
        if (viewer != null)
        {
            canvas.enabled = false;
            viewer.OpenPicker(title, deck, OnPicked);
        }
        else
        {
            CardChoiceUI.Open(title, deck, true, OnPicked);
        }
    }

    private RectTransform Element(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform)); var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.sizeDelta = size; rect.anchoredPosition = pos; return rect;
    }

    private void Text(string value, Vector2 pos, Vector2 size, int fontSize, Transform parent = null)
    {
        var label = Element("Label", parent ?? panel, pos, size).gameObject.AddComponent<TextMeshProUGUI>();
        label.text = value; label.font = font;
        label.fontSize = fontSize; label.alignment = TextAlignmentOptions.Center; label.color = TextColor; label.raycastTarget = false;
    }

    private Button Button(string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction action, Color? color = null)
    {
        var rect = Element(string.IsNullOrEmpty(label) ? "Relic" : label, panel, pos, size);
        rect.gameObject.AddComponent<Image>().color = color ?? ButtonColor;
        var button = rect.gameObject.AddComponent<Button>();
        if (!string.IsNullOrEmpty(label)) button.onClick.AddListener(() => GameSfx.Play(Sfx.UiClick));
        button.onClick.AddListener(action);
        if (!string.IsNullOrEmpty(label)) Text(label, Vector2.zero, size - new Vector2(35, 15), 25, rect);
        return button;
    }
}
