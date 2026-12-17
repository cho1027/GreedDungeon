using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// 테스트용 카드 치트. 씬에 붙일 필요 없이 게임 시작 시 자동으로 생긴다.
/// 에디터와 Development Build 에서만 동작한다 (정식 빌드에서는 생성되지 않음). 다 쓰면 이 파일만 지우면 된다.
///  - F2 : 카드 치트 창 열기/닫기
///  - 이름 검색 → [덱에 추가] (다음 전투부터) / [손패로] (전투 중, 지금 바로 쓰기)
///  - '강화된 카드로' 를 켜면 강화(+) 버전을 준다
/// </summary>
public class DebugCardCheat : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    private readonly List<CardData> _cards = new List<CardData>();
    private string _search = "";
    private bool _upgraded;
    private Vector2 _scroll;
    private string _message;
    private float _messageUntil;
    private GUIStyle _rowLabel, _small, _field;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (!Application.isEditor && !Debug.isDebugBuild) return;
        if (FindAnyObjectByType<DebugCardCheat>() != null) return;

        var go = new GameObject("Debug Card Cheat");
        DontDestroyOnLoad(go);
        go.AddComponent<DebugCardCheat>();
    }

    private void OnDestroy()
    {
        if (IsOpen) InputBlock.Release(this);
        IsOpen = false;
    }

    private void Update()
    {
        if (TogglePressed()) SetOpen(!IsOpen);
        else if (IsOpen && EscapePressed()) SetOpen(false);
    }

    private void SetOpen(bool open)
    {
        if (IsOpen == open) return;
        IsOpen = open;
        if (open)
        {
            CollectCards();
            InputBlock.Take(this);   // 검색어를 칠 때 WASD 로 캐릭터가 움직이지 않게
        }
        else InputBlock.Release(this);
    }

    private static bool TogglePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.F2)) return true;
#endif
        return false;
    }

    private static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape)) return true;
