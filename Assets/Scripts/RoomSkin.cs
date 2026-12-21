using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 던전 생성기가 만든 모든 방에 바닥 / 벽 / 문 그래픽을 입힌다.
/// - Generator 오브젝트에 붙여 두면 DungeonGenerator2D 가 방을 만들 때마다 Apply 를 호출한다
/// - 바닥: 칸마다 Floor Sprites 중 하나를 깔고, 뒤집기/밝기를 살짝 섞어 반복감을 줄인다
/// - 벽: 바닥 바깥 한 겹(벽 칸)을 덮는 테두리 이미지 1장
/// - 문: 열린 방향에만 문 이미지를 올리고, 전투 중(DoorsLocked) 에는 쇠창살 문으로 바꾼다
/// - 다음 방 표시: 열린 문마다 그 너머 방의 종류 아이콘(보스·엘리트·상점·휴식·보물·전투)을 띄운다. 깬 방은 흐리게
/// - 방 프리팹에 있던 회색 BackGround / door_n,s,e,w 스프라이트는 숨긴다 (오브젝트는 그대로 둠)
/// 스프라이트는 Pixels Per Unit 을 "타일 1칸 = 1 유닛" 이 되도록 맞춰 두었다 (64px = 1칸)
/// </summary>
public class RoomSkin : MonoBehaviour
{
    public const string SkinRootName = "GD_RoomSkin";

    [Header("스프라이트")]
    [Tooltip("바닥 타일 (1칸). 여러 개면 랜덤으로 섞는다")]
    [SerializeField] private List<Sprite> _floorSprites = new List<Sprite>();
    [Tooltip("벽 테두리 (바닥 11x7 + 벽 한 겹 = 13x9 칸 크기)")]
    [SerializeField] private Sprite _wallFrame;
    [Tooltip("열린 문 (북쪽 기준, 다른 방향은 회전). 높이 1칸, 가운데 1칸이 통로")]
    [SerializeField] private Sprite _door;
    [Tooltip("잠긴 문 (전투 중). 비우면 열린 문을 그대로 쓴다")]
    [SerializeField] private Sprite _doorLocked;

    [Header("다음 방 표시 (문 위 아이콘)")]
    [SerializeField] private Sprite _iconNormal;
    [SerializeField] private Sprite _iconElite;
    [SerializeField] private Sprite _iconBoss;
    [SerializeField] private Sprite _iconShop;
    [SerializeField] private Sprite _iconRest;
    [SerializeField] private Sprite _iconTreasure;
    [Range(0.2f, 1f)]
    [Tooltip("아이콘 크기 (타일 1칸 대비)")]
    [SerializeField] private float _iconSize = 0.7f;
    [Range(0f, 1f)]
    [Tooltip("이미 깬 방 아이콘의 불투명도")]
    [SerializeField] private float _clearedIconAlpha = 0.4f;
    [SerializeField] private int _iconOrder = 0;

    [Header("옵션")]
    [SerializeField] private bool _randomFlipFloor = true;
    [Range(0f, 0.2f)]
    [Tooltip("바닥 타일마다 최대 이만큼 랜덤으로 어둡게 한다")]
    [SerializeField] private float _floorBrightnessJitter = 0.05f;
    [Tooltip("방 프리팹의 기존 회색 배경 / 문 스프라이트 숨기기")]
    [SerializeField] private bool _hideOldVisuals = true;

    [Header("그리기 순서 (위험지역 1, 공격범위 2, 몬스터 3~5 보다 아래)")]
    [SerializeField] private int _floorOrder = -3;
    [SerializeField] private int _wallOrder = -2;
    [SerializeField] private int _doorOrder = -1;

    private static readonly string[] OldVisualNames = { "BackGround", "door_n", "door_s", "door_e", "door_w" };

