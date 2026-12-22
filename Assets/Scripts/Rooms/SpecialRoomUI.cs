using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 휴식·보물방 전용 화면. 보상 상태는 RoomUsageData에만 저장하고 UI는 그 상태를 표시합니다.
///  - 휴식방: 모닥불을 켜고 회복(최대 체력 30%) 또는 강화 중 하나. 보스 유물(흡혈귀의 성배 / 깨진 모루)이 있으면 막힌다
///  - 보물방: 상자를 열면 카드 3장 중 1장 (건너뛰기 가능). 유물은 보스 처치 보상으로 옮겼다
/// </summary>
public class SpecialRoomUI : MonoBehaviour
{
    public bool Closed { get; private set; }
    private const float CardScale = 1.3f;
    private const float CardSpacing = 330f;
    private static readonly Color ButtonColor = new Color(.2f, .13f, .08f, 1);
    private const float FocusScale = 1.32f;

    private SpecialRoomTrigger config;
    private RoomContext context;
    private RoomUsageData state;
    private RectTransform panel;
    private string notice;

    public void Initialize(SpecialRoomTrigger settings, RoomContext ctx, RoomUsageData data, bool openChest = false)
    {
        config = settings; context = ctx; state = data;
        RoomRunData.RunReset += CloseForNewRun;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 300;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        panel = Element("Black background", transform, Vector2.zero, new Vector2(1920,1080));
        panel.anchorMin = Vector2.zero; panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        panel.gameObject.AddComponent<Image>().color = Color.black;
        if (openChest && config.treasure && !state.activated)
        {
            OpenChest(ShowArt(config.chestClosed, config.chestOpen, false));
            return;
        }
        Render();
    }

    private void CloseForNewRun()
    {
        Closed = true;
        Destroy(gameObject);
    }

    private void OnDestroy() => RoomRunData.RunReset -= CloseForNewRun;

    private void Render()
    {
        // 이전 버튼은 즉시 비활성화하여 같은 프레임의 중복 클릭을 막습니다.
        foreach (Transform child in panel) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        Text(config.treasure ? "보물방" : "휴식방", new Vector2(0,450), new Vector2(1300,80), 42);

        if (config.treasure) RenderTreasure();
        else RenderRest();

        Button(state.completed ? "던전으로 돌아가기" : "나가기 (선택 상태 유지)",new Vector2(0,-470),new Vector2(650,70),()=> Closed=true);
    }

    // ───────────────────────── 휴식방 ─────────────────────────

    private void RenderRest()
    {
        Texture2D art = state.activated ? config.campfireLit : config.campfireUnlit;
        bool unlitPlaceholder = !state.activated && art == null;
        if (unlitPlaceholder) art = config.campfireLit;
        ShowArt(art, config.campfireLit, unlitPlaceholder);

        string status = notice ?? state.result;
        if (string.IsNullOrEmpty(status)) status = state.completed ? "이미 이용한 방입니다." :
            state.activated ? "보상 하나를 선택하세요." : "모닥불에 불을 붙이세요.";
        if (state.completed) status = "이미 이용한 방입니다. " + state.result;
        Text(status,new Vector2(0,-150),new Vector2(1600,100),28);

        if (state.completed) return;
        if (!state.activated)
        {
            Button("불 붙이기",new Vector2(0,-270),new Vector2(500,80),() => { state.activated = true; GameSfx.Play(Sfx.BonfireLight); Render(); });
            return;
        }

        bool healBlocked = RelicEffects.BlocksRestHeal;
        var heal = Button(healBlocked ? "회복 불가 (흡혈귀의 성배)" : "최대 체력의 30% 회복",new Vector2(-310,-270),new Vector2(560,90),() =>
        {
            if (!RestRoomController.Recover(state,context.Player.GetComponent<PlayerHealth>()) && string.IsNullOrEmpty(state.result))
                notice="살아 있는 플레이어의 PlayerHealth가 필요합니다.";
            Render();
        });
        heal.interactable = !healBlocked;

        bool upgradeBlocked = RelicEffects.BlocksRestUpgrade;
        var up = Button(upgradeBlocked ? "강화 불가 (깨진 모루)" : "강화",new Vector2(310,-270),new Vector2(560,90),() =>
        {
            var upgrade = context.Player.GetComponent<IRestRoomUpgrade>();
            RestRoomController.Upgrade(state,context.Player,upgrade); Render();
        });
        up.interactable = !upgradeBlocked;
    }

    // ───────────────────────── 보물방 (카드 3장 중 1장) ─────────────────────────

    private void OpenChest(RawImage chest)
    {
        if (Closed || state.activated) return;
        TreasureRoomController.Prepare(state, FindFirstObjectByType<RoomEconomy>());
        if (config.animateChestOpening && chest != null && config.chestOpen != null)
        {
            GameSfx.Play(Sfx.ChestReveal);
            foreach (Transform child in panel)
                if (child != chest.transform) child.gameObject.SetActive(false);
            StartCoroutine(ChestOpening.Play(chest, config.chestOpen, Render));
            return;
        }
        GameSfx.Play(Sfx.ChestOpen);
        Render();
    }

