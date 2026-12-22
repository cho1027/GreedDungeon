using System.Collections;
using UnityEngine;

public sealed class ShopMerchant : RoomInteraction
{
    private ShopRoomTrigger _settings;
    private static Sprite _sprite;
    internal static Sprite Portrait => _sprite ? _sprite : (_sprite = Draw());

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
    private static Sprite Draw()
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
            int color = keys.IndexOf(rows[y][x]);
            if (color >= 0) pixels[(size - 1 - y) * size + x] = palette[color];
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * .5f, size, 0, SpriteMeshType.FullRect);
    }
}
