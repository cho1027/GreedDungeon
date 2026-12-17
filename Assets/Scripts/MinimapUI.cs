using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 오른쪽 위 미니맵.
/// - 던전이 생성되면(DungeonGenerator2D.Generated) Room Template 을 복제해 방마다 한 칸씩 만든다.
///   (던전이 매번 랜덤이라 방 칸만 실행 중에 만들고, 틀·템플릿·색은 전부 씬에서 직접 수정할 수 있다)
/// - 가 본 방은 밝게, 가 본 방과 붙어 있는 방은 흐리게, 나머지는 숨긴다.
/// - 방 종류 아이콘을 표시한다 (문 위 '다음 방' 아이콘과 같은 그림). 스프라이트가 없으면 색 점.
///   일반 전투방은 스프라이트를 넣었을 때만 표시, 방 데이터가 없는 시작방은 표시하지 않는다.
/// - 현재 방이 항상 가운데 오도록 따라간다.
/// - 미니맵을 클릭하거나 M 키를 누르면 층 전체가 보이는 전체 지도(FullMapUI)가 열린다.
/// </summary>
public class MinimapUI : MonoBehaviour
{
    [Serializable]
    public class RoomIcon
    {
        public RoomType type;
        [Tooltip("비워두면 색 점으로 표시")]
        public Sprite sprite;
        public Color color = Color.white;
    }

    [Header("연결")]
    [SerializeField] private DungeonGenerator2D _generator;
    [SerializeField] private RoomTransitionController _roomController;

    [Header("UI")]
    [Tooltip("방 칸이 보이는 영역. 밖으로 나간 칸은 잘린다")]
    [SerializeField] private RectTransform _viewport;
    [Tooltip("방 칸들이 들어갈 부모. 현재 방이 가운데 오도록 이 오브젝트를 움직인다")]
    [SerializeField] private RectTransform _content;
    [Tooltip("방 한 칸 템플릿 (꺼 두면 복제해서 쓴다). 자식에 'Icon' 이라는 Image 가 있으면 방 종류 아이콘으로 쓴다")]
    [SerializeField] private Image _roomTemplate;

    [Header("배치")]
    [SerializeField] private Vector2 _cellSize = new Vector2(46f, 34f);
    [SerializeField] private Vector2 _gap = new Vector2(6f, 6f);
    [SerializeField] private bool _centerOnCurrent = true;
    [Min(0f)][SerializeField] private float _followSpeed = 10f;
    [Tooltip("가 본 방과 붙어 있는, 아직 안 가 본 방도 흐리게 보여준다")]
    [SerializeField] private bool _showAdjacentUnvisited = true;

    [Header("색")]
    [SerializeField] private Color _currentColor = new Color(0.98f, 0.9f, 0.68f, 1f);
    [SerializeField] private Color _clearedColor = new Color(0.46f, 0.43f, 0.56f, 1f);
    [Tooltip("들어갔지만 아직 클리어하지 못한 방 (전투 중 등)")]
    [SerializeField] private Color _unclearedColor = new Color(0.62f, 0.3f, 0.32f, 1f);
    [SerializeField] private Color _unknownColor = new Color(0.22f, 0.2f, 0.28f, 1f);
    [Range(0f, 1f)][SerializeField] private float _unknownIconAlpha = 0.6f;

    [Header("전체 지도")]
    [Tooltip("미니맵을 클릭하면 전체 지도를 연다")]
    [SerializeField] private bool _openFullMapOnClick = true;
    [Tooltip("M 키로 전체 지도를 열고 닫는다")]
    [SerializeField] private bool _fullMapHotkey = true;

    [Header("방 종류 아이콘")]
    [SerializeField]
    private List<RoomIcon> _icons = new List<RoomIcon>
    {
        new RoomIcon { type = RoomType.Boss, color = new Color(0.95f, 0.25f, 0.25f, 1f) },
        new RoomIcon { type = RoomType.Treasure, color = new Color(1f, 0.82f, 0.25f, 1f) },
        new RoomIcon { type = RoomType.Shop, color = new Color(0.35f, 0.85f, 0.45f, 1f) },
        new RoomIcon { type = RoomType.Rest, color = new Color(0.35f, 0.65f, 1f, 1f) },
        new RoomIcon { type = RoomType.Elite, color = new Color(0.75f, 0.4f, 0.95f, 1f) },
    };

    private class Tile
    {
        public DungeonRoom Room;
        public Image Image;
        public Image Icon;
    }

    private readonly Dictionary<Vector2Int, Tile> _tiles = new Dictionary<Vector2Int, Tile>();
    private FullMapUI _fullMap;

    public Color CurrentColor => _currentColor;
    public Color ClearedColor => _clearedColor;
    public Color UnclearedColor => _unclearedColor;
    public Color UnknownColor => _unknownColor;
    private static readonly Vector2Int[] Directions = { Vector2Int.up, Vector2Int.down, Vector2Int.right, Vector2Int.left };

