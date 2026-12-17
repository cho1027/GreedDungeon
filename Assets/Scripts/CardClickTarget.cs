using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 카드 목록 창(CardPileViewer)의 카드 한 장을 클릭할 수 있게 한다 (상점 카드 제거 등 '고르기' 모드).
/// OnClick 이 비어 있으면 아무 반응도 하지 않는다 (평소 덱 보기).
/// </summary>
public class CardClickTarget : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private float _hoverScale = 1.08f;

    private Action _onClick;
    private bool _hovered;
    private Image _raycastImage;

    /// <summary>클릭 동작을 정한다. null 이면 클릭 불가 (마우스 반응도 없음)</summary>
    public void SetClick(Action onClick)
    {
        _onClick = onClick;
        _hovered = false;
        transform.localScale = Vector3.one;

        // 카드 프리팹 바탕 이미지는 평소 클릭을 받지 않으므로, 고르기 모드에서만 켠다
        if (_raycastImage == null) _raycastImage = GetComponent<Image>();
        if (_raycastImage != null) _raycastImage.raycastTarget = onClick != null;
    }

    private void Update()
    {
        if (_onClick == null) return;
        float s = _hovered ? _hoverScale : 1f;
        float k = 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime);
        transform.localScale = Vector3.Lerp(transform.localScale, new Vector3(s, s, 1f), k);
    }

    public void OnPointerClick(PointerEventData eventData) => _onClick?.Invoke();
    public void OnPointerEnter(PointerEventData eventData) { if (_onClick != null) _hovered = true; }
    public void OnPointerExit(PointerEventData eventData) => _hovered = false;
    private void OnDisable() => _hovered = false;
}
