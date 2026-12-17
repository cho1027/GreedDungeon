using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 방이 잠기면(전투 중) 문 스프라이트를 쇠창살 문으로 바꿔 준다.
/// 문 위 "다음 방" 아이콘은 그 방을 깨면 흐리게 바꾼다.
/// </summary>
public class RoomSkinDoors : MonoBehaviour
{
    private readonly List<SpriteRenderer> _doors = new List<SpriteRenderer>();
    private RoomGrid _grid;
    private Sprite _open;
    private Sprite _locked;
    private bool _shownLocked;

    private struct NextRoomIcon
    {
        public SpriteRenderer Renderer;
        public DungeonRoom Room;
        public float ClearedAlpha;
        public bool ShownCleared;
    }
    private readonly List<NextRoomIcon> _icons = new List<NextRoomIcon>();

    public void Add(SpriteRenderer sr) => _doors.Add(sr);

    public void AddIcon(SpriteRenderer sr, DungeonRoom room, float clearedAlpha)
    {
        if (sr == null) return;
        _icons.Add(new NextRoomIcon { Renderer = sr, Room = room, ClearedAlpha = clearedAlpha, ShownCleared = false });
        RefreshIcon(_icons.Count - 1, true);
    }

    private void RefreshIcon(int i, bool force)
    {
        NextRoomIcon icon = _icons[i];
        if (icon.Renderer == null) return;
        bool cleared = icon.Room != null && icon.Room.IsCleared;
        if (!force && cleared == icon.ShownCleared) return;
        icon.ShownCleared = cleared;
        Color c = icon.Renderer.color;
        c.a = cleared ? icon.ClearedAlpha : 1f;
        icon.Renderer.color = c;
        _icons[i] = icon;
    }

    public void Init(RoomGrid grid, Sprite open, Sprite locked)
    {
        _grid = grid;
        _open = open;
        _locked = locked;
        _shownLocked = false;
        Refresh(true);
    }

    private void LateUpdate()
    {
        Refresh(false);
        for (int i = 0; i < _icons.Count; i++) RefreshIcon(i, false);
    }

    private void Refresh(bool force)
    {
        if (_grid == null) return;
        bool locked = _grid.DoorsLocked;
        if (!force && locked == _shownLocked) return;

        _shownLocked = locked;
        Sprite s = locked ? _locked : _open;
        foreach (var sr in _doors)
            if (sr != null) sr.sprite = s;
    }
}
