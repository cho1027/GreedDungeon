using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GreedDungeon.YeJun
{
    public sealed class CharacterPicker : MonoBehaviour
    {
        private static readonly string[] Names = { "기본", "청록의 파수꾼", "붉은 황혼" };
        private static readonly Color Gold = new Color32(247, 201, 125, 255);
        private static readonly Color Ink = new Color32(28, 22, 29, 255);
        private static readonly Color Muted = new Color32(185, 164, 147, 255);
        private readonly Image[] _tiles = new Image[Names.Length];
        private const int Columns = 3, TileSize = 140, Gap = 12;
        private ScrollRect _grid;
        private RawImage _portrait;
        private Text _name, _action;
        private Button _apply;
        private PlayerSpriteAnimator _player;
        private Font _font;
        private int _index, _opened;

        public static CharacterPicker Create(PlayerSpriteAnimator player, Font font)
        {
            var root = new GameObject("Wardrobe", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.SetActive(false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1050;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var picker = root.AddComponent<CharacterPicker>();
            picker._player = player;
            picker._font = font;
            picker.Build();
            return picker;
        }

        public void Show()
        {
            gameObject.SetActive(true);
            _opened = Time.frameCount;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            Select(_player.EquippedSkin);
            GameSfx.Play(Sfx.UiOpen);
        }

        private void OnEnable() => InputBlock.Take(this);
        private void OnDisable() => InputBlock.Release(this);

        private void Update()
        {
            if (_opened == Time.frameCount) return;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return;
            if (k.upArrowKey.wasPressedThisFrame) Move(-Columns);
            else if (k.leftArrowKey.wasPressedThisFrame) Move(-1);
            else if (k.downArrowKey.wasPressedThisFrame) Move(Columns);
            else if (k.rightArrowKey.wasPressedThisFrame) Move(1);
            else if (k.escapeKey.wasPressedThisFrame) Back();
            else if (k.enterKey.wasPressedThisFrame) Equip();
#else
            if (Input.GetKeyDown(KeyCode.UpArrow)) Move(-Columns);
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) Move(-1);
            else if (Input.GetKeyDown(KeyCode.DownArrow)) Move(Columns);
            else if (Input.GetKeyDown(KeyCode.RightArrow)) Move(1);
            else if (Input.GetKeyDown(KeyCode.Escape)) Back();
            else if (Input.GetKeyDown(KeyCode.Return)) Equip();
#endif
        }

        private void Back()
        {
            GameSfx.Play(Sfx.UiClick);
            gameObject.SetActive(false);
        }

        private void Equip()
        {
            if (!isActiveAndEnabled || _index == _player.EquippedSkin) return;
            _player.EquipSkin(_index);
            Back();
        }

        private void Move(int delta)
        {
            int next = _index + delta;
            if (delta == Columns && next >= Names.Length && _index / Columns < (Names.Length - 1) / Columns)
                next = Names.Length - 1;
            if (next >= 0 && next < Names.Length) Select(next);
        }

        private void Select(int index)
        {
            if (index != _index) GameSfx.Play(Sfx.CardHover);
            _index = index;
            _grid.StopMovement();
            float top = (index / Columns) * (TileSize + Gap);
            float offset = Mathf.Clamp(_grid.content.anchoredPosition.y,
                top + TileSize - _grid.viewport.rect.height, top);
            _grid.content.anchoredPosition = new Vector2(0, offset);
            _portrait.texture = _player.SkinSheet(index);
            _name.text = Names[index];
            for (int i = 0; i < Names.Length; i++)
            {
                _tiles[i].color = i == index ? Gold : new Color32(82, 62, 58, 255);
            }
            _apply.interactable = index != _player.EquippedSkin;
            _action.text = _apply.interactable ? "착용하기" : "착용 중";
        }

        private void Build()
        {
            var shade = Box(transform, "Shade", 0, 0, 0, 0, new Color(.02f,.01f,.04f,.84f)).rectTransform;
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            Box(transform, "Brass",0,0,1080,702,new Color32(173,124,70,255));
            var panel = Box(transform,"Panel",0,0,1072,694,Ink).transform;
            Label(panel,"옷장",-408,282,180,44,Gold);
            Label(panel,"스킨 선택",-245,278,160,22,Muted);
            Box(panel,"Rule",0,228,974,2,new Color32(115,82,60,255));
            var close = Box(panel,"Close",443,282,90,52,new Color32(69,49,46,255));
            ButtonFor(close,Back);
            Label(close.transform,"닫기",0,0,90,21,Gold);
            var viewport = Box(panel,"Grid",-263,-23,448,444,new Color32(18,15,23,255)).rectTransform;
            viewport.gameObject.AddComponent<RectMask2D>();
            _grid = viewport.gameObject.AddComponent<ScrollRect>();
            _grid.viewport = viewport;
            _grid.horizontal = false;
            _grid.movementType = ScrollRect.MovementType.Clamped;
            _grid.scrollSensitivity = TileSize + Gap;

            var content = (RectTransform)new GameObject("Content", typeof(RectTransform)).transform;
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1);
            int rows = (Names.Length + Columns - 1) / Columns;
            content.sizeDelta = new Vector2(0, rows * (TileSize + Gap) - Gap);
            _grid.content = content;
            var layout = content.gameObject.AddComponent<GridLayoutGroup>();
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = Columns;
            layout.cellSize = Vector2.one * TileSize;
            layout.spacing = Vector2.one * Gap;
            layout.childAlignment = TextAnchor.UpperCenter;

            for(int i=0;i<Names.Length;i++)
            {
                int slot = i;
                var row = _tiles[i] = Box(content,"Skin "+i,0,0,TileSize,TileSize,Gold);
                ButtonFor(row,()=>Select(slot));
                var bg = Box(row.transform,"Surface",0,0,134,134,new Color32(46,34,38,255));
                Box(bg.transform,"Tile",0,0,110,110,Ink);
                Portrait(bg.transform,0,0,102,_player.SkinSheet(i));
            }
            var stage = Box(panel,"Preview",228,-23,518,444,new Color32(18,15,23,255));
            Box(stage.transform,"Plinth",0,-123,244,12,new Color32(71,51,47,255));
            Box(stage.transform,"Rim",0,-116,216,3,new Color32(162,116,69,255));
            _portrait = Portrait(stage.transform,0,26,352,null);
            _name = Label(stage.transform,"",0,-168,480,30,Gold);
            Label(panel,rows > 3 ? "방향키로 선택   ·   휠로 스크롤" : "방향키로 선택",-263,-291,448,20,Muted);
            var button = Box(panel,"Equip",228,-291,518,66,Gold);
            _apply = ButtonFor(button,Equip);
            _action = Label(button.transform,"",0,0,460,27,Ink);
        }

        private static Button ButtonFor(Image image, UnityEngine.Events.UnityAction action)
        {
            image.raycastTarget = true;
            var b = image.gameObject.AddComponent<Button>();
            b.targetGraphic = image;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(action);
            return b;
        }

        private static RawImage Portrait(Transform parent,float x,float y,int size,Texture2D sheet)
        {
            var raw = Element<RawImage>(parent,"Portrait",x,y,size,size);
            raw.texture = sheet;
            raw.uvRect = new Rect(0,0,.25f,1);
            raw.raycastTarget = false;
            return raw;
        }

        private Text Label(Transform parent,string value,float x,float y,float width,int size,Color color)
        {
            var label = Element<Text>(parent,"Label",x,y,width,64);
            label.font = _font;
            label.fontSize = size;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.text = value;
            label.raycastTarget = false;
            return label;
        }

        private static Image Box(Transform parent,string title,float x,float y,float w,float h,Color color)
        {
            var image = Element<Image>(parent,title,x,y,w,h);
            image.color = color;
            return image;
        }

        private static T Element<T>(Transform parent,string title,float x,float y,float w,float h) where T : Graphic
        {
            var obj = new GameObject(title, typeof(RectTransform));
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent,false);
            rect.sizeDelta = new Vector2(w,h);
            rect.anchoredPosition = new Vector2(x,y);
            return obj.AddComponent<T>();
        }
    }
}
