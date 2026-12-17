using TMPro;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// TextMeshPro 글(카드 설명, 상태이상 표시 등)에서 밑줄 친 용어 위에 마우스가 있으면 설명 툴팁을 띄운다.
/// 글은 KeywordGlossary.MarkupTMP 로 링크가 걸려 있어야 한다. 화면 UI / 월드 공간 글 모두 동작한다.
/// 코드에서 KeywordLinkHover.Attach(text) 로 붙인다 (이미 있으면 그대로).
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class KeywordLinkHover : MonoBehaviour
{
    private TMP_Text _text;
    private Canvas _canvas;

    public static void Attach(TMP_Text text)
    {
        if (text == null) return;
        if (text.GetComponent<KeywordLinkHover>() == null) text.gameObject.AddComponent<KeywordLinkHover>();
    }

    private void Awake()
    {
        _text = GetComponent<TMP_Text>();
        _canvas = GetComponentInParent<Canvas>();
    }

    private void LateUpdate()
    {
        if (_text == null || !_text.isActiveAndEnabled || _text.textInfo == null || _text.textInfo.linkCount == 0) return;
        if (MouseButtonHeld()) return; // 카드를 끌고 있을 때는 띄우지 않음

        Vector3 mouse = MousePosition();
        int index = TMP_TextUtilities.FindIntersectingLink(_text, mouse, EventCamera());
        if (index < 0 || index >= _text.textInfo.linkCount) return;

        string id = _text.textInfo.linkInfo[index].GetLinkID();
        if (id.StartsWith(KeywordGlossary.LinkPrefix)) KeywordTooltip.Show(id);
    }

    /// <summary>화면 오버레이 UI 는 null, 카메라 UI / 월드 공간 글은 해당 카메라</summary>
    private Camera EventCamera()
    {
        if (_canvas != null)
        {
            if (_canvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
            return _canvas.worldCamera != null ? _canvas.worldCamera : Camera.main;
        }
        return Camera.main; // 월드 공간 TextMeshPro (몬스터 머리 위 상태 표시 등)
    }

    private static Vector3 MousePosition()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null) return Mouse.current.position.ReadValue();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.mousePosition;
#else
        return Vector3.zero;
#endif
    }

    private static bool MouseButtonHeld()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null) return Mouse.current.leftButton.isPressed;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButton(0);
#else
        return false;
#endif
    }
}
