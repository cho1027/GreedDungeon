using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "누가 나를 때리는지" 표시. 씬에 둘 필요 없다 (게임 시작 시 스스로 만들어진다).
///  - 예고한 공격 범위에 플레이어가 들어 있는 적마다: 적 옆에 행동 순서 번호(①②…) + 적 → 플레이어로 이어지는 붉은 점선
///  - 화면 오른쪽에 목록: "1  망자의 병사  6" … 합계 / 방어도 / 실제로 받을 피해
///  - 적 턴: 지금 행동하는 적 발밑에 고리 표시 + 목록에서 ▶, 맞으면 플레이어 위에 "○○의 공격"
/// 보스 유물 '눈먼 투구'를 가졌으면 (예고가 안 보이므로) 표시하지 않는다.
/// </summary>
public class EnemyThreatDisplay : MonoBehaviour
{
    private static readonly Color LineColor = new Color(1f, 0.18f, 0.12f, 0.85f);
    private static readonly Color BadgeColor = new Color(0.55f, 0.04f, 0.04f, 0.95f);
    private static readonly Color ActingColor = new Color(1f, 0.75f, 0.3f, 0.9f);
    private static readonly Color PanelColor = new Color(0.07f, 0.03f, 0.03f, 0.85f);
    // 패널 위치: 1920x1080 기준, 화면 가운데에서의 거리. 오른쪽 위 지도(가운데 x 752, 너비 370, 아래 끝 y 165) 바로 아래
    private static readonly Vector2 PanelTopCenter = new Vector2(752f, 157f);
    private const float PanelWidth = 370f;
    private static readonly Color TextColor = new Color(1f, 0.9f, 0.78f);
    private static readonly Color DimText = new Color(0.65f, 0.56f, 0.5f);
    private static readonly Color DangerText = new Color(1f, 0.45f, 0.38f);

    private static EnemyThreatDisplay _instance;
    private static Sprite _square, _circle, _ring;

    private BattleTurnManager _battle;
    private PlayerHealth _playerHealth;
    private readonly List<EnemyController> _enemies = new List<EnemyController>();
    private readonly List<Threat> _threats = new List<Threat>();
    private readonly HashSet<EnemyController> _acted = new HashSet<EnemyController>();
    private EnemyController _actingNow;

    private sealed class Threat
    {
        public EnemyController Enemy;
        public int Order;
        public int Damage;
        public string Label;
    }

    // 월드 표시 (풀)
    private Transform _root;
    private readonly List<SpriteRenderer> _dashes = new List<SpriteRenderer>();
    private readonly List<SpriteRenderer> _badges = new List<SpriteRenderer>();
    private readonly List<TextMeshPro> _badgeTexts = new List<TextMeshPro>();
    private SpriteRenderer _actingRing;

