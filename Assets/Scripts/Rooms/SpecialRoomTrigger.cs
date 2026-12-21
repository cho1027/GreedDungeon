using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>기존 RoomData 입장 트리거에 연결합니다. 화면을 닫을 때까지 기존 이동 잠금을 유지합니다.</summary>
[CreateAssetMenu(menuName = "GridDungeon/Special Room Screen")]
public class SpecialRoomTrigger : RoomTrigger
{
    public bool treasure;
    public Texture2D campfireLit;
    public Texture2D campfireUnlit;
    public Texture2D chestClosed;
    public Texture2D chestOpen;
    [Tooltip("끄면 상자 열기 즉시 기존 보상 화면을 표시합니다.")]
    public bool animateChestOpening = true;
    public TMP_FontAsset font;
    [Tooltip("보물방 카드 후보를 그릴 카드 프리팹 (card_preview). 비우면 글자 버튼으로 표시")]
    public CardDisplay cardPreview;
    [Tooltip("(사용 안 함) 예전 보물방 유물 목록. 유물은 이제 보스 처치 보상")]
    public RelicData[] relicPool;
    public bool developmentMode;

    public override IEnumerator OnRoomEnter(RoomContext ctx)
    {
        if (ctx?.Room == null || ctx.Player == null) yield break;
        // 자동 시연은 상자와 모닥불 화면의 버튼을 직접 누른다.
        if (!ShowcaseDirector.Running)
        {
            if (treasure) TreasureChest.Place(this, ctx);
            else RoomCampfire.Place(this, ctx);
            yield break;
        }
        yield return ShowScreen(ctx, false);
    }

    internal IEnumerator ShowScreen(RoomContext ctx, bool openChest)
    {
        var go = new GameObject("Special Room Screen");
        SpecialRoomUI screen = go.AddComponent<SpecialRoomUI>();
        screen.Initialize(this, ctx, RoomRunData.Get(RoomRunData.GetRoomId(ctx.Room)), openChest);
        try { while (screen != null && !screen.Closed) yield return null; }
        finally { if (go != null) Destroy(go); }
    }
}
