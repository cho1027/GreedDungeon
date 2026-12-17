using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 스테이지별 방 내용(RoomData) 목록.
/// DungeonGenerator2D 는 1스테이지에서 씬에 설정된 방 프리팹을 그대로 쓰고,
/// 2스테이지부터는 같은 방 프리팹(벽·문 모양)을 쓰되 방 내용만 이 목록의 RoomData 로 바꿔 넣는다.
///  - 일반방 → Normal Rooms 중 안 나온 것 위주
///  - 엘리트방 → Elite Rooms 중 무작위
///  - 보스방 → Boss Room
///  - 시작방 / 휴식방 / 보물방 / 상점은 그대로
///
/// 메뉴 GreedDungeon → 2·3챕터 몬스터 만들기 를 누르면 Resources/GreedDungeon/StageRoomCatalog 로 자동 생성된다.
/// DungeonGenerator2D 의 Stage Catalog 칸이 비어 있으면 Resources 에서 불러온다.
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Stage Room Catalog", fileName = "StageRoomCatalog")]
public class StageRoomCatalog : ScriptableObject
{
    public const string ResourcePath = "GreedDungeon/StageRoomCatalog";

    [Serializable]
    public class StageRooms
    {
        [Tooltip("인스펙터 구분용 (예: 2스테이지 - 대왕 슬라임)")]
        public string name;
        [Tooltip("이 스테이지 번호 (2, 3 ...)")]
        [Min(1)] public int stage = 2;
        [Tooltip("시작할 때 화면에 띄울 이름 (비우면 표시 안 함)")]
        public string title;
        public List<RoomData> normalRooms = new List<RoomData>();
        public List<RoomData> eliteRooms = new List<RoomData>();
        public RoomData bossRoom;
    }

    [SerializeField] private List<StageRooms> _stages = new List<StageRooms>();

    public IReadOnlyList<StageRooms> Stages => _stages;

    /// <summary>그 스테이지의 방 목록 (없으면 null = 씬 설정 그대로)</summary>
    public StageRooms ForStage(int stage)
    {
        foreach (StageRooms s in _stages)
            if (s != null && s.stage == stage) return s;
        return null;
    }

    private static StageRoomCatalog _cached;

    /// <summary>Resources/GreedDungeon/StageRoomCatalog (없으면 null)</summary>
    public static StageRoomCatalog LoadDefault()
    {
        if (_cached == null) _cached = Resources.Load<StageRoomCatalog>(ResourcePath);
        return _cached;
    }
}
