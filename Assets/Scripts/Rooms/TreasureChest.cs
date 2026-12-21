using System.Collections;
using UnityEngine;

public sealed class TreasureChest : RoomInteraction
{
    private SpecialRoomTrigger _settings;
    private RoomUsageData _data;
    private static Sprite _closed, _opened, _empty;

    protected override string Prompt => _data.completed ? "빈 상자" : _data.activated ? "[F] 보상 보기" : "[F] 상자 열기";
    protected override bool CanInteract => !_data.completed;
    protected override IEnumerator Open() => _settings.ShowScreen(Context, true);

    public static void Place(SpecialRoomTrigger settings, RoomContext context)
    {
        var box = PlaceAtCenter<TreasureChest>(context, settings.font, "Treasure Chest");
        box._settings = settings;
        box._data = RoomRunData.Get(RoomRunData.GetRoomId(context.Room));
        box.Refresh();
        context.Room.Grid.FitToCell(box.transform, 1f);
    }

    protected override void Refresh()
    {
        if (!_closed) _closed = Draw(false, false);
        if (!_opened) _opened = Draw(true, false);
        if (!_empty) _empty = Draw(true, true);
        Art.sprite = _data.completed ? _empty : _data.activated ? _opened : _closed;
    }

    // 화면용 원화의 검은 배경 없이 한 칸에 맞춘 나무 상자. 세 상태의 받침 위치는 동일하다.
    private static Sprite Draw(bool open, bool empty)
    {
        var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var pixels = new Color32[32 * 32];
        Color32[] colors = {
            new Color32(21,12,19,255), new Color32(80,27,24,255), new Color32(139,46,29,255),
            new Color32(191,71,35,255), new Color32(128,68,29,255), new Color32(217,137,47,255),
            new Color32(255,209,93,255), new Color32(255,249,185,255), new Color32(7,4,9,150)
        };
        void Box(int x, int y, int w, int h, int color)
        {
            for (int j = y; j < y + h; j++)
                for (int i = x; i < x + w; i++) pixels[j * 32 + i] = colors[color];
        }
        Box(3, 1, 26, 4, 8);
        Box(1, 3, 30, 14, 0);
        Box(3, 5, 26, 10, 1);
        Box(3, 7, 26, 3, 2);
        Box(3, 11, 26, 3, 2);
        Box(3, 5, 26, 1, 4);
        int top = open ? 29 : 25;
        Box(2, 15, 28, top - 16, 0);
        Box(4, top - 1, 24, 2, 0);
        Box(4, 16, 24, top - 16, 2);
        Box(5, top - 2, 22, 2, 3);
        for (int x = 4; x <= 24; x += 20)
        {
            Box(x - 1, 4, 5, top - 5, 4);
            Box(x, 5, 3, top - 5, 5);
            Box(x, 7, 1, top - 8, 6);
            Box(x, top - 2, 3, 2, 6);
            Box(x + 1, 8, 1, 1, 0);
        }
        if (open)
        {
            Box(5, 17, 22, 10, 4);
            Box(6, 17, 20, 9, 1);
            Box(7, 17, 18, 7, 0);
            Box(3, 15, 26, 5, 0);
            if (!empty)
            {
                Box(4, 16, 24, 3, 5);
                Box(8, 17, 16, 4, 6);
                Box(12, 17, 8, 5, 7);
            }
        }
        else
        {
            Box(8, 20, 16, 1, 1);
            Box(14, 16, 4, 9, 5);
            Box(15, 22, 2, 3, 6);
        }
        Box(1, 13, 30, 4, 4);
        Box(2, 14, 28, 2, 5);
        Box(2, 16, 28, 1, 6);
        Box(12, 10, 8, 7, 0);
        Box(13, 11, 6, 6, 5);
        Box(13, 16, 6, 1, 7);
        Box(15, 12, 2, 3, 0);
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, 32, 32), Vector2.one * .5f, 32, 0, SpriteMeshType.FullRect);
    }
}
