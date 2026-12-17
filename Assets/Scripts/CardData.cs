using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 카드 한 장의 데이터 (이름, 코스트, 이미지, 설명, 효과).
/// 만들기: Project 우클릭 → Create → GridDungeon → Card Data
///
/// 기획서 카드: Design Id 를 채우면 이름·코스트·설명·효과를 CardLibrary(코드)에서 가져온다.
///   - 수치/설명은 Assets/Scripts/Cards/CardLibrary.cs 에서 고친다.
///   - Upgraded 를 켜면 강화(+) 버전. 휴식방/상점 강화는 GetUpgraded() 로 런타임 사본을 만든다.
/// 예전 카드: Design Id 가 비어 있으면 아래 Effects / Planned Card 방식 그대로 동작한다.
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Card Data", fileName = "CardData")]
public class CardData : ScriptableObject
{
    [Header("기획서 카드 (비워두면 아래 예전 방식)")]
    [Tooltip("CardLibrary 의 카드 Id (예: strike, defend). 채우면 이름·코스트·설명·효과를 코드에서 가져온다")]
    [SerializeField] private string _designId;
    [Tooltip("강화(+) 버전")]
    [SerializeField] private bool _upgraded;

    [Header("표시")]
    [SerializeField] private string _cardName = "카드";
    [SerializeField] private int _cost = 1;
    [SerializeField] private Sprite _artwork;
    [TextArea]
    [SerializeField] private string _description;

    [Header("효과 (위에서부터 순서대로 실행)")]
    [SerializeField] private List<CardEffect> _effects = new List<CardEffect>();

    [SerializeField] private PlannedCard _plannedCard;
    [Header("카드 키워드")]
    [Tooltip("전투의 첫 손패에 먼저 들어갑니다.")]
    [SerializeField] private bool _innate;
    [Tooltip("사용하면 이번 전투 동안 덱에서 빠집니다.")]
    [SerializeField] private bool _exhaust;
    [Tooltip("턴 종료 후에도 손패에 남습니다.")]
    [SerializeField] private bool _retain;
    [Tooltip("사용하지 않고 턴을 끝내면 소멸합니다.")]
    [SerializeField] private bool _ethereal;
    [Tooltip("이 카드의 공격으로 적을 처치했을 때 실행할 효과입니다.")]
    [SerializeField] private List<CardEffect> _lethalEffects = new List<CardEffect>();

    [NonSerialized] private CardDef _def;
    [NonSerialized] private string _defId;
    [NonSerialized] private CardData _upgradedCopy;

    // 보스 유물 '광인의 눈': 뽑을 때마다 코스트가 무작위인 전투용 사본 (-1 = 원래 코스트)
    [NonSerialized] private int _fixedCost = -1;
    [NonSerialized] private CardData _costSource;

    /// <summary>기획서 카드 정의 (Design Id 가 없거나 잘못됐으면 null)</summary>
    public CardDef Def
    {
        get
        {
            if (_defId != _designId)
            {
                _defId = _designId;
                _def = CardLibrary.Get(_designId);
            }
            return _def;
        }
    }

    public bool IsDesigned => Def != null;
    public string DesignId => _designId;
    public bool Upgraded => _upgraded;
    public bool CanUpgrade => Def != null && !_upgraded;

    public PlannedCard Planned => _plannedCard;
    public bool Innate => _innate;
    public bool Exhaust => Def != null ? Def.ExhaustFor(_upgraded) : _exhaust;
    public bool Retain => _retain;
    public bool Ethereal => _ethereal;
    public IReadOnlyList<CardEffect> LethalEffects => _lethalEffects;

    /// <summary>사용 후 이번 전투에서 빠지는지 (소멸 카드, 파워 카드)</summary>
    public bool RemovedAfterPlay => Exhaust || (Def != null && Def.Kind == CardKind.Power);

    public string CardName => Def != null ? Def.Name + (_upgraded ? "+" : "") : _cardName;
    public int Cost => Def != null && Def.XCost ? 0 : _fixedCost >= 0 ? _fixedCost : Def != null ? Def.CostFor(_upgraded) : _cost;
    public string CostLabel => Def != null && Def.XCost ? "X" : Cost.ToString();

    /// <summary>코스트를 바꾼 사본이면 원본 카드, 아니면 자기 자신</summary>
    public CardData CostSource => _costSource != null ? _costSource : this;

    /// <summary>
    /// 코스트만 다른 전투용 사본 (광인의 눈). 다시 뽑힐 때는 원본에서 새로 만든다.
    /// X 코스트 카드는 바꾸지 않고 원본을 돌려준다. 판 전체 덱(GameManager)에는 들어가지 않는다.
    /// </summary>
    public CardData CreateCostVariant(int cost)
    {
        CardData source = CostSource;
        if (source.Def != null && source.Def.XCost) return source;
        CardData copy = Instantiate(source);
        copy.name = source.name;
        copy._fixedCost = Mathf.Max(0, cost);
        copy._costSource = source;
        copy.hideFlags = HideFlags.DontSave;
        return copy;
    }
    public Sprite Artwork => _artwork;
    public IReadOnlyList<CardEffect> Effects => _effects;

    public string Description
    {
        get
        {
            if (Def == null) return _description;
            string kind = Def.Kind == CardKind.Attack ? "공격" : Def.Kind == CardKind.Skill ? "스킬" : "파워";
            return $"[{kind}] {Def.DescFor(_upgraded)}";
        }
    }

    public CardRarity Rarity => Def != null ? Def.Rarity : CardRarity.Common;

    /// <summary>
    /// 기획서 Id 로 실행 중 카드를 만든다 (세이브를 불러올 때 카드 에셋을 찾지 못한 경우용, 그림 없음).
    /// Id 가 없는 카드면 null
    /// </summary>
    public static CardData CreateRuntime(string designId)
    {
        CardDef def = CardLibrary.Get(designId);
        if (def == null) return null;
        CardData c = CreateInstance<CardData>();
        c.name = designId;
        c._designId = designId;
        c._cardName = def.Name;
        c._cost = def.CostFor(false);
        c._description = def.Desc;
        c.hideFlags = HideFlags.DontSave;
        return c;
    }

    /// <summary>강화 버전 (런타임 사본, 같은 카드는 같은 사본을 돌려준다). 강화할 수 없으면 null</summary>
    public CardData GetUpgraded()
    {
        if (!CanUpgrade) return null;
        if (_upgradedCopy != null) return _upgradedCopy;
        CardData copy = CreateInstance<CardData>();
        copy.name = name + "+";
        copy._designId = _designId;
        copy._upgraded = true;
        copy._cardName = Def.Name + "+";
        copy._cost = Def.CostFor(true);
        copy._artwork = _artwork;
        copy._description = Def.UpDesc;
        copy._innate = _innate;
        copy._retain = _retain;
        copy._ethereal = _ethereal;
        copy.hideFlags = HideFlags.DontSave;
        _upgradedCopy = copy;
        return copy;
    }
}
