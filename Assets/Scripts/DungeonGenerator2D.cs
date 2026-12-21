using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using Random = UnityEngine.Random;

/// <summary>
/// 아이작 스타일 2D 던전 생성기.
///  1) 중앙에서 시작해 BFS(큐) 방식으로 방을 확장한다.
///     - 이미 방이 있는 칸은 건너뜀
///     - 새 칸의 이웃 방이 2개 이상이면 건너뜀 (고리 방지)
///     - 확률(기본 50%)로 확장 건너뜀 → 불규칙한 모양
///  2) 특수방 배치 규칙
///     - 보스방   : 막다른 방 중 시작점에서 가장 먼 곳
///     - 휴식방   : 시작방 → 보스방 최단 경로(메인 경로)의 중간쯤에 1개
///     - 보물방   : 스테이지당 1개, 막다른 방 중 보스방에서 가장 먼 곳
///     - 엘리트방 : 2개(기본), 메인 경로에는 놓지 않음 (곁가지에만 배치)
///     - 기타 특수방(상점 등): 남은 막다른 방에 랜덤 배치
///       같은 종류가 여러 개면 서로 Same Special Min Distance(방 칸 수, 걸어서) 이상 떨어뜨린다
///  3) 일반방은 프리팹 풀에서 "아직 안 나온 것" 위주로 뽑는다 (다 나오면 풀 리셋)
///  4) 이웃한 방이 있는 방향의 문만 연다
///  5) 스테이지 (GameManager.Stage)
///     - 1스테이지: 아래 프리팹 설정 그대로
///     - 2스테이지부터: 같은 프리팹을 쓰되 일반/엘리트/보스방의 내용(RoomData)을 Stage Catalog 의 것으로 바꾼다
///     - 보스를 잡으면 보스방에 포탈 → 들어가면 다음 스테이지 던전을 새로 만든다 (체력·덱·골드·유물 유지)
/// </summary>
public class DungeonGenerator2D : MonoBehaviour
{
    [Serializable]
    public struct SpecialRoom
    {
        public string label;        // 인스펙터 구분용 (상점, 보너스, 힐링 ...)
        public DungeonRoom prefab;
        [Min(1)] public int count;  // 몇 개 만들지 (막다른 방에 배치됨)
    }

    [Header("그리드")]
    [SerializeField] private int _gridX = 9;
    [SerializeField] private int _gridY = 9;

    [Header("생성 설정")]
    [SerializeField] private int _roomCount = 24;               // 시작방/보스방/특수방 포함 총 방 개수
    [Range(0f, 1f)]
    [SerializeField] private float _expandChance = 0.5f;        // 이웃 칸에 방을 만들 확률 (아이작: 50%)
    [SerializeField] private int _maxTryCount = 2000;           // 한 번의 시도 안에서의 반복 상한
    [SerializeField] private int _maxRegenerateCount = 50;      // 실패 시 처음부터 다시 만들 최대 횟수
    [Tooltip("켜면 방 프리팹의 실제 크기(Scale 포함) + Room Gap 으로 간격을 자동 계산한다")]
    [SerializeField] private bool _autoSpacing = true;
    [Tooltip("방과 방 사이 여백 (타일 칸 수 단위). 옆 방이 카메라에 걸리면 값을 키우세요")]
    [SerializeField] private Vector2 _roomGapCells = new Vector2(10f, 8f);
    [SerializeField] private Vector2 _roomSpacing = new Vector2(20f, 12f); // 수동 간격 (자동 간격이 꺼져 있을 때)

    [Header("디버그")]
    [Tooltip("씬 뷰에 맵이 생성될 수 있는 범위를 선으로 표시")]
    [SerializeField] private bool _drawBounds = true;

    [Header("프리팹")]
    [SerializeField] private DungeonRoom _startRoomPrefab;
    [SerializeField] private DungeonRoom _bossRoomPrefab;
    [Tooltip("시작방~보스방 메인 경로 중간에 1개 배치")]
    [SerializeField] private DungeonRoom _restRoomPrefab;
    [Tooltip("스테이지당 1개. 막다른 방 중 보스방에서 가장 먼 곳에 배치")]
    [SerializeField] private DungeonRoom _treasureRoomPrefab;
    [Tooltip("엘리트 방 프리팹들. 메인 경로(시작방→보스방)에는 배치되지 않는다")]
    [SerializeField] private List<DungeonRoom> _eliteRoomPrefabs = new List<DungeonRoom>();
    [Min(0)][SerializeField] private int _eliteRoomCount = 2;
    [Tooltip("엘리트 방은 시작방에서 최소 이 거리(방 칸 수) 이상 떨어진 곳에만 놓는다")]
    [Min(1)][SerializeField] private int _eliteMinDistanceFromStart = 2;
    [Tooltip("기타 특수방 (상점 등). 남은 막다른 방에 랜덤 배치")]
    [SerializeField] private List<SpecialRoom> _specialRooms = new List<SpecialRoom>();
    [Tooltip("같은 종류 특수방(예: 상점 2개)끼리 최소 이만큼 떨어뜨린다 (걸어서 지나가는 방 칸 수)")]
    [Min(0)][SerializeField] private int _sameSpecialMinDistance = 5;
    [Tooltip("일반 방 프리팹들. 안 나온 프리팹 위주로 선택됨")]
    [SerializeField] private List<DungeonRoom> _normalRoomPrefabs = new List<DungeonRoom>();

