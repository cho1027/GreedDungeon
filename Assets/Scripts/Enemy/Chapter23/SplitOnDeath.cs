using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 분열 슬라임: 처치되면 인접한 빈 칸에 작은 슬라임을 최대 N마리 만든다.
/// 빈 칸이 모자라면 들어가는 만큼만 만든다. 만들어진 슬라임은 바로 첫 행동을 예고한다.
/// (작은 슬라임 프리팹에는 이 컴포넌트를 붙이지 않는다 = 추가 분열 불가)
/// </summary>
[RequireComponent(typeof(EnemyHealth))]
public class SplitOnDeath : MonoBehaviour, IRoomSpawned
{
    [SerializeField] private GameObject _prefab;
    [Min(1)][SerializeField] private int _count = 2;
    [Range(0.3f, 1f)][SerializeField] private float _fill = 0.7f;

    private EnemyHealth _health;
    private EnemyController _controller;
    private DungeonRoom _room;
    private Vector2Int _cell;

    private void Awake()
    {
        _health = GetComponent<EnemyHealth>();
        _controller = GetComponent<EnemyController>();
    }

    private void OnEnable()
    {
        if (_health != null) _health.Died += OnDied;
    }

    private void OnDisable()
    {
        if (_health != null) _health.Died -= OnDied;
    }

    public void OnRoomSpawned(DungeonRoom room, Vector2Int cell, RoomSpawnEntry entry)
    {
        _room = room;
        _cell = cell;
    }

    private void OnDied(EnemyHealth health)
    {
        if (_room == null || _prefab == null) return;

        Vector2Int center = _controller != null ? _controller.Cell : _cell;
        BattleTurnManager manager = _controller != null ? _controller.Manager : FindAnyObjectByType<BattleTurnManager>();
        GridPlayer player = manager != null ? manager.Player : null;

        List<Vector2Int> cells = Ch23.FreeNeighbors(_room, center, player);
        int n = Mathf.Min(_count, cells.Count);
        for (int i = 0; i < n; i++)
            Ch23.SpawnMinion(_room, _prefab, cells[i], manager, _fill);

        Debug.Log($"[Enemy] {name} 분열 → 작은 슬라임 {n}마리", this);
    }
}
