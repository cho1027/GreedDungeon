using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>특수방 중앙 한 칸을 점유하고 인접한 플레이어에게 상호작용을 안내한다.</summary>
public abstract class RoomInteraction : MonoBehaviour
{
    protected RoomContext Context { get; private set; }
    protected SpriteRenderer Art { get; private set; }
    protected abstract string Prompt { get; }
    protected virtual bool CanInteract => true;
    protected abstract IEnumerator Open();
    protected virtual void Refresh() { }

    private TextMeshProUGUI _hint;
    private Canvas _canvas;
    private bool _busy;

    protected static T PlaceAtCenter<T>(RoomContext context, TMP_FontAsset font, string title) where T : RoomInteraction
    {
        var room = context.Room;
        var grid = room.Grid;
        var item = room.GetComponentInChildren<T>(true);
        if (!item)
        {
            var go = new GameObject(title);
            go.transform.SetParent(room.transform, false);
            go.transform.position = grid.GridToWorld(grid.Center);
            item = go.AddComponent<T>();
            item.Art = go.AddComponent<SpriteRenderer>();
            item.Art.sortingOrder = 3;
            item.BuildHint(font);
        }
        item.Context = context;
        grid.SetBlocked(grid.Center, true);
        return item;
    }

    protected void LateUpdate()
    {
        var player = Context.Player;
        var grid = Context.Room.Grid;
        bool ready = !_busy && player && player.CurrentRoom == grid && !player.InputLocked &&
            !player.IsMoving && !GameSettingsUI.IsOpen && !ScreenFader.IsBusy && !InputBlock.Active;
        if (!ready) { _canvas.enabled = false; return; }

        Vector2Int delta = player.Cell - grid.Center;
        bool near = Mathf.Abs(delta.x) + Mathf.Abs(delta.y) == 1;
        _canvas.enabled = near && player.Camera;
        if (!near) return;
        if (_canvas.enabled)
        {
            if (_hint.text != Prompt) _hint.text = Prompt;
            // 북쪽에서 접근하면 캐릭터를 가리지 않도록 안내를 아래로 내린다.
            var offset = Vector3.up * grid.WorldCellSize * (delta.y > 0 ? -.85f : .85f);
            var pos = player.Camera.WorldToScreenPoint(transform.position + offset);
            _hint.transform.parent.position = new Vector3(pos.x, pos.y, 0);
        }
        if (!CanInteract) return;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current == null || !Keyboard.current.fKey.wasPressedThisFrame) return;
#else
        if (!Input.GetKeyDown(KeyCode.F)) return;
#endif
        StartCoroutine(Interact());
    }

    private IEnumerator Interact()
    {
        _busy = true;
        _canvas.enabled = false;
        InputBlock.Take(this);
        try { yield return Open(); }
        finally
        {
            InputBlock.Release(this);
            _busy = false;
        }
        Refresh();
    }

    protected void OnDestroy()
    {
        InputBlock.Release(this);
        if (_canvas) Destroy(_canvas.gameObject);
    }

    private void BuildHint(TMP_FontAsset font)
    {
        _canvas = new GameObject("Interaction Hint", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 40;
        _canvas.enabled = false;
        var scaler = _canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        var chip = new GameObject("Hint", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        chip.rectTransform.SetParent(_canvas.transform, false);
        chip.rectTransform.sizeDelta = new Vector2(192, 44);
        chip.color = new Color32(24, 17, 23, 235);
        chip.raycastTarget = false;
        _hint = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        _hint.rectTransform.SetParent(chip.transform, false);
        _hint.rectTransform.sizeDelta = chip.rectTransform.sizeDelta;
        _hint.font = font != null ? font : TMP_Settings.defaultFontAsset;
        _hint.fontSize = 24;
        _hint.color = new Color32(255, 217, 143, 255);
        _hint.alignment = TextAlignmentOptions.Center;
        _hint.raycastTarget = false;
    }
}
