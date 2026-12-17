using System;
using UnityEngine;

/// <summary>
/// 게임 설정값 (PlayerPrefs 에 저장되어 다음 실행에도 유지된다).
///  - 전체 음량: AudioListener.volume (나중에 배경음을 넣어도 같이 줄어든다)
///  - 효과음 음량: GameSfx 가 사용
///  - 화면 흔들림 / 타격 멈춤: GameFx 가 확인
///  - 전체 화면: Screen.fullScreen (에디터에서는 바뀌지 않는다)
/// 화면은 GameSettingsUI (Esc 또는 오른쪽 위 '설정' 버튼).
/// </summary>
public static class GameSettings
{
    private const string KeyMaster = "gd.master";
    private const string KeySfx = "gd.sfx";
    private const string KeyBgm = "gd.bgm";
    private const string KeyShake = "gd.shake";
    private const string KeyHitStop = "gd.hitstop";

    public const float DefaultMaster = 0.8f;
    public const float DefaultSfx = 0.8f;
    public const float DefaultBgm = 0.6f;

    public static event Action Changed;

    private static bool _loaded;
    private static float _master = DefaultMaster;
    private static float _sfx = DefaultSfx;
    private static float _bgm = DefaultBgm;
    private static bool _shake = true;
    private static bool _hitStop = true;

    public static float MasterVolume { get { Load(); return _master; } set { Load(); _master = Mathf.Clamp01(value); Apply(); Save(); } }
    public static float SfxVolume { get { Load(); return _sfx; } set { Load(); _sfx = Mathf.Clamp01(value); Save(); } }
    /// <summary>배경음 음량 (배경음 추가 시 사용)</summary>
    public static float BgmVolume { get { Load(); return _bgm; } set { Load(); _bgm = Mathf.Clamp01(value); Save(); } }
    public static bool ScreenShake { get { Load(); return _shake; } set { Load(); _shake = value; Save(); } }
    public static bool HitStop { get { Load(); return _hitStop; } set { Load(); _hitStop = value; Save(); } }

    public static bool Fullscreen
    {
        get => Screen.fullScreen;
        set { Screen.fullScreen = value; Changed?.Invoke(); }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        _loaded = false;
        Load();
    }

    private static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        _master = PlayerPrefs.GetFloat(KeyMaster, DefaultMaster);
        _sfx = PlayerPrefs.GetFloat(KeySfx, DefaultSfx);
        _bgm = PlayerPrefs.GetFloat(KeyBgm, DefaultBgm);
        _shake = PlayerPrefs.GetInt(KeyShake, 1) == 1;
        _hitStop = PlayerPrefs.GetInt(KeyHitStop, 1) == 1;
        Apply();
    }

    private static void Apply()
    {
        AudioListener.volume = _master;
    }

    private static void Save()
    {
        PlayerPrefs.SetFloat(KeyMaster, _master);
        PlayerPrefs.SetFloat(KeySfx, _sfx);
        PlayerPrefs.SetFloat(KeyBgm, _bgm);
        PlayerPrefs.SetInt(KeyShake, _shake ? 1 : 0);
        PlayerPrefs.SetInt(KeyHitStop, _hitStop ? 1 : 0);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static void ResetToDefault()
    {
        Load();
        _master = DefaultMaster; _sfx = DefaultSfx; _bgm = DefaultBgm;
        _shake = true; _hitStop = true;
        Apply();
        Save();
    }
}
