using System.Collections.Generic;
using System.Text;

/// <summary>
/// 우리 게임 고유 용어 사전 (기세, 고립, 버티기 ...).
/// - MarkupTMP(text): TextMeshPro 글에서 용어에 밑줄 + 링크를 건다 → KeywordLinkHover 가 마우스를 올리면 설명을 띄운다
/// - MarkupIMGUI(text): IMGUI(보상/상점 창) 글에서 용어에 색을 입힌다 (IMGUI 는 밑줄을 지원하지 않음)
/// - FindIn(text): 글에 들어 있는 용어 목록 (카드 버튼에 마우스를 올렸을 때 한꺼번에 설명)
/// 용어를 추가/수정하려면 아래 Entries 만 고치면 된다.
/// </summary>
public static class KeywordGlossary
{
    public const string LinkPrefix = "kw:";

    public sealed class Entry
    {
        public string Term;
        public string Description;
        public string[] Aliases;
    }

    // 긴 말부터 찾아야 하므로("피 표식" 이 "표식" 보다 먼저) 순서는 상관없이 아래에서 정렬한다
    private static readonly Entry[] Entries =
    {
        E("기세", "이동한 칸 수만큼 쌓인다. 턴이 끝나면 절반으로 줄어든다. 기세를 소모해 피해를 키우는 카드가 있다."),
        E("고립", "범위 공격에 맞은 적이 딱 1명일 때 발동하는 추가 효과."),
        E("버티기", "이번 턴에 이동하지 않았을 때 발동하는 추가 효과."),
        E("밀치기", "대상을 카드를 쓴 방향으로 N칸 민다. 벽·장애물·다른 적에 막히면 충돌한다."),
        E("당기기", "대상을 플레이어 쪽으로 N칸 끌어온다. 막히면 충돌한다."),
        E("충돌", "밀리거나 당겨지다 막히면 밀린 적과 부딪힌 적이 각각 고정 피해 3을 받는다 (힘·취약 적용 안 됨)."),
        E("돌진", "놓은 방향으로 최대 N칸 곧게 이동하고, 막히면 그 앞에서 멈춘다. 이동이라 기세도 쌓인다."),
        E("함정", "빈 칸에 설치한다. 적이 그 칸에 들어오면 (밀리거나 당겨져도) 발동한다."),
        E("피 표식", "2턴 동안 이 적에게 공격 1타마다 피해 +1. 표식을 활용하는 카드가 있다.", "표식"),
        E("출혈", "적 턴이 시작될 때마다 수치만큼 피해를 받고 1 줄어든다. 그 사이 이동했으면 피해 2배."),
        E("취약", "받는 공격 피해 +50%. 턴이 끝날 때마다 1 줄어든다."),
        E("약화", "주는 공격 피해 -25%. 턴이 끝날 때마다 1 줄어든다."),
        E("속박", "이동할 수 없다. 방향 전환과 공격은 할 수 있다."),
        E("힘", "공격 1타마다 피해 +힘. '이번 턴' 힘은 턴이 끝나면 사라진다."),
        E("방어도", "받는 피해를 체력보다 먼저 막아 준다. 보통 다음 내 턴이 시작되면 사라진다."),
        E("소멸", "사용하면 이번 전투 동안 덱에서 빠진다. 전투가 끝나면 다시 덱으로 돌아온다."),
        E("파워", "사용하면 이번 전투가 끝날 때까지 효과가 계속된다. 쓴 카드는 이번 전투 동안 덱에서 빠진다."),
        E("행동 자원", "카드 사용과 이동에 쓰는 자원. 매 턴 다시 채워진다."),
        E("근접", "상하좌우로 바로 붙은 칸의 적 1명을 대상으로 한다."),
        E("상태이상", "취약·약화·속박·출혈·피 표식을 통틀어 부르는 말."),
        E("부패", "턴이 끝날 때 수치만큼 피해를 받는다 (방어도 무시). 부패를 거는 공격을 방어도로 전부 막으면 걸리지 않는다."),
        E("광폭화", "공격 피해가 수치만큼 늘어난다."),
        E("점착", "이동에 필요한 행동 자원이 1 늘어난다. 중복되지 않는다."),
        E("기생 표식", "내 턴이 끝날 때마다 수치만큼 피해를 받는다. 방어도로 막을 수 없고 중복되지 않는다."),
        E("산성 지대", "이 칸에서 턴을 끝내면 피해 2. 여러 지대 위에 있어도 한 번만 들어간다."),
        E("혈액 지대", "이 칸에서 턴을 끝내면 피해 2. 피구더기가 이 위에 있으면 일부 공격이 강해진다."),
    };