    /// <summary>
    /// 방 하나에 그래픽을 입힌다. 문은 room.Grid 의 열린 문 정보를 사용하므로 SetDoor 이후에 호출할 것.
    /// getNeighbor 를 주면 문마다 다음 방 종류 아이콘을 표시한다.
    /// </summary>
    public void Apply(DungeonRoom room, Func<DoorDirection, DungeonRoom> getNeighbor = null)
    {
        if (room == null) return;
        RoomGrid grid = room.Grid;
        if (grid == null) return;

        Transform old = room.transform.Find(SkinRootName);
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        Material material = null;
        if (_hideOldVisuals) material = HideOldVisuals(room.transform);

        var root = new GameObject(SkinRootName).transform;
        root.SetParent(room.transform, false);

        // 방마다 결과가 같도록 맵 좌표로 시드를 만든다
        var rnd = new System.Random(room.MapCell.x * 73856093 ^ room.MapCell.y * 19349663 ^ 0x5bd1e995);

        // ── 바닥 ──
        if (HasFloorSprite())
        {
            var floorRoot = new GameObject("Floor").transform;
            floorRoot.SetParent(root, false);
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    Sprite sprite = PickFloor(rnd);
                    SpriteRenderer sr = MakeRenderer($"Floor {x},{y}", floorRoot,
                        grid.GridToWorld(new Vector2Int(x, y)), sprite, _floorOrder, material);
                    FitSprite(sr, grid.CellSize, grid.CellSize);
                    if (_randomFlipFloor)
                    {
                        sr.flipX = rnd.NextDouble() < 0.5;
                        sr.flipY = rnd.NextDouble() < 0.5;
                    }
                    float b = 1f - (float)rnd.NextDouble() * _floorBrightnessJitter;
                    sr.color = new Color(b, b, b, 1f);
                }
            }
        }

        // ── 벽 테두리 ──
        if (_wallFrame != null)
        {
            Vector3 a = grid.GridToWorld(new Vector2Int(-1, -1));
            Vector3 c = grid.GridToWorld(new Vector2Int(grid.Width, grid.Height));
            SpriteRenderer sr = MakeRenderer("Walls", root, (a + c) * 0.5f, _wallFrame, _wallOrder, material);
            var frameSize = new Vector2(grid.Width, grid.Height) + Vector2.one * (RoomGrid.WallThickness * 2);
            // 작은 방에서도 모서리와 좌우 벽은 한 칸 두께를 유지한다.
            if (_wallFrame.border != Vector4.zero && frameSize != (Vector2)_wallFrame.bounds.size)
            {
                sr.drawMode = SpriteDrawMode.Sliced;
                sr.size = frameSize;
                sr.transform.localScale = new Vector3(grid.CellSize, grid.CellSize, 1f);
            }
            else FitSprite(sr, frameSize.x * grid.CellSize, frameSize.y * grid.CellSize);
        }

        // ── 문 ──
        if (_door != null)
        {
            var view = root.gameObject.AddComponent<RoomSkinDoors>();
            for (int i = 0; i < 4; i++)
            {
                var dir = (DoorDirection)i;
                if (!grid.IsDoorOpen(dir)) continue;

                SpriteRenderer sr = MakeRenderer($"Door {dir}", root,
                    grid.GridToWorld(grid.GetDoorCell(dir)), _door, _doorOrder, material);
                sr.transform.localRotation = Quaternion.Euler(0f, 0f, DoorAngle(dir));
                // 높이 = 벽 1칸, 가로는 그림 비율 그대로 (가운데 1칸이 통로, 양옆은 이웃 벽 칸에 걸치는 기둥)
                Vector3 ds = _door.bounds.size;
                float aspect = ds.y > 0f ? ds.x / ds.y : 1f;
                FitSprite(sr, grid.CellSize * aspect, grid.CellSize);
                view.Add(sr);

                // 다음 방 표시
                DungeonRoom next = getNeighbor != null ? getNeighbor(dir) : null;
                Sprite icon = IconFor(next);
                if (icon != null)
                {
                    SpriteRenderer ir = MakeRenderer($"Next Room Icon {dir}", root,
                        grid.GridToWorld(grid.GetDoorCell(dir)), icon, _iconOrder, material);
                    FitSprite(ir, grid.CellSize * _iconSize, grid.CellSize * _iconSize);
                    view.AddIcon(ir, next, _clearedIconAlpha);
                }
            }
            view.Init(grid, _door, _doorLocked != null ? _doorLocked : _door);
        }
    }

    /// <summary>방 종류에 맞는 아이콘 (방 데이터가 없는 시작방 등은 표시하지 않음)</summary>
    private Sprite IconFor(DungeonRoom room)
    {
        if (room == null || room.Data == null) return null;
        switch (room.Data.RoomType)
        {
            case RoomType.Boss: return _iconBoss;
            case RoomType.Elite: return _iconElite;
            case RoomType.Shop: return _iconShop;
            case RoomType.Rest: return _iconRest;
            case RoomType.Treasure: return _iconTreasure;
            default: return _iconNormal;
        }
    }

    private bool HasFloorSprite()
    {
        foreach (var s in _floorSprites) if (s != null) return true;
        return false;
    }

    private Sprite PickFloor(System.Random rnd)
    {
        for (int tries = 0; tries < 8; tries++)
        {
            Sprite s = _floorSprites[rnd.Next(_floorSprites.Count)];
            if (s != null) return s;
        }
        foreach (var s in _floorSprites) if (s != null) return s;
        return null;
    }

    private static float DoorAngle(DoorDirection dir)
    {
        switch (dir)
        {
            case DoorDirection.East: return -90f;
            case DoorDirection.South: return 180f;
            case DoorDirection.West: return 90f;
            default: return 0f;
        }
    }

    /// <summary>기존 회색 배경/문 스프라이트를 끄고, 그 재질(머티리얼)을 돌려준다 (새 스프라이트도 같은 재질 사용)</summary>
    private static Material HideOldVisuals(Transform roomRoot)
    {
        Material material = null;
        foreach (string n in OldVisualNames)
        {
            Transform t = roomRoot.Find(n);
            if (t == null) continue;
            var sr = t.GetComponent<SpriteRenderer>();
            if (sr == null) continue;
            if (material == null) material = sr.sharedMaterial;
            sr.enabled = false;
        }
        return material;
    }

    private static SpriteRenderer MakeRenderer(string name, Transform parent,
        Vector3 worldPos, Sprite sprite, int order, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Vector3 local = parent.InverseTransformPoint(worldPos);
        local.z = 0f;
        go.transform.localPosition = local;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        if (material != null) sr.sharedMaterial = material;
        return sr;
    }

    /// <summary>스프라이트가 방 로컬 좌표에서 width x height 크기가 되도록 스케일을 맞춘다</summary>
    private static void FitSprite(SpriteRenderer sr, float width, float height)
    {
        if (sr.sprite == null) return;
        Vector3 size = sr.sprite.bounds.size;
        if (size.x <= 0f || size.y <= 0f) return;
        sr.transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
    }
}
