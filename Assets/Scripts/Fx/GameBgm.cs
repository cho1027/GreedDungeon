using UnityEngine;

public enum BgmTrack { None, Title, Explore, Combat, Boss }

/// <summary>
/// 배경음악. 씬에 둘 필요 없다 (게임 시작 시 스스로 만들어지고 씬이 바뀌어도 이어진다).
///  - 타이틀 씬(전투 관리자가 없는 씬) → 타이틀 곡
///  - 게임 씬: 탐험 중 → 탐험(고요한 공기), 전투 중 → 전투 곡, 보스방 전투 → 보스 곡
///  - 판이 끝나면(사망/클리어) 서서히 꺼진다
///  - 곡이 바뀔 때 두 곡을 겹쳐 서서히 바꾼다
///  - 음량: GameSettings.BgmVolume (설정 화면 '배경음 음량') × 전체 음량
/// 파일: Resources/GreedDungeon/Bgm/bgm_title|explore|combat|boss
/// </summary>
public class GameBgm : MonoBehaviour
{
    private const string Folder = "GreedDungeon/Bgm/";
    private const float BaseVolume = 0.7f;     // 효과음보다 한 단계 낮게
    private const float CrossfadeTime = 1.6f;

    private static GameBgm _instance;

    private AudioSource _a, _b;   // 지금 곡 / 사라지는 곡
    private BgmTrack _current = BgmTrack.None;
    private float _fadeOutMul = 1f;    // 사망 페이드 등 전체 줄이기
    private float _fadeOutTarget = 1f;
    private float _fadeOutSpeed = 1f;
    private float _nextCheck;
    private BattleTurnManager _battle;

    /// <summary>지금 재생 중인 곡</summary>
    public static BgmTrack Current => _instance != null ? _instance._current : BgmTrack.None;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;
        var go = new GameObject("Game Bgm");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<GameBgm>();
    }

    /// <summary>배경음악 전체를 seconds 동안 서서히 끈다 (사망 연출용). Restore 로 되돌린다</summary>
    public static void FadeOutAll(float seconds)
    {
        if (_instance == null) return;
        _instance._fadeOutTarget = 0f;
        _instance._fadeOutSpeed = 1f / Mathf.Max(0.01f, seconds);
    }

    /// <summary>FadeOutAll 로 줄인 음량을 seconds 동안 되돌린다</summary>
    public static void Restore(float seconds)
    {
        if (_instance == null) return;
        _instance._fadeOutTarget = 1f;
        _instance._fadeOutSpeed = 1f / Mathf.Max(0.01f, seconds);
    }

    private void Awake()
    {
        _a = MakeSource();
        _b = MakeSource();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private AudioSource MakeSource()
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = true;
        s.spatialBlend = 0f;
        s.volume = 0f;
        s.ignoreListenerPause = true;
        return s;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (Time.unscaledTime >= _nextCheck)
        {
            _nextCheck = Time.unscaledTime + 0.25f;
            BgmTrack want = Decide();
            if (want != _current) SwitchTo(want);
        }

        _fadeOutMul = Mathf.MoveTowards(_fadeOutMul, _fadeOutTarget, _fadeOutSpeed * dt);

        // 겹쳐 바꾸기
        float step = dt / CrossfadeTime;
        float target = BaseVolume * GameSettings.BgmVolume * _fadeOutMul;
        _a.volume = _a.clip != null ? Mathf.MoveTowards(_a.volume, target, step * BaseVolume * 1.5f) : 0f;
        if (_b.isPlaying)
        {
            _b.volume = Mathf.MoveTowards(_b.volume, 0f, step * BaseVolume);
            if (_b.volume <= 0.001f) _b.Stop();
        }
    }

    private BgmTrack Decide()
    {
        if (_battle == null) _battle = FindFirstObjectByType<BattleTurnManager>();
        if (_battle == null) return BgmTrack.Title;   // 게임 씬이 아니면 타이틀

        if (GameManager.HasInstance && GameManager.Instance.IsRunOver) return _current; // 끝난 뒤에는 바꾸지 않고 FadeOutAll 에 맡긴다

        if (_battle.IsInCombat)
        {
            DungeonRoom room = _battle.CurrentRoom;
            bool boss = room != null && room.Data != null && room.Data.RoomType == RoomType.Boss;
            return boss ? BgmTrack.Boss : BgmTrack.Combat;
        }
        return BgmTrack.Explore;
    }

    private void SwitchTo(BgmTrack track)
    {
        _current = track;

        // 지금 곡을 '사라지는 곡' 으로 넘기고 새 곡을 0 에서 키운다
        AudioSource old = _a; _a = _b; _b = old;
        _a.Stop();
        _a.volume = 0f;
        _a.clip = null;

        if (track == BgmTrack.None) return;
        AudioClip clip = Resources.Load<AudioClip>(Folder + "bgm_" + track.ToString().ToLowerInvariant());
        if (clip == null)
        {
            Debug.LogWarning($"[GameBgm] Resources/{Folder}bgm_{track.ToString().ToLowerInvariant()} 파일이 없습니다.");
            return;
        }
        _a.clip = clip;
        _a.Play();

        // 새 판 / 타이틀로 돌아오면 사망 페이드를 풀어 준다
        if (track == BgmTrack.Title || track == BgmTrack.Explore) Restore(1.2f);
    }
}
