using System;
using UnityEngine;

/// <summary>
/// 보스를 잡으면 보스방에 생기는 "다음 스테이지" 포탈.
/// 플레이어가 포탈 칸에 들어가면 한 번만 onEnter 를 부른다 (DungeonGenerator2D → GameManager.AdvanceStage).
/// 이미지: Resources/GreedDungeon/StagePortal (없으면 보라색 원을 그려서 쓴다)
/// </summary>
public class StagePortal : MonoBehaviour
{
    private GridPlayer _player;
    private RoomGrid _grid;
    private Vector2Int _cell;
    private Action _onEnter;
    private bool _used;
    private SpriteRenderer _sr;
    private Vector3 _baseScale;

    private static Sprite _fallback;

    public Vector2Int Cell => _cell;

    public static StagePortal Create(DungeonRoom room, Vector2Int cell, GridPlayer player, Action onEnter)
    {
        if (room == null) return null;

        var go = new GameObject("StagePortal");
        go.transform.SetParent(room.transform, false);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Resources.Load<Sprite>("GreedDungeon/StagePortal");
        if (sr.sprite == null) sr.sprite = Fallback;
        sr.sortingOrder = 2;

        RoomGrid grid = room.Grid;
        Vector3 p = grid.GridToWorld(cell);
        go.transform.position = new Vector3(p.x, p.y, room.transform.position.z - 0.02f);
        grid.FitToCell(go.transform, 1f);

        var portal = go.AddComponent<StagePortal>();
        portal._player = player;
        portal._grid = grid;
        portal._cell = cell;
        portal._onEnter = onEnter;
        portal._sr = sr;
        portal._baseScale = go.transform.localScale;
        if (player != null) player.Moved += portal.OnPlayerMoved;

        // 이미 그 칸에 서 있으면 (보스 바로 옆에서 잡은 경우는 빈 칸을 고르므로 드물다) 한 칸 움직이면 들어간다
        return portal;
    }

    private void OnDestroy()
    {
        if (_player != null) _player.Moved -= OnPlayerMoved;
    }

    private void Update()
    {
        // 천천히 맥동 + 회전
        bool training = _player && _player.Training;
        float now = training ? Time.unscaledTime : Time.time;
        float k = 1f + Mathf.Sin(now * 3f) * 0.06f;
        transform.localScale = _baseScale * k;
        transform.Rotate(0f, 0f, 40f * (training ? Time.unscaledDeltaTime : Time.deltaTime));
        if (_sr != null)
        {
            Color c = _sr.color;
            c.a = 0.8f + Mathf.Sin(now * 4f) * 0.2f;
            _sr.color = c;
        }
    }

    private void OnPlayerMoved(Vector2Int cell)
    {
        if (_used || _player == null || _player.CurrentRoom != _grid || cell != _cell) return;
        _used = true;
        Debug.Log("[Stage] 포탈 진입");
        _onEnter?.Invoke();
    }

    private static Sprite Fallback
    {
        get
        {
            if (_fallback != null) return _fallback;

            const int n = 32;
            var tex = new Texture2D(n, n) { filterMode = FilterMode.Point };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    if (r > 1f) { px[y * n + x] = Color.clear; continue; }

                    // 소용돌이 무늬
                    float swirl = Mathf.Sin(ang * 3f + r * 9f) * 0.5f + 0.5f;
                    Color inner = new Color(1f, 0.9f, 1f, 1f);
                    Color mid = new Color(0.65f, 0.3f, 0.95f, 1f);
                    Color outer = new Color(0.25f, 0.05f, 0.45f, 1f);
                    Color c = r < 0.5f ? Color.Lerp(inner, mid, r / 0.5f) : Color.Lerp(mid, outer, (r - 0.5f) / 0.5f);
                    c = Color.Lerp(c, mid * 1.2f, swirl * 0.35f);
                    c.a = r > 0.85f ? Mathf.Lerp(1f, 0f, (r - 0.85f) / 0.15f) : 1f;
                    px[y * n + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            _fallback = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return _fallback;
        }
    }
}
