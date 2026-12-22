using System.Collections;
using UnityEngine;

public sealed class ShopMerchant : RoomInteraction
{
    private ShopRoomTrigger _settings;
    private static readonly Sprite[] Frames = new Sprite[4];
    internal static Sprite Portrait
    {
        get
        {
            float t = Time.time;
            bool lowered = t % 2.4f >= 1.2f;
            bool blink = t % 4.1f >= 3.96f;
            int index = (lowered ? 1 : 0) + (blink ? 2 : 0);
            if (!Frames[index]) Frames[index] = Draw(lowered, blink);
            return Frames[index];
        }
    }

    private void Update()
    {
        if (!Context.Player || Context.Player.CurrentRoom != Context.Room.Grid) return;
        var frame = Portrait;
        if (Art.sprite != frame) Art.sprite = frame;
    }

    protected override string Prompt => "[F] 거래하기";
    protected override IEnumerator Open() => _settings.ShowScreen(Context);

    public static void Place(ShopRoomTrigger settings, RoomContext context)
    {
        var merchant = PlaceAtCenter<ShopMerchant>(context, settings.font, "Shop Merchant");
        merchant._settings = settings;
        merchant.Art.sprite = Portrait;
        context.Room.Grid.FitToCell(merchant.transform, 1f);
    }

    // 청록색 후드, 금장 망토와 상품을 올린 가판대.
    private static Sprite Draw(bool lowered, bool blink)
    {
        string[] rows = {
            ".............#####............",
            "...........##llttt##..........",
            "..........#llttttttd#.........",
            ".........#lttttggttdd#........",
            "........#ltttggyyggtdd#.......",
            "........#ttggddggddggd#.......",
            ".......#ttgd########dg#.......",
            ".......#tgd##########dd#......",
            ".......#td###y####y###d#......",
            ".......#dd###y####y###d#......",
            ".......#dd###########dd#......",
            "........#dd########tdd#.......",
            ".......##ggttddddttgg##.......",
            "......#ltddgggyygggddtt#......",
            ".....#ltdddttgyrgttdddtd#.....",
            "....#ttt#dtttdggdtttd#ttd#....",
            "....#ttd#dddddddddddd#ttd#....",
            "....#dd#ww#ttddddtt#ww#dd#....",
            "...#####gg##########gg####....",
            "...#g#wwwwwww##wwwwwwwwwww#...",
            "..#yyg#bbbbbb##bbbbbgyygbb#...",
            "..#rrr#wwwwwwwwwwgyyggggww#...",
            "..#rwr#bbbbbbbbbbggggyygbb#...",
            ".############################.",
            ".#gwwwww#gggggggggggg#wwwwwg#.",
            ".#gbbbbb#grrrrrrrrrrg#bbbbbg#.",
            "..#b##b##grrrryyrrrrg##b##b#..",
            "..#b##b##grrrggggrrrg##b##b#..",
            "..#b#######gggggggg#######b#..",
            "..###....................###.."
        };
        const string keys = "#dtlgywbr";
        Color32[] palette = {
            new Color32(22,16,27,255), new Color32(23,59,64,255),
            new Color32(31,118,114,255), new Color32(83,185,155,255),
            new Color32(204,133,48,255), new Color32(255,229,122,255),
            new Color32(175,103,58,255), new Color32(88,46,36,255),
            new Color32(152,44,48,255)
        };
        int size = rows.Length;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            // 후드와 어깨만 한 픽셀 내려가고 손과 가판대는 고정한다.
            int row = lowered && y < 17 ? y - 1 : y;
            if (row < 0) continue;
            char pixel = rows[row][x];
            if (blink && row == 8 && pixel == 'y') pixel = '#';
            int color = keys.IndexOf(pixel);
            if (color >= 0) pixels[(size - 1 - y) * size + x] = palette[color];
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * .5f, size, 0, SpriteMeshType.FullRect);
    }
}