    // ───────────────────────── 연결 ─────────────────────────

    private void Awake()
    {
        if (_roomTemplate != null) _roomTemplate.gameObject.SetActive(false);

        // 칸이 영역 밖으로 삐져나오지 않도록 (씬에 이미 있으면 그대로 사용)
        if (_viewport != null && _viewport.GetComponent<RectMask2D>() == null)
            _viewport.gameObject.AddComponent<RectMask2D>();

        if (_openFullMapOnClick) SetupClickToOpen();
    }

    /// <summary>미니맵 영역을 클릭하면 전체 지도를 연다 (칸 사이 빈 곳을 눌러도 되도록 투명 배경을 깐다)</summary>
    private void SetupClickToOpen()
    {
        RectTransform target = _viewport != null ? _viewport : transform as RectTransform;
        if (target == null) return;

        if (target.GetComponent<Graphic>() == null)
        {
            Image hit = target.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
        }
        target.GetComponent<Graphic>().raycastTarget = true;

        EventTrigger trigger = target.GetComponent<EventTrigger>();
        if (trigger == null) trigger = target.gameObject.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        entry.callback.AddListener(_ => OpenFullMap());
        trigger.triggers.Add(entry);
    }

    /// <summary>전체 지도 열기</summary>
    public void OpenFullMap()
    {
        if (_fullMap == null) _fullMap = FullMapUI.Create(this);
        if (!FullMapUI.IsOpen) _fullMap.Open();
    }

    /// <summary>M 키를 이번 프레임에 눌렀는지</summary>
    public static bool ToggleKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.M);
