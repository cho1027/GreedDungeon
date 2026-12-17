using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>시연 모드에서 카드 범위 표시가 읽는 가상 커서 위치</summary>
public static class ShowcasePointer
{
    public static bool Active;
    public static Vector2 Position;
}

/// <summary>
/// 시연 모드 (홍보 영상 녹화용). 씬에 둘 필요 없다.
///  - F5 : 시작 / 멈춤 (멈추면 타이틀로 돌아간다)
///  - F6 : 화면 위쪽 구간 자막 켜기/끄기 (기본: 끔. 편집할 때 깔끔한 화면)
///  - F7 : 녹화하면서 시연 (ShowcaseRecorder 가 화면·소리를 Assets/ShowcaseCapture~ 에 저장)
///  - Assets/ShowcaseCapture~/autostart.flag 파일이 있으면 플레이를 누르자마자 F7 과 같이 시작 (파일은 지워진다)
/// 새 판을 시작해 실제 게임 플레이로 거의 모든 것을 자동으로 보여 준다 (약 3분):
///  탐험·문 이동·지도 → 일반 전투(카드 끌어 쓰기, 범위 표시, 이동, 턴 종료, 적 예고·공격, 덱 보기) → 전투 보상 → 전체 지도
///  → 엘리트 전투 → 휴식방(모닥불·회복) → 보물방(상자·카드) → 상점(구매)
///  → 1스테이지 보스 → 스테이지 클리어 연출 → 보스 유물 → 포탈
///  → 2스테이지 전투 + 보스 → 3스테이지 보스 → 던전 정복 연출 → 마지막 덱 / 유물 보기
/// 시연 중에는: 플레이어가 죽지 않고, 적이 받는 피해가 커지며, 저장 파일은 건드리지 않는다 (원래 이어하기 그대로).
/// 진짜 마우스 커서는 숨기고 가상 커서를 그린다.
/// </summary>
public class ShowcaseDirector : MonoBehaviour
{
    // ── 조절값 ──
    private const int MinPlayerHealth = 6;        // 이 아래로 체력이 내려가지 않는다
    private const int BonusGoldAtStart = 400;     // 상점에서 살 수 있게
    private const int BonusEnergyPerTurn = 1;     // 한 턴에 카드를 더 많이 보여 주기 위해
    private const float NormalDamage = 1.6f, EliteDamage = 2.4f, BossDamage = 3.2f;
    private const int NormalTurns = 3, EliteTurns = 3, BossTurns = 7; // 이 턴 수를 넘기면 남은 적을 정리한다
    private const float FightTimeout = 120f;

    private static ShowcaseDirector _instance;
    public static bool Running { get; private set; }

    private Coroutine _run;
    private bool _captionsOn;
    private bool _record;
    private bool _sceneLoaded;
    private int _generatedCount;

    // 씬 참조
    private BattleTurnManager _battle;
    private HandUI _hand;
    private CardEngineHost _host;
    private RoomTransitionController _rooms;
    private DungeonGenerator2D _generator;
    private GridPlayer _player;
    private RoomEconomy _economy;

    // 화면
    private Canvas _canvas;
    private RectTransform _cursor;
    private Image _cursorImage;
    private Text _caption;
    private CanvasGroup _captionGroup;
    private Font _font;
    private Vector2 _cursorPos;

    private readonly HashSet<string> _shownCards = new HashSet<string>();
    private readonly HashSet<string> _usedPowers = new HashSet<string>();
    private bool _deckViewerShown;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;
        var go = new GameObject("Showcase Director");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<ShowcaseDirector>();
    }

    private void Awake()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        BuildUI();
    }

    private IEnumerator Start()
    {
        // 자동 시작 표시 파일 (녹화 자동화용)
        string flag = System.IO.Path.Combine(ShowcaseRecorder.Folder, "autostart.flag");
        bool auto = false;
        try { auto = System.IO.File.Exists(flag); if (auto) System.IO.File.Delete(flag); } catch { }
        if (!auto) yield break;
        yield return Wait(2.0f);
        StartShowcase(true);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (_instance == this) _instance = null;
    }

    private void OnSceneLoaded(Scene s, LoadSceneMode m) => _sceneLoaded = true;

    private void Update()
    {
        if (!InputBlock.Active || Running)
        {
            if (KeyDown(5))
            {
                if (Running) StopShowcase(true);
                else StartShowcase(false);
            }
            if (KeyDown(7) && !Running) StartShowcase(true);
            if (KeyDown(6))
            {
                _captionsOn = !_captionsOn;
                if (_captionGroup != null) _captionGroup.alpha = _captionsOn && Running ? 1f : 0f;
            }
        }

        if (Running) Cursor.visible = false;
        if (_cursor != null) _cursor.position = _cursorPos;
    }

    private static bool KeyDown(int f)
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (f == 5 && Keyboard.current.f5Key.wasPressedThisFrame) return true;
            if (f == 6 && Keyboard.current.f6Key.wasPressedThisFrame) return true;
            if (f == 7 && Keyboard.current.f7Key.wasPressedThisFrame) return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (f == 5 && Input.GetKeyDown(KeyCode.F5)) return true;
        if (f == 6 && Input.GetKeyDown(KeyCode.F6)) return true;
        if (f == 7 && Input.GetKeyDown(KeyCode.F7)) return true;