    private static Entry E(string term, string desc, params string[] aliases) =>
        new Entry { Term = term, Description = desc, Aliases = aliases };

    private static List<KeyValuePair<string, Entry>> _patterns; // (찾을 글자, 용어) 긴 것부터
    private static Dictionary<string, Entry> _byTerm;

    private static void Build()
    {
        if (_patterns != null) return;
        _patterns = new List<KeyValuePair<string, Entry>>();
        _byTerm = new Dictionary<string, Entry>();
        foreach (Entry e in Entries)
        {
            _byTerm[e.Term] = e;
            _patterns.Add(new KeyValuePair<string, Entry>(e.Term, e));
            foreach (string a in e.Aliases) _patterns.Add(new KeyValuePair<string, Entry>(a, e));
        }
        _patterns.Sort((a, b) => b.Key.Length.CompareTo(a.Key.Length));
    }

    /// <summary>용어 설명 (없으면 null)</summary>
    public static Entry Get(string term)
    {
        Build();
        if (string.IsNullOrEmpty(term)) return null;
        if (term.StartsWith(LinkPrefix)) term = term.Substring(LinkPrefix.Length);
        return _byTerm.TryGetValue(term, out Entry e) ? e : null;
    }

    /// <summary>TextMeshPro 용: 용어에 밑줄과 링크를 건다</summary>
    public static string MarkupTMP(string text) =>
        Markup(text, (shown, e) => $"<link=\"{LinkPrefix}{e.Term}\"><u>{shown}</u></link>");

    /// <summary>IMGUI 용: 용어에 색을 입힌다 (IMGUI 는 밑줄 미지원)</summary>
    public static string MarkupIMGUI(string text) =>
        Markup(text, (shown, e) => $"<color=#f0c87a>{shown}</color>");

    /// <summary>글에 들어 있는 용어 (중복 없이, 나온 순서대로)</summary>
    public static List<Entry> FindIn(string text)
    {
        var result = new List<Entry>();
        Markup(text, (shown, e) => { if (!result.Contains(e)) result.Add(e); return shown; });
        return result;
    }

    private static string Markup(string text, System.Func<string, Entry, string> wrap)
    {
        if (string.IsNullOrEmpty(text)) return text;
        Build();

        var sb = new StringBuilder(text.Length + 32);
        int i = 0;
        while (i < text.Length)
        {
            char c = text[i];

            // 이미 있는 서식 태그(<b>, <size=..> 등)는 건드리지 않고 그대로 복사
            if (c == '<')
            {
                int close = text.IndexOf('>', i);
                if (close > i)
                {
                    sb.Append(text, i, close - i + 1);
                    i = close + 1;
                    continue;
                }
            }

            bool matched = false;
            foreach (var p in _patterns)
            {
                string key = p.Key;
                if (i + key.Length > text.Length || string.CompareOrdinal(text, i, key, 0, key.Length) != 0) continue;
                sb.Append(wrap(key, p.Value));
                i += key.Length;
                matched = true;
                break;
            }
            if (matched) continue;

            sb.Append(c);
            i++;
        }
        return sb.ToString();
    }
}
