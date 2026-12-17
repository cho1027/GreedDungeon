using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 클리어 연출. 씬에 둘 필요 없다 (게임 시작 시 스스로 만들어진다).
///  1) 보스가 쓰러지는 순간: 하얀 섬광 + 잠깐 슬로모션
///  2) 스테이지 클리어 (마지막 스테이지가 아닌 보스): 위아래 검은 띠 → "제N스테이지 정복 / ○○ 처치" → 포탈 안내 → 걷힘
///  3) 판 클리어 (마지막 보스): 화면이 어두워지고 금빛 불씨가 떠오르며 "그리드 던전 정복",
///     기록(도달 스테이지·처치 수·골드·덱·유물·플레이 시간)이 하나씩 올라오고 [타이틀로] [다시 하기] 버튼
///     '덱' 줄을 누르면 마지막 덱 + 제거한 카드를 카드 모양으로, '유물' 줄을 누르면 가진 유물과 능력을 보여 준다
/// 글자·시간은 아래 상수에서 고친다.
/// </summary>
public class ClearCinematic : MonoBehaviour
{
    private const string RunClearTitle = "그리드 던전 정복";
    private const string RunClearSub = "모든 보스가 쓰러졌다. 금화의 무게만이 남았다.";
    private static readonly Color Gold = new Color(0.98f, 0.82f, 0.42f, 1f);
    private static readonly Color Bone = new Color(0.92f, 0.86f, 0.74f, 1f);
    private static readonly Color Dim = new Color(0.68f, 0.62f, 0.54f, 1f);

    private static ClearCinematic _instance;

    /// <summary>스테이지/판 클리어 연출 중 (보스 유물 창은 이게 끝난 뒤 열린다)</summary>
    public static bool IsPlaying => _instance != null && _instance._seq != null;

    private Canvas _canvas;
    private RectTransform _root;
    private Image _flash, _dark, _barTop, _barBottom;
    private CanvasGroup _titleGroup, _statsGroup, _buttonsGroup;
    private TextMeshProUGUI _title, _sub, _hint;
    private RectTransform _line;
    private readonly List<(TextMeshProUGUI label, TextMeshProUGUI value)> _rows = new List<(TextMeshProUGUI, TextMeshProUGUI)>();
    private readonly List<(RectTransform t, Image img, Vector2 v, float life, float max)> _embers = new List<(RectTransform, Image, Vector2, float, float)>();
    private bool _embersOn;
    private TMP_FontAsset _font;

    private GameManager _game;
    private string _lastBossName = "보스";
    private Coroutine _seq;
    private bool _runClearShown;

