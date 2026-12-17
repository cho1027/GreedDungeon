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
        private const int Count = 3;
        private static readonly Color Gold = new Color32(244, 198, 108, 255);
        private static readonly Color Ink = new Color32(28, 22, 26, 255);
        private Font _font;
        private System.Action _start;
        private RawImage _portrait;
        private Text _name, _position, _action;
        private Button _play;
        private int _index, _opened;

        public static CharacterPicker Create(Texture2D sheet, Font font, System.Action start)
        {
            var root = new GameObject("Character Selection", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CharacterPicker));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1050;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1100, 980);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var picker = root.GetComponent<CharacterPicker>();
            picker._font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            picker._start = start;
            picker.Build(sheet);
            return picker;
        }

        public void Show()
        {
            gameObject.SetActive(true);
            _opened = Time.frameCount;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Select(0);
        }

        private void OnEnable() => InputBlock.Take(this);
        private void OnDisable() => InputBlock.Release(this);

        private void Update()
        {
            if (_opened == Time.frameCount) return;
#if ENABLE_INPUT_SYSTEM
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.leftArrowKey.wasPressedThisFrame) Move(-1);
            else if (keys.rightArrowKey.wasPressedThisFrame) Move(1);
            else if (keys.escapeKey.wasPressedThisFrame) Back();
            else if (keys.enterKey.wasPressedThisFrame) Play();
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.LeftArrow)) Move(-1);
            else if (Input.GetKeyDown(KeyCode.RightArrow)) Move(1);
            else if (Input.GetKeyDown(KeyCode.Escape)) Back();
            else if (Input.GetKeyDown(KeyCode.Return)) Play();
#endif
        }

        private void Back()
        {
            GameSfx.Play(Sfx.UiClick);
            gameObject.SetActive(false);
        }

        private void Play()
        {
            if (_index != 0 || !isActiveAndEnabled) return;
            Back();
            _start();
        }

        private void Move(int step)
        {
            GameSfx.Play(Sfx.CardHover);
            Select((_index + step + Count) % Count);
        }

        private void Select(int index)
        {
            _index = index;
            bool ready = index == 0;
            _portrait.color = ready ? Color.white : Color.black;
            _name.text = ready ? "기본 캐릭터" : "???";
            _position.text = $"{index + 1}   /   {Count}";
            _play.interactable = ready;
            _action.text = ready ? "게임 시작" : "준비중";
            _action.color = ready ? Ink : Color.white;
        }

        private void Build(Texture2D sheet)
        {
            var shade = Box(transform, "Shade", 0, 0, 0, 0, new Color(.035f,.025f,.05f,.92f)).rectTransform;
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            Box(transform, "Frame", 0, 0, 852, 864, new Color32(151,112,65,255));
            Box(transform, "Panel", 0, 0, 844, 856, Ink);
            Label(transform, "캐릭터 선택", 343, 52, Gold);
            Box(transform, "Rule", 0, 284, 630, 2, new Color32(117,86,57,255));
            _position = Label(transform, "", 230, 26, Gold);
            var frame = Box(transform, "Portrait frame", 0, 0, 354, 354, Gold);
            Box(frame.transform, "Backdrop", 0, 0, 346, 346, new Color32(169,139,103,255));
            _portrait = Element<RawImage>(frame.transform, "Player", 0, 0, 320, 320);
            _portrait.texture = sheet;
            // PlayerImage contains four directions, front first.
            _portrait.uvRect = new Rect(0, 0, .25f, 1);
            Control("◀", -300, 0, 104, () => Move(-1));
            Control("▶", 300, 0, 104, () => Move(1));
            _name = Label(transform, "", -236, 38, Color.white);
            Control("뒤로", -174, -344, 230, Back);
            _play = Control("게임 시작", 128, -344, 322, Play);
            _action = _play.GetComponentInChildren<Text>();
            _play.targetGraphic.color = Gold;
        }

        private Button Control(string caption, float x, float y, float width, UnityEngine.Events.UnityAction click)
        {
            var bg = Box(transform, caption, x, y, width, 84, new Color32(85,63,53,255));
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(click);
            Label(bg.transform, caption, 0, 34, Gold).rectTransform.sizeDelta = new Vector2(width, 80);
            return button;
        }

        private Text Label(Transform parent, string value, float y, int size, Color color)
        {
            var label = Element<Text>(parent, "Label", 0, y, 700, 80);
            label.font = _font;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.text = value;
            label.raycastTarget = false;
            return label;
        }

        private static Image Box(Transform parent, string title, float x, float y, float w, float h, Color color)
        {
            var image = Element<Image>(parent, title, x, y, w, h);
            image.color = color;
            return image;
        }

        private static T Element<T>(Transform parent, string title, float x, float y, float w, float h) where T : Graphic
        {
            var obj = new GameObject(title, typeof(RectTransform));
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            return obj.AddComponent<T>();
        }
    }
}
