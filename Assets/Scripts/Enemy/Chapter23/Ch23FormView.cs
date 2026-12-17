using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 예고한 행동에 따라 몸 이미지를 바꾼다 (변이 슬라임: 기본 → 가시 → 분열 형태, 피구더기 2페이즈 등).
/// 목록에 없는 행동이면 마지막 형태를 유지한다.
/// </summary>
[RequireComponent(typeof(EnemyController))]
public class Ch23FormView : MonoBehaviour
{
    [Serializable]
    public class Form
    {
        public string name;
        [Tooltip("이 행동을 예고하면 이 형태가 된다")]
        public List<EnemyAction> actions = new List<EnemyAction>();
        public Sprite sprite;
        public Color color = Color.white;
    }

    [SerializeField] private List<Form> _forms = new List<Form>();

    private EnemyController _controller;

    private void Awake()
    {
        _controller = GetComponent<EnemyController>();
    }

    private void OnEnable()
    {
        if (_controller != null) _controller.IntentChanged += OnIntentChanged;
    }

    private void OnDisable()
    {
        if (_controller != null) _controller.IntentChanged -= OnIntentChanged;
    }

    private void OnIntentChanged(EnemyIntent intent)
    {
        if (intent == null || intent.Action == null) return;
        SpriteRenderer body = _controller.BodySprite;
        if (body == null) return;

        foreach (Form f in _forms)
        {
            if (f == null || !f.actions.Contains(intent.Action)) continue;
            if (f.sprite != null) body.sprite = f.sprite;
            body.color = f.color;
            return;
        }
    }
}
