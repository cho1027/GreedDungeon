#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 2·3챕터 몬스터 / 바닥 지대 픽셀 아트 (32x32) 를 코드로 그린다.
/// 기획서에 이미지가 없어 임시로 그린 것이며, 같은 이름의 PNG 를 덮어쓰면 그 이미지를 쓴다
/// (Chapter23Builder 는 파일이 이미 있으면 다시 그리지 않는다).
/// </summary>
public static class Chapter23Art
{
    public const int N = 32;

    /// <summary>이름 → 그리는 함수. Folder: "Art2", "Art3", "Resources"</summary>
    public static readonly (string folder, string name, Func<Texture2D> draw)[] Entries =
    {
        // ── 2스테이지 슬라임
        ("Art2", "Split_Slime",       () => Slime(Hex("5cc45a"), 12, 9)),
        ("Art2", "Small_Slime",       () => Slime(Hex("8be07a"), 8, 6)),
        ("Art2", "Acid_Slime",        () => Slime(Hex("c3d930"), 11, 9, bubbles: true)),
        ("Art2", "Sticky_Slime",      () => Slime(Hex("d39a3c"), 12, 9, drips: true)),
        ("Art2", "Hard_Slime",        () => Slime(Hex("7f9bb0"), 13, 10, cracks: true, angry: true)),
        ("Art2", "Mutant_Slime",      () => Slime(Hex("a65cc4"), 12, 10, swirl: true)),
        ("Art2", "Mutant_Slime_Spike",() => Slime(Hex("d0506e"), 12, 10, spikes: true, angry: true)),
        ("Art2", "Mutant_Slime_Split",() => Slime(Hex("5a86d0"), 12, 10, splitLine: true)),
        ("Art2", "Mutant_Bit",        () => Slime(Hex("b97ad8"), 8, 6)),
        ("Art2", "King_Slime",        () => Slime(Hex("38bf9a"), 14, 11, crown: true, angry: true)),
        ("Art2", "King_Bit",          () => Slime(Hex("5fd8b8"), 8, 6)),

        // ── 3스테이지 구더기 / 기생체
        ("Art3", "Blood_Maggot",      () => Worm(Hex("e2b3ad"), 4, 1f, false)),
        ("Art3", "Parasite",          () => Bug(Hex("c4475e"))),
        ("Art3", "Blood_Spore",       () => Plant(Hex("b8323f"))),
        ("Art3", "Parasite_Host",     () => Worm(Hex("9a4a72"), 4, 1.25f, false, pustules: true)),
        ("Art3", "Giant_Maggot",      () => Worm(Hex("e6cdb0"), 5, 1.35f, true)),
        ("Art3", "Blood_Grub",        () => Worm(Hex("a3192c"), 5, 1.45f, true, pustules: true)),
        ("Art3", "Blood_Grub_Frenzy", () => Worm(Hex("e0182e"), 5, 1.45f, true, pustules: true, glow: true)),

        // ── 바닥 지대 (런타임에 Resources 에서 불러옴)
        ("Resources", "AcidZone",     () => Puddle(Hex("b6d92a"), Hex("eaff8a"), 0.55f)),
        ("Resources", "BloodZone",    () => Puddle(Hex("8c0f1e"), Hex("d93a4a"), 0.6f)),
    };

    // ───────────────────────── 캔버스 ─────────────────────────

    private sealed class Canvas
    {
        public readonly Color[] Px = new Color[N * N];

        public bool In(int x, int y) => x >= 0 && y >= 0 && x < N && y < N;

        public void Set(int x, int y, Color c)
        {
            if (!In(x, y)) return;
            if (c.a >= 0.999f) { Px[y * N + x] = c; return; }
            Color b = Px[y * N + x];
            float a = c.a + b.a * (1f - c.a);
            if (a <= 0f) return;
            Color o = (c * c.a + b * b.a * (1f - c.a)) / a;
            o.a = a;
            Px[y * N + x] = o;
        }

        public Color Get(int x, int y) => In(x, y) ? Px[y * N + x] : Color.clear;

        public void Ellipse(float cx, float cy, float rx, float ry, Func<float, float, Color> shade, float minY = -1f)
        {
            for (int y = 0; y < N; y++)
            {
                if (y < minY) continue;
                for (int x = 0; x < N; x++)
                {
                    float nx = (x + 0.5f - cx) / rx;
                    float ny = (y + 0.5f - cy) / ry;
                    if (nx * nx + ny * ny > 1f) continue;
                    Set(x, y, shade(nx, ny));
                }
            }
        }

        public void Disc(float cx, float cy, float r, Color c) => Ellipse(cx, cy, r, r, (a, b) => c);

