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
        bool lit = frame != 0;
        Color32 ink = new Color32(24, 16, 19, 255);
        Color32 shade = new Color32(53, 39, 38, 255);
        Color32 stone = lit ? new Color32(125, 76, 55, 255) : new Color32(90, 76, 73, 255);
        Color32 rim = lit ? new Color32(213, 130, 73, 255) : new Color32(141, 123, 108, 255);
        Color32 wood = lit ? new Color32(147, 61, 28, 255) : new Color32(84, 45, 32, 255);
        Color32 grain = lit ? new Color32(244, 126, 45, 255) : new Color32(146, 86, 53, 255);
        Color32 red = new Color32(222, 58, 13, 255);
        Color32 orange = new Color32(255, 142, 24, 255);
        Color32 gold = new Color32(255, 223, 73, 255);
        Color32 white = new Color32(255, 250, 181, 255);

        void Box(int x, int y, int w, int h, Color32 color)
        {
            for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++) pixels[j * size + i] = color;
        }

        void Rock(int x, int y, int width)
        {
            Box(x + 1, y, width - 2, 7, ink);
            Box(x, y + 1, width, 5, ink);
            Box(x + 1, y + 1, width - 2, 4, shade);
            Box(x + 1, y + 3, width - 2, 2, stone);
            Box(x + 2, y + 5, width - 4, 1, rim);
            Box(x + 2, y + 4, 2, 1, rim);
            Box(x + width - 2, y + 3, 1, 1, shade);
        }

        // 원화처럼 타원형 돌무더기 안에 장작을 비스듬히 세운다.
        Box(4, 5, 24, 10, ink);
        Box(8, 3, 16, 14, ink);
        Rock(7, 11, 7); Rock(18, 11, 7);
        Rock(3, 9, 6); Rock(23, 9, 6);
        Rock(0, 6, 7); Rock(25, 6, 7);

        if (lit)
        {
            void Flame(int x, int y, int width, int height, int lean)
            {
                for (int j = 0; j < height; j++)
                {
                    float t = (float)j / height;
                    int r = Mathf.FloorToInt(width * (1 - t) * (1 + .9f * t));
                    int cx = x + Mathf.RoundToInt(lean * t * t + (float)System.Math.Sin(t * 7 + frame * 1.57) * t * 1.6f);
                    Box(cx - r, y + j, 2 * r + 1, 1, red);
                    if (r > 0) Box(cx - r + 1, y + j, 2 * r - 1, 1, orange);
                    if (r > 1) Box(cx - r + 2, y + j, 2 * r - 3, 1, gold);
                    if (r > 2) Box(cx - r + 3, y + j, 2 * r - 5, 1, white);
                }
            }
            Flame(10, 10, 3, 8 + frame, -2);
            Flame(21, 10, 3, 13 - frame, 2);
            Flame(16, 9, 6, frame % 2 == 0 ? 20 : 18, -1);
            Box(9 + frame, 22 + frame * 2, 1, 1, gold);
            Box(24 - frame, 21 + (frame + 2) % 4 * 2, 1, 1, orange);
            Box(12, 6, 8, 4, red);
            Box(14, 7, 4, 2, gold);
        }

        var fireLayer = lit ? (Color32[])pixels.Clone() : null;
        void Log(int foot, int tip, int height)
        {
            for (int i = 0; i < height; i++)
            {
                int x = foot + Mathf.RoundToInt((tip - foot) * i / (height - 1f));
                int y = 5 + i;
                Box(x - 2, y, 5, 1, ink);
                Box(x - 1, y, 3, 1, wood);
                if (i % 5 != 0) Box(x + (foot < 16 ? 1 : -1), y, 1, 1, grain);
            }
            Box(tip - 1, 5 + height, 3, 1, ink);
            Box(tip, 4 + height, 1, 1, grain);
        }
        Log(6, 14, 10); Log(25, 17, 10);
        Log(21, 15, 11); Log(10, 16, 12);
        if (lit)
        {
            // 장작 끝을 따라 불길을 앞으로 드러내고 맞닿은 부분에 불씨를 그린다.
            int[] edge = { 12, 12, 13, 14, 13, 12, 14, 15, 16, 15, 13, 12, 14, 13, 13, 12, 12 };
            for (int i = 0; i < edge.Length; i++)
            {
                int x = 8 + i, y = edge[i];
                for (int j = y; j <= 17; j++) pixels[j * size + x] = fireLayer[j * size + x];
                Box(x, y - 1, 1, 1, x % 3 == 0 ? orange : red);
                if (x == 11 || x == 15 || x == 19 || x == 21)
                    Box(x, y - 2, 1, 1, new Color32(196, 57, 16, 255));
            }
        }
        Rock(3, 3, 7); Rock(22, 3, 7);
        Rock(7, 1, 9); Rock(16, 0, 8);

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * .5f, size, 0, SpriteMeshType.FullRect);
    }
}
