using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>덱 구성 한 줄: 어떤 카드를 몇 장</summary>
[Serializable]
public class DeckEntry
{
    public CardData card;
    [Min(1)] public int count = 1;
}

/// <summary>
/// 덱(뽑을 카드 더미)과 버린 카드 더미를 관리한다. 두 더미 모두 Stack 으로 구현한다.
/// - 덱: 섞은 뒤 Push 로 쌓고, 뽑을 때는 맨 위에서 Pop (후입선출)
/// - 버린 카드: 버릴 때 Push, 다시 섞을 때 전부 꺼내 섞은 뒤 덱에 Push
/// - 플레이어 턴 시작: 덱에서 Draw Per Turn 장 뽑아 패에 추가 (덱이 비면 버린 카드를 섞어 덱으로)
/// - 카드 사용: 바로 버린 카드 더미로 (소멸·파워 카드는 이번 전투에서만 빠짐)
/// - 턴 종료: 보존하지 않은 손패를 버린 카드 더미로
/// - 소멸 카드와 미사용 휘발성 카드는 이번 전투에서만 빠진다 (판 전체 덱에는 그대로 남음)
/// - 전투 시작: GameManager 의 덱(판 전체에서 유지되는 덱)으로 다시 만들고 섞음
///   → 보상/상점에서 GameManager.AddCard / RemoveCard 한 결과가 다음 전투부터 반영된다
/// - 전투 종료: 손패·버린 카드·소멸 카드를 전부 덱으로 되돌린다 (덱 = 지금 가진 모든 카드)
/// - 전투 밖에서 GameManager 의 덱이 바뀌면(보상·상점·보물방) 바로 덱 더미에 반영한다
/// 씬의 CardSystem 오브젝트에 붙어 있다.
/// </summary>
public class DeckManager : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private BattleTurnManager _battle;
    [SerializeField] private HandUI _hand;

    [Header("덱")]
    [Tooltip("시작 덱 구성 (카드 + 장수)")]
    [SerializeField] private List<DeckEntry> _startingDeck = new List<DeckEntry>();
    [Min(0)][SerializeField] private int _drawPerTurn = 5;

    [Header("UI (오른쪽 덱 / 버린 카드)")]
    [SerializeField] private CardPileView _drawPileView;
    [SerializeField] private CardPileView _discardPileView;

    private readonly Stack<CardData> _drawPile = new Stack<CardData>();
    private readonly Stack<CardData> _discardPile = new Stack<CardData>();
    private readonly List<CardData> _handCards = new List<CardData>();

    private readonly List<CardData> _exhausted = new List<CardData>();
    private readonly List<CardData> _resolving = new List<CardData>();
    private readonly List<CardData> _generated = new List<CardData>();
    private bool _openingHand;

    public int DrawPileCount => _drawPile.Count;
    public int DiscardPileCount => _discardPile.Count;

    /// <summary>지금 손에 든 카드 (CardData 목록)</summary>
    public IReadOnlyList<CardData> HandCards => _handCards;

    /// <summary>이번 전투에서 소멸한 카드</summary>
    public IReadOnlyList<CardData> ExhaustedCards => _exhausted;

    /// <summary>덱 맨 위 카드 (비었으면 null). 뽑지 않고 확인만 한다</summary>
    public CardData PeekDrawPile() => _drawPile.Count > 0 ? _drawPile.Peek() : null;

    /// <summary>버린 카드 더미 맨 위 카드 (마지막으로 버린 카드, 비었으면 null)</summary>
    public CardData PeekDiscardPile() => _discardPile.Count > 0 ? _discardPile.Peek() : null;

    /// <summary>덱의 카드를 result 에 복사한다 (덱은 그대로, 목록 창에서 쓴다)</summary>
    public void CopyDrawPile(List<CardData> result)
    {
        result.AddRange(_drawPile);
    }

    /// <summary>버린 카드를 result 에 복사한다 (더미는 그대로)</summary>
    public void CopyDiscardPile(List<CardData> result)
    {
        result.AddRange(_discardPile);
    }

    /// <summary>덱 / 버린 카드 장수가 바뀌었을 때</summary>
    public event Action PilesChanged;

    private void Awake()
    {
        BuildStartingDeck();
    }

    private void OnEnable()
    {
        if (_battle != null)
        {
            _battle.CombatStarted += OnCombatStarted;
            _battle.PlayerTurnStarted += OnPlayerTurnStarted;
            _battle.PlayerTurnEnded += OnPlayerTurnEnded;
            _battle.CombatEnded += OnCombatEnded;
        }
        else Debug.LogWarning("DeckManager: Battle Turn Manager 가 연결되지 않았습니다.", this);

        if (_hand != null)
        {
            _hand.CardAdded += OnCardAdded;
            _hand.CardUseStarted += OnCardUseStarted;
        }
        else Debug.LogWarning("DeckManager: Hand 가 연결되지 않았습니다.", this);

        GameManager.Instance.DeckChanged += OnMasterDeckChanged;

        RefreshUI();
    }

    private void OnDisable()
    {
        if (GameManager.HasInstance) GameManager.Instance.DeckChanged -= OnMasterDeckChanged;

        if (_battle != null)
        {
            _battle.CombatStarted -= OnCombatStarted;
            _battle.PlayerTurnStarted -= OnPlayerTurnStarted;
            _battle.PlayerTurnEnded -= OnPlayerTurnEnded;
            _battle.CombatEnded -= OnCombatEnded;
        }

        if (_hand != null)
        {
            _hand.CardAdded -= OnCardAdded;
            _hand.CardUseStarted -= OnCardUseStarted;
        }
    }

    // ───────────────────────── 덱 구성 ─────────────────────────

    private void BuildStartingDeck()
    {
        // GameManager 에 덱이 없으면 여기 시작 덱을 넣어 둔다 (처음 시작할 때만)
        GameManager.Instance.SeedDeckIfEmpty(_startingDeck);
        RebuildFromMasterDeck();
    }

    /// <summary>패, 덱, 버린 카드를 비우고 GameManager 의 덱으로 다시 만든다</summary>
    public void RebuildFromMasterDeck()
    {
        _drawPile.Clear();
        _discardPile.Clear();
        _exhausted.Clear();
        _resolving.Clear();
        _generated.Clear();
        _handCards.Clear();
        if (_hand != null) _hand.ClearHand();

        var cards = new List<CardData>(GameManager.Instance.Deck);
        PushShuffled(cards);
        RefreshUI();
    }

    private void OnCombatStarted(DungeonRoom room)
    {
        // 전투마다 판 전체 덱에서 새로 시작 (보상으로 얻은 카드 반영)
        RebuildFromMasterDeck();
        _openingHand = true;
    }

    // ───────────────────────── 턴 / 전투 ─────────────────────────

    private void OnPlayerTurnStarted()
    {
        int count = _drawPerTurn + RelicEffects.BonusDraw; // 보스 유물 '광인의 눈': +2장
        if (_openingHand)
        {
            _openingHand = false;
            var remaining = new Stack<CardData>();
            while (_drawPile.Count > 0)
            {
                CardData card = _drawPile.Pop();
                if (card.Innate && _hand != null && _hand.AddCard(card) != null)
                    count--;
                else
                    remaining.Push(card);
            }
            while (remaining.Count > 0) _drawPile.Push(remaining.Pop());
        }
        Draw(count);
    }

    private void OnPlayerTurnEnded()
    {
        if (RelicEffects.KeepsHand) KeepHand(); // 보스 유물 '봉인된 손'
        else DiscardHand();
    }

    /// <summary>봉인된 손: 턴이 끝나도 손패를 버리지 않는다 (휘발성 카드는 그대로 소멸)</summary>
    private void KeepHand()
    {
        FlushPlayed();
        List<CardData> ethereal = _handCards.FindAll(card => card != null && card.Ethereal);
        foreach (CardData card in ethereal)
        {
            _handCards.Remove(card);
            Exhaust(card);
            if (_hand != null) _hand.RemoveCard(card);
        }
        RefreshUI();
    }

    private void OnCombatEnded(DungeonRoom room)
    {
        // 전투가 끝나면 버린 카드·손패·소멸 카드까지 전부 덱으로 되돌린다
        RebuildFromMasterDeck();
    }

    /// <summary>보상·상점 등으로 판 전체 덱이 바뀌었을 때: 전투 중이 아니면 덱 더미를 바로 다시 만든다</summary>
    private void OnMasterDeckChanged()
    {
        if (_battle != null && _battle.IsInCombat) return; // 전투 중에는 다음 전투부터 반영
        RebuildFromMasterDeck();
    }

    // ───────────────────────── 뽑기 / 버리기 ─────────────────────────

    /// <summary>덱에서 count 장 뽑아 패에 추가한다. 덱이 비면 버린 카드를 섞어 덱으로 만든다</summary>
    public void Draw(int count)
    {
        if (_hand == null) return;

        for (int i = 0; i < count; i++)
        {
            if (_drawPile.Count == 0)
            {
                if (_discardPile.Count == 0) break; // 뽑을 카드가 전혀 없음
                ReshuffleDiscardIntoDraw();
            }

            CardData card = _drawPile.Pop(); // 맨 위에서 한 장

            // 보스 유물 '광인의 눈': 뽑을 때마다 코스트 0~3 무작위
            if (RelicEffects.RandomizesDrawnCost && card != null)
                card = card.CreateCostVariant(UnityEngine.Random.Range(0, RelicEffects.MadEyeMaxCost + 1));

            // 패가 가득 차서 못 받으면 바로 버린 카드로
            if (_hand.AddCard(card) == null)
                _discardPile.Push(card);
        }

        RefreshUI();
    }

    /// <summary>남은 패를 전부 버린 카드 더미로 보낸다</summary>
    public void DiscardHand()
    {
        FlushPlayed();
        foreach (CardData card in _handCards)
        {
            if (card.Ethereal) Exhaust(card);
            else if (!card.Retain) _discardPile.Push(card);
        }
        _handCards.RemoveAll(card => !card.Retain || card.Ethereal);
        if (_hand != null) _hand.RemoveUnretainedCards();
        RefreshUI();
    }

    public void GainToHand(CardData card)
    {
        if (card == null || _hand == null) return;
        _generated.Add(card);
        if (_hand.AddCard(card) == null) _discardPile.Push(card);
        RefreshUI();
    }

    public void ShuffleHandIntoDraw()
    {
        int count = _handCards.Count;
        var cards = new List<CardData>(_drawPile);
        cards.AddRange(_handCards);
        _drawPile.Clear();
        _handCards.Clear();
        _hand.ClearHand();
        PushShuffled(cards);
        Draw(count);
    }

    private void OnCardAdded(CardData card)
    {
        if (card != null) _handCards.Add(card);
    }

    private void OnCardUseStarted(CardData card)
    {
        if (card == null) return;
        _handCards.Remove(card);
        if (card.RemovedAfterPlay) Exhaust(card);
        else _resolving.Add(card); // 효과가 끝난 뒤 버린 카드로 (자기 자신을 다시 뽑지 않게)
        RefreshUI();
    }

    /// <summary>사용 중이던 카드를 버린 카드 더미로 보낸다 (CardEffectRunner 가 효과 실행 뒤 호출)</summary>
    public void FlushPlayed()
    {
        if (_resolving.Count == 0) return;
        foreach (CardData card in _resolving) _discardPile.Push(card);
        _resolving.Clear();
        RefreshUI();
    }

    /// <summary>이번 전투에서만 뺀다 (판 전체 덱은 그대로). 전투 중 생긴 카드는 그냥 사라진다</summary>
    private void Exhaust(CardData card)
    {
        if (!_generated.Remove(card)) _exhausted.Add(card);
    }

    /// <summary>손패의 카드 한 장을 버린 카드 더미로 (금 냄새, 도주 본능)</summary>
    public bool DiscardFromHand(CardData card)
    {
        if (card == null || !_handCards.Remove(card)) return false;
        if (_hand != null) _hand.RemoveCard(card);
        _discardPile.Push(card);
        RefreshUI();
        return true;
    }

    /// <summary>뽑기 더미에서 그 카드를 꺼내 손으로 (도굴꾼의 직감)</summary>
    public bool TakeFromDrawPile(CardData card)
    {
        if (card == null || _hand == null) return false;
        var rest = new List<CardData>(_drawPile);
        if (!rest.Remove(card)) return false;
        _drawPile.Clear();
        for (int i = rest.Count - 1; i >= 0; i--) _drawPile.Push(rest[i]);
        if (_hand.AddCard(card) == null) _discardPile.Push(card);
        RefreshUI();
        return true;
    }

    // ───────────────────────── 기타 ─────────────────────────

    /// <summary>버린 카드 더미를 전부 꺼내 섞은 뒤 덱에 쌓는다</summary>
    private void ReshuffleDiscardIntoDraw()
    {
        var cards = new List<CardData>(_discardPile.Count);
        while (_discardPile.Count > 0) cards.Add(_discardPile.Pop());
        PushShuffled(cards);
    }

    /// <summary>카드 목록을 섞어서 덱(Stack)에 차례로 Push 한다</summary>
    private void PushShuffled(List<CardData> cards)
    {
        Shuffle(cards);
        foreach (CardData card in cards) _drawPile.Push(card);
    }

    private static void Shuffle(List<CardData> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void RefreshUI()
    {
        if (_drawPileView != null) _drawPileView.SetCount(_drawPile.Count);
        if (_discardPileView != null) _discardPileView.SetCount(_discardPile.Count);
        PilesChanged?.Invoke();
    }
}
