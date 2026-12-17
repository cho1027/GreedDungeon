using TMPro;
using UnityEngine;

/// <summary>
/// 적 머리 위의 다음 행동 표시 (아이콘 + 수치).
/// 아이콘은 각 행동 에셋(EnemyAction)의 Icon 을 그대로 쓴다 → 공격 종류마다 다른 이미지를 연결하면 구분된다.
/// 몬스터 프리팹의 자식 오브젝트(머리 위 위치)에 붙인다.
/// </summary>
public class EnemyIntentView : MonoBehaviour
{
    [Tooltip("숨길 때 끌 오브젝트 (아이콘과 수치의 부모). 비워두면 아이콘·수치만 각각 끈다. 몬스터 본체를 넣지 마세요")]
    [SerializeField] private GameObject _root;
    [SerializeField] private SpriteRenderer _icon;
    [Tooltip("수치 표시. 월드 공간 텍스트(TextMeshPro) 사용")]
    [SerializeField] private TMP_Text _valueText;
    [Tooltip("켜면 아이콘 아래 끝을 몬스터 칸 위쪽 끝에 맞춘다 (머리 바로 위). 끄면 프리팹에 놓은 위치 그대로")]
    [SerializeField] private bool _snapAboveCell = true;
    [Tooltip("칸 위쪽 끝과 아이콘 아래 끝이 겹치는 정도 (칸 크기 대비)")]
    [Range(0f, 0.5f)][SerializeField] private float _overlap = 0.12f;

    private bool _visible;
    private Vector3 _baseScale = Vector3.one;
    private bool _baseInit;
    private Coroutine _pop;

    private void EnsureBase()
    {
        if (_baseInit) return;
        _baseInit = true;
        _baseScale = transform.localScale;
    }

    private void Awake()
    {
        EnsureBase();
        Hide();
    }

    /// <summary>새 예고가 떴을 때 톡 튀어나오게 (적 턴에 다음 행동을 예고할 때 EnemyController 가 부른다)</summary>
    public void PlayPop()
    {
        if (!isActiveAndEnabled) return;
        EnsureBase();
        if (_pop != null) StopCoroutine(_pop);
        _pop = StartCoroutine(Pop());
    }

    private System.Collections.IEnumerator Pop()
    {
        float t = 0f;
        const float time = 0.22f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / time);
            float s = 1f + 0.45f * (1f - k) * (1f - k);
            transform.localScale = _baseScale * s;
            yield return null;
        }
        transform.localScale = _baseScale;
        _pop = null;
    }

    public void Show(EnemyIntent intent)
    {
        if (intent == null || intent.Action == null)
        {
            Hide();
            return;
        }

        if (_root != null) _root.SetActive(true);

        _visible = true;

        if (_icon != null)
        {
            _icon.sprite = intent.Action.Icon;
            _icon.enabled = intent.Action.Icon != null; // 이미지가 연결되지 않았으면 아이콘을 띄우지 않는다
        }

        if (_valueText != null)
        {
            bool hasLabel = !string.IsNullOrEmpty(intent.ValueLabel);
            bool show = intent.Action.ShowValue && (hasLabel || intent.Value > 0);
            _valueText.text = !show ? string.Empty : (hasLabel ? intent.ValueLabel : intent.Value.ToString());
            _valueText.enabled = show;
        }

        SnapAboveCell();
    }

    /// <summary>아이콘 아래 끝을 몬스터 칸 위쪽 끝(큰 보스는 그림 위쪽 끝)에 맞춘다</summary>
    private void SnapAboveCell()
    {
        if (!_snapAboveCell || _icon == null || _icon.sprite == null) return;
        EnemyController enemy = GetComponentInParent<EnemyController>();
        if (enemy == null || enemy.gameObject == gameObject) return; // 몬스터 본체에 붙어 있으면 움직이지 않는다

        float cell = enemy.Room != null && enemy.Room.Grid != null ? enemy.Room.Grid.WorldCellSize : 1f;
        float top = enemy.transform.position.y + cell * 0.5f;
        SpriteRenderer body = enemy.BodySprite;
        if (body != null && body.sprite != null && body.bounds.size.y > cell * 1.4f)
            top = body.bounds.max.y - cell * 0.15f; // 칸보다 큰 보스는 그림 위에

        Vector3 scale = transform.localScale;
        transform.localScale = _baseScale;   // 튀어나오는 연출 중이어도 원래 크기 기준으로 잰다
        float bottom = _icon.bounds.min.y;
        transform.localScale = scale;

        float delta = (top - cell * _overlap) - bottom;
        transform.position += new Vector3(0f, delta, 0f);
    }

    public void Hide()
    {
        _visible = false;
        EnsureBase();
        if (_pop != null) { StopCoroutine(_pop); _pop = null; }
        transform.localScale = _baseScale;
        if (_root != null)
        {
            _root.SetActive(false);
            return;
        }

        if (_icon != null) _icon.enabled = false;
        if (_valueText != null) _valueText.enabled = false;
    }
}
