using UnityEngine;

/// <summary>
/// 어두운 바닥에서 잘 안 보이는 몬스터·상자·장애물·소품 밑에 깔리는 네모 칸 표시.
/// 밝은 반투명 바탕 + 종류별 색 테두리 (몬스터 빨강, 엘리트 보라, 상자 금색, 장애물 회색, 소품 하늘색).
///  - 붙이기: CellBackdrop.Attach(물체, 종류)  (EnemyController / DungeonRoom 이 알아서 붙인다)
///  - 물체의 자식으로 붙어 같이 움직이고, 물체가 사라지거나 투명해지면 같이 사라진다
///  - 한 칸보다 훨씬 큰 물체(보스 등)에는 붙이지 않는다
/// </summary>
public class CellBackdrop : MonoBehaviour
{
    public enum Kind { Enemy, Elite, Chest, Obstacle, Prop }

    [Tooltip("칸 크기 대비 네모 크기")]
    [Range(0.5f, 1f)][SerializeField] private float _fill = 0.92f;

    private static Sprite _fillSprite, _borderSprite;

    private SpriteRenderer _back, _border;
    private SpriteRenderer _body;
    private Kind _kind;
    private float _cellSize = 1f;
    private Color _backColor, _borderColor;

    public static CellBackdrop Attach(GameObject target, Kind kind)
    {
        if (target == null) return null;
        CellBackdrop existing = target.GetComponentInChildren<CellBackdrop>(true);
        if (existing != null) return existing;

        var go = new GameObject("Cell Backdrop");
        go.transform.SetParent(target.transform, false);
        var backdrop = go.AddComponent<CellBackdrop>();
        backdrop.Init(target, kind);
        return backdrop;
    }

    private void Init(GameObject target, Kind kind)
    {
        _kind = kind;
        _body = FindBody(target);

        DungeonRoom room = target.GetComponentInParent<DungeonRoom>();
        if (room != null && room.Grid != null) _cellSize = room.Grid.WorldCellSize;
        else if (_body != null && _body.sprite != null) _cellSize = Mathf.Max(_body.bounds.size.x, _body.bounds.size.y);

        switch (kind)
        {
            case Kind.Enemy: _borderColor = new Color(1f, 0.33f, 0.24f, 0.95f); break;
            case Kind.Elite: _borderColor = new Color(0.92f, 0.5f, 1f, 0.95f); break;
            case Kind.Chest: _borderColor = new Color(1f, 0.82f, 0.35f, 0.95f); break;
            case Kind.Obstacle: _borderColor = new Color(0.82f, 0.79f, 0.72f, 0.8f); break;
            default: _borderColor = new Color(0.55f, 0.85f, 1f, 0.9f); break;
        }
        _backColor = new Color(1f, 0.93f, 0.82f, 0.26f);

        int layer = _body != null ? _body.sortingLayerID : 0;
        int order = _body != null ? _body.sortingOrder : 3;
        _back = MakeRenderer("Back", FillSprite, _backColor, layer, order - 2);
        _border = MakeRenderer("Border", BorderSprite, _borderColor, layer, order - 1);

        LateUpdate();
    }

    private SpriteRenderer MakeRenderer(string name, Sprite sprite, Color color, int layer, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingLayerID = layer;
        sr.sortingOrder = order;
        return sr;
    }

    private SpriteRenderer FindBody(GameObject target)
    {
        var enemy = target.GetComponent<EnemyController>();
        if (enemy != null && enemy.BodySprite != null) return enemy.BodySprite;

        SpriteRenderer best = null;
        float bestArea = -1f;
        foreach (SpriteRenderer sr in target.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr.sprite == null || sr.GetComponentInParent<CellBackdrop>() != null) continue;
            Vector3 s = sr.bounds.size;
            float area = s.x * s.y;
            if (area > bestArea) { bestArea = area; best = sr; }
        }
        return best;
    }

    private void LateUpdate()
    {
        if (_back == null) return;

        // 몸이 사라졌거나 숨겨졌으면 같이 숨긴다. 투명해지면(죽는 연출) 같이 흐려진다
        bool visible = _body == null || (_body.enabled && _body.gameObject.activeInHierarchy && _body.color.a > 0.02f);
        // 한 칸보다 훨씬 큰 물체(보스 등)는 네모가 오히려 어색하다
        if (visible && _body != null && _body.sprite != null)
        {
            Vector3 b = _body.bounds.size;
            if (Mathf.Max(b.x, b.y) > _cellSize * 1.8f) visible = false;
        }
        _back.enabled = visible;
        _border.enabled = visible;
        if (!visible) return;

        float alpha = _body != null ? _body.color.a : 1f;
        _back.color = new Color(_backColor.r, _backColor.g, _backColor.b, _backColor.a * alpha);
        _border.color = new Color(_borderColor.r, _borderColor.g, _borderColor.b, _borderColor.a * alpha);

        // 물체의 크기·좌우 뒤집기와 상관없이 월드에서 항상 칸 크기의 정사각형
        Transform parent = transform.parent;
        Vector3 lossy = parent != null ? parent.lossyScale : Vector3.one;
        float size = _cellSize * _fill;
        transform.localScale = new Vector3(
            Mathf.Abs(lossy.x) > 1e-5f ? size / lossy.x : 1f,
            Mathf.Abs(lossy.y) > 1e-5f ? size / lossy.y : 1f,
            1f);
        transform.rotation = Quaternion.identity;
        if (parent != null) transform.position = parent.position;
    }

    // ───────────────────────── 그림 (코드로 만든 둥근 네모) ─────────────────────────

    private const int TexSize = 64;
    private const float Corner = 9f;
    private const float BorderWidth = 4f;

    private static Sprite FillSprite => _fillSprite != null ? _fillSprite : (_fillSprite = MakeSprite(false));
    private static Sprite BorderSprite => _borderSprite != null ? _borderSprite : (_borderSprite = MakeSprite(true));

    private static Sprite MakeSprite(bool border)
    {
        var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[TexSize * TexSize];
        float half = TexSize / 2f;
        for (int y = 0; y < TexSize; y++)
        {
            for (int x = 0; x < TexSize; x++)
            {
                // 둥근 네모까지의 거리 (안쪽이 음수)
                float px = Mathf.Abs(x + 0.5f - half) - (half - Corner);
                float py = Mathf.Abs(y + 0.5f - half) - (half - Corner);
                float outside = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude + Mathf.Min(Mathf.Max(px, py), 0f) - Corner;
                float a = Mathf.Clamp01(0.5f - outside); // 바깥 경계 부드럽게
                if (border) a *= Mathf.Clamp01(outside + BorderWidth + 0.5f); // 안쪽은 비운다
                pixels[y * TexSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        var sprite = Sprite.Create(tex, new Rect(0, 0, TexSize, TexSize), new Vector2(0.5f, 0.5f), TexSize);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
