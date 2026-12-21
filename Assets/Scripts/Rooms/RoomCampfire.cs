using System.Collections;
using UnityEngine;

public sealed class RoomCampfire : RoomInteraction
{
    private SpecialRoomTrigger _settings;
    private RoomUsageData _data;
    private static readonly Sprite[] Frames = new Sprite[5];

    protected override string Prompt => _data.completed ? "휴식 완료" :
        _data.activated ? "[F] 휴식하기" : "[F] 모닥불";
    protected override bool CanInteract => !_data.completed;
    protected override IEnumerator Open() => _settings.ShowScreen(Context, false);

    public static void Place(SpecialRoomTrigger settings, RoomContext context)
    {
        var fire = PlaceAtCenter<RoomCampfire>(context, settings.font, "Campfire");
        fire._settings = settings;
        fire._data = RoomRunData.Get(RoomRunData.GetRoomId(context.Room));
        fire.Refresh();
        context.Room.Grid.FitToCell(fire.transform, 1f);
    }

    private void Update()
    {
        if (Context.Player && Context.Player.CurrentRoom == Context.Room.Grid) Refresh();
    }

    protected override void Refresh()
    {
        // 0은 꺼진 장작. 보상 선택 여부와 관계없이 점화 상태만 따라간다.
        int frame = _data.activated ? 1 + (Mathf.FloorToInt(Time.time * 8f) % 4) : 0;
        if (!Frames[frame]) Frames[frame] = Draw(frame);
        if (Art.sprite != Frames[frame]) Art.sprite = Frames[frame];
    }

    private static Sprite Draw(int frame)
    {
        const int size = 32;
        var pixels = new Color32[size * size];
        Color32 ink = new Color32(27, 19, 24, 255);
        Color32 stone = new Color32(96, 85, 84, 255);
        Color32 rim = frame == 0 ? new Color32(158, 142, 122, 255) : new Color32(255, 168, 79, 255);
        Color32 wood = new Color32(117, 56, 29, 255);
        Color32 bark = new Color32(196, 111, 51, 255);
        void Box(int x, int y, int w, int h, Color32 color)
        {
            for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++) pixels[j * size + i] = color;
        }
        void Rock(int x, int y)
        {
            Box(x, y + 1, 6, 3, ink);
            Box(x + 1, y, 4, 5, ink);
            Box(x + 1, y + 1, 4, 3, stone);
            Box(x + 1, y + 3, 3, 1, rim);
        }
        Box(4, 5, 24, 10, ink);
        for (int x = 4; x <= 22; x += 6) Rock(x, 13);
        Rock(1, 10); Rock(25, 10);
        Rock(0, 6); Rock(26, 6);
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < 16; i++)
            {
                int x = side == 0 ? 6 + i : 21 - i;
                int y = 6 + i / 2;
                Box(x, y, 5, 5, ink);
                Box(x + 1, y + 1, 3, 3, wood);
                Box(x + 1, y + 3, 3, 1, bark);
            }
            Box(side == 0 ? 7 : 22, 7, 3, 3, bark);
        }
        Rock(3, 3); Rock(23, 3);
        Rock(7, 1); Rock(19, 1); Rock(13, 0);

        if (frame > 0)
        {
            Color32 red = new Color32(225, 61, 18, 255);
            Color32 orange = new Color32(255, 140, 22, 255);
            Color32 gold = new Color32(255, 224, 68, 255);
            Color32 white = new Color32(255, 251, 189, 255);
            void Flame(int x, int y, int width, int height, int lean)
            {
                for (int j = 0; j < height; j++)
                {
                    float t = (float)j / height;
                    int r = Mathf.FloorToInt(width * (1 - t * t));
                    int cx = x + Mathf.RoundToInt(lean * t * t);
                    Box(cx - r, y + j, 2 * r + 1, 1, red);
                    if (r > 0) Box(cx - r + 1, y + j, 2 * r - 1, 1, orange);
                    if (r > 1 && t < .68f) Box(cx - r + 2, y + j, 2 * r - 3, 1, gold);
                    if (r > 3 && t < .4f) Box(cx - 1, y + j, 3, 1, white);
                }
            }
            Flame(11, 11, 3, 8 + frame, -2);
            Flame(21, 11, 3, 13 - frame, 2);
            Flame(16, 10, 5, frame % 2 == 0 ? 17 : 15, frame <= 2 ? -2 : 2);
            Box(9 + frame, 22 + frame * 2, 1, 2, gold);
            Box(24 - frame, 21 + (frame + 2) % 4 * 2, 1, 1, orange);
        }
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * .5f, size, 0, SpriteMeshType.FullRect);
    }
}
