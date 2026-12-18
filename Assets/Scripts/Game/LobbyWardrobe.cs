using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GreedDungeon.YeJun
{
    public sealed class LobbyWardrobe : MonoBehaviour
    {
        private GridPlayer _player;
        private RoomGrid _grid;
        private Vector2Int _cell;
        private CharacterPicker _picker;
        private RectTransform _prompt;
        private Text _label;
        private Font _font;
        private static Sprite _wood;

        public static void Place(DungeonRoom room, GridPlayer player)
        {
            var grid = room.Grid;
            var cell = new Vector2Int(grid.Width - 1, 0);
            var go = new GameObject("LobbyWardrobe");
            go.transform.SetParent(room.transform, false);
            go.transform.position = grid.GridToWorld(cell);
            var sr = go.AddComponent<SpriteRenderer>();
            if (!_wood) _wood = DrawWardrobe();
            sr.sprite = _wood;
            sr.sortingOrder = 3;
            grid.FitToCell(go.transform, 1.04f);
            grid.SetBlocked(cell, true);
            var wardrobe = go.AddComponent<LobbyWardrobe>();
            wardrobe._player = player;
            wardrobe._grid = grid;
            wardrobe._cell = cell;
            wardrobe.BuildPrompt();
        }

        private void BuildPrompt()
        {
            _font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 26);
            if (!_font) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = new GameObject("Wardrobe Hint", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var chip = new GameObject("Hint", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _prompt = chip.rectTransform;
            _prompt.SetParent(canvas.transform, false);
            chip.color = new Color32(24,17,23,235);
            chip.raycastTarget = false;
            _label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            _label.rectTransform.SetParent(_prompt, false);
            _label.font = _font;
            _label.fontSize = 22;
            _label.fontStyle = FontStyle.Bold;
            _label.alignment = TextAnchor.MiddleCenter;
            _label.color = new Color32(255,217,143,255);
            _label.raycastTarget = false;
            _prompt.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_prompt) Destroy(_prompt.parent.gameObject);
            if (_picker) Destroy(_picker.gameObject);
        }

        private void Update()
        {
            bool ready = _player && _player.Camera && _player.CurrentRoom == _grid &&
                !_player.InputLocked && !InputBlock.Active && !ScreenFader.IsBusy && !GameSettingsUI.IsOpen;
            _prompt.gameObject.SetActive(ready);
            if (!ready) return;
            var d = _player.Cell - _cell;
            bool near = Mathf.Abs(d.x) + Mathf.Abs(d.y) == 1;
            var cam = _player.Camera;
            var point = cam.WorldToScreenPoint(transform.position);
            float step = cam.WorldToScreenPoint(transform.position + Vector3.right * _grid.WorldCellSize).x - point.x;
            _prompt.position = new Vector3(point.x, point.y + step * .7f, 0);
            _prompt.localScale = Vector3.one * (step / 90f);
            _prompt.sizeDelta = _label.rectTransform.sizeDelta = new Vector2(near ? 128 : 80, 34);
            _label.text = near ? "[F] 옷장" : "옷장";
            if (_player.IsMoving) return;
#if ENABLE_INPUT_SYSTEM
            bool use = Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
            var pointer = Pointer.current;
            bool click = pointer != null && pointer.press.wasPressedThisFrame;
            Vector2 mouse = pointer == null ? Vector2.zero : pointer.position.ReadValue();
#else
            bool use = Input.GetKeyDown(KeyCode.F);
            bool click = Input.GetMouseButtonDown(0);
            Vector2 mouse = Input.mousePosition;
#endif
            Vector2 delta = mouse - (Vector2)point;
            if (!(near && use) && !(click && (Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y)) < step * .5f ||
                RectTransformUtility.RectangleContainsScreenPoint(_prompt, mouse)))) return;
            if (!_picker) _picker = CharacterPicker.Create(_player.GetComponent<PlayerSpriteAnimator>(), _font);
            _picker.Show();
        }

        // 32픽셀 목제 옷장. 양개문과 서랍, 황동 손잡이, 상단 옷걸이 문양.
        private static Sprite DrawWardrobe()
        {
            var tex = new Texture2D(32, 36, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var pixels = new Color32[32 * 36];
            void RectPx(int x,int y,int w,int h,int hex)
            {
                var c = new Color32((byte)(hex >> 16),(byte)(hex >> 8),(byte)hex,255);
                for(int j=y;j<y+h;j++) for(int i=x;i<x+w;i++) pixels[j*32+i]=c;
            }
            const int dark=0x211521, edge=0x492635, oak=0x89462f, lit=0xc37a43, gold=0xf5bf61;
            RectPx(2,0,28,2,dark);
            RectPx(3,2,26,29,dark);
            RectPx(4,3,24,27,oak);
            RectPx(5,4,22,25,edge);
            for(int i=0;i<2;i++)
            {
                int x=6+i*10;
                RectPx(x,9,10,19,dark);
                RectPx(x+1,10,9,18,lit);
                RectPx(x+2,10,8,17,oak);
                RectPx(x+2,11,7,15,edge);
                RectPx(x+3,12,6,13,0xa95735);
                RectPx(x+4,12,2,12,0x97442e);
                RectPx(x+6,19,1,6,lit);
                int knob=13+i*4;
                RectPx(knob-1,15,3,4,dark);
                RectPx(knob,17,2,2,gold);
                RectPx(knob,16,1,1,lit);
                RectPx(4+i*22,1,2,4,lit);
                for(int y=11;y<=23;y+=12) RectPx(4+i*21,y,3,2,gold);
            }
            RectPx(6,4,20,4,lit);
            RectPx(7,4,18,3,oak);
            RectPx(14,5,4,1,gold);
            RectPx(2,28,28,4,dark);
            RectPx(3,29,26,2,lit);
            RectPx(4,30,24,1,gold);
            RectPx(10,30,12,3,dark);
            RectPx(13,32,6,3,dark);
            RectPx(11,30,10,1,gold);
            for(int i=0;i<3;i++)
            {
                RectPx(12+i,31+i/2,2,1,gold);
                RectPx(18-i,31+i/2,2,1,gold);
            }
            RectPx(15,32,1,2,gold);
            RectPx(16,33,1,1,gold);
            tex.SetPixels32(pixels);
            tex.Apply(false,true);
            return Sprite.Create(tex,new Rect(0,0,32,36),Vector2.one*.5f,32,0,SpriteMeshType.FullRect);
        }
    }
}