        public void Line(int x0, int y0, int x1, int y1, Color c)
        {
            int dx = Mathf.Abs(x1 - x0), dy = -Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy;
            while (true)
            {
                Set(x0, y0, c);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        public void Rect(int x, int y, int w, int h, Color c)
        {
            for (int i = 0; i < w; i++) for (int j = 0; j < h; j++) Set(x + i, y + j, c);
        }

        /// <summary>불투명 픽셀 바깥쪽 한 칸에 외곽선</summary>
        public void Outline(Color c)
        {
            var add = new List<int>();
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    if (Get(x, y).a > 0.5f) continue;
                    if (Get(x + 1, y).a > 0.5f || Get(x - 1, y).a > 0.5f || Get(x, y + 1).a > 0.5f || Get(x, y - 1).a > 0.5f)
                        add.Add(y * N + x);
                }
            }
            foreach (int i in add) Px[i] = c;
        }

        public Texture2D ToTexture()
        {
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            tex.SetPixels(Px);
            tex.Apply();
            return tex;
        }
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        return c;
    }

    private static Color Shade(Color c, float k) =>
        k >= 0f ? Color.Lerp(c, Color.white, k) : Color.Lerp(c, Color.black, -k);

    private static float Hash(int x, int y, int seed = 0)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + seed * 2147483647;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }

    private static void Eyes(Canvas cv, int cx, int cy, int gap, bool angry, Color pupil)
    {
        foreach (int s in new[] { -1, 1 })
        {
            int x = cx + s * gap - (s < 0 ? 1 : 0);
            cv.Rect(x, cy, 2, 3, Color.white);
            cv.Rect(x + (s < 0 ? 1 : 0), cy, 1, 2, pupil);
            if (angry) cv.Line(x - (s < 0 ? 0 : 0), cy + 3 + (s < 0 ? 1 : 0), x + 1, cy + 3 + (s < 0 ? 0 : 1), Hex("1a1014"));
        }
    }

    // ───────────────────────── 슬라임 ─────────────────────────

    private static Texture2D Slime(Color body, float rx, float ry, bool bubbles = false, bool drips = false,
                                   bool cracks = false, bool spikes = false, bool crown = false, bool angry = false,
                                   bool swirl = false, bool splitLine = false)
    {
        var cv = new Canvas();
        float cx = 16f, baseY = 3f, cy = baseY + ry * 0.85f;

        if (spikes)
        {
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.PI * (0.08f + i * 0.14f);
                int x0 = Mathf.RoundToInt(cx + Mathf.Cos(a) * rx * 0.8f), y0 = Mathf.RoundToInt(cy + Mathf.Sin(a) * ry * 0.8f);
                int x1 = Mathf.RoundToInt(cx + Mathf.Cos(a) * (rx + 4)), y1 = Mathf.RoundToInt(cy + Mathf.Sin(a) * (ry + 4));
                cv.Line(x0, y0, x1, y1, Shade(body, -0.35f));
                cv.Line(x0 + 1, y0, x1, y1, Shade(body, -0.2f));
            }
        }

        cv.Ellipse(cx, cy, rx, ry, (nx, ny) =>
        {
            float light = 0.25f * ny - 0.15f * nx;
            return Shade(body, Mathf.Clamp(light, -0.35f, 0.3f));
        }, baseY);

        // 바닥 그림자 띠
        for (int x = 0; x < N; x++)
            if (cv.Get(x, (int)baseY).a > 0.5f) cv.Set(x, (int)baseY, Shade(body, -0.35f));

        // 하이라이트
        cv.Ellipse(cx - rx * 0.45f, cy + ry * 0.45f, Mathf.Max(1.5f, rx * 0.22f), Mathf.Max(1.2f, ry * 0.18f),
                   (a, b) => new Color(1f, 1f, 1f, 0.55f));

        if (bubbles)
            foreach (var (bx, by, br) in new[] { (cx + rx * 0.35f, cy + ry * 0.1f, 1.6f), (cx - rx * 0.1f, cy - ry * 0.35f, 1.2f), (cx + rx * 0.55f, cy - ry * 0.4f, 1f) })
                cv.Ellipse(bx, by, br, br, (a, b) => new Color(1f, 1f, 0.8f, 0.6f));

        if (drips)
        {
            Color d = Shade(body, -0.15f);
            foreach (int dx in new[] { -7, -2, 4, 8 })
            {
                int len = 2 + (int)(Hash(dx, 3) * 3);
                cv.Rect((int)cx + dx, (int)baseY - len, 1, len, d);
                cv.Set((int)cx + dx, (int)baseY - len, Shade(body, 0.2f));
            }
        }

        if (cracks)
        {
            Color k = Shade(body, -0.55f);
            cv.Line((int)(cx - rx * 0.6f), (int)(cy + 1), (int)(cx - rx * 0.2f), (int)(cy - 3), k);
            cv.Line((int)(cx + rx * 0.3f), (int)(cy + ry * 0.6f), (int)(cx + rx * 0.6f), (int)(cy - 1), k);
            cv.Line((int)(cx + rx * 0.1f), (int)(baseY + 2), (int)(cx + rx * 0.35f), (int)(baseY + 5), k);
        }

        if (swirl)
        {
            Color s = Shade(body, 0.3f);
            for (int i = 0; i < 18; i++)
            {
                float a = i * 0.55f, r = 1f + i * 0.35f;
                cv.Set(Mathf.RoundToInt(cx + Mathf.Cos(a) * r), Mathf.RoundToInt(cy - 3 + Mathf.Sin(a) * r * 0.7f), s);
            }
        }

        if (splitLine)
            for (int y = (int)baseY; y < (int)(cy + ry); y++)
                if (cv.Get((int)cx, y).a > 0.5f) cv.Set((int)cx, y, Shade(body, -0.45f));

        cv.Outline(Shade(body, -0.7f));

        int eyeY = Mathf.RoundToInt(cy - ry * 0.05f);
        if (splitLine)
        {
            Eyes(cv, (int)(cx - rx * 0.45f), eyeY, 2, false, Hex("1a1014"));
            Eyes(cv, (int)(cx + rx * 0.45f), eyeY, 2, false, Hex("1a1014"));
        }
        else
        {
            Eyes(cv, (int)cx, eyeY, Mathf.Max(2, Mathf.RoundToInt(rx * 0.35f)), angry, Hex("1a1014"));
        }

        if (crown)
        {
            Color g = Hex("ffd25a"), gd = Hex("a8781a");
            int top = Mathf.RoundToInt(cy + ry) - 1, w = 10, x0 = (int)cx - w / 2;
            cv.Rect(x0, top, w, 3, g);
            foreach (int px in new[] { 0, 3, 6, 9 }) cv.Rect(x0 + px, top + 3, 1, 2 + (px == 3 || px == 6 ? 1 : 0), g);
            cv.Set(x0 + 4, top + 1, Hex("e8344a"));
            cv.Set(x0 + 5, top + 1, Hex("e8344a"));
            for (int i = 0; i < w; i++) cv.Set(x0 + i, top - 1, gd);
        }

        return cv.ToTexture();
    }

    // ───────────────────────── 구더기 ─────────────────────────

    private static Texture2D Worm(Color body, int segments, float scale, bool teeth, bool pustules = false, bool glow = false)
    {
        var cv = new Canvas();
        float baseR = 3.6f * scale;
        // 꼬리~입이 32칸 안에 들어오도록 길이를 맞추고, 마디가 끊기지 않게 마디 수를 늘린다
        float x0 = 1.5f + baseR * 0.65f;
        float len = (30.5f - baseR * 1.1f * 0.85f) - x0;
        segments = Mathf.Max(segments, Mathf.CeilToInt(len / (baseR * 0.85f)) + 1);

        for (int i = 0; i < segments; i++)
        {
            float t = segments == 1 ? 1f : (float)i / (segments - 1);
            float x = x0 + t * len;
            float y = 11f + Mathf.Sin(t * 3.2f) * 2.2f;
            float r = baseR * (0.65f + 0.45f * t);
            Color c = i % 2 == 0 ? body : Shade(body, -0.12f);
            cv.Ellipse(x, y, r, r * 0.95f, (nx, ny) => Shade(c, Mathf.Clamp(0.3f * ny, -0.3f, 0.25f)));
            // 마디 줄
            cv.Line(Mathf.RoundToInt(x - r * 0.6f), Mathf.RoundToInt(y - r * 0.7f), Mathf.RoundToInt(x - r * 0.6f), Mathf.RoundToInt(y + r * 0.7f), Shade(body, -0.3f));
        }

        float hx = x0 + len, hy = 11f + Mathf.Sin(3.2f) * 2.2f, hr = baseR * 1.1f;

        if (pustules)
        {
            Color p = glow ? Hex("ff6a6a") : Shade(body, 0.35f);
            for (int i = 0; i < 6; i++)
            {
                float t = Hash(i, 7);
                float px = x0 + t * len * 0.9f, py = 11f + Mathf.Sin(t * 3.2f) * 2.2f + baseR * (0.4f + 0.3f * Hash(i, 9));
                cv.Disc(px, py, 1.1f, p);
            }
        }

        cv.Outline(Shade(body, -0.7f));

        // 입 (오른쪽 끝)
        cv.Ellipse(hx + hr * 0.35f, hy, hr * 0.45f, hr * 0.55f, (a, b) => Hex("2a070c"));
        if (teeth)
            for (int k = -1; k <= 1; k++)
                cv.Set(Mathf.RoundToInt(hx + hr * 0.25f), Mathf.RoundToInt(hy + k * hr * 0.35f), Color.white);

        // 눈
        Color eye = glow ? Hex("ffe14a") : Hex("1a1014");
        cv.Rect(Mathf.RoundToInt(hx - hr * 0.35f), Mathf.RoundToInt(hy + hr * 0.45f), 2, 2, Color.white);
        cv.Set(Mathf.RoundToInt(hx - hr * 0.35f) + 1, Mathf.RoundToInt(hy + hr * 0.45f), eye);

        if (glow)
            for (int i = 0; i < 8; i++)
                cv.Set((int)(x0 + Hash(i, 3) * len), (int)(4 + Hash(i, 5) * 3), new Color(0.9f, 0.1f, 0.15f, 0.8f));

        return cv.ToTexture();
    }

    // ───────────────────────── 기생충 ─────────────────────────

    private static Texture2D Bug(Color body)
    {
        var cv = new Canvas();
        Color leg = Shade(body, -0.45f);
        for (int i = -1; i <= 1; i++)
        {
            int x = 15 + i * 4;
            cv.Line(x, 12, x - 2 + i, 5, leg);
            cv.Line(x, 12, x - 3 + i, 19, leg);
        }
        cv.Ellipse(14f, 12f, 8f, 5f, (nx, ny) => Shade(body, Mathf.Clamp(0.35f * ny - 0.1f * nx, -0.3f, 0.3f)));
        cv.Ellipse(23f, 12.5f, 3.6f, 3.4f, (nx, ny) => Shade(body, Mathf.Clamp(0.3f * ny, -0.2f, 0.2f) - 0.08f));
        // 등 무늬
        for (int x = 9; x <= 19; x += 3) cv.Line(x, 9, x + 1, 15, Shade(body, -0.25f));
        cv.Outline(Shade(body, -0.7f));
        // 턱
        cv.Line(26, 14, 28, 15, Hex("f2e6d8"));
        cv.Line(26, 11, 28, 10, Hex("f2e6d8"));
        cv.Rect(23, 13, 2, 2, Color.white);
        cv.Set(24, 13, Hex("1a1014"));
        return cv.ToTexture();
    }

    // ───────────────────────── 혈액 포자 ─────────────────────────

    private static Texture2D Plant(Color body)
    {
        var cv = new Canvas();
        Color stem = Hex("4b6a2e"), leaf = Hex("5f8a35");
        cv.Line(16, 2, 15, 9, stem);
        cv.Line(17, 2, 16, 9, stem);
        cv.Ellipse(11f, 5f, 4.5f, 1.8f, (a, b) => leaf);
        cv.Ellipse(21f, 5f, 4.5f, 1.8f, (a, b) => leaf);
        cv.Ellipse(16f, 16f, 8.5f, 7.5f, (nx, ny) => Shade(body, Mathf.Clamp(0.35f * ny - 0.1f * nx, -0.3f, 0.3f)));
        // 꽃잎 돌기
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f + 0.3f;
            cv.Disc(16f + Mathf.Cos(a) * 8.5f, 16f + Mathf.Sin(a) * 7.5f, 2f, Shade(body, -0.15f));
        }
        cv.Outline(Shade(body, -0.7f));
        // 포자 구멍
        foreach (var (x, y) in new[] { (13, 18), (18, 19), (16, 14), (20, 15), (12, 14) })
        {
            cv.Rect(x, y, 2, 2, Hex("3a060c"));
            cv.Set(x, y + 1, Hex("ff8a96"));
        }
        return cv.ToTexture();
    }

    // ───────────────────────── 바닥 지대 ─────────────────────────

    private static Texture2D Puddle(Color dark, Color light, float alpha)
    {
        var cv = new Canvas();
        for (int y = 0; y < N; y++)
        {
            for (int x = 0; x < N; x++)
            {
                float nx = (x + 0.5f) / N * 2f - 1f, ny = (y + 0.5f) / N * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float wobble = 0.82f + 0.12f * Mathf.Sin(Mathf.Atan2(ny, nx) * 5f) + 0.06f * Hash(x / 4, y / 4);
                if (r > wobble) continue;
                float k = Hash(x, y, 11);
                Color c = Color.Lerp(dark, light, Mathf.Clamp01(0.35f - ny * 0.25f + k * 0.2f));
                c.a = alpha * (r > wobble - 0.08f ? 0.6f : 1f);
                cv.Px[y * N + x] = c;
            }
        }
        // 거품
        foreach (var (x, y) in new[] { (10, 18), (19, 12), (15, 22), (22, 19), (12, 10) })
        {
            cv.Set(x, y, new Color(light.r, light.g, light.b, 0.9f));
            cv.Set(x + 1, y, new Color(1f, 1f, 1f, 0.7f));
        }
        return cv.ToTexture();
    }
}
#endif
