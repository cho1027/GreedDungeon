using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 화면 전체를 검게 덮었다가 걷는 페이드. 씬에 둘 필요 없다 (처음 쓸 때 스스로 만들어지고 씬이 바뀌어도 남는다).
///  ScreenFader.Transition(1.6f, 1.2f, () => SceneManager.LoadScene("..."))
///   → 서서히 어두워짐 → 가운데 동작(씬 이동 등) → 새 씬이 뜬 뒤 서서히 밝아짐
/// </summary>
public class ScreenFader : MonoBehaviour
{
    private static ScreenFader _instance;
    private Image _image;
    private Coroutine _routine;

    public static bool IsBusy => _instance != null && _instance._routine != null;

    private static ScreenFader Instance
    {
        get
        {
            if (_instance != null) return _instance;
            var go = new GameObject("Screen Fader");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ScreenFader>();
            return _instance;
        }
    }

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000; // 모든 화면 위
        var go = new GameObject("Black", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        _image = go.AddComponent<Image>();
        _image.color = new Color(0f, 0f, 0f, 0f);
        _image.raycastTarget = false;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    /// <summary>어두워짐(outTime) → middle 실행 → (씬이 바뀌면 다 뜬 뒤) 밝아짐(inTime)</summary>
    public static void Transition(float outTime, float inTime, Action middle)
    {
        ScreenFader f = Instance;
        if (f._routine != null) f.StopCoroutine(f._routine);
        f._routine = f.StartCoroutine(f.TransitionRoutine(outTime, inTime, middle));
    }

    private IEnumerator TransitionRoutine(float outTime, float inTime, Action middle)
    {
        _image.raycastTarget = true; // 페이드 중에는 클릭 막기
        yield return Fade(1f, outTime);

        int sceneBefore = SceneManager.GetActiveScene().handle;
        middle?.Invoke();

        // 씬을 불러왔다면 바뀔 때까지 기다리고, 첫 프레임이 그려질 때까지 한 번 더
        float wait = 0f;
        while (SceneManager.GetActiveScene().handle == sceneBefore && wait < 3f)
        {
            wait += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return null;
        yield return new WaitForSecondsRealtime(0.25f);

        yield return Fade(0f, inTime);
        _image.raycastTarget = false;
        _routine = null;
    }

    private IEnumerator Fade(float to, float time)
    {
        float from = _image.color.a;
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, time));
            k = k * k * (3f - 2f * k); // 부드럽게
            _image.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, k));
            yield return null;
        }
        _image.color = new Color(0f, 0f, 0f, to);
    }
}