    [Header("스테이지")]
    [Tooltip("2스테이지부터 쓸 방 내용 목록. 비워두면 Resources/GreedDungeon/StageRoomCatalog 를 쓴다")]
    [SerializeField] private StageRoomCatalog _stageCatalog;
    [Tooltip("다음 스테이지 던전을 만들기 전 기다리는 시간 (초)")]
    [Min(0f)][SerializeField] private float _stageTransitionDelay = 0.4f;

    [Header("방 그래픽")]
    [Tooltip("바닥/벽/문 그래픽. 비우면 같은 오브젝트의 RoomSkin 을 자동으로 찾는다")]
    [SerializeField] private RoomSkin _roomSkin;

    [Header("플레이어")]
    [Tooltip("던전 생성 후 시작방 중앙에 배치할 플레이어")]
    [SerializeField] private GridPlayer _player;

    // 북(+y) 남(-y) 동(+x) 서(-x)
    private static readonly Vector2Int[] Directions =
    {
        Vector2Int.up, Vector2Int.down, Vector2Int.right, Vector2Int.left
    };

    /// <summary>던전 생성과 플레이어 배치가 끝났을 때 (인자: 시작방)</summary>
    public event Action<DungeonRoom> Generated;

    private bool[,] _map;
    private int[,] _distance;                       // 시작점으로부터의 거리
    private Vector2Int[,] _parent;                  // BFS 부모 (메인 경로 복원용)
    private DungeonRoom[,] _rooms;
    private List<Vector2Int> _placed;
    private Dictionary<Vector2Int, DungeonRoom> _specialAssign;  // 특수방(보스 포함) 배정 결과
    private readonly List<GameObject> _spawned = new List<GameObject>();
    private readonly List<DungeonRoom> _unusedPool = new List<DungeonRoom>();

    // 스테이지
    private DungeonRoom _bossRoom;
    private StagePortal _portal;
    private Coroutine _stageRoutine;
    private readonly List<RoomData> _unusedNormalData = new List<RoomData>();

    /// <summary>이번에 만든 던전의 보스방</summary>
    public DungeonRoom BossRoom => _bossRoom;

    /// <summary>이번 던전을 만든 난수 씨앗 (세이브: 같은 씨앗이면 같은 지도가 나온다)</summary>
    public int Seed { get; private set; }

    /// <summary>만들어진 모든 방</summary>
    public IEnumerable<DungeonRoom> AllRooms
    {
        get
        {
            if (_rooms == null) yield break;
            foreach (DungeonRoom r in _rooms) if (r != null) yield return r;
        }
    }

    private Vector2Int StartCell => new Vector2Int(_gridX / 2, _gridY / 2);

    private int SpecialTotalCount
    {
        get
        {
            int total = 1; // 보스
            if (_treasureRoomPrefab != null) total += 1; // 보물
            foreach (var s in _specialRooms) if (s.prefab != null) total += Mathf.Max(1, s.count);
            return total;
        }
    }

    private void OnValidate()
    {
        _gridX = Mathf.Max(1, _gridX);
        _gridY = Mathf.Max(1, _gridY);
        // 시작방 + 특수방들 + (일반방 최소 0)
        _roomCount = Mathf.Clamp(_roomCount, 1, _gridX * _gridY);
    }

    private void OnEnable()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        gm.StageCleared += OnStageCleared;
        gm.StageStarted += OnStageStarted;
    }

    private void OnDisable()
    {
        if (!GameManager.HasInstance) return;
        GameManager.Instance.StageCleared -= OnStageCleared;
        GameManager.Instance.StageStarted -= OnStageStarted;
    }

    private void Start()
    {
        Generate();
    }

    // 맵이 생성될 수 있는 범위(Grid X x Grid Y)를 씬 뷰에 표시
    private void OnDrawGizmos()
    {
        if (!_drawBounds) return;

        Vector2 sp = GetSpacing();
        Gizmos.matrix = transform.localToWorldMatrix;

        // 칸마다 방이 들어갈 자리 (옅은 청록)
        Gizmos.color = new Color(0f, 1f, 1f, 0.25f);
        for (int x = 0; x < _gridX; x++)
        {
            for (int y = 0; y < _gridY; y++)
            {
                Gizmos.DrawWireCube(new Vector3(x * sp.x, y * sp.y, 0f), new Vector3(sp.x, sp.y, 0f));
            }
        }

        // 시작방 자리 (노랑)
        Vector2Int s = StartCell;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(new Vector3(s.x * sp.x, s.y * sp.y, 0f), new Vector3(sp.x, sp.y, 0f));

        // 전체 생성 범위 (초록, 굵게 보이도록 살짝 겹쳐 그림)
        Gizmos.color = Color.green;
        Vector3 center = new Vector3((_gridX - 1) * sp.x * 0.5f, (_gridY - 1) * sp.y * 0.5f, 0f);
        Vector3 size = new Vector3(_gridX * sp.x, _gridY * sp.y, 0f);
        Gizmos.DrawWireCube(center, size);
        Gizmos.DrawWireCube(center, size + new Vector3(0.1f, 0.1f, 0f));

        Gizmos.matrix = Matrix4x4.identity;
    }

