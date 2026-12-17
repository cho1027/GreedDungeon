using TMPro;
using UnityEngine;

/// <summary>
/// (선택) 적의 체력과 방어막 수치 표시. EnemyHealth / DamageShield 값을 읽어서 보여주기만 한다.
/// 몬스터 프리팹의 자식(발밑 등)에 월드 공간 텍스트(TextMeshPro)로 붙인다.
/// </summary>
public class EnemyStatusView : MonoBehaviour
{
    [SerializeField] private EnemyHealth _health;
    [SerializeField] private DamageShield _shield;

    [Tooltip("체력 표시 (예: 20/20)")]
    [SerializeField] private TMP_Text _healthText;
    [SerializeField] private string _healthFormat = "{0}/{1}";

    [Tooltip("방어막 수치 표시. 방어막이 0이면 숨긴다")]
    [SerializeField] private TMP_Text _shieldText;
    [Tooltip("방어막 아이콘 등, 방어막이 있을 때만 켤 오브젝트 (선택)")]
    [SerializeField] private GameObject _shieldRoot;

    [Tooltip("체력 아래 줄에 상태이상(취약, 약화, 출혈, 피 표식, 속박 등)을 함께 표시")]
    [SerializeField] private bool _showStatuses = true;

    [Header("잘 보이게")]
    [Tooltip("켜면 체력 글자를 흰색 + 검은 테두리로 바꾸고, 몬스터 칸 아래쪽 끝에 붙인다 (그림을 가리지 않게)")]
    [SerializeField] private bool _readable = true;
    [SerializeField] private Color _healthColor = new Color(1f, 0.96f, 0.9f, 1f);
    [SerializeField] private Color _shieldColor = new Color(0.62f, 0.86f, 1f, 1f);
    [Tooltip("체력 글자 가운데를 칸 아래쪽 끝에서 얼마나 올릴지 (칸 크기 대비, 0 = 칸 경계에 걸침)")]
    [Range(-0.5f, 0.5f)][SerializeField] private float _healthRaise = 0.02f;

    private StatusEffectHolder _status;

    private void Awake()
    {
        if (_health == null) _health = GetComponentInParent<EnemyHealth>();
        if (_shield == null) _shield = GetComponentInParent<DamageShield>();
        if (_health != null) _status = StatusEffectHolder.GetOrAdd(_health.gameObject);
        KeywordLinkHover.Attach(_healthText); // 상태이상 이름에 마우스를 올리면 설명
        if (_readable) MakeReadable();
    }

    private EnemyController _enemy;

    /// <summary>글자를 흰색 + 검은 테두리로, 몬스터 그림·칸 표시보다 앞에 그린다</summary>
    private void MakeReadable()
    {
        _enemy = GetComponentInParent<EnemyController>();
        int order = _enemy != null && _enemy.BodySprite != null ? _enemy.BodySprite.sortingOrder + 6 : 20;
        Style(_healthText, _healthColor, order);
        Style(_shieldText, _shieldColor, order);
    }

    private static void Style(TMP_Text text, Color color, int order)
    {
        if (text == null) return;
        text.color = color;
        text.fontStyle |= FontStyles.Bold;
        text.outlineWidth = 0.28f;
        text.outlineColor = new Color32(12, 8, 10, 255);
        var r = text.GetComponent<Renderer>();
        if (r != null) r.sortingOrder = order;
    }

    private void LateUpdate()
    {
        // 체력 글자 첫 줄(체력 수치)의 가운데를 몬스터 칸 가운데 아래(칸 경계)에 맞춘다.
        // 글자 정렬·크기와 상관없이 실제로 그려진 글자 범위를 재서 옮긴다
        if (!_readable || _healthText == null || _enemy == null || !_healthText.enabled) return;
        if (_healthText.textInfo == null || _healthText.textInfo.lineCount == 0) _healthText.ForceMeshUpdate();
        TMP_TextInfo info = _healthText.textInfo;
        if (info == null || info.lineCount == 0) return;

        TMP_LineInfo line = info.lineInfo[0];
        Vector3 localCenter = new Vector3((line.lineExtents.min.x + line.lineExtents.max.x) * 0.5f,
                                          (line.ascender + line.descender) * 0.5f, 0f);
        Vector3 worldCenter = _healthText.transform.TransformPoint(localCenter);

        float cell = _enemy.Room != null && _enemy.Room.Grid != null ? _enemy.Room.Grid.WorldCellSize : 1f;
        Vector3 p = _enemy.transform.position;
        Vector3 target = new Vector3(p.x, p.y - cell * 0.5f + cell * _healthRaise, worldCenter.z);
        _healthText.transform.position += target - worldCenter;
    }

    private void OnEnable()
    {
        if (_health != null) _health.HealthChanged += OnHealthChanged;
        if (_shield != null) _shield.Changed += OnShieldChanged;
        if (_status != null) _status.Changed += OnStatusChanged;
    }

    private void OnDisable()
    {
        if (_health != null) _health.HealthChanged -= OnHealthChanged;
        if (_shield != null) _shield.Changed -= OnShieldChanged;
        if (_status != null) _status.Changed -= OnStatusChanged;
    }

    private void Start()
    {
        if (_health != null) OnHealthChanged(_health.CurrentHealth, _health.MaxHealth);
        OnShieldChanged(_shield != null ? _shield.Amount : 0);
    }

    private void OnHealthChanged(int current, int max)
    {
        if (_healthText == null) return;
        string text = string.Format(_healthFormat, current, max);
        if (_showStatuses && _status != null && _status.Statuses.Count > 0)
            text += "\n<size=70%>" + KeywordGlossary.MarkupTMP(_status.Describe(" ")) + "</size>";
        _healthText.text = text;
    }

    private void OnStatusChanged()
    {
        if (_health != null) OnHealthChanged(_health.CurrentHealth, _health.MaxHealth);
    }

    private void OnShieldChanged(int amount)
    {
        bool show = amount > 0;
        if (_shieldText != null)
        {
            _shieldText.text = show ? amount.ToString() : string.Empty;
            _shieldText.enabled = show;
        }
        if (_shieldRoot != null) _shieldRoot.SetActive(show);
    }
}