    private void RenderTreasure()
    {
        if (!state.activated)
        {
            var chest = ShowArt(config.chestClosed, config.chestOpen, false);
            Text(notice ?? "상자를 열어 보상을 확인하세요.",new Vector2(0,-150),new Vector2(1600,100),28);
            Button("상자 열기",new Vector2(0,-270),new Vector2(500,80),() => OpenChest(chest));
            return;
        }

        int count = state.cardOffers.Count;
        if (count == 0)
        {
            ShowArt(config.chestOpen, config.chestOpen, false);
            Text(state.result ?? "상자가 비어 있습니다.",new Vector2(0,-150),new Vector2(1600,100),28);
            return;
        }

        if (state.completed)
        {
            if (state.pickedCardIndex >= 0 && state.pickedCardIndex < count)
                ShowCard(state.cardOffers[state.pickedCardIndex], Vector2.zero).localScale = Vector3.one * FocusScale;
            Text(state.result, new Vector2(0, -275), new Vector2(1600, 70), 30);
            return;
        }

        var cards = new RectTransform[count];
        for (int i = 0; i < count; i++)
        {
            int index = i;
            float x = (i - (count - 1) * 0.5f) * CardSpacing;
            cards[i] = ShowCard(state.cardOffers[i], new Vector2(x, 90));
            Button("가져가기", new Vector2(x, -130), new Vector2(260, 64), () =>
            {
                if (Closed || !TreasureRoomController.Choose(state, index)) return;
                StartCoroutine(FocusReward(cards, index));
            });
        }

        Text("카드 한 장을 고르세요.", new Vector2(0, -225), new Vector2(1600, 70), 28);
        Button("건너뛰기", new Vector2(0, -320), new Vector2(400, 70), () => { TreasureRoomController.Skip(state); Render(); });
    }

    private System.Collections.IEnumerator FocusReward(RectTransform[] cards, int index)
    {
        var chosen = cards[index];
        var start = chosen.anchoredPosition;
        // 선택과 동시에 기존 버튼을 숨기고, 나머지 카드만 한 그룹으로 페이드한다.
        foreach (Transform child in panel)
            if (child.GetComponent<Button>() || child.GetComponent<TextMeshProUGUI>())
                child.gameObject.SetActive(false);
        Text("보물방", new Vector2(0, 450), new Vector2(1300, 80), 42);
        var others = Element("Other cards", panel, Vector2.zero, panel.rect.size);
        var fade = others.gameObject.AddComponent<CanvasGroup>();
        fade.blocksRaycasts = false;
        foreach (var card in cards)
            if (card != chosen) card.SetParent(others, false);
        chosen.SetAsLastSibling();

        const float duration = .46f;
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            fade.alpha = 1f - Mathf.SmoothStep(0, 1, t / .19f);
            chosen.anchoredPosition = Vector2.Lerp(start, Vector2.zero, Mathf.SmoothStep(0, 1, t / .34f));
            float scale = t < .32f
                ? Mathf.SmoothStep(1f, FocusScale + .06f, t / .32f)
                : Mathf.SmoothStep(FocusScale + .06f, FocusScale, (t - .32f) / (duration - .32f));
            chosen.localScale = Vector3.one * scale;
            yield return null;
        }
        Render();
    }

    // ───────────────────────── 그리기 도우미 ─────────────────────────

    private RawImage ShowArt(Texture2D art, Texture2D layoutArt, bool dim)
    {
        if (art == null) return null;
        var image = Element("Room art", panel, new Vector2(0,140), new Vector2(900,506));
        var raw = image.gameObject.AddComponent<RawImage>(); raw.texture = art;
        raw.color = dim ? new Color(0.16f,0.16f,0.16f,1) : Color.white;
        raw.raycastTarget = false;
        // 상태별 원본 해상도가 조금 달라도 같은 영역에 표시하여 전환 시 크기 변화를 막습니다.
        Texture2D layout = layoutArt != null ? layoutArt : art;
        float aspect = (float)layout.width / layout.height;
        image.sizeDelta = aspect >= 900f/506f ? new Vector2(900,900/aspect) : new Vector2(506*aspect,506);
        return raw;
    }

    private RectTransform ShowCard(CardData card, Vector2 pos)
    {
        var slot = Element("Reward card", panel, pos, new Vector2(300, 300));
        if (card == null) return slot;
        if (config.cardPreview != null)
        {
            CardDisplay view = Instantiate(config.cardPreview, slot);
            var rect = (RectTransform)view.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = Vector3.one * CardScale;
            view.Show(card);
            return slot;
        }
        Text($"<b>{card.CardName}</b> ({card.CostLabel})\n<size=20>{card.Description}</size>", Vector2.zero, slot.sizeDelta, 26, slot);
        return slot;
    }

    private RectTransform Element(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var go=new GameObject(name,typeof(RectTransform)); var rect=go.GetComponent<RectTransform>();
        rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.sizeDelta=size;rect.anchoredPosition=pos;return rect;
    }
    private void Text(string value,Vector2 pos,Vector2 size,int fontSize,Transform parent=null)
    {
        var label=Element("Label",parent ?? panel,pos,size).gameObject.AddComponent<TextMeshProUGUI>();
        label.text=value;label.font=config.font != null ? config.font : TMP_Settings.defaultFontAsset;
        label.fontSize=fontSize;label.alignment=TextAlignmentOptions.Center;label.color=new Color(1,.9f,.73f);label.raycastTarget=false;
    }
    private Button Button(string label,Vector2 pos,Vector2 size,UnityEngine.Events.UnityAction action)
    {
        var rect=Element(label,panel,pos,size);rect.gameObject.AddComponent<Image>().color=ButtonColor;
        var button=rect.gameObject.AddComponent<Button>();
        button.onClick.AddListener(() => GameSfx.Play(Sfx.UiClick));
        button.onClick.AddListener(action);
        Text(label,Vector2.zero,size-new Vector2(35,15),25,rect);return button;
    }
}
