using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 임시 테스트용 치트. 씬에 붙일 필요 없이 게임 시작 시 자동으로 생긴다.
/// 에디터와 Development Build 에서만 동작한다 (정식 빌드에서는 생성되지 않음).
///  - K : 지금 방의 몬스터를 전부 처치 (처치 수 / 전투 종료 / 보상 / 보스 클리어가 정상적으로 처리된다)
///  - F3 : 다음 스테이지로 (체력·덱·골드·유물 유지, 던전만 새로)
///  - F4 : 이번 스테이지 보스방으로 바로 이동
///  (전투 중이면 지금 방의 적을 먼저 처치한 뒤 넘어간다)
/// 다 쓰면 이 파일만 지우면 된다.
/// </summary>
public class DebugCheats : MonoBehaviour
{
    private const string KeyLabel = "K";
    private string _message;
    private float _messageUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (!Application.isEditor && !Debug.isDebugBuild) return;
        if (FindAnyObjectByType<DebugCheats>() != null) return;

        var go = new GameObject("Debug Cheats");
        DontDestroyOnLoad(go);
        go.AddComponent<DebugCheats>();
    }

    private void Update()
    {
        if (InputBlock.Active) return; // 카드 치트 검색창에 글자를 치는 중
        if (KillKeyPressed()) KillAllInCurrentRoom();
        if (KeyPressed(3)) NextStage();
        if (KeyPressed(4)) GoToBossRoom();
    }

    private static bool KeyPressed(int f)
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (f == 3 && Keyboard.current.f3Key.wasPressedThisFrame) return true;
            if (f == 4 && Keyboard.current.f4Key.wasPressedThisFrame) return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (f == 3 && Input.GetKeyDown(KeyCode.F3)) return true;
        if (f == 4 && Input.GetKeyDown(KeyCode.F4)) return true;
#endif
        return false;
    }

    // ───────────────────────── 다음 스테이지 / 보스방 ─────────────────────────

    private bool _busy;

    /// <summary>다음 스테이지로 넘어간다 (마지막 스테이지면 안 됨)</summary>
    public void NextStage()
    {
        if (_busy) return;
        if (!GameManager.HasInstance || FindAnyObjectByType<BattleTurnManager>() == null) { Show("치트: 게임 화면에서만 됩니다"); return; }
        GameManager gm = GameManager.Instance;
        if (gm.IsRunOver) { Show("치트: 판이 이미 끝났습니다"); return; }
        if (gm.IsFinalStage) { Show($"치트: 지금이 마지막 스테이지입니다 ({gm.Stage}/{gm.FinalStage}). F4 로 보스방에 가세요"); return; }
        StartCoroutine(NextStageRoutine());
    }

    private System.Collections.IEnumerator NextStageRoutine()
    {
        _busy = true;
        yield return ClearCombatFirst();
        GameManager gm = GameManager.Instance;
        if (gm != null && !gm.IsRunOver && !gm.IsFinalStage)
        {
            int before = gm.Stage;
            gm.AdvanceStage(true);
            Show($"치트: {before}스테이지 → {gm.Stage}스테이지");
        }
        _busy = false;
    }

    /// <summary>이번 스테이지 보스방으로 바로 간다</summary>
    public void GoToBossRoom()
    {
        if (_busy) return;
        DungeonGenerator2D generator = FindAnyObjectByType<DungeonGenerator2D>();
        RoomTransitionController transition = FindAnyObjectByType<RoomTransitionController>();
        if (generator == null || transition == null) { Show("치트: 게임 화면에서만 됩니다"); return; }
        if (generator.BossRoom == null) { Show("치트: 보스방을 찾지 못했습니다"); return; }
        if (transition.CurrentRoom == generator.BossRoom) { Show("치트: 이미 보스방입니다"); return; }
        StartCoroutine(BossRoutine(generator, transition));
    }

    private System.Collections.IEnumerator BossRoutine(DungeonGenerator2D generator, RoomTransitionController transition)
    {
        _busy = true;
        yield return ClearCombatFirst();
        // 방 이동·입장 연출이 끝날 때까지 기다린다
        float wait = 0f;
        while (transition.IsTransitioning && wait < 5f) { wait += Time.unscaledDeltaTime; yield return null; }
        if (transition.TeleportTo(generator.BossRoom)) Show("치트: 보스방으로 이동");
        else Show("치트: 지금은 이동할 수 없습니다");
        _busy = false;
    }

    // 전투 중이면 지금 방의 적을 처치하고 전투가 끝날 때까지 기다린다 (보상 창이 뜨면 그대로 둔다)
    private System.Collections.IEnumerator ClearCombatFirst()
    {
        BattleTurnManager battle = FindAnyObjectByType<BattleTurnManager>();
        if (battle == null || !battle.IsInCombat) yield break;
        KillAllInCurrentRoom();
        float wait = 0f;
        while (battle != null && battle.IsInCombat && wait < 4f) { wait += Time.unscaledDeltaTime; yield return null; }
        yield return new WaitForSecondsRealtime(0.3f);
    }

    private static bool KillKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.kKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.K)) return true;
#endif
        return false;
    }

    /// <summary>지금 방의 살아 있는 몬스터를 모두 즉시 사망 처리한다</summary>
    public void KillAllInCurrentRoom()
    {
        BattleTurnManager battle = FindAnyObjectByType<BattleTurnManager>();
        DungeonRoom room = battle != null ? battle.CurrentRoom : null;
        if (room == null)
        {
            Show("치트: 현재 방을 찾지 못했습니다");
            return;
        }

        // 방에 소속된 적 전부 (소환된 적 포함). 죽이면서 목록이 바뀌므로 먼저 모아 둔다
        var targets = new List<EnemyHealth>();
        foreach (EnemyHealth h in room.GetComponentsInChildren<EnemyHealth>(false))
            if (h != null && !h.IsDead && !targets.Contains(h)) targets.Add(h);
        foreach (SpawnedEntity s in room.Spawned)
        {
            if (s == null || s.Object == null) continue;
            EnemyHealth h = s.Object.GetComponentInChildren<EnemyHealth>();
            if (h != null && !h.IsDead && !targets.Contains(h)) targets.Add(h);
        }

        foreach (EnemyHealth h in targets)
            if (h != null) h.Kill();

        // 적 턴 중이면 턴이 끝날 때 알아서 판정하고, 아니면 바로 전투 종료(보상) 판정
        battle.RefreshCombatState();

        Show($"치트: 몬스터 {targets.Count}마리 처치");
        Debug.Log($"[DebugCheats] {room.name} 몬스터 {targets.Count}마리 처치", room);
    }

    private void Show(string message)
    {
        _message = message;
        _messageUntil = Time.unscaledTime + 1.5f;
    }

    private void OnGUI()
    {
        if (string.IsNullOrEmpty(_message) || Time.unscaledTime > _messageUntil) return;
        Matrix4x4 previous = GameGUI.Begin();
        Vector2 v = GameGUI.VirtualSize;
        GUI.Label(new Rect(0f, v.y - 140f, v.x, 60f), $"<color=#ffd27a>{_message}</color>", GameGUI.Title);
        GameGUI.End(previous);
    }
}
