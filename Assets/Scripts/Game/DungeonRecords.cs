using UnityEngine;
using System.Collections.Generic;

// 이어하기 파일과 별개로 유지한다. 복구한 판의 과거 시간은 다시 더하지 않는다.
public sealed class DungeonRecords
{
    private const string TotalKey = "gd.records.seconds";
    private const string ClearKey = "gd.records.clears";
    private const string DeathKey = "gd.records.deaths";
    private const string KillsKey = "gd.records.kills";
    private const string BestKey = "gd.records.best";
    private const string RecentKey = "gd.records.recent";
    [System.Serializable]
    public sealed class RecentRun
    {
        public RunResult result;
        public List<string> deck = new List<string>();
        public List<string> removed = new List<string>();
        public List<string> relics = new List<string>();
    }

    public static RecentRun LoadRecent()
    {
        if (!PlayerPrefs.HasKey(RecentKey)) return null;
        try
        {
            var run = JsonUtility.FromJson<RecentRun>(PlayerPrefs.GetString(RecentKey));
            return run != null && run.result.Outcome != RunOutcome.None &&
                run.deck != null && run.removed != null && run.relics != null ? run : null;
        }
        catch (System.ArgumentException) { return null; }
    }
    private double? _since;

    public static int Clears => PlayerPrefs.GetInt(ClearKey);
    public static int Deaths => PlayerPrefs.GetInt(DeathKey);
    public static int Kills => PlayerPrefs.GetInt(KillsKey);

    public static void InitializeKills()
    {
        // 업데이트 이전에 남아 있는 최근 종료 판과 진행 중인 판만 한 번 반영한다.
        if (PlayerPrefs.HasKey(KillsKey) || SaveSystem.Suspended) return;
        int last = LoadRecent()?.result.KillCount ?? 0;
        int active = SaveSystem.Load()?.kills ?? 0;
        PlayerPrefs.SetInt(KillsKey, Mathf.Max(0, last) + Mathf.Max(0, active));
        PlayerPrefs.Save();
    }

    public void RecordKill()
    {
        // 처치 이벤트만 센다. 이어하기로 복원된 판별 합계는 다시 더하지 않는다.
        if (!_since.HasValue || SaveSystem.Suspended) return;
        PlayerPrefs.SetInt(KillsKey, Kills + 1);
    }
    public static string Total => Format(PlayerPrefs.GetFloat(TotalKey));
    public static string Best => PlayerPrefs.HasKey(BestKey) ? Format(PlayerPrefs.GetFloat(BestKey)) : "기록 없음";

    private static string Format(float seconds)
    {
        int t = Mathf.FloorToInt(seconds);
        return $"{t / 3600:00}:{t / 60 % 60:00}:{t % 60:00}";
    }

    public void EnterRoom()
    {
        if (SaveSystem.Suspended) return;
        _since ??= Time.timeAsDouble;
        Checkpoint();
    }

    public void Checkpoint()
    {
        if (!_since.HasValue) return;
        double now = Time.timeAsDouble;
        double elapsed = now - _since.Value;
        _since = now;
        if (SaveSystem.Suspended || elapsed <= 0) return;
        PlayerPrefs.SetFloat(TotalKey, PlayerPrefs.GetFloat(TotalKey) + (float)elapsed);
        PlayerPrefs.Save();
    }

    public void Stop(RunResult result = default)
    {
        if (!_since.HasValue) return;
        Checkpoint();
        _since = null;
        var outcome = result.Outcome;
        if (SaveSystem.Suspended || outcome == RunOutcome.None) return;
        var run = new RecentRun { result = result };
        var game = GameManager.Instance;
        foreach (var card in game.Deck)
            if (card != null) run.deck.Add(SaveSystem.CardKey(card));
        foreach (var card in game.RemovedCards)
            if (card != null) run.removed.Add(SaveSystem.CardKey(card));
        if (RoomRunData.Relics != null) run.relics.AddRange(RoomRunData.Relics.OwnedIds);
        PlayerPrefs.SetString(RecentKey, JsonUtility.ToJson(run));
        float duration = result.PlayTime;
        if (outcome == RunOutcome.Cleared)
        {
            PlayerPrefs.SetInt(ClearKey, Clears + 1);
            if (!PlayerPrefs.HasKey(BestKey) || duration < PlayerPrefs.GetFloat(BestKey))
                PlayerPrefs.SetFloat(BestKey, duration);
        }
        else if (outcome == RunOutcome.GameOver)
            PlayerPrefs.SetInt(DeathKey, Deaths + 1);
        PlayerPrefs.Save();
    }
}
