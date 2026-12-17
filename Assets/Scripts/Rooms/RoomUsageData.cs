using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>방별 실제 진행 데이터. UI를 닫아도 점화·상자 개봉·선택 결과를 유지합니다.</summary>
[Serializable]
public class RoomUsageData
{
    public bool activated;
    public bool completed;
    public string result;
    public string selectedRelicId;
    public List<RelicData> offers = new List<RelicData>();
    /// <summary>보물방 카드 후보 (상자를 처음 열 때 정해지고 재방문해도 그대로)</summary>
    public List<CardData> cardOffers = new List<CardData>();
    /// <summary>고른 카드 번호 (-1 = 아직 안 고름 또는 건너뜀)</summary>
    public int pickedCardIndex = -1;
}

/// <summary>씬을 넘어 유지되는 현재 런 데이터. 새 던전 생성 시 BeginNewRun을 호출합니다.
/// 디스크 저장/복원은 SaveSystem 이 맡는다 (TryGet 으로 읽고 Get 으로 채운다).</summary>
public static class RoomRunData
{
    private static readonly Dictionary<string, RoomUsageData> rooms = new Dictionary<string, RoomUsageData>();
    public static event Action RunReset;
    public static string RunId { get; private set; } = Guid.NewGuid().ToString("N");
    public static RelicManager Relics { get; private set; } = new RelicManager();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void BeginNewRun()
    {
        RunReset?.Invoke();
        RunReset = null;
        rooms.Clear();
        Relics = new RelicManager();
        RunId = Guid.NewGuid().ToString("N");
    }
    /// <summary>
    /// 다음 스테이지로 넘어갈 때: 방 사용 기록(휴식방·보물방 사용 여부)만 지운다.
    /// 유물, 런 ID 는 그대로 남는다 (BeginNewRun 과 다름).
    /// </summary>
    public static void BeginNewStage()
    {
        rooms.Clear();
    }
    public static string GetRoomId(DungeonRoom room) =>
        $"{RunId}:{room.gameObject.scene.path}:{room.MapCell.x},{room.MapCell.y}";
    /// <summary>기록이 있을 때만 가져온다 (없으면 만들지 않는다)</summary>
    public static bool TryGet(string id, out RoomUsageData data) => rooms.TryGetValue(id, out data);

    public static RoomUsageData Get(string id)
    {
        if (!rooms.TryGetValue(id, out RoomUsageData data)) rooms.Add(id, data = new RoomUsageData());
        return data;
    }
}