    // 판 클리어 순간의 기록 (덱 / 제거한 카드 / 유물)
    private readonly List<CardData> _finalDeck = new List<CardData>();
    private readonly List<CardData> _finalRemoved = new List<CardData>();
    private readonly List<RelicData> _finalRelics = new List<RelicData>();
    private readonly List<string> _finalRelicIds = new List<string>();
    private CardDisplay _cardPrefab;
    private GameObject _popup;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;
        var go = new GameObject("Clear Cinematic");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<ClearCinematic>();
    }

    private void Awake()
    {
        EnemyHealth.AnyDied += OnEnemyDied;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        EnemyHealth.AnyDied -= OnEnemyDied;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        if (_game != null) { _game.StageCleared -= OnStageCleared; _game.RunEnded -= OnRunEnded; }
        if (_instance == this) _instance = null;
    }

    // 새 씬(타이틀/다시 하기)에서는 화면을 치운다
    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
    {
        if (_seq != null) { StopCoroutine(_seq); _seq = null; }
        _runClearShown = false;
        _embersOn = false;
        if (_canvas != null) Destroy(_canvas.gameObject);
        _canvas = null;
        if (_recordPopup && _popup != null) Destroy(_popup);
        _popup = null;
        _recordPopup = false;
        InputBlock.Release(this);
        _embers.Clear();
        _rows.Clear();
    }

    private void Update()
    {
        if (_game == null && GameManager.HasInstance)
        {
            _game = GameManager.Instance;
            _game.StageCleared += OnStageCleared;
            _game.RunEnded += OnRunEnded;
        }
        StepEmbers();

        if (!_recordPopup && _popup != null && EscapePressed()) ClosePopup();
    }

    private static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    // ───────────────────────── 이벤트 ─────────────────────────

    private void OnEnemyDied(EnemyHealth health)
    {
        if (health == null) return;
        EnemyController ec = health.GetComponent<EnemyController>();
        if (ec == null || !ec.IsBoss) return;
        _lastBossName = ec.DisplayName;
        StartCoroutine(BossFallMoment());
    }

    private void OnStageCleared(int stage)
    {
        if (_seq != null) StopCoroutine(_seq);
        _seq = null;
        _seq = StartCoroutine(StageClearRoutine(stage));
    }

    private void OnRunEnded(RunResult result)
    {
        if (!result.IsCleared || _runClearShown) return;
        _runClearShown = true;
        if (_seq != null) StopCoroutine(_seq);
        _seq = StartCoroutine(RunClearRoutine(result));
    }

    // ───────────────────────── 1) 보스가 쓰러지는 순간 ─────────────────────────

    private IEnumerator BossFallMoment()
    {
        EnsureUI();
        float prev = Time.timeScale;
        if (prev > 0f && !GameSettingsUI.IsOpen) Time.timeScale = 0.2f;

        _flash.color = new Color(1f, 0.96f, 0.85f, 0.85f);
        float t = 0f;
        while (t < 0.9f)
        {
            t += Time.unscaledDeltaTime;
            _flash.color = new Color(1f, 0.96f, 0.85f, Mathf.Lerp(0.85f, 0f, t / 0.6f));
            yield return null;
        }
        _flash.color = Color.clear;
        if (Time.timeScale > 0f && Time.timeScale < 1f && !GameSettingsUI.IsOpen) Time.timeScale = 1f;
    }

    // ───────────────────────── 2) 스테이지 클리어 ─────────────────────────

    private IEnumerator StageClearRoutine(int stage)
    {
        EnsureUI();
        yield return new WaitForSecondsRealtime(1.0f); // 쓰러지는 순간을 먼저 보여 준다

        yield return Bars(true, 0.45f);
        _title.text = $"제{stage}스테이지 정복";
        _title.fontSize = 92;
        _sub.text = $"{_lastBossName} 처치";
        _hint.text = "";
        yield return ShowTitle(0.7f);

        yield return new WaitForSecondsRealtime(1.4f);
        _hint.text = "보스방에 열린 포탈로 다음 스테이지에 들어간다";
        yield return FadeText(_hint, 0f, 1f, 0.4f);
        yield return new WaitForSecondsRealtime(1.6f);

        yield return FadeGroup(_titleGroup, 1f, 0f, 0.6f);
        _hint.color = new Color(_hint.color.r, _hint.color.g, _hint.color.b, 0f);
        yield return Bars(false, 0.45f);
        _seq = null;
    }

    // ───────────────────────── 3) 판 클리어 ─────────────────────────

    private IEnumerator RunClearRoutine(RunResult result)
    {
        SnapshotRun();
        EnsureUI();
        GameBgm.FadeOutAll(2.5f);

        yield return Bars(true, 0.6f);
        yield return FadeImage(_dark, 0f, 0.9f, 1.4f);
        _embersOn = true;

        _title.text = RunClearTitle;
        _title.fontSize = 120;
        _sub.text = RunClearSub;
        _hint.text = "";
        _titleGroup.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 230f);
        yield return ShowTitle(1.3f);
        yield return new WaitForSecondsRealtime(0.5f);

        // 기록
        int deck = _finalDeck.Count;
        int relics = _finalRelicIds.Count;
        var stats = new (string label, int value, string unit)[]
        {
            ("정복한 스테이지", result.Stage, ""),
            ("쓰러뜨린 적", result.KillCount, "마리"),
            ("남은 금화", result.Gold, ""),
            ("덱", deck, "장"),
            ("유물", relics, "개"),
        };
        BuildRows(stats.Length + 1);
        _statsGroup.alpha = 1f;
        for (int i = 0; i < stats.Length; i++)
        {
            yield return ShowRow(i, stats[i].label, stats[i].value, stats[i].unit);
        }
        yield return ShowRowText(stats.Length, "플레이 시간", FormatTime(result.PlayTime));

        // 덱 / 유물 줄은 눌러서 자세히 보기
        MakeRowClickable(3, OpenDeckPopup);
        MakeRowClickable(4, OpenRelicPopup);

        yield return new WaitForSecondsRealtime(0.4f);
        yield return FadeGroup(_buttonsGroup, 0f, 1f, 0.5f);
        _buttonsGroup.interactable = true;
        _buttonsGroup.blocksRaycasts = true;
        _seq = null;
    }

    // ───────────────────────── 덱 / 유물 자세히 보기 ─────────────────────────

    // 시연 모드(F5)에서 판 클리어 화면의 '덱 / 유물 보기' 를 열고 닫는다
    public static bool RunClearReady => _instance != null && _instance._buttonsGroup != null && _instance._buttonsGroup.interactable;
    public static void ShowcaseOpenDeck() { if (_instance != null && _instance._root != null) _instance.OpenDeckPopup(); }
    public static void ShowcaseOpenRelics() { if (_instance != null && _instance._root != null) _instance.OpenRelicPopup(); }
    public static void ShowcaseClosePopup() { if (_instance != null) _instance.ClosePopup(); }

    /// <summary>마지막 보스를 잡은 순간의 덱·제거한 카드·유물을 기억해 둔다</summary>
    private void SnapshotRun()
    {
        _finalDeck.Clear();
        _finalRemoved.Clear();
        _finalRelics.Clear();
        _finalRelicIds.Clear();
        if (_game != null)
        {
            foreach (CardData c in _game.Deck) if (c != null) _finalDeck.Add(c);
            foreach (CardData c in _game.RemovedCards) if (c != null) _finalRemoved.Add(c);
        }
        if (RoomRunData.Relics != null)
        {
            foreach (string id in RoomRunData.Relics.OwnedIds)
            {
                _finalRelicIds.Add(id);
                RelicData r = RelicCatalog.Find(id);
                if (r != null) _finalRelics.Add(r);
            }
        }
        _finalDeck.Sort(CompareCards);
        _finalRemoved.Sort(CompareCards);

        CardPileViewer viewer = FindAnyObjectByType<CardPileViewer>(FindObjectsInactive.Include);
        _cardPrefab = viewer != null ? viewer.CardPrefab : null;
    }

    private static int CompareCards(CardData a, CardData b)
    {
        int c = a.Cost.CompareTo(b.Cost);
        return c != 0 ? c : string.Compare(a.CardName, b.CardName, System.StringComparison.CurrentCulture);
    }

    /// <summary>기록 줄을 누를 수 있게 (마우스를 올리면 밝아지고, 오른쪽에 '보기 ▶')</summary>
    private void MakeRowClickable(int index, UnityEngine.Events.UnityAction action)
    {
        if (index < 0 || index >= _rows.Count) return;
        _statsGroup.blocksRaycasts = true;
        _statsGroup.interactable = true;

        RectTransform row = (RectTransform)_rows[index].label.transform.parent;
        // 마우스를 올리면 켜지는 금빛 바탕 (평소엔 투명)
        RectTransform glow = Rect("Hover", row, Vector2.zero, Vector2.zero);
        glow.anchorMin = Vector2.zero; glow.anchorMax = Vector2.one;
        glow.offsetMin = glow.offsetMax = Vector2.zero;
        glow.SetAsFirstSibling();
        var glowImg = glow.gameObject.AddComponent<Image>();
        glowImg.color = new Color(Gold.r, Gold.g, Gold.b, 0.22f);
        var button = row.gameObject.AddComponent<Button>();
        button.targetGraphic = glowImg;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(1f, 1f, 1f, 0f);
        colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
        colors.pressedColor = new Color(1f, 1f, 1f, 1f);
        colors.selectedColor = new Color(1f, 1f, 1f, 0f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.onClick.AddListener(() => { GameSfx.Play(Sfx.UiOpen); action(); });

        // 값을 조금 왼쪽으로 밀고 오른쪽 끝에 안내
        TextMeshProUGUI value = _rows[index].value;
        value.rectTransform.anchoredPosition += new Vector2(-70f, 0f);
        TextMeshProUGUI hint = Label(row, "보기 ▶", 22, Gold, new Vector2(330, 0), new Vector2(110, 56), FontStyles.Bold);
        hint.alignment = TextAlignmentOptions.MidlineRight;
    }

    private void OpenDeckPopup() => ShowDeck(_root, _finalDeck, _finalRemoved);
    private void OpenRelicPopup() => ShowRelics(_root, _finalRelicIds);

    public static void OpenRecordDetails(Transform parent, DungeonRecords.RecentRun run, bool showDeck)
    {
        var ui = _instance;
        if (ui == null || run == null) return;
        if (ui._font == null) ui._font = FindKoreanFont();
        if (showDeck)
        {
            var viewer = FindAnyObjectByType<CardPileViewer>(FindObjectsInactive.Include);
            ui._cardPrefab = viewer != null ? viewer.CardPrefab : null;
            var deck = SaveSystem.ResolveDeck(run.deck);
            var removed = SaveSystem.ResolveDeck(run.removed);
            deck.Sort(CompareCards);
            removed.Sort(CompareCards);
            ui.ShowDeck(parent, deck, removed);
        }
        else ui.ShowRelics(parent, run.relics);
    }

    public static bool CloseRecordDetails()
    {
        if (_instance == null || !_instance._recordPopup) return false;
        _instance.ClosePopup();
        return true;
    }

    private bool _recordPopup;

    private void ShowDeck(Transform parent, List<CardData> deck, List<CardData> removed)
    {
        RectTransform content = BeginPopup(parent, $"마지막 덱 · {deck.Count}장");
        float y = 0f;
        y = AddSection(content, y, $"마지막에 들고 있던 카드 · {deck.Count}장");
        y = AddCardGrid(content, y, deck, false);
        y -= 30f;
        y = AddSection(content, y, removed.Count > 0 ? $"제거한 카드 · {removed.Count}장" : "제거한 카드 없음");
        if (removed.Count > 0) y = AddCardGrid(content, y, removed, true);
        content.sizeDelta = new Vector2(content.sizeDelta.x, -y + 30f);
    }

    private void ShowRelics(Transform parent, List<string> relics)
    {
        RectTransform content = BeginPopup(parent, $"가진 유물 · {relics.Count}개");
        float y = 0f;
        if (relics.Count == 0)
        {
            y = AddSection(content, y, "보유한 유물 없음");
        }
        else
        {
            float width = content.sizeDelta.x;
            foreach (string id in relics)
            {
                RelicData r = RelicCatalog.Find(id);
                RectTransform row = Rect("Relic", content, Vector2.zero, new Vector2(width - 40f, 120f));
                row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, y - 10f);
                row.gameObject.AddComponent<Image>().color = new Color(1f, 0.85f, 0.5f, 0.06f);

                RectTransform frame = Rect("Frame", row, new Vector2(-(width - 40f) / 2f + 70f, 0f), new Vector2(96f, 96f));
                frame.gameObject.AddComponent<Image>().color = new Color(Gold.r, Gold.g, Gold.b, 0.9f);
                RectTransform back = Rect("Back", frame, Vector2.zero, new Vector2(90f, 90f));
                back.gameObject.AddComponent<Image>().color = new Color(0.12f, 0.09f, 0.07f, 1f);
                if (r != null && r.icon != null)
                {
                    RectTransform icon = Rect("Icon", frame, Vector2.zero, new Vector2(80f, 80f));
                    var img = icon.gameObject.AddComponent<Image>();
                    img.sprite = r.icon; img.preserveAspect = true; img.raycastTarget = false;
                }

                float textX = -(width - 40f) / 2f + 140f;
                float textW = width - 40f - 170f;
                TextMeshProUGUI name = Label(row, r != null && !string.IsNullOrEmpty(r.relicName) ? r.relicName : id, 32, Gold,
                    new Vector2(textX + textW / 2f, 30f), new Vector2(textW, 44f), FontStyles.Bold);
                name.alignment = TextAlignmentOptions.MidlineLeft;
                TextMeshProUGUI desc = Label(row, r != null ? r.description : "", 24, Bone,
                    new Vector2(textX + textW / 2f, -24f), new Vector2(textW, 72f), FontStyles.Normal);
                desc.alignment = TextAlignmentOptions.TopLeft;
                desc.textWrappingMode = TextWrappingModes.Normal;
                y -= 132f;
            }
        }
        content.sizeDelta = new Vector2(content.sizeDelta.x, -y + 30f);
    }

    /// <summary>가운데 큰 창(제목 + 스크롤 + 닫기)을 열고 스크롤 내용(위쪽 기준)을 돌려준다</summary>
    private RectTransform BeginPopup(Transform parent, string title)
    {
        ClosePopup();
        InputBlock.Take(this); // Esc 로 설정 창이 같이 열리지 않게

        _recordPopup = parent != _root;
        RectTransform overlay = Rect("Popup", parent, Vector2.zero, Vector2.zero);
        overlay.anchorMin = Vector2.zero; overlay.anchorMax = Vector2.one;
        overlay.offsetMin = overlay.offsetMax = Vector2.zero;
        overlay.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.82f);
        _popup = overlay.gameObject;

        const float w = 1240f, h = 940f;
        RectTransform border = Rect("Border", overlay, Vector2.zero, new Vector2(w + 8f, h + 8f));
        border.gameObject.AddComponent<Image>().color = new Color(0.55f, 0.4f, 0.2f, 1f);
        RectTransform panel = Rect("Panel", border, Vector2.zero, new Vector2(w, h));
        panel.gameObject.AddComponent<Image>().color = new Color(0.07f, 0.055f, 0.045f, 0.98f);

        TextMeshProUGUI t = Label(panel, title, 42, Gold, new Vector2(0f, h / 2f - 50f), new Vector2(w - 80f, 60f), FontStyles.Bold);
        Label(panel, "Esc 또는 닫기", 20, Dim, new Vector2(0f, h / 2f - 92f), new Vector2(w - 80f, 30f), FontStyles.Normal);

        // 스크롤
        RectTransform viewport = Rect("Viewport", panel, new Vector2(0f, -10f), new Vector2(w - 40f, h - 250f));
        viewport.gameObject.AddComponent<RectMask2D>();
        var hit = viewport.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0.001f); // 빈 곳에서도 휠이 먹히게
        RectTransform content = Rect("Content", viewport, Vector2.zero, new Vector2(w - 40f, 0f));
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 45f;

        RectTransform close = Rect("Close", panel, new Vector2(0f, -h / 2f + 60f), new Vector2(280f, 70f));
        close.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.11f, 0.07f, 0.95f);
        var outline = close.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.7f);
        outline.effectDistance = new Vector2(2f, -2f);
        close.gameObject.AddComponent<Button>().onClick.AddListener(ClosePopup);
        Label(close, "닫기", 30, Gold, Vector2.zero, close.sizeDelta, FontStyles.Bold);

        return content;
    }

    private void ClosePopup()
    {
        if (_popup == null) return;
        Destroy(_popup);
        _popup = null;
        _recordPopup = false;
        GameSfx.Play(Sfx.UiClick);
        InputBlock.Release(this);
    }

    private float AddSection(RectTransform content, float y, string text)
    {
        TextMeshProUGUI t = Label(content, text, 28, Bone, Vector2.zero, new Vector2(content.sizeDelta.x - 40f, 44f), FontStyles.Bold);
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = new Vector2(0f, y - 8f);
        t.alignment = TextAlignmentOptions.MidlineLeft;

        RectTransform line = Rect("Line", content, Vector2.zero, new Vector2(content.sizeDelta.x - 40f, 2f));
        line.anchorMin = line.anchorMax = new Vector2(0.5f, 1f);
        line.pivot = new Vector2(0.5f, 1f);
        line.anchoredPosition = new Vector2(0f, y - 56f);
        line.gameObject.AddComponent<Image>().color = new Color(Gold.r, Gold.g, Gold.b, 0.35f);
        return y - 70f;
    }

    /// <summary>카드를 덱 보기 창과 같은 모양으로 격자 배치. 다음 내용이 들어갈 y 를 돌려준다</summary>
    private float AddCardGrid(RectTransform content, float y, List<CardData> cards, bool dim)
    {
        if (cards.Count == 0) return y;
        Vector2 cell = new Vector2(170f, 240f);
        if (_cardPrefab != null)
        {
            Vector2 s = ((RectTransform)_cardPrefab.transform).rect.size;
            if (s.x > 10f && s.y > 10f) cell = s;
        }
        const float gap = 22f;
        float width = content.sizeDelta.x - 40f;
        int columns = Mathf.Max(1, Mathf.FloorToInt((width + gap) / (cell.x + gap)));

        for (int i = 0; i < cards.Count; i++)
        {
            int col = i % columns, row = i / columns;
            int inRow = Mathf.Min(columns, cards.Count - row * columns);
            Vector2 pos = new Vector2((col - (inRow - 1) * 0.5f) * (cell.x + gap), y - row * (cell.y + gap) - cell.y * 0.5f);

            RectTransform rt;
            if (_cardPrefab != null)
            {
                CardDisplay card = Instantiate(_cardPrefab, content);
                card.Show(cards[i]);
                rt = (RectTransform)card.transform;
            }
            else
            {
                // 카드 프리팜을 못 찾으면 이름·코스트만 적은 판
                rt = Rect("Card", content, Vector2.zero, cell);
                rt.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.15f, 0.1f, 1f);
                Label(rt, $"[{cards[i].CostLabel}] {cards[i].CardName}", 22, Bone, Vector2.zero, cell - new Vector2(10f, 10f), FontStyles.Bold)
                    .textWrappingMode = TextWrappingModes.Normal;
            }
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;
            rt.anchoredPosition = pos;
            if (dim)
            {
                var cg = rt.gameObject.GetComponent<CanvasGroup>();
                if (cg == null) cg = rt.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0.55f;
            }
        }
        int rows = Mathf.CeilToInt(cards.Count / (float)columns);
        return y - rows * (cell.y + gap);
    }

    internal static string FormatTime(float seconds)
    {
        int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
        return s >= 3600 ? $"{s / 3600}시간 {s / 60 % 60}분 {s % 60}초" : $"{s / 60}분 {s % 60}초";
    }

    private void GoTitle()
    {
        if (ScreenFader.IsBusy || _game == null) return;
        GameSfx.Play(Sfx.UiClick);
        _buttonsGroup.interactable = false;
        ScreenFader.Transition(1.2f, 1.2f, _game.GoToTitle);
    }

    private void Restart()
    {
        if (ScreenFader.IsBusy || _game == null) return;
        GameSfx.Play(Sfx.UiClick);
        _buttonsGroup.interactable = false;
        ScreenFader.Transition(1.0f, 1.0f, _game.RestartInLobby);
    }

    // ───────────────────────── 화면 만들기 ─────────────────────────

    private void EnsureUI()
    {
        if (_canvas != null) return;
        _font = FindKoreanFont();

        var go = new GameObject("Clear Canvas", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        _canvas = go.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 900; // 설정(1000)·페이드(5000) 아래, 게임 화면 위
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        _root = (RectTransform)go.transform;

        _dark = FullImage("Dark", new Color(0.03f, 0.02f, 0.02f, 0f));
        _barTop = Bar("Bar Top", true);
        _barBottom = Bar("Bar Bottom", false);

        // 제목 묶음
        RectTransform tg = Rect("Title Group", _root, Vector2.zero, new Vector2(1600, 360));
        _titleGroup = tg.gameObject.AddComponent<CanvasGroup>();
        _titleGroup.alpha = 0f; _titleGroup.blocksRaycasts = false;
        _title = Label(tg, "", 92, Gold, new Vector2(0, 50), new Vector2(1600, 150), FontStyles.Bold);
        _title.outlineWidth = 0.18f; _title.outlineColor = new Color32(40, 18, 6, 255);
        _line = Rect("Line", tg, new Vector2(0, -38), new Vector2(0, 3));
        _line.gameObject.AddComponent<Image>().color = new Color(Gold.r, Gold.g, Gold.b, 0.8f);
        _sub = Label(tg, "", 36, Bone, new Vector2(0, -90), new Vector2(1600, 60), FontStyles.Normal);
        _hint = Label(tg, "", 26, Dim, new Vector2(0, -150), new Vector2(1600, 50), FontStyles.Normal);
        _hint.color = new Color(Dim.r, Dim.g, Dim.b, 0f);

        // 기록
        RectTransform sg = Rect("Stats", _root, new Vector2(0, -110), new Vector2(760, 400));
        _statsGroup = sg.gameObject.AddComponent<CanvasGroup>();
        _statsGroup.alpha = 0f; _statsGroup.blocksRaycasts = false;

        // 버튼
        RectTransform bg = Rect("Buttons", _root, new Vector2(0, -400), new Vector2(760, 90));
        _buttonsGroup = bg.gameObject.AddComponent<CanvasGroup>();
        _buttonsGroup.alpha = 0f; _buttonsGroup.interactable = false; _buttonsGroup.blocksRaycasts = false;
        Button(bg, "타이틀로", new Vector2(-190, 0), GoTitle);
        Button(bg, "다시 하기", new Vector2(190, 0), Restart);

        _flash = FullImage("Flash", Color.clear);
    }

    private void BuildRows(int count)
    {
        foreach (var r in _rows) { if (r.label != null) Destroy(r.label.transform.parent.gameObject); }
        _rows.Clear();
        RectTransform parent = (RectTransform)_statsGroup.transform;
        for (int i = 0; i < count; i++)
        {
            RectTransform row = Rect("Row", parent, new Vector2(0, 165 - i * 62), new Vector2(760, 56));
            var bgImg = row.gameObject.AddComponent<Image>();
            bgImg.color = new Color(1f, 0.85f, 0.5f, i % 2 == 0 ? 0.05f : 0.02f);
            TextMeshProUGUI l = Label(row, "", 30, Dim, new Vector2(-170, 0), new Vector2(380, 56), FontStyles.Normal);
            l.alignment = TextAlignmentOptions.MidlineLeft;
            TextMeshProUGUI v = Label(row, "", 36, Bone, new Vector2(170, 0), new Vector2(380, 56), FontStyles.Bold);
            v.alignment = TextAlignmentOptions.MidlineRight;
            row.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
            _rows.Add((l, v));
        }
    }

    private IEnumerator ShowRow(int i, string label, int value, string unit)
    {
        var (l, v) = _rows[i];
        l.text = label;
        CanvasGroup cg = l.transform.parent.GetComponent<CanvasGroup>();
        RectTransform rt = (RectTransform)l.transform.parent;
        Vector2 basePos = rt.anchoredPosition;
        float t = 0f;
        GameSfx.Play(Sfx.Gold, 0.6f);
        while (t < 0.45f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.45f);
            cg.alpha = k;
            rt.anchoredPosition = basePos + new Vector2(0f, -14f * (1f - k));
            v.text = Mathf.RoundToInt(Mathf.Lerp(0, value, 1f - (1f - k) * (1f - k))) + (string.IsNullOrEmpty(unit) ? "" : " " + unit);
            yield return null;
        }
        rt.anchoredPosition = basePos;
        v.text = value + (string.IsNullOrEmpty(unit) ? "" : " " + unit);
        yield return new WaitForSecondsRealtime(0.08f);
    }

    private IEnumerator ShowRowText(int i, string label, string value)
    {
        var (l, v) = _rows[i];
        l.text = label; v.text = value;
        CanvasGroup cg = l.transform.parent.GetComponent<CanvasGroup>();
        yield return FadeGroup(cg, 0f, 1f, 0.45f);
    }

    private IEnumerator ShowTitle(float time)
    {
        RectTransform t = (RectTransform)_titleGroup.transform;
        float e = 0f;
        while (e < time)
        {
            e += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(e / time);
            float ease = 1f - Mathf.Pow(1f - k, 3f);
            _titleGroup.alpha = ease;
            t.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, ease);
            _title.characterSpacing = Mathf.Lerp(40f, 6f, ease);
            _line.sizeDelta = new Vector2(Mathf.Lerp(0f, 900f, ease), 3f);
            yield return null;
        }
        _titleGroup.alpha = 1f;
        t.localScale = Vector3.one;
    }

    private IEnumerator Bars(bool show, float time)
    {
        float from = show ? 0f : 130f, to = show ? 130f : 0f, e = 0f;
        while (e < time)
        {
            e += Time.unscaledDeltaTime;
            float h = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, e / time));
            _barTop.rectTransform.sizeDelta = new Vector2(0f, h);
            _barBottom.rectTransform.sizeDelta = new Vector2(0f, h);
            yield return null;
        }
    }

    private static IEnumerator FadeGroup(CanvasGroup g, float from, float to, float time)
    {
        float e = 0f;
        while (e < time) { e += Time.unscaledDeltaTime; g.alpha = Mathf.Lerp(from, to, e / time); yield return null; }
        g.alpha = to;
    }

    private static IEnumerator FadeImage(Image img, float from, float to, float time)
    {
        float e = 0f; Color c = img.color;
        while (e < time) { e += Time.unscaledDeltaTime; img.color = new Color(c.r, c.g, c.b, Mathf.Lerp(from, to, e / time)); yield return null; }
        img.color = new Color(c.r, c.g, c.b, to);
    }

    private static IEnumerator FadeText(TMP_Text txt, float from, float to, float time)
    {
        float e = 0f; Color c = txt.color;
        while (e < time) { e += Time.unscaledDeltaTime; txt.color = new Color(c.r, c.g, c.b, Mathf.Lerp(from, to, e / time)); yield return null; }
        txt.color = new Color(c.r, c.g, c.b, to);
    }

    // 금빛 불씨
    private void StepEmbers()
    {
        if (_canvas == null) return;
        float dt = Time.unscaledDeltaTime;
        if (_embersOn && _embers.Count < 70 && Random.value < 0.6f)
        {
            RectTransform r = Rect("Ember", _root, new Vector2(Random.Range(-960f, 960f), -560f), Vector2.one * Random.Range(4f, 10f));
            r.SetSiblingIndex(1); // 어두운 배경 바로 위, 글자 아래
            Image img = r.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            img.color = new Color(1f, Random.Range(0.55f, 0.85f), 0.25f, 0f);
            _embers.Add((r, img, new Vector2(Random.Range(-20f, 20f), Random.Range(60f, 160f)), 0f, Random.Range(4f, 8f)));
        }
        for (int i = _embers.Count - 1; i >= 0; i--)
        {
            var e = _embers[i];
            e.life += dt;
            if (e.t == null || e.life >= e.max) { if (e.t != null) Destroy(e.t.gameObject); _embers.RemoveAt(i); continue; }
            e.t.anchoredPosition += (e.v + new Vector2(Mathf.Sin(e.life * 2f + i) * 18f, 0f)) * dt;
            float a = Mathf.Sin(e.life / e.max * Mathf.PI) * 0.8f;
            e.img.color = new Color(e.img.color.r, e.img.color.g, e.img.color.b, a);
            _embers[i] = e;
        }
    }

    // ── 부품 ──
    private RectTransform Rect(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos; r.sizeDelta = size;
        return r;
    }

    private Image FullImage(string name, Color c)
    {
        RectTransform r = Rect(name, _root, Vector2.zero, Vector2.zero);
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        Image img = r.gameObject.AddComponent<Image>();
        img.color = c; img.raycastTarget = false;
        return img;
    }

    private Image Bar(string name, bool top)
    {
        RectTransform r = Rect(name, _root, Vector2.zero, Vector2.zero);
        r.anchorMin = new Vector2(0f, top ? 1f : 0f); r.anchorMax = new Vector2(1f, top ? 1f : 0f);
        r.pivot = new Vector2(0.5f, top ? 1f : 0f);
        r.sizeDelta = new Vector2(0f, 0f); r.anchoredPosition = Vector2.zero;
        Image img = r.gameObject.AddComponent<Image>();
        img.color = Color.black; img.raycastTarget = false;
        return img;
    }

    private TextMeshProUGUI Label(Transform parent, string text, float size, Color color, Vector2 pos, Vector2 box, FontStyles style)
    {
        RectTransform r = Rect("Text", parent, pos, box);
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) t.font = _font;
        t.text = text; t.fontSize = size; t.color = color; t.fontStyle = style;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    private void Button(Transform parent, string text, Vector2 pos, UnityEngine.Events.UnityAction action)
    {
        RectTransform r = Rect(text, parent, pos, new Vector2(320, 76));
        var img = r.gameObject.AddComponent<Image>();
        img.color = new Color(0.16f, 0.11f, 0.07f, 0.95f);
        var outline = r.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.7f);
        outline.effectDistance = new Vector2(2f, -2f);
        var b = r.gameObject.AddComponent<Button>();
        b.onClick.AddListener(action);
        TextMeshProUGUI t = Label(r, text, 32, Gold, Vector2.zero, r.sizeDelta, FontStyles.Bold);
    }

    private static TMP_FontAsset FindKoreanFont()
    {
        foreach (TMP_Text t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t != null && t.font != null && t.font.HasCharacter('정', false, true)) return t.font;
        foreach (TMP_FontAsset f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            if (f != null && f.HasCharacter('정', false, true)) return f;
        return TMP_Settings.defaultFontAsset;
    }
}