#endif
    }

    private void OnDestroy()
    {
        if (_fullMap != null) Destroy(_fullMap.gameObject);
    }

    private void OnEnable()
    {
        if (_generator != null) _generator.Generated += OnGenerated;
        else Debug.LogWarning("MinimapUI: Generator 가 연결되지 않았습니다.", this);

        if (_roomController != null) _roomController.RoomEntered += OnRoomEntered;
        else Debug.LogWarning("MinimapUI: Room Controller 가 연결되지 않았습니다.", this);
    }

    private void OnDisable()
    {
        if (_generator != null) _generator.Generated -= OnGenerated;
        if (_roomController != null) _roomController.RoomEntered -= OnRoomEntered;
        ClearTiles();
    }

    private void OnGenerated(DungeonRoom startRoom) => Rebuild();
    private void OnRoomEntered(DungeonRoom room) => Refresh();
    private void OnRoomCleared(DungeonRoom room) => Refresh();

    private void Update()
    {
        // M 키: 전체 지도 열기 (닫기는 전체 지도 쪽에서 처리, 다른 입력 창이 열려 있으면 무시)
        if (_fullMapHotkey && !FullMapUI.IsOpen && FullMapUI.LastClosedFrame != Time.frameCount && !GameSettingsUI.IsOpen && !InputBlock.Active && _tiles.Count > 0 &&
            ToggleKeyPressed())
            OpenFullMap();

        if (!_centerOnCurrent || _content == null) return;

        float k = _followSpeed <= 0f ? 1f : 1f - Mathf.Exp(-_followSpeed * Time.deltaTime);
        _content.anchoredPosition = Vector2.Lerp(_content.anchoredPosition, GetTargetOffset(), k);
    }

    // ───────────────────────── 생성 ─────────────────────────

    /// <summary>현재 던전 기준으로 방 칸을 전부 다시 만든다</summary>
    public void Rebuild()
    {
        ClearTiles();
        if (_generator == null || _content == null || _roomTemplate == null) return;

        foreach (DungeonRoom room in _generator.GetComponentsInChildren<DungeonRoom>(true))
        {
            // 재생성 직후에는 지워질 예정인 이전 방도 남아 있으므로, 생성기에 등록된 방만 사용
            if (room == null || _generator.GetRoom(room.MapCell) != room) continue;
            if (_tiles.ContainsKey(room.MapCell)) continue;

            Image image = Instantiate(_roomTemplate, _content);
            image.name = $"Room {room.MapCell.x},{room.MapCell.y}";

            RectTransform rt = image.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = _cellSize;
            rt.anchoredPosition = CellToPosition(room.MapCell);

            Transform iconTr = image.transform.Find("Icon");
            var tile = new Tile
            {
                Room = room,
                Image = image,
                Icon = iconTr != null ? iconTr.GetComponent<Image>() : null
            };

            _tiles[room.MapCell] = tile;
            room.Cleared += OnRoomCleared;
        }

        Refresh();
        _content.anchoredPosition = GetTargetOffset(); // 처음에는 바로 맞춘다
    }

    private void ClearTiles()
    {
        foreach (Tile tile in _tiles.Values)
        {
            if (tile.Room != null) tile.Room.Cleared -= OnRoomCleared;
            if (tile.Image != null) Destroy(tile.Image.gameObject);
        }
        _tiles.Clear();
    }

    // ───────────────────────── 표시 ─────────────────────────

    /// <summary>방문/클리어/현재 방 상태에 맞춰 색과 표시 여부를 갱신한다</summary>
    public void Refresh()
    {
        DungeonRoom current = _roomController != null ? _roomController.CurrentRoom : null;

        foreach (Tile tile in _tiles.Values)
        {
            DungeonRoom room = tile.Room;
            if (room == null || tile.Image == null) continue;

            bool visited = room.IsVisited;
            bool known = visited || (_showAdjacentUnvisited && HasVisitedNeighbor(room.MapCell));
            tile.Image.gameObject.SetActive(known);
            if (!known) continue;

            if (room == current) tile.Image.color = _currentColor;
            else if (!visited) tile.Image.color = _unknownColor;
            else tile.Image.color = _clearedColor; // 전투 중인 방은 항상 현재 방

            UpdateIcon(tile, visited);
        }
    }

    private void UpdateIcon(Tile tile, bool visited)
    {
        if (tile.Icon == null) return;

        // 방 데이터가 없는 방(시작방)은 아이콘 없음
        if (tile.Room.Data == null)
        {
            tile.Icon.gameObject.SetActive(false);
            return;
        }

        RoomType type = tile.Room.Data.RoomType;
        RoomIcon icon = FindIcon(type);

        if (icon == null || (type == RoomType.Normal && icon.sprite == null))
        {
            tile.Icon.gameObject.SetActive(false);
            return;
        }

        tile.Icon.gameObject.SetActive(true);
        tile.Icon.preserveAspect = true;
        if (icon.sprite != null) tile.Icon.sprite = icon.sprite;

        Color c = icon.sprite != null ? Color.white : icon.color;
        if (!visited) c.a *= _unknownIconAlpha;
        tile.Icon.color = c;
    }

    /// <summary>전체 지도에 그릴 방 목록 (미니맵과 같은 공개 규칙: 가 본 방 + 그 옆 방)</summary>
    public void CollectFullMapEntries(List<FullMapUI.Entry> result)
    {
        DungeonRoom current = _roomController != null ? _roomController.CurrentRoom : null;
        foreach (Tile tile in _tiles.Values)
        {
            DungeonRoom room = tile.Room;
            if (room == null) continue;

            bool visited = room.IsVisited;
            bool known = visited || (_showAdjacentUnvisited && HasVisitedNeighbor(room.MapCell));
            if (!known) continue;

            var e = new FullMapUI.Entry
            {
                Cell = room.MapCell,
                Visited = visited,
                Current = room == current,
                Fill = room == current ? _currentColor
                     : !visited ? _unknownColor
                     : _clearedColor, // 전투 중인 방은 항상 현재 방이므로 '전투 중' 색은 쓰지 않는다
                Label = room.Data == null ? "시작" : TypeLabel(room.Data.RoomType)
            };

            if (room.Data != null)
            {
                RoomIcon icon = FindIcon(room.Data.RoomType);
                if (icon != null && !(room.Data.RoomType == RoomType.Normal && icon.sprite == null))
                {
                    e.HasIcon = true;
                    e.IconSprite = icon.sprite;
                    Color c = icon.sprite != null ? Color.white : icon.color;
                    if (!visited) c.a *= _unknownIconAlpha;
                    e.IconColor = c;
                }
            }

            // 안 가 본 일반 방은 종류 글자를 숨긴다 (아이콘 규칙은 미니맵과 같다)
            if (!visited && (room.Data == null || room.Data.RoomType == RoomType.Normal)) e.Label = "";
            result.Add(e);
        }
    }

    private static string TypeLabel(RoomType type)
    {
        switch (type)
        {
            case RoomType.Boss: return "보스";
            case RoomType.Treasure: return "보물";
            case RoomType.Shop: return "상점";
            case RoomType.Rest: return "휴식";
            case RoomType.Elite: return "엘리트";
            default: return "전투";
        }
    }

    private RoomIcon FindIcon(RoomType type)
    {
        foreach (RoomIcon icon in _icons)
        {
            if (icon != null && icon.type == type) return icon;
        }
        return null;
    }

    private bool HasVisitedNeighbor(Vector2Int cell)
    {
        foreach (Vector2Int dir in Directions)
        {
            if (_tiles.TryGetValue(cell + dir, out Tile n) && n.Room != null && n.Room.IsVisited)
                return true;
        }
        return false;
    }

    private Vector2 CellToPosition(Vector2Int cell)
    {
        return new Vector2(cell.x * (_cellSize.x + _gap.x), cell.y * (_cellSize.y + _gap.y));
    }

    /// <summary>현재 방이 미니맵 가운데 오도록 하는 Content 위치</summary>
    private Vector2 GetTargetOffset()
    {
        DungeonRoom current = _roomController != null ? _roomController.CurrentRoom : null;
        if (current != null && _tiles.ContainsKey(current.MapCell))
            return -CellToPosition(current.MapCell);

        return _content != null ? _content.anchoredPosition : Vector2.zero;
    }
}