#endif
        return false;
    }

    // ───────────────────────── 카드 목록 ─────────────────────────

    /// <summary>프로젝트의 카드 에셋을 모은다 (같은 카드는 하나만, 카드 기획서 순서대로)</summary>
    private void CollectCards()
    {
        var byId = new Dictionary<string, CardData>();
#if UNITY_EDITOR
        foreach (string guid in AssetDatabase.FindAssets("t:CardData"))
        {
            CardData c = AssetDatabase.LoadAssetAtPath<CardData>(AssetDatabase.GUIDToAssetPath(guid));
            Consider(c, byId);
        }
#endif
        // 빌드: 이미 불러온 카드 (상점·보상 풀, 시작 덱 등)
        foreach (CardData c in Resources.FindObjectsOfTypeAll<CardData>()) Consider(c, byId);

        _cards.Clear();
        _cards.AddRange(byId.Values);
        var order = new Dictionary<string, int>();
        IReadOnlyList<CardDef> all = CardLibrary.All;
        for (int i = 0; i < all.Count; i++) order[all[i].Id] = i;
        _cards.Sort((a, b) =>
        {
            int ia = order.TryGetValue(a.DesignId, out int x) ? x : 9999;
            int ib = order.TryGetValue(b.DesignId, out int y) ? y : 9999;
            return ia.CompareTo(ib);
        });
    }

    private static void Consider(CardData c, Dictionary<string, CardData> byId)
    {
        if (c == null || !c.IsDesigned || c.Upgraded || c.CostSource != c) return; // 강화본·비용 변형 같은 실행 중 복사본은 뺀다
        if (c.name.Contains("(Clone)")) return;
        if (!byId.ContainsKey(c.DesignId)) byId[c.DesignId] = c;
    }

    // ───────────────────────── 주기 ─────────────────────────

    private void GiveToDeck(CardData card)
    {
        if (!GameManager.HasInstance) { Show("치트: GameManager 가 없습니다"); return; }
        CardData give = Prepare(card);
        GameManager.Instance.AddCard(give);
        Show($"치트: 덱에 '{give.CardName}' 추가");
    }

    private void GiveToHand(CardData card)
    {
        BattleTurnManager battle = FindAnyObjectByType<BattleTurnManager>();
        DeckManager deck = FindAnyObjectByType<DeckManager>();
        if (battle == null || deck == null || !battle.IsInCombat)
        {
            Show("치트: 손패로 받기는 전투 중에만 됩니다");
            return;
        }
        CardData give = Prepare(card);
        deck.GainToHand(give);
        Show($"치트: 손패에 '{give.CardName}' (이번 전투에서만)");
    }

    private CardData Prepare(CardData card)
    {
        if (_upgraded && card.CanUpgrade)
        {
            CardData up = card.GetUpgraded();
            if (up != null) return up;
        }
        return card;
    }

    // ───────────────────────── 화면 ─────────────────────────

    private void OnGUI()
    {
        Matrix4x4 previous = GameGUI.Begin();
        EnsureStyles();

        if (IsOpen) DrawWindow();

        if (!string.IsNullOrEmpty(_message) && Time.unscaledTime < _messageUntil)
        {
            Vector2 v = GameGUI.VirtualSize;
            GUI.Label(new Rect(0f, v.y - 200f, v.x, 60f), $"<color=#ffd27a>{_message}</color>", GameGUI.Title);
        }
        GameGUI.End(previous);
    }

    private void DrawWindow()
    {
        Rect r = GameGUI.CenterRect(1180f, 860f);
        GUI.Box(r, GUIContent.none, GameGUI.Panel);
        GUILayout.BeginArea(new Rect(r.x + 24f, r.y + 18f, r.width - 48f, r.height - 36f));

        GUILayout.BeginHorizontal();
        GUILayout.Label("<b>카드 치트</b>  <size=20><color=#b8aea4>(F2 / Esc 로 닫기)</color></size>", GameGUI.Title);
        GUILayout.FlexibleSpace();
        DebugCheats cheats = FindAnyObjectByType<DebugCheats>();
        GUI.enabled = cheats != null;
        if (GUILayout.Button("다음 스테이지 (F3)", GameGUI.Button, GUILayout.Width(230f), GUILayout.Height(48f))) { SetOpen(false); cheats.NextStage(); }
        if (GUILayout.Button("보스방으로 (F4)", GameGUI.Button, GUILayout.Width(210f), GUILayout.Height(48f))) { SetOpen(false); cheats.GoToBossRoom(); }
        GUI.enabled = true;
        if (GUILayout.Button("닫기", GameGUI.Button, GUILayout.Width(110f), GUILayout.Height(48f))) SetOpen(false);
        GUILayout.EndHorizontal();

        GUILayout.Space(8f);
        GUILayout.BeginHorizontal();
        GUILayout.Label("검색", _rowLabel, GUILayout.Width(70f), GUILayout.Height(44f));
        GUI.SetNextControlName("CardCheatSearch");
        _search = GUILayout.TextField(_search ?? "", 30, _field, GUILayout.Height(44f), GUILayout.ExpandWidth(true));
        GUILayout.Space(12f);
        _upgraded = GUILayout.Toggle(_upgraded, _upgraded ? "강화(+) 켜짐" : "강화(+) 꺼짐", GameGUI.Button, GUILayout.Width(230f), GUILayout.Height(44f));
        GUILayout.EndHorizontal();
        if (string.IsNullOrEmpty(GUI.GetNameOfFocusedControl())) GUI.FocusControl("CardCheatSearch");

        BattleTurnManager battle = FindAnyObjectByType<BattleTurnManager>();
        bool inCombat = battle != null && battle.IsInCombat;
        int deckCount = GameManager.HasInstance ? GameManager.Instance.Deck.Count : 0;
        GUILayout.Label($"<size=20><color=#b8aea4>카드 {_cards.Count}종 · 지금 덱 {deckCount}장 · {(inCombat ? "전투 중 (손패로 받기 가능)" : "탐험 중 (손패로 받기는 전투 중에만)")}</color></size>", _small);
        GUILayout.Space(6f);

        _scroll = GUILayout.BeginScrollView(_scroll, false, true);
        string q = (_search ?? "").Trim();
        int shown = 0;
        foreach (CardData card in _cards)
        {
            if (q.Length > 0 && !Matches(card, q)) continue;
            shown++;
            GUILayout.BeginHorizontal(GUILayout.Height(52f));
            GUILayout.Label(RowText(card), _rowLabel, GUILayout.Height(52f), GUILayout.ExpandWidth(true));
            if (GUILayout.Button("덱에 추가", GameGUI.Button, GUILayout.Width(150f), GUILayout.Height(46f))) GiveToDeck(card);
            GUI.enabled = inCombat;
            if (GUILayout.Button("손패로", GameGUI.Button, GUILayout.Width(120f), GUILayout.Height(46f))) GiveToHand(card);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }
        if (shown == 0) GUILayout.Label("<color=#b8aea4>찾는 카드가 없습니다</color>", _rowLabel);
        GUILayout.EndScrollView();

        GUILayout.EndArea();
    }

    private static bool Matches(CardData card, string q)
    {
        CardDef d = card.Def;
        if (d == null) return false;
        return d.Name.Contains(q) || d.Id.Contains(q.ToLowerInvariant()) || KindName(d.Kind).Contains(q) || RarityName(d.Rarity).Contains(q);
    }

    private static string RowText(CardData card)
    {
        CardDef d = card.Def;
        string kindColor = d.Kind == CardKind.Attack ? "#ff8a7a" : d.Kind == CardKind.Power ? "#e8b04a" : "#8ec5ff";
        string cost = d.XCost ? "X" : d.Cost.ToString();
        return $"<b>{d.Name}</b>  <color=#c9b48a>({cost})</color>  <size=20><color={kindColor}>{KindName(d.Kind)}</color> · <color=#b8aea4>{RarityName(d.Rarity)}</color></size>";
    }

    private static string KindName(CardKind k) => k == CardKind.Attack ? "공격" : k == CardKind.Power ? "파워" : "기술";

    private static string RarityName(CardRarity r)
    {
        switch (r)
        {
            case CardRarity.Rare: return "희귀";
            case CardRarity.Uncommon: return "특수";
            case CardRarity.Basic: return "기본";
            default: return "일반";
        }
    }

    private void EnsureStyles()
    {
        if (_rowLabel != null) return;
        _rowLabel = new GUIStyle(GameGUI.Label) { richText = true, alignment = TextAnchor.MiddleLeft, fontSize = 26, wordWrap = false };
        _small = new GUIStyle(GameGUI.Label) { richText = true, alignment = TextAnchor.MiddleLeft, fontSize = 20 };
        _field = new GUIStyle(GUI.skin.textField) { fontSize = 26, alignment = TextAnchor.MiddleLeft, font = GameGUI.Label.font };
        _field.padding = new RectOffset(12, 12, 6, 6);
    }

    private void Show(string message)
    {
        _message = message;
        _messageUntil = Time.unscaledTime + 1.6f;
        Debug.Log("[DebugCardCheat] " + message);
    }
}