#if UNITY_EDITOR
    // 에디터 전용 맵 재생성: E 시작방, R 보물방, T 상점방, Y 휴식방.
    private void Update()
    {
        if (InputBlock.Active || GameSettingsUI.IsOpen || ScreenFader.IsBusy) return;
#if ENABLE_INPUT_SYSTEM
        var keys = Keyboard.current;
        if (keys == null) return;
        bool normal = keys.eKey.wasPressedThisFrame;
        bool treasure = keys.rKey.wasPressedThisFrame;
        bool shop = keys.tKey.wasPressedThisFrame;
        bool rest = keys.yKey.wasPressedThisFrame;
#else
        bool normal = Input.GetKeyDown(KeyCode.E);
        bool treasure = Input.GetKeyDown(KeyCode.R);
        bool shop = Input.GetKeyDown(KeyCode.T);
        bool rest = Input.GetKeyDown(KeyCode.Y);
#endif
        if (normal) Generate();
        else if (treasure || shop || rest)
        {
            if (SaveSystem.IsLoading || (GameManager.HasInstance &&
                (GameManager.Instance.InLobby || GameManager.Instance.IsRunOver))) return;
            GenerateInternal(true, treasure ? RoomType.Treasure : shop ? RoomType.Shop : RoomType.Rest);
        }
    }
