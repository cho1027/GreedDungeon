using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 패에 보이는 카드 한 장.
/// - 드래그해서 옮길 수 있고, 손 영역 안에 놓으면 제자리로 돌아간다.
/// - 손 영역 밖에 놓으면 "사용": 살짝 커졌다가 사라진다 (효과는 CardEffectRunner 가 실행).
/// - 마우스를 올리면 살짝 커지며 위로 올라온다.
/// 카드 프리팹 구성: RectTransform(앵커/피벗 중앙) + Image(Raycast Target 켜기) + CanvasGroup + 이 컴포넌트
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class CardView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler,
                        IPointerEnterHandler, IPointerExitHandler
{
    [Header("표시 (연결 안 해도 동작함)")]
    [SerializeField] private Image _artImage;
    [SerializeField] private TMP_Text _nameText;
    [SerializeField] private TMP_Text _costText;
    [SerializeField] private TMP_Text _descriptionText;

    [Header("손 안에서의 이동")]
    [Tooltip("목표 위치를 따라가는 속도 (클수록 빠름)")]
    [SerializeField] private float _followSpeed = 14f;

    [Header("마우스 올렸을 때")]
    [SerializeField] private float _hoverScale = 1.12f;
    [SerializeField] private float _hoverLift = 40f;

    [Header("끌어서 판 위에 있을 때 (뒤가 보이도록)")]
    [SerializeField] private float _boardScale = 0.55f;  // 작게
    [SerializeField] private float _boardAlpha = 0.4f;   // 반투명
    [Tooltip("마우스 끝이 가리키는 칸이 가려지지 않게 카드를 커서 위쪽으로 띄우는 거리 (화면 픽셀)")]
    [SerializeField] private float _boardLift = 30f;

    [Header("사용 연출")]
    [SerializeField] private float _useScale = 1.25f;    // 커지는 정도
    [SerializeField] private float _scaleUpTime = 0.12f; // 커지는 시간
    [SerializeField] private float _holdTime = 0.05f;    // 커진 상태로 잠깐 유지
    [SerializeField] private float _fadeTime = 0.15f;    // 사라지는 시간

    private HandUI _hand;
    private RectTransform _rect;
    private RectTransform _parentRect;
    private CanvasGroup _group;

    private Vector2 _targetPos;
    private float _targetRot;
    private bool _used;
    private bool _hovered;
    private Vector2 _dragLocal;     // 마우스 위치 (부모 로컬)
    private bool _overBoard;        // 손 영역 밖(판 위)에 있는지

    public CardData Data { get; private set; }
    public bool IsDragging { get; private set; }

    private void Awake()
    {
        _rect = (RectTransform)transform;
        _group = GetComponent<CanvasGroup>();
    }

    public void Init(HandUI hand, CardData data, Vector2 startLocalPos)
    {
        _hand = hand;
        Data = data;
        _parentRect = (RectTransform)transform.parent;

        _rect.localPosition = new Vector3(startLocalPos.x, startLocalPos.y, 0f);
        _targetPos = startLocalPos;

        if (data == null) return;

        if (_artImage != null && data.Artwork != null)
        {
            // 이미지가 있으면 원래 색으로 표시 (없으면 프리팹의 빈 칸 색 그대로)
            _artImage.sprite = data.Artwork;
            _artImage.color = Color.white;
            _artImage.preserveAspect = true;
        }

        if (_nameText != null) _nameText.text = data.CardName;
        if (_costText != null) _costText.text = data.CostLabel;
        if (_descriptionText != null)
        {
            // 게임 용어(기세, 고립 ...)에 밑줄 + 마우스 올리면 설명
            _descriptionText.text = KeywordGlossary.MarkupTMP(data.Description);
            KeywordLinkHover.Attach(_descriptionText);
        }
    }

    /// <summary>손 정렬이 정해준 목표 위치/각도 (부모 기준 로컬 좌표)</summary>
    public void SetTarget(Vector2 localPos, float rotationZ)
    {
        _targetPos = localPos;
        _targetRot = rotationZ;
    }

    private void Update()
    {
        if (_used) return;
        float k = 1f - Mathf.Exp(-_followSpeed * Time.unscaledDeltaTime);

        if (IsDragging)
        {
            // 판 위에서는 작고 투명하게, 카드 아래쪽 끝이 마우스 위에 오도록 띄운다 → 가리키는 칸이 가려지지 않는다
            float scale = _overBoard ? _boardScale : 1f;
            float alpha = _overBoard ? _boardAlpha : 1f;
            float kd = 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime);
            _rect.localScale = Vector3.Lerp(_rect.localScale, new Vector3(scale, scale, 1f), kd);
            _group.alpha = Mathf.Lerp(_group.alpha, alpha, kd);

            Vector2 offset = Vector2.zero;
            if (_overBoard)
            {
                float halfHeight = _rect.rect.height * _rect.localScale.y * 0.5f;
                offset = new Vector2(0f, halfHeight + _boardLift);
            }
            _rect.localPosition = new Vector3(_dragLocal.x + offset.x, _dragLocal.y + offset.y, 0f);
            return;
        }

        _group.alpha = Mathf.Lerp(_group.alpha, 1f, k);

        Vector2 pos = _targetPos + (_hovered ? new Vector2(0f, _hoverLift) : Vector2.zero);
        _rect.localPosition = Vector3.Lerp(_rect.localPosition, new Vector3(pos.x, pos.y, 0f), k);

        float targetRot = _hovered ? 0f : _targetRot;
        float z = Mathf.LerpAngle(_rect.localEulerAngles.z, targetRot, k);
        _rect.localRotation = Quaternion.Euler(0f, 0f, z);

        float s = _hovered ? _hoverScale : 1f;
        _rect.localScale = Vector3.Lerp(_rect.localScale, new Vector3(s, s, 1f), k);
    }

    // ───────────────────────── 마우스 올리기 ─────────────────────────

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_used) return;
        if (!_hovered) GameSfx.Play(Sfx.CardHover);
        _hovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _hovered = false;
    }

    // ───────────────────────── 드래그 ─────────────────────────

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (_used) return;

        IsDragging = true;
        _overBoard = false;
        _dragLocal = _rect.localPosition;
        _group.blocksRaycasts = false;
        _rect.localRotation = Quaternion.identity;
        _rect.SetAsLastSibling(); // 다른 카드 위에 그려지도록
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!IsDragging) return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _parentRect, eventData.position, eventData.pressEventCamera, out Vector2 local))
        {
            _dragLocal = local;
        }
        _overBoard = _hand != null && !_hand.IsInsideHand(eventData.position);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!IsDragging) return;

        IsDragging = false;
        _overBoard = false;
        _hovered = false;
        _group.blocksRaycasts = true;
        _hand.OnCardDropped(this, eventData.position, eventData.pressEventCamera);
    }

    // ───────────────────────── 코드로 끌기 (시연 모드 ShowcaseDirector) ─────────────────────────

    /// <summary>마우스 없이 끌기 시작 (손으로 끌 때와 똑같이 작아지고 투명해지며 범위가 보인다)</summary>
    public void BeginScriptedDrag()
    {
        if (_used || IsDragging) return;
        IsDragging = true;
        _overBoard = false;
        _dragLocal = _rect.localPosition;
        _group.blocksRaycasts = false;
        _rect.localRotation = Quaternion.identity;
        _rect.SetAsLastSibling();
    }

    /// <summary>끌고 있는 위치 (화면 좌표)</summary>
    public void ScriptedDrag(Vector2 screen)
    {
        if (!IsDragging) return;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_parentRect, screen, EventCamera(), out Vector2 local))
            _dragLocal = local;
        _overBoard = _hand != null && !_hand.IsInsideHand(screen);
    }

    /// <summary>그 화면 좌표에 놓는다 (손 안이면 제자리, 밖이면 사용)</summary>
    public void EndScriptedDrag(Vector2 screen)
    {
        if (!IsDragging) return;
        IsDragging = false;
        _overBoard = false;
        _hovered = false;
        _group.blocksRaycasts = true;
        _hand.OnCardDropped(this, screen, EventCamera());
    }

    /// <summary>이 카드가 있는 화면 좌표</summary>
    public Vector2 ScreenPosition => RectTransformUtility.WorldToScreenPoint(EventCamera(), _rect.position);

    private Camera EventCamera()
    {
        Canvas c = GetComponentInParent<Canvas>();
        c = c != null ? c.rootCanvas : null;
        return c == null || c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
    }

    // ───────────────────────── 사용 연출 ─────────────────────────

    /// <summary>
    /// 살짝 커졌다가 사라진다. 가장 커진 순간 onUsed 가 호출된다 (카드 효과 발동 시점).
    /// 연출이 끝나면 오브젝트가 삭제된다.
    /// </summary>
    public void PlayUse(Action onUsed)
    {
        if (_used) return;

        _used = true;
        _hovered = false;
        _group.blocksRaycasts = false;
        _group.interactable = false;
        _rect.SetAsLastSibling();

        StartCoroutine(UseRoutine(onUsed));
    }

    private IEnumerator UseRoutine(Action onUsed)
    {
        Vector3 startScale = _rect.localScale;
        Vector3 peakScale = startScale * _useScale; // 작아진 채로 썼으면 그 크기에서 살짝 커진다
        float startAlpha = _group.alpha;

        // 1) 살짝 커지기
        float t = 0f;
        while (t < _scaleUpTime)
        {
            t += _hand && _hand.Training ? Time.unscaledDeltaTime : Time.deltaTime;
            float x = Mathf.Clamp01(t / _scaleUpTime);
            float eased = 1f - (1f - x) * (1f - x); // ease-out
            _rect.localScale = Vector3.LerpUnclamped(startScale, peakScale, eased);
            yield return null;
        }
        _rect.localScale = peakScale;

        // 2) 사용 (효과 발동 시점)
        onUsed?.Invoke();

        if (_holdTime > 0f)
            yield return _hand && _hand.Training
                ? (object)new WaitForSecondsRealtime(_holdTime)
                : new WaitForSeconds(_holdTime);

        // 3) 사라지기
        t = 0f;
        while (t < _fadeTime)
        {
            t += _hand && _hand.Training ? Time.unscaledDeltaTime : Time.deltaTime;
            _group.alpha = startAlpha * (1f - Mathf.Clamp01(t / _fadeTime));
            yield return null;
        }

        Destroy(gameObject);
    }
}
