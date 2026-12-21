using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// 상점방 중앙에 상인을 배치한다. 상인 옆에서 F를 누르면 상점을 열고,
/// '나가기'를 누를 때까지 이동이 잠긴다. 다시 들어오면 같은 상품으로 다시 열린다.
/// 상품·가격·구매 규칙은 씬의 RoomEconomy 가 맡는다.
/// 만들기: Project 우클릭 → Create → GridDungeon → Shop Room Screen → 상점 RoomData 의 Enter Triggers 에 넣기
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Shop Room Screen")]
public class ShopRoomTrigger : RoomTrigger
{
    [Tooltip("상품 카드를 그릴 카드 프리팹 (card_preview). 비우면 글자 버튼으로 표시")]
    public CardDisplay cardPreview;
    public TMP_FontAsset font;

    public override IEnumerator OnRoomEnter(RoomContext ctx)
    {
        if (ctx?.Room == null || ctx.Player == null) yield break;

        if (ShowcaseDirector.Running)
            yield return ShowScreen(ctx);
        else
            ShopMerchant.Place(this, ctx);
    }

    internal IEnumerator ShowScreen(RoomContext ctx)
    {
        RoomEconomy economy = FindFirstObjectByType<RoomEconomy>();
        if (economy == null)
        {
            Debug.LogWarning("ShopRoomTrigger: 씬에 RoomEconomy 가 없어 상점을 열 수 없습니다.");
            yield break;
        }

        var go = new GameObject("Shop Room Screen");
        ShopRoomUI screen = go.AddComponent<ShopRoomUI>();
        screen.Initialize(this, ctx, economy);
        try { while (screen != null && !screen.Closed) yield return null; }
        finally { if (go != null) Destroy(go); }
    }
}