#endif

    // ───────────────────────── 진입점 ─────────────────────────

    [ContextMenu("Generate")]
    public void Generate()
    {
        if (Application.isPlaying && GameManager.HasInstance && GameManager.Instance.InLobby)
        {
            if (_portal == null) CreateLobby();
            return;
        }
        GenerateInternal(true);
    }

    private void CreateLobby()
    {
        RoomRunData.BeginNewRun();
        // 시작방 하나만 배치하면 SpawnRooms가 네 방향 모두 벽으로 그린다.
        _map = new bool[_gridX, _gridY];
        _map[StartCell.x, StartCell.y] = true;
        _placed = new List<Vector2Int> { StartCell };
        SpawnRooms();

        DungeonRoom lobby = GetRoom(StartCell);
        Vector2Int center = lobby.Grid.Center;
        _player.EnterRoom(lobby.Grid, center + Vector2Int.down * 2);
        _portal = StagePortal.Create(lobby, center, _player, () =>
        {
            _player.InputLocked = true;
            ScreenFader.Transition(0.35f, 0.45f, GameManager.Instance.EnterDungeon);
        });
        GreedDungeon.YeJun.LobbyWardrobe.Place(lobby, _player);
        Generated?.Invoke(lobby);
        StartCoroutine(ShowLobbyHint());
    }

    private IEnumerator ShowLobbyHint()
    {
        yield return null;
        while (ScreenFader.IsBusy) yield return null;
        ShowEntranceBanner("대기실", string.Empty);
    }

    /// <summary>다음 스테이지 던전을 만든다 (유물 등 런 데이터는 유지, 방 사용 기록만 초기화)</summary>
    public void GenerateNextStage()
    {
        GenerateInternal(false);
    }

    private void GenerateInternal(bool newRun, RoomType? debugStart = null)
    {
        if (newRun) RoomRunData.BeginNewRun();
        else RoomRunData.BeginNewStage();
        ClearAll();
        _bossRoom = null;
        _portal = null;

        // 이어하기: 저장된 씨앗으로 같은 지도를 다시 만든다
        RunSave restore = newRun ? SaveSystem.TakePending() : null;
        Seed = restore != null ? restore.seed : NewSeed();
        Random.InitState(Seed);

        bool success = false;
        for (int i = 0; i < _maxRegenerateCount; i++)
        {
            if (TryGenerateMap() && TryAssignSpecialRooms())
            {
                success = true;
                break;
            }
        }

        if (!success)
        {
            Debug.LogWarning("DungeonGenerator2D: 조건을 만족하는 맵을 만들지 못했습니다. " +
                             "방 개수를 늘리거나 특수방/엘리트방 개수를 줄여 보세요.");
            return;
        }

        SpawnRooms();
        DungeonRoom startAt = restore != null ? ApplyRestore(restore) : null;
#if UNITY_EDITOR
        // 생성된 방을 그대로 사용해 지도, 문 연결, 입장 트리거와 저장 좌표를 유지한다.
        if (restore == null && debugStart.HasValue)
        {
            foreach (var room in AllRooms)
            {
                if (room.Data == null || room.Data.RoomType != debugStart.Value) continue;
                startAt = room;
                break;
            }
            if (startAt == null)
                Debug.LogWarning($"[치트] {debugStart.Value} 방이 없어 시작방에 배치합니다. 특수방 설정을 확인하세요.", this);
        }
#endif
        Random.InitState(NewSeed()); // 지도만 같게, 전투의 난수는 매번 다르게
        PlacePlayer(startAt);

        if (restore != null && GameManager.HasInstance && GameManager.Instance.IsStageCleared)
            OnStageCleared(GameManager.Instance.Stage); // 보스를 잡고 저장했다면 포탈도 다시
    }

    private static int NewSeed() => unchecked(Environment.TickCount * 397 ^ Guid.NewGuid().GetHashCode());

    /// <summary>세이브의 유물 / 방 사용 기록 / 클리어한 방을 되돌리고, 플레이어가 있던 방을 돌려준다</summary>
    private DungeonRoom ApplyRestore(RunSave save)
    {
        if (save.relics != null)
            foreach (string id in save.relics) RoomRunData.Relics.Restore(id);

        if (save.rooms != null)
        {
            foreach (RoomSave rs in save.rooms)
            {
                DungeonRoom room = GetRoom(new Vector2Int(rs.x, rs.y));
                if (room == null) continue;
                if (rs.hasUsage) SaveSystem.ApplyUsage(rs, RoomRunData.Get(RoomRunData.GetRoomId(room)));
            }
            foreach (RoomSave rs in save.rooms)
            {
                DungeonRoom room = GetRoom(new Vector2Int(rs.x, rs.y));
                if (room != null && rs.cleared) room.RestoreCleared();
            }
        }

        return GetRoom(new Vector2Int(save.roomX, save.roomY));
    }

    [ContextMenu("Clear")]
    public void ClearAll()
    {
        for (int i = 0; i < _spawned.Count; i++)
        {
            if (_spawned[i] == null) continue;

            if (Application.isPlaying) Destroy(_spawned[i]);
            else DestroyImmediate(_spawned[i]);
        }
        _spawned.Clear();
    }

    // ───────────────────────── 1. 아이작식 맵 생성 ─────────────────────────

    private bool TryGenerateMap()
    {
        _map = new bool[_gridX, _gridY];
        _placed = new List<Vector2Int>(_roomCount);

        Vector2Int start = StartCell;
        _map[start.x, start.y] = true;
        _placed.Add(start);

        var queue = new Queue<Vector2Int>();
        queue.Enqueue(start);

        int tryCount = 0;
        while (_placed.Count < _roomCount && tryCount < _maxTryCount)
        {
            tryCount++;

            // 큐가 비었는데 아직 방이 모자라면, 만들어진 방들을 다시 큐에 넣어 재확장
            if (queue.Count == 0)
            {
                foreach (var cell in _placed) queue.Enqueue(cell);
            }

            Vector2Int current = queue.Dequeue();

            // 방향 순서를 섞어서 한쪽으로 치우치지 않게
            Shuffle(Directions, out Vector2Int[] dirs);

            foreach (var dir in dirs)
            {
                if (_placed.Count >= _roomCount) break;

                Vector2Int next = current + dir;

                if (!InBounds(next)) continue;
                if (_map[next.x, next.y]) continue;
                if (CountNeighbors(next) > 1) continue;      // 고리 방지
                if (Random.value > _expandChance) continue;   // 확률적으로 건너뜀

                _map[next.x, next.y] = true;
                _placed.Add(next);
                queue.Enqueue(next);
            }
        }

        if (_placed.Count < _roomCount) return false;

        ComputeDistances();
        return true;
    }

    private void ComputeDistances()
    {
        _distance = new int[_gridX, _gridY];
        _parent = new Vector2Int[_gridX, _gridY];
        for (int x = 0; x < _gridX; x++)
            for (int y = 0; y < _gridY; y++)
                _distance[x, y] = -1;

        var queue = new Queue<Vector2Int>();
        Vector2Int start = StartCell;
        _distance[start.x, start.y] = 0;
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            Vector2Int cur = queue.Dequeue();
            foreach (var dir in Directions)
            {
                Vector2Int n = cur + dir;
                if (!HasRoom(n.x, n.y)) continue;
                if (_distance[n.x, n.y] != -1) continue;

                _distance[n.x, n.y] = _distance[cur.x, cur.y] + 1;
                _parent[n.x, n.y] = cur;
                queue.Enqueue(n);
            }
        }
    }

    // ───────────────────────── 2. 특수방 배정 (막다른 방) ─────────────────────────

    private bool TryAssignSpecialRooms()
    {
        _specialAssign = new Dictionary<Vector2Int, DungeonRoom>();

        // 시작방을 제외한 막다른 방(이웃 1개) 목록
        var deadEnds = new List<Vector2Int>();
        foreach (var cell in _placed)
        {
            if (cell == StartCell) continue;
            if (CountNeighbors(cell) == 1) deadEnds.Add(cell);
        }

        if (deadEnds.Count < SpecialTotalCount) return false;

        // ① 보스방: 시작점에서 가장 먼 막다른 방
        Vector2Int boss = deadEnds[0];
        foreach (var cell in deadEnds)
        {
            if (_distance[cell.x, cell.y] > _distance[boss.x, boss.y])
                boss = cell;
        }
        _specialAssign[boss] = _bossRoomPrefab;
        deadEnds.Remove(boss);

        // 메인 경로: 시작방 → 보스방 (고리가 없으므로 경로는 하나뿐)
        List<Vector2Int> mainPath = GetPathFromStart(boss);
        var onMainPath = new HashSet<Vector2Int>(mainPath);

        // ② 휴식방: 메인 경로 중간쯤 (시작방/보스방 제외) 에 1개
        if (_restRoomPrefab != null)
        {
            int last = mainPath.Count - 1;           // 보스방 인덱스
            if (last < 2) return false;              // 시작방과 보스방 사이에 방이 없음

            int min = Mathf.Clamp(last / 3, 1, last - 1);
            int max = Mathf.Clamp(last - last / 3, 1, last - 1);
            Vector2Int rest = mainPath[Random.Range(min, max + 1)];
            _specialAssign[rest] = _restRoomPrefab;
        }

        // ③ 보물방: 막다른 방 중 보스방에서 가장 먼 곳 (스테이지당 1개)
        if (_treasureRoomPrefab != null)
        {
            int[,] fromBoss = ComputeDistancesFrom(boss);
            int best = -1;
            var bestCells = new List<Vector2Int>();
            foreach (var cell in deadEnds)
            {
                int d = fromBoss[cell.x, cell.y];
                if (d > best) { best = d; bestCells.Clear(); }
                if (d == best) bestCells.Add(cell);
            }
            if (bestCells.Count == 0) return false;

            Vector2Int treasure = bestCells[Random.Range(0, bestCells.Count)];
            _specialAssign[treasure] = _treasureRoomPrefab;
            deadEnds.Remove(treasure);
        }

        // ④ 기타 특수방(상점 등): 남은 막다른 방에 랜덤 배치
        //    같은 종류끼리는 걸어서 _sameSpecialMinDistance 칸 이상 떨어진 곳에만 (못 찾으면 맵을 다시 만든다)
        foreach (var special in _specialRooms)
        {
            if (special.prefab == null) continue;
            int count = Mathf.Max(1, special.count);
            var sameKind = new List<int[,]>(); // 이미 놓은 같은 종류 방들로부터의 거리
            for (int i = 0; i < count; i++)
            {
                var candidates = new List<Vector2Int>();
                foreach (var cell in deadEnds)
                {
                    bool farEnough = true;
                    foreach (int[,] d in sameKind)
                    {
                        if (d[cell.x, cell.y] < _sameSpecialMinDistance) { farEnough = false; break; }
                    }
                    if (farEnough) candidates.Add(cell);
                }
                if (candidates.Count == 0) return false;

                Vector2Int picked = candidates[Random.Range(0, candidates.Count)];
                _specialAssign[picked] = special.prefab;
                deadEnds.Remove(picked);
                sameKind.Add(ComputeDistancesFrom(picked));
            }
        }

        // ⑤ 엘리트방: 메인 경로가 아닌 곳 중 시작방에서 조금 떨어진 일반방 자리
        if (_eliteRoomCount > 0 && HasAnyPrefab(_eliteRoomPrefabs))
        {
            var candidates = new List<Vector2Int>();
            foreach (var cell in _placed)
            {
                if (cell == StartCell) continue;
                if (onMainPath.Contains(cell)) continue;
                if (_specialAssign.ContainsKey(cell)) continue;
                if (_distance[cell.x, cell.y] < _eliteMinDistanceFromStart) continue;
                candidates.Add(cell);
            }

            if (candidates.Count < _eliteRoomCount) return false;

            var elitePool = new List<DungeonRoom>();
            for (int i = 0; i < _eliteRoomCount; i++)
            {
                // 엘리트 프리팹도 겹치지 않게 돌려 쓴다 (다 쓰면 다시 채움)
                if (elitePool.Count == 0)
                    foreach (var p in _eliteRoomPrefabs) if (p != null) elitePool.Add(p);

                int c = Random.Range(0, candidates.Count);
                int e = Random.Range(0, elitePool.Count);
                _specialAssign[candidates[c]] = elitePool[e];
                candidates.RemoveAt(c);
                elitePool.RemoveAt(e);
            }
        }

        return true;
    }

    /// <summary>시작방 → target 까지의 경로 (시작방, ..., target)</summary>
    private List<Vector2Int> GetPathFromStart(Vector2Int target)
    {
        var path = new List<Vector2Int>();
        Vector2Int cur = target;
        path.Add(cur);
        while (cur != StartCell)
        {
            cur = _parent[cur.x, cur.y];
            path.Add(cur);
        }
        path.Reverse();
        return path;
    }

    /// <summary>origin 에서 각 방까지의 거리 (방이 없으면 -1)</summary>
    private int[,] ComputeDistancesFrom(Vector2Int origin)
    {
        var dist = new int[_gridX, _gridY];
        for (int x = 0; x < _gridX; x++)
            for (int y = 0; y < _gridY; y++)
                dist[x, y] = -1;

        var queue = new Queue<Vector2Int>();
        dist[origin.x, origin.y] = 0;
        queue.Enqueue(origin);

        while (queue.Count > 0)
        {
            Vector2Int cur = queue.Dequeue();
            foreach (var dir in Directions)
            {
                Vector2Int n = cur + dir;
                if (!HasRoom(n.x, n.y)) continue;
                if (dist[n.x, n.y] != -1) continue;

                dist[n.x, n.y] = dist[cur.x, cur.y] + 1;
                queue.Enqueue(n);
            }
        }
        return dist;
    }

    private static bool HasAnyPrefab(List<DungeonRoom> list)
    {
        if (list == null) return false;
        foreach (var p in list) if (p != null) return true;
        return false;
    }

    // ───────────────────────── 3. 방 생성 + 문 연결 ─────────────────────────

    private void SpawnRooms()
    {
        _rooms = new DungeonRoom[_gridX, _gridY];
        RefillPool();
        Vector2 spacing = GetSpacing();
        StageRoomCatalog.StageRooms stageRooms = CurrentStageRooms();
        _unusedNormalData.Clear();

        foreach (var cell in _placed)
        {
            DungeonRoom prefab = GetPrefab(cell);
            if (prefab == null)
            {
                Debug.LogError($"DungeonGenerator2D: ({cell.x}, {cell.y}) 방에 쓸 프리팹이 지정되지 않았습니다.");
                continue;
            }

            DungeonRoom room = Instantiate(prefab, transform);
            room.transform.localPosition = new Vector3(cell.x * spacing.x, cell.y * spacing.y, 0f);
            room.transform.localRotation = Quaternion.identity;
            room.name = $"{prefab.name} ({cell.x}, {cell.y})";

            _rooms[cell.x, cell.y] = room;
            room.SetMapCell(cell);
            _spawned.Add(room.gameObject);

            bool isBoss = prefab == _bossRoomPrefab && cell != StartCell;
            if (isBoss) _bossRoom = room;
            if (stageRooms != null) ApplyStageRoomData(room, cell, prefab, isBoss, stageRooms);
        }

        // 이웃한 방이 있는 방향의 문만 열기
        foreach (var cell in _placed)
        {
            DungeonRoom room = _rooms[cell.x, cell.y];
            if (room == null) continue;

            room.SetDoor(
                HasRoom(cell.x, cell.y + 1),   // north
                HasRoom(cell.x, cell.y - 1),   // south
                HasRoom(cell.x + 1, cell.y),   // east
                HasRoom(cell.x - 1, cell.y));  // west

            // 바닥/벽/문 그래픽 입히기 (문이 정해진 뒤라야 열린 문만 그릴 수 있다)
            if (_roomSkin == null) _roomSkin = GetComponent<RoomSkin>();
            if (_roomSkin != null) _roomSkin.Apply(room, d => GetNeighbor(room, d));
        }
    }

    // ───────────────────────── 스테이지 ─────────────────────────

    private static int CurrentStage => GameManager.HasInstance ? GameManager.Instance.Stage : 1;

    /// <summary>지금 스테이지의 방 내용 목록 (1스테이지 또는 목록이 없으면 null = 프리팹 그대로)</summary>
    private StageRoomCatalog.StageRooms CurrentStageRooms()
    {
        int stage = CurrentStage;
        if (stage <= 1) return null;

        StageRoomCatalog catalog = _stageCatalog != null ? _stageCatalog : StageRoomCatalog.LoadDefault();
        StageRoomCatalog.StageRooms rooms = catalog != null ? catalog.ForStage(stage) : null;
        if (rooms == null)
            Debug.LogWarning($"DungeonGenerator2D: {stage}스테이지 방 목록이 없어 1스테이지 방을 그대로 씁니다. " +
                             "메뉴 GreedDungeon → 2·3챕터 몬스터 만들기 를 실행하세요.");
        return rooms;
    }

    /// <summary>일반/엘리트/보스방의 내용을 이번 스테이지 것으로 바꾼다 (시작방·휴식방·보물방·상점은 그대로)</summary>
    private void ApplyStageRoomData(DungeonRoom room, Vector2Int cell, DungeonRoom prefab, bool isBoss,
                                    StageRoomCatalog.StageRooms stageRooms)
    {
        if (cell == StartCell) return;

        RoomData data = null;
        if (isBoss)
        {
            data = stageRooms.bossRoom;
        }
        else if (_eliteRoomPrefabs.Contains(prefab))
        {
            data = PickRandom(stageRooms.eliteRooms);
        }
        else if (_specialAssign == null || !_specialAssign.ContainsKey(cell))
        {
            // 일반방: 안 나온 것 위주
            if (_unusedNormalData.Count == 0)
                foreach (RoomData d in stageRooms.normalRooms) if (d != null) _unusedNormalData.Add(d);
            if (_unusedNormalData.Count > 0)
            {
                int i = Random.Range(0, _unusedNormalData.Count);
                data = _unusedNormalData[i];
                _unusedNormalData.RemoveAt(i);
            }
        }

        if (data != null) room.SetData(data);
    }

    private static RoomData PickRandom(List<RoomData> list)
    {
        if (list == null) return null;
        var valid = list.FindAll(d => d != null);
        return valid.Count > 0 ? valid[Random.Range(0, valid.Count)] : null;
    }

    /// <summary>보스를 잡았다 (마지막 스테이지 아님) → 보스방에 다음 스테이지 포탈</summary>
    private void OnStageCleared(int stage)
    {
        if (_portal != null) return;

        DungeonRoom room = _bossRoom;
        if (_player != null && _player.CurrentRoom != null)
        {
            // 플레이어가 있는 방(= 보스를 잡은 방)을 우선
            foreach (GameObject go in _spawned)
            {
                DungeonRoom r = go != null ? go.GetComponent<DungeonRoom>() : null;
                if (r != null && r.Grid == _player.CurrentRoom) { room = r; break; }
            }
        }
        if (room == null) return;

        Vector2Int cell = FindPortalCell(room);
        _portal = StagePortal.Create(room, cell, _player, () => GameManager.Instance.AdvanceStage());

        // 스테이지 클리어 글자는 ClearCinematic 이 보여 준다
    }

    /// <summary>방 가운데에서 가장 가까운 빈 칸 (플레이어 칸 제외)</summary>
    private Vector2Int FindPortalCell(DungeonRoom room)
    {
        RoomGrid grid = room.Grid;
        Vector2Int center = grid.Center;
        Vector2Int best = center;
        int bestDistance = int.MaxValue;

        for (int x = 0; x < grid.Width; x++)
        {
            for (int y = 0; y < grid.Height; y++)
            {
                var c = new Vector2Int(x, y);
                if (!grid.IsWalkable(c)) continue;
                if (_player != null && _player.CurrentRoom == grid && _player.Cell == c) continue;
                int d = Mathf.Abs(c.x - center.x) + Mathf.Abs(c.y - center.y);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = c;
                }
            }
        }
        return best;
    }

    /// <summary>다음 스테이지 시작 → 잠깐 물러서서 던전을 새로 만든다</summary>
    private void OnStageStarted(int stage)
    {
        if (!isActiveAndEnabled) return;
        if (_stageRoutine != null) StopCoroutine(_stageRoutine);
        _stageRoutine = StartCoroutine(StageRoutine(stage));
    }

    private IEnumerator StageRoutine(int stage)
    {
        if (_player != null) _player.InputLocked = true;
        if (_stageTransitionDelay > 0f) yield return new WaitForSeconds(_stageTransitionDelay);
        else yield return null; // 포탈의 이동 이벤트가 끝난 뒤에 만든다

        GenerateNextStage();
        _stageRoutine = null;
        ShowStageBanner(stage);
    }

    public void ShowStageBanner(int stage)
    {
        StageRoomCatalog catalog = _stageCatalog != null ? _stageCatalog : StageRoomCatalog.LoadDefault();
        StageRoomCatalog.StageRooms rooms = catalog != null ? catalog.ForStage(stage) : null;
        string title = rooms != null && !string.IsNullOrEmpty(rooms.title) ? rooms.title : null;
        if (stage == 1 && title == null) title = "지하묘지";
        ShowEntranceBanner($"제{stage}스테이지", title);
    }

    private static void ShowEntranceBanner(string title, string subtitle)
    {
        if (GameFx.Instance != null)
            GameFx.Instance.Banner(title, subtitle, new Color(0.95f, 0.78f, 0.35f, 1f), 1.8f);
    }

    // 방 프리팹의 실제 월드 크기 + 여백으로 방 간격 계산 (프리팹 Scale이 커도 안 겹침)
    private Vector2 GetSpacing()
    {
        if (!_autoSpacing) return _roomSpacing;

        DungeonRoom reference = _startRoomPrefab != null ? _startRoomPrefab : null;
        if (reference == null && _normalRoomPrefabs.Count > 0) reference = _normalRoomPrefabs[0];
        if (reference == null) return _roomSpacing;

        RoomGrid grid = reference.Grid;
        if (grid == null) return _roomSpacing;

        // 여백은 타일 칸 수 기준이라 프리팹 Scale이 커도 같은 비율로 벌어진다
        return grid.WorldSize + _roomGapCells * grid.WorldCellSize;
    }

    private void PlacePlayer(DungeonRoom target = null)
    {
        if (_player == null)
        {
            Debug.LogWarning("DungeonGenerator2D: Player 칸이 비어 있어서 플레이어를 배치하지 못했습니다.");
            return;
        }

        if (_rooms == null) return;

        DungeonRoom startRoom = _rooms[StartCell.x, StartCell.y];
        if (startRoom == null)
        {
            Debug.LogWarning("DungeonGenerator2D: 시작방이 생성되지 않아 플레이어를 배치하지 못했습니다. Start Room Prefab을 확인하세요.");
            return;
        }

        // 이어하기: 저장한 방에서 시작 (문 하나 앞 칸. 가운데는 몬스터 자리일 수 있다)
        DungeonRoom room = target != null ? target : startRoom;
        Vector2Int cell = room.Grid.Center;
        if (room != startRoom)
        {
            foreach (DoorDirection d in new[] { DoorDirection.South, DoorDirection.West, DoorDirection.East, DoorDirection.North })
            {
                if (GetNeighbor(room, d) == null) continue;
                cell = room.Grid.GetDoorFrontCell(d);
                break;
            }
        }

        _player.EnterRoom(room.Grid, cell);
        Generated?.Invoke(room);
    }

    /// <summary>그리드 좌표의 방을 반환 (없으면 null)</summary>
    public DungeonRoom GetRoom(Vector2Int cell)
    {
        if (_rooms == null || !InBounds(cell)) return null;
        return _rooms[cell.x, cell.y];
    }

    /// <summary>문 방향으로 이어진 옆 방 (없으면 null). 북=+y, 남=-y, 동=+x, 서=-x</summary>
    public DungeonRoom GetNeighbor(DungeonRoom room, DoorDirection dir)
    {
        if (room == null) return null;

        Vector2Int offset;
        switch (dir)
        {
            case DoorDirection.North: offset = Vector2Int.up; break;
            case DoorDirection.South: offset = Vector2Int.down; break;
            case DoorDirection.East: offset = Vector2Int.right; break;
            default: offset = Vector2Int.left; break;
        }

        return GetRoom(room.MapCell + offset);
    }

    private DungeonRoom GetPrefab(Vector2Int cell)
    {
        if (cell == StartCell) return _startRoomPrefab;
        if (_specialAssign != null && _specialAssign.TryGetValue(cell, out var special)) return special;
        return PickNormalPrefab();
    }

    // ───────────────────────── 일반방 프리팹 선택: 안 나온 것 위주 ─────────────────────────

    private void RefillPool()
    {
        _unusedPool.Clear();
        foreach (var p in _normalRoomPrefabs)
            if (p != null) _unusedPool.Add(p);
    }

    private DungeonRoom PickNormalPrefab()
    {
        // 한 번씩 다 나왔으면 풀을 다시 채움
        if (_unusedPool.Count == 0) RefillPool();
        if (_unusedPool.Count == 0) return null;

        int idx = Random.Range(0, _unusedPool.Count);
        DungeonRoom picked = _unusedPool[idx];
        _unusedPool.RemoveAt(idx);
        return picked;
    }

    // ───────────────────────── 유틸 ─────────────────────────

    private bool InBounds(Vector2Int p)
    {
        return p.x >= 0 && p.x < _gridX && p.y >= 0 && p.y < _gridY;
    }

    private bool HasRoom(int x, int y)
    {
        return x >= 0 && x < _gridX && y >= 0 && y < _gridY && _map[x, y];
    }

    private int CountNeighbors(Vector2Int p)
    {
        int count = 0;
        foreach (var dir in Directions)
        {
            Vector2Int n = p + dir;
            if (HasRoom(n.x, n.y)) count++;
        }
        return count;
    }

    private static void Shuffle(Vector2Int[] source, out Vector2Int[] result)
    {
        result = (Vector2Int[])source.Clone();
        for (int i = result.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (result[i], result[j]) = (result[j], result[i]);
        }
    }
}
