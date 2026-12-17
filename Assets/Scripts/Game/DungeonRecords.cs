using UnityEngine;

// 이어하기 파일과 별개로 유지한다. 복구한 판의 과거 시간은 다시 더하지 않는다.
public sealed class DungeonRecords
{
    private const string TotalKey = "gd.records.seconds";
    private const string ClearKey = "gd.records.clears";
    private const string DeathKey = "gd.records.deaths";
    private const string BestKey = "gd.records.best";
    private double? _since;

    public static int Clears => PlayerPrefs.GetInt(ClearKey);
    public static int Deaths => PlayerPrefs.GetInt(DeathKey);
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

    public void Stop(RunOutcome outcome = RunOutcome.None, float duration = 0)
    {
        if (!_since.HasValue) return;
        Checkpoint();
        _since = null;
        if (SaveSystem.Suspended || outcome == RunOutcome.None) return;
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