    // 화면 목록
    private Font _font;
    private GameObject _panel;
    private RectTransform _panelRect;
    private Text _title, _list, _footer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;
        var go = new GameObject("Enemy Threat Display");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<EnemyThreatDisplay>();
    }

    private void Awake()
    {
        _root = new GameObject("Threat Markers").transform;
        _root.SetParent(transform, false);
        BuildPanel();
    }

    private void OnDestroy()
    {
        Unbind();
        if (_instance == this) _instance = null;
    }

    // ───────────────────────── 연결 ─────────────────────────

    private void Bind(BattleTurnManager battle)
    {
        _battle = battle;
        _battle.EnemyTurnStarted += OnEnemyTurnStarted;
        _battle.EnemyActorTurnStarting += OnEnemyActorStarting;
        _battle.EnemyActorTurnEnded += OnEnemyActorEnded;
        _battle.PlayerTurnStarted += OnPlayerTurnStarted;
        _playerHealth = battle.PlayerHealth;
        if (_playerHealth != null) _playerHealth.Damaged += OnPlayerDamaged;
    }

    private void Unbind()
    {
        if (_battle != null)
        {
            _battle.EnemyTurnStarted -= OnEnemyTurnStarted;
            _battle.EnemyActorTurnStarting -= OnEnemyActorStarting;
            _battle.EnemyActorTurnEnded -= OnEnemyActorEnded;
            _battle.PlayerTurnStarted -= OnPlayerTurnStarted;
        }
        if (_playerHealth != null) _playerHealth.Damaged -= OnPlayerDamaged;
        _battle = null; _playerHealth = null;
    }

    private void OnEnemyTurnStarted() { _acted.Clear(); _actingNow = null; }
    private void OnPlayerTurnStarted() { _acted.Clear(); _actingNow = null; }

    private void OnEnemyActorStarting(GameObject enemy)
    {
        _actingNow = enemy != null ? enemy.GetComponentInChildren<EnemyController>() : null;
    }

    private void OnEnemyActorEnded(GameObject enemy)
    {
        EnemyController ec = enemy != null ? enemy.GetComponentInChildren<EnemyController>() : null;
        if (ec != null) _acted.Add(ec);
        if (_actingNow == ec) _actingNow = null;
    }

    // 맞으면 플레이어 머리 위에 누가 때렸는지
    private void OnPlayerDamaged(DamageInfo info, DamageResult result)
    {
        if (info.Source == null || GameFx.Instance == null || _battle == null || _battle.Player == null) return;
        EnemyController ec = info.Source.GetComponentInChildren<EnemyController>();
        if (ec == null) ec = info.Source.GetComponentInParent<EnemyController>();
        if (ec == null) return;
        float cell = Cell;
        GameFx.Instance.Text(_battle.Player.transform.position + Vector3.up * 1.15f * cell, $"{ec.DisplayName}의 공격", TextColor, 0.6f);
    }

    // ───────────────────────── 매 프레임 ─────────────────────────

    private void LateUpdate()
    {
        if (_battle == null)
        {
            BattleTurnManager battle = FindFirstObjectByType<BattleTurnManager>();
            if (battle != null) Bind(battle);
        }

        CollectThreats();
        DrawWorld();
        DrawPanel();
    }

    private float Cell => _battle != null && _battle.CurrentRoom != null ? _battle.CurrentRoom.Grid.WorldCellSize : 1f;

    private void CollectThreats()
    {
        _threats.Clear();
        _enemies.Clear();
        if (_battle == null || !_battle.IsInCombat || _battle.CurrentRoom == null || _battle.Player == null) return;
        if (_battle.IsPlayerDead || RelicEffects.HidesEnemyIntent) return;

        // 적이 행동하는 순서 = 방에 놓인 순서 (BattleTurnManager 와 같다)
        IReadOnlyList<SpawnedEntity> spawned = _battle.CurrentRoom.Spawned;
        for (int i = 0; i < spawned.Count; i++)
        {
            SpawnedEntity s = spawned[i];
            if (s == null || s.Entry == null || s.Entry.kind != RoomSpawnKind.Monster || s.Object == null) continue;
            EnemyController ec = s.Object.GetComponentInChildren<EnemyController>();
            if (ec != null && ec.IsAlive) _enemies.Add(ec);
        }

        Vector2Int playerCell = _battle.Player.Cell;
        int order = 0;
        foreach (EnemyController ec in _enemies)
        {
            order++;
            if (!ec.IsIntentVisible) continue;
            EnemyIntent intent = ec.CurrentIntent;
            if (intent.Cells.Count == 0 || !intent.Cells.Contains(playerCell)) continue;
            int damage = DamageOf(intent);
            if (damage <= 0) continue;
            _threats.Add(new Threat
            {
                Enemy = ec,
                Order = order,
                Damage = damage,
                Label = !string.IsNullOrEmpty(intent.ValueLabel) ? intent.ValueLabel : damage.ToString()
            });
        }
        // 번호는 1부터 다시 매긴다 (때리는 적끼리의 순서)
        for (int i = 0; i < _threats.Count; i++) _threats[i].Order = i + 1;
    }

    private static readonly Regex Multi = new Regex(@"(\d+)\s*[xX×]\s*(\d+)");

    private static int DamageOf(EnemyIntent intent)
    {
        if (!string.IsNullOrEmpty(intent.ValueLabel))
        {
            Match m = Multi.Match(intent.ValueLabel);
            if (m.Success) return int.Parse(m.Groups[1].Value) * int.Parse(m.Groups[2].Value);
        }
        return intent.Value;
    }

    // ───────────────────────── 월드 표시 ─────────────────────────

    private void DrawWorld()
    {
        int dashUsed = 0, badgeUsed = 0;
        float cell = Cell;
        float time = Time.unscaledTime;

        if (_battle != null && _battle.Player != null)
        {
            Vector3 to = _battle.Player.transform.position;
            foreach (Threat t in _threats)
            {
                Vector3 from = t.Enemy.transform.position;
                Vector3 d = to - from; d.z = 0f;
                float len = d.magnitude;
                if (len > 0.01f)
                {
                    Vector3 dir = d / len;
                    float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                    float dash = 0.22f * cell, gap = 0.14f * cell, step = dash + gap;
                    float start = 0.35f * cell, end = len - 0.35f * cell;
                    float offset = (time * 1.2f * cell) % step; // 플레이어 쪽으로 흐른다
                    for (float s = start + offset - step; s < end; s += step)
                    {
                        float a = Mathf.Max(s, start), b = Mathf.Min(s + dash, end);
                        if (b <= a) continue;
                        SpriteRenderer sr = Dash(dashUsed++);
                        Vector3 mid = from + dir * ((a + b) * 0.5f);
                        sr.transform.position = new Vector3(mid.x, mid.y, from.z - 0.05f);
                        sr.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                        sr.transform.localScale = new Vector3(b - a, 0.07f * cell, 1f);
                        sr.color = LineColor;
                        sr.enabled = true;
                    }
                }

                // 순서 번호
                SpriteRenderer badge = Badge(badgeUsed, out TextMeshPro text);
                Vector3 bp = from + new Vector3(-0.38f, 0.42f, 0f) * cell;
                badge.transform.position = new Vector3(bp.x, bp.y, from.z - 0.1f);
                badge.transform.localScale = Vector3.one * 0.36f * cell;
                badge.enabled = true;
                text.transform.position = new Vector3(bp.x, bp.y, from.z - 0.12f);
                text.fontSize = 3.2f * cell;
                text.text = t.Order.ToString();
                text.enabled = true;
                badgeUsed++;
            }
        }

        for (int i = dashUsed; i < _dashes.Count; i++) _dashes[i].enabled = false;
        for (int i = badgeUsed; i < _badges.Count; i++) { _badges[i].enabled = false; _badgeTexts[i].enabled = false; }

        // 지금 행동 중인 적 발밑 고리
        if (_actingRing == null)
        {
            _actingRing = NewRenderer("Acting Ring", Ring, 140);
        }
        bool showRing = _actingNow != null && _actingNow.IsAlive && _battle != null && _battle.IsInCombat;
        _actingRing.enabled = showRing;
        if (showRing)
        {
            Vector3 p = _actingNow.transform.position;
            float pulse = 1f + 0.08f * Mathf.Sin(time * 9f);
            _actingRing.transform.position = new Vector3(p.x, p.y - 0.05f * cell, p.z + 0.01f);
            _actingRing.transform.localScale = Vector3.one * 1.05f * cell * pulse;
            _actingRing.color = ActingColor;
        }
    }

    private SpriteRenderer Dash(int i)
    {
        while (_dashes.Count <= i) _dashes.Add(NewRenderer("Threat Line", Square, 150));
        return _dashes[i];
    }

    private SpriteRenderer Badge(int i, out TextMeshPro text)
    {
        while (_badges.Count <= i)
        {
            SpriteRenderer sr = NewRenderer("Threat Badge", Circle, 270);
            sr.color = BadgeColor;
            _badges.Add(sr);
            var go = new GameObject("Threat Number");
            go.transform.SetParent(_root, false);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(2f, 1f);
            tmp.sortingOrder = 271;
            _badgeTexts.Add(tmp);
        }
        text = _badgeTexts[i];
        return _badges[i];
    }

    private SpriteRenderer NewRenderer(string name, Sprite sprite, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(_root, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        sr.enabled = false;
        return sr;
    }

    private static Sprite Square
    {
        get
        {
            if (_square != null) return _square;
            var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point };
            var px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            tex.SetPixels(px); tex.Apply();
            _square = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            return _square;
        }
    }

    private static Sprite Circle => _circle != null ? _circle : (_circle = MakeDisc(64, 0f, 1f));
    private static Sprite Ring => _ring != null ? _ring : (_ring = MakeDisc(64, 0.82f, 1f));

    private static Sprite MakeDisc(int size, float inner, float outer)
    {
        var tex = new Texture2D(size, size) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color[size * size];
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
            float a = Mathf.Clamp01((outer - r) * c * 0.5f) * (inner > 0f ? Mathf.Clamp01((r - inner) * c * 0.5f) : 1f);
            px[y * size + x] = new Color(1f, 1f, 1f, a);
        }
        tex.SetPixels(px); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    // ───────────────────────── 화면 목록 ─────────────────────────

    private void BuildPanel()
    {
        try { _font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 32); }
        catch { _font = null; }
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvasGo = new GameObject("Threat Panel Canvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250; // 특수방·상점 화면(300)·설정(1000) 아래
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0f; // 게임 화면 Canvas 와 같은 기준 (지도 바로 아래에 붙이기 위해)

        // 오른쪽 위 지도(가운데 기준 x 752, 아래 끝 y 165) 바로 아래에 붙인다
        _panel = new GameObject("Threat Panel", typeof(RectTransform));
        _panelRect = (RectTransform)_panel.transform;
        _panelRect.SetParent(canvasGo.transform, false);
        _panelRect.anchorMin = _panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        _panelRect.pivot = new Vector2(0.5f, 1f);
        _panelRect.anchoredPosition = PanelTopCenter;
        var bg = _panel.AddComponent<Image>();
        bg.color = PanelColor;
        bg.raycastTarget = false;

        _title = Label("Title", 21, DangerText, FontStyle.Bold);
        _list = Label("List", 19, TextColor, FontStyle.Normal);
        _footer = Label("Footer", 18, TextColor, FontStyle.Normal);
        _panel.SetActive(false);
    }

    private Text Label(string name, int size, Color color, FontStyle style)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(_panel.transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f); rect.anchorMax = new Vector2(1f, 1f); rect.pivot = new Vector2(0.5f, 1f);
        var t = go.AddComponent<Text>();
        t.font = _font; t.fontSize = size; t.color = color; t.fontStyle = style;
        t.alignment = TextAnchor.UpperLeft; t.raycastTarget = false; t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    private void DrawPanel()
    {
        bool show = _threats.Count > 0;
        if (_panel.activeSelf != show) _panel.SetActive(show);
        if (!show) return;

        int total = 0;
        var sb = new System.Text.StringBuilder();
        foreach (Threat t in _threats)
        {
            total += t.Damage;
            bool acting = t.Enemy == _actingNow;
            bool nextTurn = _acted.Contains(t.Enemy); // 이번 적 턴에 이미 행동하고 다시 예고한 적
            string mark = acting ? "<color=#FFC04D>▶</color> " : "   ";
            string tail = nextTurn ? "  <color=#9C8F80>(다음 턴)</color>" : "";
            sb.Append(mark).Append(t.Order).Append(". ").Append(t.Enemy.DisplayName)
              .Append("  <color=#FF6A5C><b>").Append(t.Label).Append("</b></color>").Append(tail).Append('\n');
        }

        int shield = _battle != null && _battle.PlayerShield != null ? _battle.PlayerShield.Amount : 0;
        int taken = Mathf.Max(0, total - shield);

        _title.text = _threats.Count >= 2 ? $"!  {_threats.Count}명이 당신을 노린다" : "!  당신을 노리는 공격";
        _list.text = sb.ToString().TrimEnd('\n');
        _footer.text = shield > 0
            ? $"합계 {total}  ·  방어도 {shield}  →  <color=#FF6A5C><b>받는 피해 {taken}</b></color>"
            : $"합계 <color=#FF6A5C><b>{total}</b></color> 피해";

        // 크기 맞추기
        const float pad = 14f, lineH = 26f;
        float listH = _threats.Count * lineH;
        float width = PanelWidth;
        float y = -pad;
        Place(_title, ref y, 28f, pad);
        Place(_list, ref y, listH, pad);
        y -= 4f;
        Place(_footer, ref y, 26f, pad);
        _panelRect.sizeDelta = new Vector2(width, -y + pad);
    }

    private static void Place(Text t, ref float y, float height, float pad)
    {
        var r = t.rectTransform;
        r.offsetMin = new Vector2(pad, 0f); r.offsetMax = new Vector2(-pad, 0f);
        r.anchoredPosition = new Vector2(0f, y);
        r.sizeDelta = new Vector2(-pad * 2f, height);
        t.lineSpacing = 1.15f;
        y -= height + 4f;
    }
}
