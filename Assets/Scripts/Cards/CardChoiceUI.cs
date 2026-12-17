using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 카드 한 장을 고르는 간단한 화면 (버리기, 뽑기 더미에서 가져오기, 강화할 카드 고르기).
/// 열려 있는 동안 이동·카드·턴 종료가 막힌다 (BattleTurnManager.CanAct).
/// </summary>
public class CardChoiceUI : MonoBehaviour
{
    private static CardChoiceUI _instance;

    private string _title;
    private List<CardData> _cards;
    private Action<CardData> _onPick;
    private bool _cancelable;
    private Vector2 _scroll;

    public static bool IsOpen => _instance != null && _instance._cards != null;

    /// <summary>선택 화면을 연다. cancelable 이면 '취소' 버튼이 생기고 onPick(null) 이 호출된다</summary>
    public static void Open(string title, List<CardData> cards, bool cancelable, Action<CardData> onPick)
    {
        if (cards == null || cards.Count == 0) return;
        if (_instance == null)
        {
            var go = new GameObject("Card Choice UI");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<CardChoiceUI>();
        }
        _instance._title = title;
        _instance._cards = new List<CardData>(cards);
        _instance._onPick = onPick;
        _instance._cancelable = cancelable;
        _instance._scroll = Vector2.zero;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    /// <summary>시연 모드: 열려 있으면 첫 카드를 고른다</summary>
    public static void ShowcasePickFirst()
    {
        if (_instance == null || _instance._cards == null) return;
        _instance.Close(_instance._cards.Count > 0 ? _instance._cards[0] : null);
    }

    private void Close(CardData picked)
    {
        Action<CardData> callback = _onPick;
        _cards = null;
        _onPick = null;
        callback?.Invoke(picked);
    }

    private void OnGUI()
    {
        if (_cards == null) return;
        Matrix4x4 previous = GameGUI.Begin();
        try
        {
            GUI.depth = -100;
            float height = 60f + 56f + _cards.Count * 140f + (_cancelable ? 90f : 10f);
            height = Mathf.Min(height, GameGUI.VirtualSize.y - 80f);
            GUILayout.BeginArea(GameGUI.CenterRect(980f, height), GameGUI.Panel);
            GUILayout.Label(_title, GameGUI.Title, GUILayout.Height(56));
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            for (int i = 0; i < _cards.Count; i++)
            {
                CardData card = _cards[i];
                if (card == null) continue;
                if (GameGUI.CardButtonWithTips(GameGUI.CardText(card), card, GUILayout.Height(120f)))
                {
                    GUILayout.EndScrollView();
                    GUILayout.EndArea();
                    Close(card);
                    return;
                }
            }
            GUILayout.EndScrollView();
            if (_cancelable && GUILayout.Button("취소", GameGUI.Button, GUILayout.Height(64)))
            {
                GUILayout.EndArea();
                Close(null);
                return;
            }
            GUILayout.EndArea();
        }
        finally
        {
            GameGUI.End(previous);
        }
    }
}
