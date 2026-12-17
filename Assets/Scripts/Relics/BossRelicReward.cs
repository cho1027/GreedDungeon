using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 보스 처치 보상: 보스 유물 3개 중 1개 (건너뛰기 가능).
///  - GameManager.StageCleared (마지막이 아닌 스테이지의 보스 처치) 때 잠깐 기다렸다가 BossRelicUI 를 띄운다
///  - 마지막 스테이지 보스는 판 클리어라 유물을 주지 않는다
///  - 후보는 Resources/GreedDungeon/BossRelicPool 에서 아직 없는 것 중 무작위
/// 씬에 둘 필요 없다: 게임이 시작되면 스스로 하나 만들어진다 (DontDestroyOnLoad).
/// </summary>
public class BossRelicReward : MonoBehaviour
{
    private const int OfferCount = 3;
    private const float OpenDelay = 1.5f; // 스테이지 클리어 배너가 지나간 뒤 연다

    private static BossRelicReward _instance;
    private GameManager _boundTo;

    public static bool IsOpen { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;
        var go = new GameObject("Boss Relic Reward");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<BossRelicReward>();
    }

    // GameManager 는 게임 씬에서 생기므로, 생긴 뒤에 이벤트를 연결한다 (타이틀 씬에서 억지로 만들지 않게)
    private void Update()
    {
        if (!GameManager.HasInstance) return;
        GameManager gm = GameManager.Instance;
        if (gm == _boundTo) return;
        if (_boundTo != null) _boundTo.StageCleared -= OnStageCleared;
        _boundTo = gm;
        _boundTo.StageCleared += OnStageCleared;
    }

    private void OnDestroy()
    {
        if (_boundTo != null) _boundTo.StageCleared -= OnStageCleared;
        if (_instance == this) _instance = null;
    }

    private void OnStageCleared(int stage)
    {
        StartCoroutine(OpenRoutine());
    }

    private IEnumerator OpenRoutine()
    {
        BossRelicPool pool = BossRelicPool.LoadDefault();
        if (pool == null)
        {
            Debug.LogWarning($"BossRelicReward: Resources/{BossRelicPool.ResourcePath} 가 없어 보스 유물을 줄 수 없습니다.");
            yield break;
        }

        List<RelicData> offers = pool.RollOffers(OfferCount, RoomRunData.Relics);
        if (offers.Count == 0) yield break; // 다 가졌다

        // 보스를 잡자마자 이동을 잠근다 (기다리는 동안 포탈로 들어가지 못하게)
        GridPlayer player = FindFirstObjectByType<GridPlayer>();
        GameObject go = null;
        IsOpen = true;

        try
        {
            float until = Time.realtimeSinceStartup + OpenDelay;
            // 클리어 연출(ClearCinematic)이 끝날 때까지도 기다린다
            while (Time.realtimeSinceStartup < until || ClearCinematic.IsPlaying)
            {
                if (player != null) player.InputLocked = true;
                yield return null;
            }
            if (GameManager.HasInstance && GameManager.Instance.IsRunOver) yield break;

            go = new GameObject("Boss Relic Screen");
            BossRelicUI screen = go.AddComponent<BossRelicUI>();
            screen.Initialize(offers);

            while (screen != null && !screen.Closed)
            {
                if (player != null) player.InputLocked = true; // 고르는 동안 이동 금지
                yield return null;
            }
        }
        finally
        {
            IsOpen = false;
            if (go != null) Destroy(go);
            if (player != null) player.InputLocked = false;
        }
    }
}