#endif
        return false;
    }

    // ───────────────────────── 시작 / 멈춤 ─────────────────────────

    private void StartShowcase(bool record)
    {
        if (ScreenFader.IsBusy) return;
        Running = true;
        _record = record;
        SaveSystem.Suspended = true;      // 원래 저장 파일을 지킨다
        TutorialUI.SuppressAuto = true;
        TutorialUI.Hide();
        GameSettingsUI.Close();
        _shownCards.Clear();
        _usedPowers.Clear();
        _deckViewerShown = false;
        _cursorPos = new Vector2(Screen.width * 0.5f, Screen.height * 0.35f);
        _canvas.gameObject.SetActive(true);
        _captionGroup.alpha = _captionsOn ? 1f : 0f;
        _run = StartCoroutine(Script());
    }

    private void StopShowcase(bool toTitle)
    {
        if (_run != null) StopCoroutine(_run);
        _run = null;
        ShowcaseRecorder.End();
        Cleanup();

        if (toTitle && GameManager.HasInstance && !ScreenFader.IsBusy)
        {
            GameBgm.FadeOutAll(0.6f);
            ScreenFader.Transition(0.6f, 0.8f, () =>
            {
                GameManager.Instance.GoToTitle();
                SaveSystem.Suspended = false;
            });
        }
        else SaveSystem.Suspended = false;
    }

    private void Cleanup()
    {
        Running = false;
        ShowcasePointer.Active = false;
        PlayerHealth.ShowcaseMinHealth = 0;
        EnemyHealth.ShowcaseDamageMultiplier = 1f;
        TutorialUI.SuppressAuto = false;
        Cursor.visible = true;
        if (_canvas != null) _canvas.gameObject.SetActive(false);
        if (_generator != null) _generator.Generated -= OnGenerated;
    }

    private void OnGenerated(DungeonRoom room) => _generatedCount++;

    // ───────────────────────── 대본 ─────────────────────────

    private IEnumerator Script()
    {
        // 0) 새 판
        Caption("탐욕의 던전");
        _sceneLoaded = false;
        GameBgm.FadeOutAll(0.5f);
        ScreenFader.Transition(0.5f, 0.9f, () => GameManager.Instance.RestartRun());
        yield return WaitFor(() => _sceneLoaded, 6f);
        yield return null;
        FindRefs();
        yield return WaitFor(() => _rooms != null && _rooms.CurrentRoom != null && !_rooms.IsTransitioning, 10f);
        if (_rooms == null || _generator == null || _player == null || _battle == null)
        {
            Debug.LogWarning("[Showcase] 게임 화면을 찾지 못해 시연을 멈춥니다.");
            StopShowcase(false);
            yield break;
        }
        _generator.Generated += OnGenerated;
        if (_record) ShowcaseRecorder.Begin();

        PlayerHealth.ShowcaseMinHealth = MinPlayerHealth;
        GameManager.Instance.AddGold(BonusGoldAtStart);
        yield return Wait(0.4f);
        BuildShowcaseDeck();
        yield return Wait(1.2f);

        // 1) 탐험: 시작방을 걷다가 문으로 옆 방(전투)에 들어간다
        Caption("탐험 — 방을 하나씩");
        yield return WanderInRoom(4);
        DungeonRoom first = FindNeighborOfType(_rooms.CurrentRoom, RoomType.Normal);
        if (first != null) yield return WalkThroughDoorTo(first);
        else yield return TeleportAndEnter(FindRoom(RoomType.Normal));

        // 2) 일반 전투
        Caption("전투 — 카드를 끌어 적을 공격");
        yield return Fight(NormalTurns, NormalDamage, true);
        yield return ClaimReward();

        // 2-1) 지도: 미니맵을 눌러 층 전체 지도 보기
        MinimapUI minimap = FindAnyObjectByType<MinimapUI>();
        if (minimap != null)
        {
            Caption("지도 — 미니맵을 누르면 전체 지도");
            yield return Wait(0.3f);
            minimap.OpenFullMap();
            yield return Wait(3.0f);
            FullMapUI fullMap = FindAnyObjectByType<FullMapUI>();
            if (fullMap != null) fullMap.Close();
            yield return Wait(0.5f);
        }

        // 3) 엘리트
        DungeonRoom elite = FindRoom(RoomType.Elite);
        if (elite != null)
        {
            Caption("엘리트 — 더 강한 적, 더 좋은 보상");
            yield return TeleportAndEnter(elite);
            yield return Fight(EliteTurns, EliteDamage, false);
            yield return ClaimReward();
        }

        // 4) 휴식방
        DungeonRoom rest = FindRoom(RoomType.Rest);
        if (rest != null)
        {
            Caption("휴식방 — 모닥불");
            yield return TeleportAndEnter(rest);
            yield return WaitFor(() => FindAnyObjectByType<SpecialRoomUI>() != null, 4f);
            yield return Wait(1.0f);
            yield return Click("불 붙이기");
            yield return Wait(1.4f);
            yield return Click("회복");
            yield return Wait(1.6f);
            yield return Click("던전으로");
            yield return WaitFor(() => !_rooms.IsTransitioning, 4f);
        }

        // 5) 보물방
        DungeonRoom treasure = FindRoom(RoomType.Treasure);
        if (treasure != null)
        {
            Caption("보물방 — 카드 한 장");
            yield return TeleportAndEnter(treasure);
            yield return WaitFor(() => FindAnyObjectByType<SpecialRoomUI>() != null, 4f);
            yield return Wait(0.9f);
            yield return Click("상자 열기");
            yield return Wait(1.6f);
            yield return Click("가져가기");
            yield return Wait(1.4f);
            yield return Click("던전으로");
            yield return WaitFor(() => !_rooms.IsTransitioning, 4f);
        }

        // 6) 상점
        DungeonRoom shop = FindRoom(RoomType.Shop);
        if (shop != null)
        {
            Caption("상점 — 카드 구매 · 제거");
            yield return TeleportAndEnter(shop);
            yield return WaitFor(() => FindAnyObjectByType<ShopRoomUI>() != null, 4f);
            yield return Wait(1.2f);
            yield return ClickWhere(t => t.Contains("골드") && !t.Contains("제거") && !t.Contains("보유"));
            yield return Wait(1.5f);
            yield return Click("나가기");
            yield return WaitFor(() => !_rooms.IsTransitioning, 4f);
        }

        // 7) 스테이지별 보스
        int finalStage = GameManager.Instance.FinalStage;
        for (int guard = 0; guard < 6 && GameManager.HasInstance && !GameManager.Instance.IsRunOver; guard++)
        {
            int stage = GameManager.Instance.Stage;

            if (stage == 2)
            {
                // 2스테이지: 새 몬스터 전투 하나
                DungeonRoom normal = FindRoom(RoomType.Normal);
                if (normal != null)
                {
                    Caption("2스테이지 — 새로운 몬스터");
                    yield return TeleportAndEnter(normal);
                    yield return Fight(2, BossDamage, false);
                    yield return ClaimReward();
                }
            }

            Caption(stage >= finalStage ? "최종 보스" : $"{stage}스테이지 보스");
            yield return TeleportAndEnter(_generator.BossRoom);
            yield return Fight(BossTurns, BossDamage, false);

            if (GameManager.Instance.IsRunOver) break;
            yield return AfterBoss();
        }

        // 8) 던전 정복
        Caption("던전 정복");
        yield return WaitFor(() => ClearCinematic.RunClearReady, 30f);
        yield return Wait(2.2f);
        yield return MoveCursor(new Vector2(Screen.width * 0.6f, Screen.height * 0.42f), 0.5f);
        ClearCinematic.ShowcaseOpenDeck();
        yield return Wait(4.5f);
        ClearCinematic.ShowcaseClosePopup();
        yield return Wait(0.8f);
        ClearCinematic.ShowcaseOpenRelics();
        yield return Wait(3.5f);
        ClearCinematic.ShowcaseClosePopup();
        yield return Wait(1.5f);
        ShowcaseRecorder.End();

        Debug.Log("[Showcase] 시연 끝");
        _run = null;
        Cleanup();
        SaveSystem.Suspended = false;
    }

    // ───────────────────────── 구간 ─────────────────────────

    private void FindRefs()
    {
        _battle = FindAnyObjectByType<BattleTurnManager>();
        _hand = FindAnyObjectByType<HandUI>();
        _host = FindAnyObjectByType<CardEngineHost>();
        _rooms = FindAnyObjectByType<RoomTransitionController>();
        _generator = FindAnyObjectByType<DungeonGenerator2D>();
        _player = FindAnyObjectByType<GridPlayer>();
        _economy = FindAnyObjectByType<RoomEconomy>();
    }

    /// <summary>여러 종류의 카드가 고루 나오게 덱을 바꾼다 (같은 결과가 나오게 고정 난수)</summary>
    private void BuildShowcaseDeck()
    {
        GameManager gm = GameManager.Instance;
        var all = new List<CardData>(SaveSystem.BuildCardLookup().Values);
        all.RemoveAll(c => c == null || c.Def == null || c.Def.XCost || c.Def.CostFor(false) > 2);
        if (all.Count < 6) return; // 카드 에셋을 못 찾으면 원래 덱 그대로

        var rng = new System.Random(20261129);
        all.Sort((a, b) => string.CompareOrdinal(a.DesignId, b.DesignId));
        for (int i = all.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (all[i], all[j]) = (all[j], all[i]); }

        var chosen = new List<CardData>();
        foreach (CardAxis axis in new[] { CardAxis.Rush, CardAxis.Area, CardAxis.Shield, CardAxis.Combo, CardAxis.Trap, CardAxis.Neutral })
        {
            int attacks = 0, skills = 0;
            // 범위가 있는 공격을 먼저 (화면에 잘 보인다)
            foreach (CardData c in all)
                if (c.Def.Axis == axis && c.Def.Kind == CardKind.Attack && c.Def.Area != null && attacks < 2 && !chosen.Contains(c)) { chosen.Add(c); attacks++; }
            foreach (CardData c in all)
                if (c.Def.Axis == axis && c.Def.Kind == CardKind.Attack && attacks < 2 && !chosen.Contains(c)) { chosen.Add(c); attacks++; }
            foreach (CardData c in all)
                if (c.Def.Axis == axis && c.Def.Kind == CardKind.Skill && skills < 1 && !chosen.Contains(c)) { chosen.Add(c); skills++; }
        }
        int powers = 0;
        foreach (CardData c in all)
            if (c.Def.Kind == CardKind.Power && powers < 2 && !chosen.Contains(c)) { chosen.Add(c); powers++; }
        if (chosen.Count < 8) return;

        foreach (CardData c in new List<CardData>(gm.Deck)) gm.RemoveCard(c, false);
        foreach (CardData c in chosen) gm.AddCard(c);
        Debug.Log($"[Showcase] 시연용 덱 {chosen.Count}장");
    }

    private IEnumerator WanderInRoom(int steps)
    {
        Vector2Int[] pattern = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.left, Vector2Int.down, Vector2Int.right };
        int done = 0;
        for (int i = 0; i < pattern.Length && done < steps; i++)
        {
            if (_player.ScriptedMove(pattern[i])) done++;
            yield return WaitFor(() => !_player.IsMoving, 1f);
            yield return Wait(0.18f);
        }
        yield return Wait(0.4f);
    }

    private IEnumerator WalkThroughDoorTo(DungeonRoom target)
    {
        DungeonRoom from = _rooms.CurrentRoom;
        DoorDirection? dir = null;
        foreach (DoorDirection d in new[] { DoorDirection.North, DoorDirection.East, DoorDirection.South, DoorDirection.West })
            if (_generator.GetNeighbor(from, d) == target) { dir = d; break; }
        if (dir == null) { yield return TeleportAndEnter(target); yield break; }

        RoomGrid grid = from.Grid;
        Vector2Int door = grid.GetDoorCell(dir.Value);
        List<Vector2Int> path = FindPath(grid, _player.Cell, door, false);
        if (path == null) { yield return TeleportAndEnter(target); yield break; }

        foreach (Vector2Int step in path)
        {
            if (_rooms.IsTransitioning) break;
            _player.ScriptedMove(step - _player.Cell);
            yield return WaitFor(() => !_player.IsMoving, 1f);
            yield return Wait(0.12f);
        }
        yield return WaitUntilEntered(target);
    }

    private IEnumerator TeleportAndEnter(DungeonRoom target)
    {
        if (target == null) yield break;
        yield return WaitFor(() => !_rooms.IsTransitioning, 6f);
        if (_economy != null && _economy.HasPendingReward) _economy.ShowcaseClaim(0);
        if (_rooms.CurrentRoom == target) yield break;
        if (!_rooms.TeleportTo(target)) yield break;
        yield return WaitUntilEntered(target);
    }

    // 방에 들어간 뒤: 전투가 시작됐거나, 특수방 화면이 떴거나, 이동 연출이 끝날 때까지
    private IEnumerator WaitUntilEntered(DungeonRoom target)
    {
        yield return WaitFor(() => _rooms.CurrentRoom == target, 6f);
        yield return WaitFor(() =>
            !_rooms.IsTransitioning ||
            FindAnyObjectByType<SpecialRoomUI>() != null || FindAnyObjectByType<ShopRoomUI>() != null ||
            (_battle.IsInCombat && _battle.IsPlayerTurn && _battle.CanAct()), 15f);
    }

    private IEnumerator ClaimReward()
    {
        if (_economy == null) yield break;
        yield return WaitFor(() => _economy.HasPendingReward || GameManager.Instance.IsRunOver, 3f);
        if (!_economy.HasPendingReward) yield break;
        yield return Wait(2.2f); // 보상 창을 보여 준다
        _economy.ShowcaseClaim(0);
        GameSfx.Play(Sfx.CardPick);
        yield return Wait(0.8f);
    }

    /// <summary>보스를 잡은 뒤: 클리어 연출 → 보스 유물 고르기 → 포탈로 다음 스테이지</summary>
    private IEnumerator AfterBoss()
    {
        yield return WaitFor(() => FindAnyObjectByType<BossRelicUI>() != null || GameManager.Instance.IsRunOver, 20f);
        BossRelicUI relicUI = FindAnyObjectByType<BossRelicUI>();
        if (relicUI != null)
        {
            Caption("보스 유물 — 강하지만 대가가 따른다");
            yield return Wait(2.2f);
            Button pick = PickRelicButton(relicUI);
            if (pick != null) yield return ClickButton(pick);
            else yield return Click("건너뛰기");
            yield return WaitFor(() => !BossRelicReward.IsOpen, 6f);
            yield return Wait(1.2f);
        }

        // 포탈
        StagePortal portal = null;
        yield return WaitFor(() => (portal = FindAnyObjectByType<StagePortal>()) != null, 5f);
        yield return WaitFor(() => !_player.InputLocked, 5f);
        if (portal == null) yield break;

        Caption("포탈 — 다음 스테이지로");
        int generatedBefore = _generatedCount;
        List<Vector2Int> path = FindPath(_player.CurrentRoom, _player.Cell, portal.Cell, false);
        if (path != null)
        {
            foreach (Vector2Int step in path)
            {
                if (_generatedCount != generatedBefore) break;
                _player.ScriptedMove(step - _player.Cell);
                yield return WaitFor(() => !_player.IsMoving, 1f);
                yield return Wait(0.1f);
            }
        }
        else
        {
            GameManager.Instance.AdvanceStage();
        }

        yield return WaitFor(() => _generatedCount != generatedBefore, 8f);
        yield return WaitFor(() => _rooms.CurrentRoom != null && !_rooms.IsTransitioning, 6f);
        yield return Wait(2.0f); // 스테이지 글자
    }

    private Button PickRelicButton(BossRelicUI ui)
    {
        // 시연에 어울리는 순서 (덱 고르기 창이 뜨거나 적 예고를 가리는 유물은 뺀다)
        string[] prefer =
        {
            RelicEffects.GoldCrown, RelicEffects.RushingSpur, RelicEffects.RottenHeart, RelicEffects.GreedAvatar,
            RelicEffects.MadEye, RelicEffects.VampireChalice, RelicEffects.BrokenAnvil, RelicEffects.SealedHand,
            RelicEffects.RobberSack, RelicEffects.LeadBoots, RelicEffects.RootedFoot
        };
        Button[] buttons = ui.GetComponentsInChildren<Button>(false);
        foreach (string id in prefer)
        {
            RelicData relic = RelicCatalog.Find(id);
            if (relic == null || string.IsNullOrEmpty(relic.relicName)) continue;
            foreach (Button b in buttons)
                if (b != null && b.interactable && ButtonText(b).Contains(relic.relicName)) return b;
        }
        return null;
    }

    // ───────────────────────── 전투 ─────────────────────────

    private IEnumerator Fight(int maxTurns, float damage, bool showDeckViewer)
    {
        EnemyHealth.ShowcaseDamageMultiplier = damage;
        yield return WaitFor(() => _battle.IsInCombat, 6f);
        if (!_battle.IsInCombat) { EnemyHealth.ShowcaseDamageMultiplier = 1f; yield break; }

        float start = Time.unscaledTime;
        int turns = 0;
        while (_battle.IsInCombat && !GameManager.Instance.IsRunOver)
        {
            ResolvePickers();
            if (Time.unscaledTime - start > FightTimeout) { KillAllEnemies(); break; }

            if (_battle.IsPlayerTurn && _battle.CanAct() && !_rooms.IsTransitioning && !_player.IsMoving)
            {
                turns++;
                if (turns > maxTurns) { KillAllEnemies(); break; }

                yield return Wait(0.45f);
                if (!_battle.IsInCombat || !_battle.IsPlayerTurn) continue;
                _battle.GainCost(BonusEnergyPerTurn);

                if (showDeckViewer && !_deckViewerShown)
                {
                    _deckViewerShown = true;
                    yield return ShowDeckViewer();
                }

                yield return PlayerTurn();
                if (_battle.IsInCombat && _battle.IsPlayerTurn) yield return EndTurn();
                // 적 턴이 시작될 때까지
                yield return WaitFor(() => !_battle.IsPlayerTurn || !_battle.IsInCombat, 3f);
            }
            yield return null;
        }

        yield return WaitFor(() => !_battle.IsInCombat, 6f);
        EnemyHealth.ShowcaseDamageMultiplier = 1f;
        yield return Wait(0.6f);
    }

    private IEnumerator ShowDeckViewer()
    {
        CardPileViewer viewer = FindAnyObjectByType<CardPileViewer>();
        if (viewer == null) yield break;
        yield return MoveCursor(new Vector2(Screen.width * 0.84f, Screen.height * 0.17f), 0.4f);
        Press();
        viewer.OpenDrawPile();
        yield return Wait(2.4f);
        viewer.Close();
        yield return Wait(0.4f);
    }

    private class Plan
    {
        public CardView View;
        public Vector2Int Cell;
        public int Score;
    }

    private IEnumerator PlayerTurn()
    {
        var failed = new HashSet<CardView>();
        int plays = 0, moves = 0;
        float turnStart = Time.unscaledTime;

        while (plays < 8 && _battle.IsInCombat && _battle.IsPlayerTurn && Time.unscaledTime - turnStart < 25f)
        {
            ResolvePickers();
            if (!_battle.CanAct() || _player.IsMoving || _rooms.IsTransitioning) { yield return null; continue; }

            Plan best = FindBestPlay(failed);
            if (best != null && best.Score >= 100)
            {
                yield return DragCard(best, failed);
                plays++;
                yield return Settle();
                continue;
            }

            if (moves < 2 && StepTowardEnemy())
            {
                moves++;
                yield return Settle();
                continue;
            }

            if (best != null && best.Score > 0)
            {
                yield return DragCard(best, failed);
                plays++;
                yield return Settle();
                continue;
            }
            break;
        }
    }

    private IEnumerator Settle()
    {
        yield return Wait(0.3f);
        yield return WaitFor(() => !_player.IsMoving && (_battle.CanAct() || !_battle.IsPlayerTurn), 3f);
        ResolvePickers();
        yield return Wait(0.35f);
    }

    private Plan FindBestPlay(HashSet<CardView> failed)
    {
        if (_hand == null || _host == null || _host.Engine == null || _battle.CurrentRoom == null) return null;
        RoomGrid grid = _battle.CurrentRoom.Grid;
        IReadOnlyList<ICardEnemy> enemies = _host.Enemies;
        Vector2Int facing = _player.Facing;
        Vector2Int me = _player.Cell;
        Plan best = null;

        foreach (CardView view in _hand.Cards)
        {
            if (view == null || view.IsDragging || failed.Contains(view)) continue;
            CardData data = view.Data;
            if (data == null || data.Def == null) continue;
            if (_hand.CanUseCard != null && !_hand.CanUseCard(data)) continue;
            CardDef def = data.Def;

            IEnumerable<Vector2Int> cells = def.Target == CardTarget.Self ? new[] { me } : AllCells(grid);
            foreach (Vector2Int cell in cells)
            {
                if (def.Target != CardTarget.Self && cell != me) _player.Face(CardEngine.DirTowards(me, cell));
                CardPreview preview = _host.Engine.Preview(def, data.Upgraded, cell);
                if (preview == null || !preview.Valid) continue;

                int hits = 0;
                if (enemies != null)
                    foreach (ICardEnemy e in enemies)
                    {
                        if (e == null || !e.Alive) continue;
                        foreach (Vector2Int c in preview.Effect) if (e.Occupies(c)) { hits++; break; }
                    }

                int score;
                if (def.Kind == CardKind.Attack)
                {
                    if (hits == 0) continue;
                    score = 100 * hits + 5 * def.CostFor(data.Upgraded);
                }
                else if (def.Kind == CardKind.Power) score = _usedPowers.Contains(def.Id) ? 0 : 65;
                else if (hits > 0) score = 70 + 10 * hits;
                else if (def.Target == CardTarget.Self) score = 40;
                else score = 15 + Mathf.Max(0, 8 - DistanceToNearestEnemy(cell, enemies));
                if (score <= 0) continue;
                if (!_shownCards.Contains(def.Id)) score += 20; // 아직 안 보여 준 카드 먼저
                if (best != null && score <= best.Score) continue;
                if (!_host.CanPlay(data, cell)) continue;
                best = new Plan { View = view, Cell = cell, Score = score };
            }
        }

        _player.Face(facing);
        return best;
    }

    private IEnumerator DragCard(Plan plan, HashSet<CardView> failed)
    {
        CardView view = plan.View;
        if (view == null) yield break;
        CardData data = view.Data;

        Vector2 from = view.ScreenPosition;
        Vector2 to = CellToScreen(plan.Cell);
        yield return MoveCursor(from, 0.3f);
        Press();

        view.BeginScriptedDrag();
        ShowcasePointer.Active = true;
        float t = 0f;
        const float travel = 0.55f, hold = 0.5f;
        while (t < travel + hold)
        {
            if (view == null) break;
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / travel);
            k = k * k * (3f - 2f * k);
            Vector2 p = Vector2.Lerp(from, to, k);
            ShowcasePointer.Position = p;
            _cursorPos = p;
            view.ScriptedDrag(p);
            yield return null;
        }
        if (view != null) view.EndScriptedDrag(to);
        ShowcasePointer.Active = false;

        yield return null;
        if (view != null && ContainsView(view)) failed.Add(view); // 놓였는데 그대로면 다시 고르지 않는다
        else if (data != null && data.Def != null)
        {
            _shownCards.Add(data.Def.Id);
            if (data.Def.Kind == CardKind.Power) _usedPowers.Add(data.Def.Id);
        }
    }

    private bool ContainsView(CardView view)
    {
        foreach (CardView v in _hand.Cards) if (v == view) return true;
        return false;
    }

    private bool StepTowardEnemy()
    {
        if (_battle.CurrentRoom == null) return false;
        int moveCost = _battle.CurrentMoveCost;
        if (moveCost > 0 && _battle.CurrentCost < moveCost + 1) return false; // 카드 쓸 코스트는 남긴다

        RoomGrid grid = _battle.CurrentRoom.Grid;
        IReadOnlyList<ICardEnemy> enemies = _host != null ? _host.Enemies : null;
        if (enemies == null) return false;
        if (DistanceToNearestEnemy(_player.Cell, enemies) <= 1) return false;

        // 적 옆 칸 중 가장 가까운 곳으로 가는 첫 걸음
        List<Vector2Int> bestPath = null;
        foreach (ICardEnemy e in enemies)
        {
            if (e == null || !e.Alive) continue;
            foreach (Vector2Int d in CardEngine.Dirs4)
            {
                Vector2Int goal = e.Cell + d;
                if (!grid.IsWalkable(goal) || IsEnemyCell(goal, enemies)) continue;
                List<Vector2Int> path = FindPath(grid, _player.Cell, goal, true);
                if (path != null && path.Count > 0 && (bestPath == null || path.Count < bestPath.Count)) bestPath = path;
            }
        }
        if (bestPath == null) return false;
        return _player.ScriptedMove(bestPath[0] - _player.Cell);
    }

    private IEnumerator EndTurn()
    {
        Button button = _battle.EndTurnButton;
        if (button != null)
        {
            yield return MoveCursor(ScreenOf((RectTransform)button.transform), 0.35f);
            Press();
            yield return Wait(0.12f);
        }
        if (_battle.IsInCombat && _battle.IsPlayerTurn) _battle.EndPlayerTurn();
    }

    private void KillAllEnemies()
    {
        DungeonRoom room = _battle != null ? _battle.CurrentRoom : null;
        if (room == null) return;
        var targets = new List<EnemyHealth>();
        foreach (EnemyHealth h in room.GetComponentsInChildren<EnemyHealth>(false))
            if (h != null && !h.IsDead && !targets.Contains(h)) targets.Add(h);
        foreach (EnemyHealth h in targets) if (h != null) h.Kill();
        _battle.RefreshCombatState();
    }

    // 카드 효과가 '카드 고르기' 창을 띄웠으면 첫 카드를 고른다
    private void ResolvePickers()
    {
        if (CardChoiceUI.IsOpen) CardChoiceUI.ShowcasePickFirst();
        CardPileViewer viewer = FindAnyObjectByType<CardPileViewer>();
        if (viewer != null && viewer.IsPicking) viewer.ShowcasePickFirst();
    }

    // ───────────────────────── 길 찾기 ─────────────────────────

    /// <summary>from → to 까지의 칸들 (from 제외). avoidEnemies 면 적 칸을 지나지 않는다. 못 가면 null</summary>
    private List<Vector2Int> FindPath(RoomGrid grid, Vector2Int from, Vector2Int to, bool avoidEnemies)
    {
        if (grid == null) return null;
        IReadOnlyList<ICardEnemy> enemies = avoidEnemies && _host != null ? _host.Enemies : null;
        var prev = new Dictionary<Vector2Int, Vector2Int>();
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(from);
        prev[from] = from;
        int guard = 0;
        while (queue.Count > 0 && guard++ < 2000)
        {
            Vector2Int c = queue.Dequeue();
            if (c == to) break;
            foreach (Vector2Int d in CardEngine.Dirs4)
            {
                Vector2Int n = c + d;
                if (prev.ContainsKey(n)) continue;
                if (n != to && !grid.InBounds(n)) continue;
                if (!grid.IsWalkable(n)) continue;
                if (enemies != null && IsEnemyCell(n, enemies)) continue;
                prev[n] = c;
                queue.Enqueue(n);
            }
        }
        if (!prev.ContainsKey(to)) return null;
        var path = new List<Vector2Int>();
        for (Vector2Int c = to; c != from; c = prev[c]) path.Add(c);
        path.Reverse();
        return path;
    }

    private static bool IsEnemyCell(Vector2Int cell, IReadOnlyList<ICardEnemy> enemies)
    {
        foreach (ICardEnemy e in enemies) if (e != null && e.Alive && e.Occupies(cell)) return true;
        return false;
    }

    private static int DistanceToNearestEnemy(Vector2Int cell, IReadOnlyList<ICardEnemy> enemies)
    {
        int best = 99;
        if (enemies == null) return best;
        foreach (ICardEnemy e in enemies)
            if (e != null && e.Alive) best = Mathf.Min(best, Mathf.Abs(e.Cell.x - cell.x) + Mathf.Abs(e.Cell.y - cell.y));
        return best;
    }

    private static IEnumerable<Vector2Int> AllCells(RoomGrid grid)
    {
        for (int y = 0; y < grid.Height; y++)
            for (int x = 0; x < grid.Width; x++)
                yield return new Vector2Int(x, y);
    }

    // ───────────────────────── 방 찾기 ─────────────────────────

    private DungeonRoom FindRoom(RoomType type)
    {
        if (_generator == null) return null;
        DungeonRoom best = null;
        int bestDist = int.MaxValue;
        Vector2Int here = _rooms.CurrentRoom != null ? _rooms.CurrentRoom.MapCell : Vector2Int.zero;
        foreach (DungeonRoom r in _generator.AllRooms)
        {
            if (r == null || r.IsVisited || r == _generator.BossRoom) continue;
            RoomType t = r.Data != null ? r.Data.RoomType : RoomType.Normal;
            if (t != type) continue;
            if (type == RoomType.Normal && (r.Data == null || r.Data.ClearedOnEnter)) continue; // 몬스터 없는 방 제외
            int d = Mathf.Abs(r.MapCell.x - here.x) + Mathf.Abs(r.MapCell.y - here.y);
            if (d < bestDist) { bestDist = d; best = r; }
        }
        return best;
    }

    private DungeonRoom FindNeighborOfType(DungeonRoom room, RoomType type)
    {
        foreach (DoorDirection d in new[] { DoorDirection.North, DoorDirection.East, DoorDirection.South, DoorDirection.West })
        {
            DungeonRoom n = _generator.GetNeighbor(room, d);
            if (n == null || n.IsVisited || n == _generator.BossRoom || n.Data == null || n.Data.ClearedOnEnter) continue;
            if (n.Data.RoomType == type) return n;
        }
        return null;
    }

    // ───────────────────────── UI 누르기 ─────────────────────────

    private IEnumerator Click(string contains) => ClickWhere(t => t.Contains(contains));

    private IEnumerator ClickWhere(Func<string, bool> match)
    {
        Button target = null;
        foreach (Button b in FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (b == null || !b.interactable || !b.isActiveAndEnabled) continue;
            string text = ButtonText(b);
            if (text.Length > 0 && match(text)) { target = b; break; }
        }
        if (target == null) yield break;
        yield return ClickButton(target);
    }

    private IEnumerator ClickButton(Button button)
    {
        if (button == null) yield break;
        yield return MoveCursor(ScreenOf((RectTransform)button.transform), 0.4f);
        Press();
        yield return Wait(0.12f);
        if (button != null && button.interactable) button.onClick.Invoke();
    }

    private static string ButtonText(Button b)
    {
        var sb = new System.Text.StringBuilder();
        foreach (TMP_Text t in b.GetComponentsInChildren<TMP_Text>(false)) sb.Append(t.text).Append(' ');
        foreach (Text t in b.GetComponentsInChildren<Text>(false)) sb.Append(t.text).Append(' ');
        return sb.ToString();
    }

    private static Vector2 ScreenOf(RectTransform rect)
    {
        Canvas c = rect.GetComponentInParent<Canvas>();
        c = c != null ? c.rootCanvas : null;
        Camera cam = c == null || c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
        return RectTransformUtility.WorldToScreenPoint(cam, rect.TransformPoint(rect.rect.center));
    }

    private Vector2 CellToScreen(Vector2Int cell)
    {
        Camera cam = _player.Camera != null ? _player.Camera : Camera.main;
        Vector3 world = _battle.CurrentRoom.Grid.GridToWorld(cell);
        return cam != null ? (Vector2)cam.WorldToScreenPoint(world) : Vector2.zero;
    }

    // ───────────────────────── 가상 커서 / 자막 ─────────────────────────

    private IEnumerator MoveCursor(Vector2 target, float time)
    {
        Vector2 from = _cursorPos;
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / time);
            k = k * k * (3f - 2f * k);
            _cursorPos = Vector2.Lerp(from, target, k);
            yield return null;
        }
        _cursorPos = target;
    }

    private void Press()
    {
        if (_cursor != null) StartCoroutine(PressRoutine());
    }

    private IEnumerator PressRoutine()
    {
        float t = 0f;
        while (t < 0.18f)
        {
            t += Time.unscaledDeltaTime;
            float s = 1f - 0.18f * Mathf.Sin(Mathf.Clamp01(t / 0.18f) * Mathf.PI);
            if (_cursor != null) _cursor.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        if (_cursor != null) _cursor.localScale = Vector3.one;
    }

    private void Caption(string text)
    {
        if (_caption != null) _caption.text = text;
        Debug.Log("[Showcase] " + text);
    }

    private void BuildUI()
    {
        try { _font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 32); }
        catch { _font = null; }
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvasGo = new GameObject("Showcase Canvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 4500; // 화면 어둡게(5000) 아래, 나머지 모든 화면 위

        // 자막
        var capGo = new GameObject("Caption", typeof(RectTransform));
        var capRect = (RectTransform)capGo.transform;
        capRect.SetParent(canvasGo.transform, false);
        capRect.anchorMin = capRect.anchorMax = new Vector2(0.5f, 1f);
        capRect.pivot = new Vector2(0.5f, 1f);
        capRect.anchoredPosition = new Vector2(0f, -24f);
        capRect.sizeDelta = new Vector2(1400f, 60f);
        _captionGroup = capGo.AddComponent<CanvasGroup>();
        _captionGroup.blocksRaycasts = false;
        _caption = capGo.AddComponent<Text>();
        _caption.font = _font;
        _caption.fontSize = Mathf.RoundToInt(34f * Screen.height / 1080f);
        _caption.alignment = TextAnchor.MiddleCenter;
        _caption.color = new Color(1f, 0.86f, 0.55f);
        _caption.raycastTarget = false;
        _caption.horizontalOverflow = HorizontalWrapMode.Overflow;
        var shadow = capGo.AddComponent<Outline>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);

        // 커서
        var curGo = new GameObject("Cursor", typeof(RectTransform));
        _cursor = (RectTransform)curGo.transform;
        _cursor.SetParent(canvasGo.transform, false);
        _cursor.pivot = new Vector2(0.08f, 0.95f); // 화살표 끝
        float size = 38f * Mathf.Max(0.6f, Screen.height / 1080f);
        _cursor.sizeDelta = new Vector2(size, size);
        _cursorImage = curGo.AddComponent<Image>();
        _cursorImage.sprite = MakeCursorSprite();
        _cursorImage.raycastTarget = false;

        _canvas.gameObject.SetActive(false);
    }

    private static Sprite MakeCursorSprite()
    {
        const int n = 64;
        // 화살표 모양 (왼쪽 위가 끝, 아래쪽이 y=0 이므로 위아래를 뒤집어 계산)
        Vector2[] poly =
        {
            new Vector2(4, 2), new Vector2(4, 50), new Vector2(16, 39), new Vector2(25, 60),
            new Vector2(33, 56), new Vector2(24, 36), new Vector2(40, 36)
        };
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + 0.5f, n - 1 - y + 0.5f);
                bool inside = Inside(poly, p);
                float edge = EdgeDistance(poly, p);
                Color32 c = new Color32(0, 0, 0, 0);
                if (inside) c = edge < 3.2f ? new Color32(20, 12, 8, 255) : new Color32(255, 240, 210, 255);
                else if (edge < 1.2f) c = new Color32(20, 12, 8, 160);
                px[y * n + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        var sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.08f, 0.95f), 100f);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    private static bool Inside(Vector2[] poly, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                inside = !inside;
        }
        return inside;
    }

    private static float EdgeDistance(Vector2[] poly, Vector2 p)
    {
        float best = float.MaxValue;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            Vector2 a = poly[j], b = poly[i];
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
        }
        return best;
    }

    // ───────────────────────── 기다리기 ─────────────────────────

    private static IEnumerator Wait(float seconds)
    {
        float until = Time.unscaledTime + seconds;
        while (Time.unscaledTime < until) yield return null;
    }

    private static IEnumerator WaitFor(Func<bool> condition, float timeout)
    {
        float until = Time.unscaledTime + timeout;
        while (Time.unscaledTime < until)
        {
            bool ok;
            try { ok = condition(); }
            catch (Exception) { ok = false; }
            if (ok) yield break;
            yield return null;
        }
    }
}
