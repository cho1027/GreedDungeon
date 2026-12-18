using UnityEngine;

// 훈련 전용 참조. 실제 전투방 목록에는 포함하지 않는다.
public sealed class TutorialRoomData : RoomData
{
    public DungeonRoom RoomPrefab;
    public EnemyAction Attack;
    public CardData Strike;
}
