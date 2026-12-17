using UnityEngine;

/// <summary>
/// 연출용 그림을 코드로 만든다 (아트 에셋 없이 동작). 한 번 만든 뒤 재사용한다.
/// 나중에 아트가 생기면 GameFx 의 Sprite 필드에 넣어 바꿔 쓰면 된다.
/// </summary>
public static class FxSprites
{
    private static Sprite _square, _soft, _slash, _vignette, _ring, _spike, _shard;

    public static Sprite Square => _square != null ? _square : (_square = Make(4, (x, y, n) => 1f));

    /// <summary>가운데가 진하고 가장자리로 갈수록 투명한 원 (피, 먼지, 불꽃)</summary>
    public static Sprite Soft => _soft != null ? _soft : (_soft = Make(32, (x, y, n) =>
    {
        float d = Dist(x, y, n) / (n * 0.5f);
        return Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d);
    }));

    /// <summary>초승달 모양 베기 궤적 (위쪽이 날, 양 끝이 가늘어짐)</summary>
    public static Sprite Slash => _slash != null ? _slash : (_slash = Make(64, (x, y, n) =>
    {
        float ax = x - 32f, ay = y - 22f;
        float bx = x - 32f, by = y - 12f;
        bool inA = ax * ax + ay * ay < 29f * 29f;
        bool inB = bx * bx + by * by < 27f * 27f;
        if (!inA || inB) return 0f;
        float ends = 1f - Mathf.Abs(x - 32f) / 32f;
        float edge = Mathf.Clamp01((Mathf.Sqrt(bx * bx + by * by) - 27f) / 6f);
        return Mathf.Clamp01(ends * 1.6f) * (0.55f + 0.45f * edge);
    }));

    /// <summary>화면 가장자리를 어둡게 하는 비네트</summary>
    public static Sprite Vignette => _vignette != null ? _vignette : (_vignette = Make(128, (x, y, n) =>
    {
        float dx = (x - n * 0.5f) / (n * 0.5f), dy = (y - n * 0.5f) / (n * 0.5f);
        float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.41f;
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, d));
    }));

    /// <summary>퍼지는 고리 (폭발, 충격파)</summary>
    public static Sprite Ring => _ring != null ? _ring : (_ring = Make(64, (x, y, n) =>
    {
        float d = Dist(x, y, n);
        return Mathf.Clamp01(1f - Mathf.Abs(d - 27f) / 4f);
    }));

    /// <summary>위로 솟는 가시 (함정)</summary>
    public static Sprite Spike => _spike != null ? _spike : (_spike = Make(32, (x, y, n) =>
    {
        float half = (1f - y / (float)n) * n * 0.35f;
        return Mathf.Abs(x - n * 0.5f) < half ? 1f : 0f;
    }));

    /// <summary>길쭉한 파편 (돌 조각, 쇳조각)</summary>
    public static Sprite Shard => _shard != null ? _shard : (_shard = Make(16, (x, y, n) =>
        Mathf.Abs(x - 8f) < 2.5f && y > 1 && y < 15 ? 1f : 0f));

    private static float Dist(int x, int y, int n)
    {
        float dx = x - (n - 1) * 0.5f, dy = y - (n - 1) * 0.5f;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private static Sprite Make(int size, System.Func<int, int, int, float> alpha)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = size <= 16 ? FilterMode.Point : FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
            pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(x, y, size)));
        tex.SetPixels(pixels);
        tex.Apply();
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }
}
