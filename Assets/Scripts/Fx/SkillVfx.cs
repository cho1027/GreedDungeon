using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 카드 이름 / 적 행동 이름에 맞춘 사용 이펙트. 씬에 둘 필요 없다 (게임 시작 시 스스로 만들어지고 전투에 연결된다).
///  - 카드 85종: 카드가 효과를 낼 때 (CardEngine.CardResolved) 이름에 맞는 이펙트
///  - 적 행동 (사격, 할퀴기, 산성 폭발, 망자 소환 …): 행동을 시작할 때 (EnemyController.AnyActionStarted)
///    적 머리 위에 행동 이름 + 기를 모으는 연출 → 실제로 때리는 순간(행동 대기 시간 뒤)에 이펙트
///  - 이름 → 이펙트 종류와 색은 아래 표(CardFx / EnemyFx)에서 고친다. 표에 없는 이름은 낱말(베기, 찌르기, 폭발 …)로 고른다
/// 그림은 모두 코드로 만든다 (FxSprites). 피 튀김·피해 숫자·화면 흔들림은 GameFx 가 따로 한다.
/// </summary>
public class SkillVfx : MonoBehaviour
{
    // ───────────────────────── 종류 / 색 ─────────────────────────

    public enum Kind
    {
        Slash, MultiSlash, Claw, Bite, Thrust, Pierce, Smash, Cleave, CircleCleave, Dash, DashSlash, Leap,
        Projectile, Arrow, Lob, AreaWave, SpikeWave, Delayed, Shield, Counter, Step, Trap, Cloud, Fire, Powder,
        BloodMark, Drain, Rage, Chain, Summon, Coins, Breath, Insight, Push, Aura
    }

    public enum Theme { Steel, Blood, Bone, Ember, Acid, Rot, Death, Gold, Ash, Rust, Shadow, Slime, Flesh, Earth }

    private static Color Main(Theme t)
    {
        switch (t)
        {
            case Theme.Blood: return new Color(0.85f, 0.08f, 0.08f, 1f);
            case Theme.Bone: return new Color(0.9f, 0.86f, 0.74f, 1f);
            case Theme.Ember: return new Color(1f, 0.55f, 0.12f, 1f);
            case Theme.Acid: return new Color(0.62f, 1f, 0.18f, 1f);
            case Theme.Rot: return new Color(0.5f, 0.62f, 0.22f, 1f);
            case Theme.Death: return new Color(0.62f, 0.35f, 1f, 1f);
            case Theme.Gold: return new Color(1f, 0.82f, 0.3f, 1f);
            case Theme.Ash: return new Color(0.55f, 0.53f, 0.5f, 1f);
            case Theme.Rust: return new Color(0.7f, 0.38f, 0.18f, 1f);
            case Theme.Shadow: return new Color(0.35f, 0.25f, 0.45f, 1f);
            case Theme.Slime: return new Color(0.75f, 0.92f, 0.3f, 1f);
            case Theme.Flesh: return new Color(0.78f, 0.36f, 0.36f, 1f);
            case Theme.Earth: return new Color(0.55f, 0.42f, 0.28f, 1f);
            default: return new Color(0.82f, 0.86f, 0.92f, 1f); // Steel
        }
    }

    private struct Fx
    {
        public Kind K; public Theme T; public int N; public bool Heavy;
        public Fx(Kind k, Theme t, int n = 1, bool heavy = false) { K = k; T = t; N = n; Heavy = heavy; }
    }

    // 카드 이름 → 이펙트
    private static readonly Dictionary<string, Fx> CardFx = new Dictionary<string, Fx>
    {
        { "베기", new Fx(Kind.Slash, Theme.Steel) },
        { "막기", new Fx(Kind.Shield, Theme.Steel) },
        { "뒷걸음", new Fx(Kind.Step, Theme.Ash) },
        { "어깨치기", new Fx(Kind.Smash, Theme.Bone) },
        { "도망자의 걸음", new Fx(Kind.Step, Theme.Ash, 2) },
        { "몸 낮추기", new Fx(Kind.Shield, Theme.Ash) },
        { "도굴꾼의 돌진", new Fx(Kind.Dash, Theme.Earth) },
        { "스쳐 긋기", new Fx(Kind.DashSlash, Theme.Steel) },
        { "걷어차기", new Fx(Kind.Push, Theme.Bone) },
        { "대방패 돌진", new Fx(Kind.Dash, Theme.Steel, 1, true) },
        { "버티는 발", new Fx(Kind.Shield, Theme.Earth) },
        { "방패 밀어내기", new Fx(Kind.Push, Theme.Steel, 1, true) },
        { "벽 등지기", new Fx(Kind.Shield, Theme.Bone) },
        { "곰 덫", new Fx(Kind.Trap, Theme.Steel) },
        { "마름쇠 뿌리기", new Fx(Kind.Trap, Theme.Rust, 3) },
        { "끓는 기름", new Fx(Kind.Fire, Theme.Ember) },
        { "독 바른 단도", new Fx(Kind.Thrust, Theme.Acid) },
        { "핏자국 새기기", new Fx(Kind.BloodMark, Theme.Blood) },
        { "낫질", new Fx(Kind.Cleave, Theme.Steel) },
        { "장창 꿰뚫기", new Fx(Kind.Pierce, Theme.Steel) },
        { "도리깨 휘두르기", new Fx(Kind.Cleave, Theme.Rust, 1, true) },
        { "올가미 그물", new Fx(Kind.Chain, Theme.Earth) },
        { "튀는 점액", new Fx(Kind.Lob, Theme.Slime) },
        { "쌍단검", new Fx(Kind.MultiSlash, Theme.Steel, 2) },
        { "송곳 찌르기", new Fx(Kind.Thrust, Theme.Steel) },
        { "난도질", new Fx(Kind.MultiSlash, Theme.Blood, 4) },
        { "울부짖음", new Fx(Kind.Rage, Theme.Blood, 1, true) },
        { "투척 단검", new Fx(Kind.Arrow, Theme.Steel) },
        { "갈고리 사슬", new Fx(Kind.Chain, Theme.Steel) },
        { "측면 파고들기", new Fx(Kind.Step, Theme.Shadow, 2) },
        { "쥐의 발걸음", new Fx(Kind.Aura, Theme.Ash) },
        { "무모한 돌격", new Fx(Kind.Dash, Theme.Blood, 1, true) },
        { "피 묻은 발자국", new Fx(Kind.BloodMark, Theme.Blood, 2) },
        { "퇴로 확인", new Fx(Kind.Insight, Theme.Bone) },
        { "날랜 손버릇", new Fx(Kind.Insight, Theme.Gold) },
        { "몰아붙이기", new Fx(Kind.Push, Theme.Blood, 1, true) },
        { "벽에 처박기", new Fx(Kind.Smash, Theme.Earth, 1, true) },
        { "되받아치기 자세", new Fx(Kind.Counter, Theme.Steel) },
        { "돌덩이 투척", new Fx(Kind.Lob, Theme.Earth, 1, true) },
        { "잔해 수거", new Fx(Kind.Drain, Theme.Ash) },
        { "방패 모서리", new Fx(Kind.Smash, Theme.Steel) },
        { "참호 파기", new Fx(Kind.Smash, Theme.Earth) },
        { "제자리 호흡", new Fx(Kind.Breath, Theme.Bone) },
        { "덫사냥꾼의 손", new Fx(Kind.Aura, Theme.Rust) },
        { "미끼 고기", new Fx(Kind.Trap, Theme.Flesh) },
        { "화약 통", new Fx(Kind.Powder, Theme.Ember) },
        { "상처 후벼파기", new Fx(Kind.Thrust, Theme.Blood, 1, true) },
        { "역병 가루", new Fx(Kind.Cloud, Theme.Rot) },
        { "끈적이 투척", new Fx(Kind.Lob, Theme.Slime) },
        { "핏빛 낙인", new Fx(Kind.BloodMark, Theme.Blood, 1, true) },
        { "핏자국 전이", new Fx(Kind.BloodMark, Theme.Blood, 3) },
        { "낙오자 만들기", new Fx(Kind.Smash, Theme.Blood) },
        { "낙오자 사냥꾼", new Fx(Kind.Aura, Theme.Blood) },
        { "점액 응축", new Fx(Kind.Drain, Theme.Slime) },
        { "철퇴 내리찍기", new Fx(Kind.Smash, Theme.Steel, 1, true) },
        { "미늘창 찌르기", new Fx(Kind.Pierce, Theme.Steel, 1, true) },
        { "도살장의 질서", new Fx(Kind.Aura, Theme.Blood) },
        { "부풀어 오른 살", new Fx(Kind.Rage, Theme.Flesh) },
        { "굳은살", new Fx(Kind.Aura, Theme.Bone) },
        { "피의 맹세", new Fx(Kind.BloodMark, Theme.Blood, 1, true) },
        { "원한 쌓기", new Fx(Kind.Slash, Theme.Shadow, 1, true) },
        { "광란", new Fx(Kind.MultiSlash, Theme.Blood, 3) },
        { "숨 돌릴 틈 없이", new Fx(Kind.Insight, Theme.Ember) },
        { "핏자국 밟기", new Fx(Kind.Step, Theme.Blood, 2) },
        { "피 빨기", new Fx(Kind.Drain, Theme.Blood) },
        { "숨 고르기", new Fx(Kind.Breath, Theme.Bone) },
        { "웅크리기", new Fx(Kind.Shield, Theme.Ash) },
        { "뒷통수 치기", new Fx(Kind.Slash, Theme.Shadow, 1, true) },
        { "잿가루 뿌리기", new Fx(Kind.Cloud, Theme.Ash) },
        { "금 냄새", new Fx(Kind.Coins, Theme.Gold) },
        { "자리 바꿔치기", new Fx(Kind.Step, Theme.Shadow, 3) },
        { "도주 본능", new Fx(Kind.Aura, Theme.Ash) },
        { "빚진 숨", new Fx(Kind.Breath, Theme.Shadow) },
        { "쫓기는 자의 칼날", new Fx(Kind.Aura, Theme.Steel) },
        { "광기의 질주", new Fx(Kind.Dash, Theme.Blood, 2, true) },
        { "공성 망치", new Fx(Kind.Aura, Theme.Rust) },
        { "녹슨 성벽", new Fx(Kind.Shield, Theme.Rust, 1, true) },
        { "덫줄 당기기", new Fx(Kind.Chain, Theme.Rust) },
        { "고문관의 손길", new Fx(Kind.Aura, Theme.Blood) },
        { "처형인의 원", new Fx(Kind.CircleCleave, Theme.Blood, 1, true) },
        { "짐승의 피", new Fx(Kind.Rage, Theme.Blood) },
        { "천 번의 칼질", new Fx(Kind.MultiSlash, Theme.Steel, 8, true) },
        { "도굴꾼의 직감", new Fx(Kind.Insight, Theme.Gold) },
        { "마지막 금화", new Fx(Kind.Coins, Theme.Gold, 3) },
    };

    // 적 행동 이름 → 이펙트
    private static readonly Dictionary<string, Fx> EnemyFx = new Dictionary<string, Fx>
    {
        // 1부
        { "대각선 사격", new Fx(Kind.Arrow, Theme.Rot) },
        { "관통 사격", new Fx(Kind.Pierce, Theme.Rot) },
        { "일반 사격", new Fx(Kind.Arrow, Theme.Bone) },
        { "난타", new Fx(Kind.AreaWave, Theme.Flesh, 2, true) },
        { "육체 강타", new Fx(Kind.Pierce, Theme.Flesh, 1, true) },
        { "육체 돌진", new Fx(Kind.Dash, Theme.Flesh, 1, true) },
        { "시체 분쇄", new Fx(Kind.Smash, Theme.Bone, 1, true) },
        { "대지 붕괴", new Fx(Kind.Delayed, Theme.Earth, 1, true) },
        { "광폭화", new Fx(Kind.Rage, Theme.Blood, 1, true) },
        { "부패 폭발", new Fx(Kind.AreaWave, Theme.Rot, 1, true) },
        { "부패의 파동", new Fx(Kind.AreaWave, Theme.Rot) },
        { "할퀴기", new Fx(Kind.Claw, Theme.Bone) },
        { "부패 분출", new Fx(Kind.Cloud, Theme.Rot) },
        { "반격 태세", new Fx(Kind.Counter, Theme.Steel) },
        { "철벽 방어", new Fx(Kind.Shield, Theme.Steel, 1, true) },
        { "방패 강타", new Fx(Kind.Push, Theme.Steel, 1, true) },
        { "내려찍기", new Fx(Kind.Cleave, Theme.Steel, 1, true) },
        { "사령탄", new Fx(Kind.Projectile, Theme.Death, 1, true) },
        { "죽음의 파동", new Fx(Kind.AreaWave, Theme.Death, 1, true) },
        { "생명력 흡수", new Fx(Kind.Drain, Theme.Death) },
        { "망자 소환", new Fx(Kind.Summon, Theme.Death) },
        { "공격", new Fx(Kind.Slash, Theme.Steel) },
        { "방어", new Fx(Kind.Shield, Theme.Steel) },
        { "강공격", new Fx(Kind.Cleave, Theme.Steel, 1, true) },
        { "직선 공격", new Fx(Kind.Thrust, Theme.Steel) },
        { "가로 공격", new Fx(Kind.Cleave, Theme.Steel) },
        // 2부
        { "산성 폭발", new Fx(Kind.Delayed, Theme.Acid) },
        { "산성 관통포", new Fx(Kind.Pierce, Theme.Acid, 1, true) },
        { "산성 탄환", new Fx(Kind.Projectile, Theme.Acid) },
        { "점액 갑옷", new Fx(Kind.Shield, Theme.Slime, 1, true) },
        { "지면 진동", new Fx(Kind.Delayed, Theme.Earth) },
        { "응고 충격파", new Fx(Kind.AreaWave, Theme.Slime, 1, true) },
        { "몸체 강타", new Fx(Kind.Pierce, Theme.Slime, 1, true) },
        { "몸통 박치기", new Fx(Kind.Smash, Theme.Slime) },
        { "산성 분출", new Fx(Kind.Cloud, Theme.Acid) },
        { "점액 폭발", new Fx(Kind.Delayed, Theme.Slime, 1, true) },
        { "점액 낙하", new Fx(Kind.Delayed, Theme.Slime) },
        { "점액 강타", new Fx(Kind.Pierce, Theme.Slime, 1, true) },
        { "슬라임 분열", new Fx(Kind.Summon, Theme.Slime) },
        { "점액 포격", new Fx(Kind.Delayed, Theme.Slime) },
        { "가시 분출", new Fx(Kind.SpikeWave, Theme.Bone) },
        { "분열", new Fx(Kind.Summon, Theme.Slime) },
        { "몸체 튀기기", new Fx(Kind.AreaWave, Theme.Slime) },
        { "점액 던지기", new Fx(Kind.Delayed, Theme.Slime) },
        { "점액 사슬", new Fx(Kind.Chain, Theme.Slime) },
        { "점액 분출", new Fx(Kind.Cloud, Theme.Slime) },
        // 3부
        { "물어뜯기", new Fx(Kind.Bite, Theme.Blood) },
        { "혈액 폭발", new Fx(Kind.Delayed, Theme.Blood, 1, true) },
        { "혈액 분출", new Fx(Kind.AreaWave, Theme.Blood) },
        { "흡혈 돌진", new Fx(Kind.Dash, Theme.Blood) },
        { "포식", new Fx(Kind.Bite, Theme.Blood, 2, true) },
        { "폭주", new Fx(Kind.Rage, Theme.Blood, 1, true) },
        { "기생 분출", new Fx(Kind.SpikeWave, Theme.Rot) },
        { "난폭한 돌진", new Fx(Kind.Dash, Theme.Flesh, 1, true) },
        { "몸통 휩쓸기", new Fx(Kind.Cleave, Theme.Flesh, 1, true) },
        { "포식 돌진", new Fx(Kind.Dash, Theme.Blood) },
        { "흡혈", new Fx(Kind.Drain, Theme.Blood) },
        { "몸부림", new Fx(Kind.AreaWave, Theme.Flesh) },
        { "혈액 폭격", new Fx(Kind.Delayed, Theme.Blood) },
        { "혈액 탄환", new Fx(Kind.Projectile, Theme.Blood) },
        { "탈진", new Fx(Kind.Breath, Theme.Ash) },
        { "기생 강화", new Fx(Kind.Aura, Theme.Rot) },
        { "기생충 소환", new Fx(Kind.Summon, Theme.Rot) },
        { "육체 휩쓸기", new Fx(Kind.Cleave, Theme.Flesh, 1, true) },
        { "기생 부착", new Fx(Kind.Thrust, Theme.Rot) },
        { "도약 공격", new Fx(Kind.Leap, Theme.Rot) },
        { "이동", new Fx(Kind.Step, Theme.Ash) },
    };

    // 표에 없는 이름: 낱말로 고른다
    private static Fx Guess(string name, CardKind? cardKind)
    {
        Theme t = Theme.Steel;
        if (Has(name, "산성")) t = Theme.Acid;
        else if (Has(name, "점액", "슬라임")) t = Theme.Slime;
        else if (Has(name, "부패", "역병", "기생")) t = Theme.Rot;
        else if (Has(name, "피", "혈", "흡혈")) t = Theme.Blood;
        else if (Has(name, "사령", "죽음", "망자")) t = Theme.Death;
        else if (Has(name, "불", "기름", "화약")) t = Theme.Ember;
        else if (Has(name, "금")) t = Theme.Gold;

        if (Has(name, "소환", "분열")) return new Fx(Kind.Summon, t);
        if (Has(name, "흡수", "흡혈", "빨기")) return new Fx(Kind.Drain, t);
        if (Has(name, "방어", "방패", "갑옷", "태세")) return new Fx(Kind.Shield, t);
        if (Has(name, "광폭", "폭주", "강화", "울부")) return new Fx(Kind.Rage, t);
        if (Has(name, "돌진", "돌격", "질주")) return new Fx(Kind.Dash, t);
        if (Has(name, "도약")) return new Fx(Kind.Leap, t);
        if (Has(name, "사슬", "그물", "올가미")) return new Fx(Kind.Chain, t);
        if (Has(name, "사격", "탄", "투척", "던지")) return new Fx(Kind.Projectile, t);
        if (Has(name, "관통", "꿰뚫", "찌르")) return new Fx(Kind.Pierce, t);
        if (Has(name, "할퀴")) return new Fx(Kind.Claw, t);
        if (Has(name, "물어", "포식")) return new Fx(Kind.Bite, t);
        if (Has(name, "휩쓸", "휘두르", "낫")) return new Fx(Kind.Cleave, t);
        if (Has(name, "폭발", "파동", "충격파", "분출")) return new Fx(Kind.AreaWave, t);
        if (Has(name, "낙하", "포격", "붕괴", "진동")) return new Fx(Kind.Delayed, t);
        if (Has(name, "강타", "박치기", "분쇄", "내리찍", "처박")) return new Fx(Kind.Smash, t, 1, true);
        if (Has(name, "덫", "마름쇠")) return new Fx(Kind.Trap, t);
        if (Has(name, "걸음", "물러", "뒷걸음")) return new Fx(Kind.Step, t);
        if (Has(name, "베", "긋", "칼")) return new Fx(Kind.Slash, t);
        if (cardKind == CardKind.Power) return new Fx(Kind.Aura, t);
        if (cardKind == CardKind.Skill) return new Fx(Kind.Insight, t);
        return new Fx(Kind.Slash, t);
    }

    private static bool Has(string s, params string[] words)
    {
        foreach (string w in words) if (s.Contains(w)) return true;
        return false;
    }

    // ───────────────────────── 연결 ─────────────────────────

    private static SkillVfx _instance;
    private BattleTurnManager _battle;
    private CardEngine _engine;
    private Transform _root;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;
        var go = new GameObject("Skill Vfx");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<SkillVfx>();
    }

    private void Awake()
    {
        _root = new GameObject("Skill Particles").transform;
        _root.SetParent(transform, false);
        EnemyController.AnyActionStarted += OnEnemyAction;
    }

    private void OnDestroy()
    {
        EnemyController.AnyActionStarted -= OnEnemyAction;
        if (_engine != null) _engine.CardResolved -= OnCardResolved;
        if (_instance == this) _instance = null;
    }

    // 훈련방은 본편과 다른 그리드를 사용하며, 방을 닫을 때 효과도 함께 정리한다.
    internal static void AttachTraining(CardEngineHost host, BattleTurnManager battle)
    {
        var fx = host.gameObject.AddComponent<SkillVfx>();
        fx._battle = battle;
        fx._engine = host.Engine;
        fx._engine.CardResolved += fx.OnCardResolved;
    }

    private float _nextBind;
    private void Update()
    {
        if (this == _instance && !TutorialUI.IsOpen && Time.unscaledTime >= _nextBind)
        {
            _nextBind = Time.unscaledTime + 0.5f;
            if (_battle == null) _battle = FindFirstObjectByType<BattleTurnManager>();
            if (_engine == null)
            {
                CardEngineHost host = FindFirstObjectByType<CardEngineHost>();
                if (host != null && host.Engine != null)
                {
                    _engine = host.Engine;
                    _engine.CardResolved += OnCardResolved;
                }
            }
        }
        StepParticles();
    }

    private RoomGrid Grid => _battle != null && _battle.CurrentRoom != null ? _battle.CurrentRoom.Grid : null;
    private float Cell => Grid != null ? Grid.WorldCellSize : 1f;

    private Vector3 W(Vector2Int c)
    {
        RoomGrid g = Grid;
        if (g == null) return Vector3.zero;
        Vector3 p = g.GridToWorld(c);
        return new Vector3(p.x, p.y, g.transform.position.z - 0.3f);
    }

    private Vector3 Flat(Vector3 p) => new Vector3(p.x, p.y, Grid != null ? Grid.transform.position.z - 0.3f : p.z);

    // ───────────────────────── 카드 ─────────────────────────

    private void OnCardResolved(CardPlay play, List<Vector2Int> cells, Vector2Int start)
    {
        if (play == null || play.Def == null || Grid == null || _battle == null || _battle.Player == null) return;
        CardDef def = play.Def;
        Fx fx = CardFx.TryGetValue(def.Name, out Fx f) ? f : Guess(def.Name, def.Kind);

        Vector3 from = W(start);
        Vector3 me = Flat(_battle.Player.transform.position);
        Vector2Int dirCell = play.Dir == Vector2Int.zero ? Vector2Int.right : play.Dir;
        Vector3 dir = new Vector3(dirCell.x, dirCell.y, 0f);

        // 대상 칸: 적 → 범위 가운데 → 놓은 칸 → 바라보는 앞 칸
        Vector3 target;
        List<Vector3> area = new List<Vector3>();
        foreach (Vector2Int c in cells) area.Add(W(c));
        if (play.Target != null) target = W(play.TargetCell);
        else if (area.Count > 0) target = Centroid(area);
        else if (play.Cell != _battle.Player.Cell && Grid.InBounds(play.Cell)) target = W(play.Cell);
        else target = me + dir * Cell;

        var path = new List<Vector3> { from };
        foreach (Vector2Int c in play.Path) path.Add(W(c));

        Play(fx, from, me, target, dir, area, path, true);
    }

    // ───────────────────────── 적 행동 ─────────────────────────

    private void OnEnemyAction(EnemyController enemy, EnemyIntent intent)
    {
        if (enemy == null || intent == null || intent.Action == null || Grid == null) return;
        if (enemy.Room != _battle.CurrentRoom) return;
        string name = intent.Action.DisplayName ?? "";
        StartCoroutine(EnemyRoutine(enemy, intent, name));
    }

    private IEnumerator EnemyRoutine(EnemyController enemy, EnemyIntent intent, string fullName)
    {
        Vector3 me = Flat(enemy.transform.position);
        Vector2Int facing = intent.Facing == Vector2Int.zero ? enemy.Facing : intent.Facing;
        if (facing == Vector2Int.zero) facing = Vector2Int.down;
        Vector3 dir = new Vector3(facing.x, facing.y, 0f);

        var area = new List<Vector3>();
        foreach (Vector2Int c in intent.Cells) area.Add(W(c));
        Vector2Int playerCell = _battle != null && _battle.Player != null ? _battle.Player.Cell : enemy.Cell;
        Vector3 target;
        if (intent.Cells.Contains(playerCell)) target = W(playerCell);
        else if (area.Count > 0) target = Farthest(area, me);
        else target = _battle != null && _battle.Player != null ? Flat(_battle.Player.transform.position) : me + dir * Cell;

        // '점액 폭발 + 낙하' 처럼 두 동작이면 차례로
        string[] parts = fullName.Split('+');
        Fx first = Resolve(parts[0].Trim());
        Color c0 = Main(first.T);

        // 기 모으기 (행동 대기 시간 동안)
        if (GameFx.Instance != null && !string.IsNullOrEmpty(fullName) && !RelicEffects.HidesEnemyIntent)
            GameFx.Instance.Text(me + Vector3.up * 0.95f * Cell, fullName, Color.Lerp(c0, Color.white, 0.35f), 0.7f);
        Gather(me, c0, enemy.ActionDelay);

        float wait = Mathf.Max(0f, enemy.ActionDelay - (IsTraveling(first.K) ? 0.1f : 0f));
        if (wait > 0f) yield return BattleTurnManager.Delay(_battle, wait);
        if (enemy == null) yield break;

        var path = new List<Vector3> { me };
        for (int i = 0; i < parts.Length; i++)
        {
            Fx fx = i == 0 ? first : Resolve(parts[i].Trim());
            Play(fx, me, me, target, dir, area, path, false);
            if (i < parts.Length - 1) yield return BattleTurnManager.Delay(_battle, 0.35f);
        }
    }

    private static Fx Resolve(string name) => EnemyFx.TryGetValue(name, out Fx f) ? f : Guess(name, null);

    private static bool IsTraveling(Kind k) => k == Kind.Projectile || k == Kind.Arrow || k == Kind.Lob;

    // ───────────────────────── 이펙트 고르기 ─────────────────────────

    private void Play(Fx fx, Vector3 from, Vector3 me, Vector3 target, Vector3 dir, List<Vector3> area, List<Vector3> path, bool byPlayer)
    {
        Color c = Main(fx.T);
        float size = fx.Heavy ? 1.35f : 1f;
        switch (fx.K)
        {
            case Kind.Slash: SlashAt(target, target - me, c, size); break;
            case Kind.MultiSlash: StartCoroutine(MultiSlash(target, c, fx.N, size)); break;
            case Kind.Claw: Claw(target, target - me, c); break;
            case Kind.Bite: StartCoroutine(Bite(target, target - me, c, size)); if (fx.N > 1) StartCoroutine(Later(0.15f, () => Drain(target, me, c, 18))); break;
            case Kind.Thrust: Thrust(me, target, c, size); break;
            case Kind.Pierce: Pierce(me, area.Count > 0 ? Farthest(area, me) : target, area, c, size); break;
            case Kind.Smash: Smash(target, c, size); break;
            case Kind.Cleave: StartCoroutine(Cleave(me, area.Count > 0 ? area : new List<Vector3> { target }, c, size)); break;
            case Kind.CircleCleave: StartCoroutine(CircleCleave(me, c, size)); break;
            case Kind.Dash: Dash(byPlayer ? path : new List<Vector3> { me, target }, me, byPlayer ? me : target, c, size, fx.N); break;
            case Kind.DashSlash: Dash(path, me, me, c, 0.9f, 1); SlashAt(target, target - me, c, 1f); break;
            case Kind.Leap: StartCoroutine(Leap(me, target, c)); break;
            case Kind.Projectile: StartCoroutine(Projectile(me, target, c, size, false, 0.22f, area)); break;
            case Kind.Arrow: StartCoroutine(Projectile(me, target, c, 0.8f, true, 0.16f, null)); break;
            case Kind.Lob: StartCoroutine(Lob(me, target, c, size, area)); break;
            case Kind.AreaWave: StartCoroutine(AreaWave(me, area.Count > 0 ? area : new List<Vector3> { target }, c, size, false)); break;
            case Kind.SpikeWave: StartCoroutine(AreaWave(me, area.Count > 0 ? area : new List<Vector3> { target }, c, size, true)); break;
            case Kind.Delayed: StartCoroutine(DelayedMark(me, area.Count > 0 ? area : new List<Vector3> { target }, c, size)); break;
            case Kind.Shield: ShieldFx(me, c, size); break;
            case Kind.Counter: ShieldFx(me, c, 1f); Sparks(me, 14, Color.white, 1.3f); break;
            case Kind.Step: StepFx(from, me, c, fx.N); break;
            case Kind.Trap: foreach (Vector3 p in TargetsOr(area, target)) TrapFx(p, c, fx.N); break;
            case Kind.Cloud: foreach (Vector3 p in TargetsOr(area, target)) CloudFx(p, c, area.Count > 3 ? 6 : 12); break;
            case Kind.Fire: foreach (Vector3 p in TargetsOr(area, target)) FireFx(p); break;
            case Kind.Powder: PowderFx(target); break;
            case Kind.BloodMark: foreach (Vector3 p in fx.N == 2 ? path : TargetsOr(area, target)) BloodMarkFx(p, size); break;
            case Kind.Drain: Drain(target, me, c, 26); break;
            case Kind.Rage: RageFx(me, c, size); break;
            case Kind.Chain: StartCoroutine(Chain(me, target, c)); break;
            case Kind.Summon: SummonFx(area.Count > 0 ? Centroid(area) : me + dir * Cell, c); break;
            case Kind.Coins: CoinsFx(me, fx.N); break;
            case Kind.Breath: BreathFx(me, c); break;
            case Kind.Insight: InsightFx(me, c); break;
            case Kind.Push: Smash(target, c, size * 0.85f); WindLines(target, target - me, c); break;
            case Kind.Aura: AuraFx(me, c); break;
        }
    }

    private static IEnumerable<Vector3> TargetsOr(List<Vector3> area, Vector3 target)
    {
        if (area.Count == 0) { yield return target; yield break; }
        foreach (Vector3 p in area) yield return p;
    }

    private static Vector3 Centroid(List<Vector3> ps)
    {
        Vector3 s = Vector3.zero;
        foreach (Vector3 p in ps) s += p;
        return s / Mathf.Max(1, ps.Count);
    }

    private static Vector3 Farthest(List<Vector3> ps, Vector3 from)
    {
        Vector3 best = ps[0]; float bd = -1f;
        foreach (Vector3 p in ps) { float d = (p - from).sqrMagnitude; if (d > bd) { bd = d; best = p; } }
        return best;
    }

    private IEnumerator Later(float t, System.Action a)
    {
        yield return new WaitForSecondsRealtime(t);
        a?.Invoke();
    }

    // ───────────────────────── 이펙트 ─────────────────────────

    private static float Angle(Vector3 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
    private static Vector3 Rand2(float r) { Vector2 v = Random.insideUnitCircle * r; return new Vector3(v.x, v.y, 0f); }
    private static Vector3 Dir2(float deg) => new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad), 0f);

    private void SlashAt(Vector3 at, Vector3 towards, Color c, float size)
    {
        float k = Cell;
        float a = (towards.sqrMagnitude > 0.0001f ? Angle(towards) : 0f) - 90f + Random.Range(-35f, 35f);
        P(FxSprites.Slash, at, Vector3.zero, Color.Lerp(c, Color.white, 0.55f), 0.24f, 1.7f * k * size, rot: a, grow: 1.5f, order: 268);
        P(FxSprites.Slash, at, Vector3.zero, new Color(c.r, c.g, c.b, 0.8f), 0.28f, 1.9f * k * size, rot: a + 7f, grow: 1.2f, order: 267);
        Vector3 perp = Dir2(a);
        for (int i = 0; i < 8; i++)
            P(FxSprites.Shard, at, (perp * Random.Range(-1f, 1f) + Rand2(0.4f)) * 4f * k, Color.Lerp(c, Color.white, 0.4f), Random.Range(0.18f, 0.3f), 0.1f * k, spin: Random.Range(-900f, 900f), drag: 4f, order: 269);
    }

    private IEnumerator MultiSlash(Vector3 at, Color c, int n, float size)
    {
        for (int i = 0; i < n; i++)
        {
            Vector3 off = Rand2(0.18f * Cell);
            SlashAt(at + off, Dir2(Random.Range(0f, 360f)), c, size * (n > 4 ? 0.8f : 1f));
            yield return new WaitForSecondsRealtime(n > 4 ? 0.045f : 0.08f);
        }
        Ring(at, c, 0.2f, 1.6f * size, 0.3f);
    }

    private void Claw(Vector3 at, Vector3 towards, Color c)
    {
        float k = Cell;
        float a = (towards.sqrMagnitude > 0.0001f ? Angle(towards) : -90f) - 90f + 20f;
        Vector3 side = Dir2(a);
        for (int i = -1; i <= 1; i++)
        {
            Particle p = P(FxSprites.Slash, at + side * (i * 0.18f * k), Vector3.zero, Color.Lerp(c, Color.white, 0.4f), 0.26f, 1.3f * k, rot: a + 90f, grow: 0.8f, order: 268);
            p.T.localScale = new Vector3(p.Scale.x * 0.35f, p.Scale.y, 1f); p.Scale = p.T.localScale;
        }
        Sparks(at, 8, c, 1f);
    }

    private IEnumerator Bite(Vector3 at, Vector3 towards, Color c, float size)
    {
        float k = Cell;
        float a = towards.sqrMagnitude > 0.0001f ? Angle(towards) : 0f;
        Vector3 perp = Dir2(a + 90f);
        Particle top = P(FxSprites.Slash, at + perp * 0.45f * k, -perp * 2.2f * k, Color.Lerp(c, Color.white, 0.5f), 0.22f, 1.2f * k * size, rot: a - 90f + 180f, order: 268);
        Particle bot = P(FxSprites.Slash, at - perp * 0.45f * k, perp * 2.2f * k, Color.Lerp(c, Color.white, 0.5f), 0.22f, 1.2f * k * size, rot: a - 90f, order: 268);
        yield return new WaitForSecondsRealtime(0.17f);
        Ring(at, c, 0.2f, 1.4f * size, 0.25f);
        Burst(at, FxSprites.Square, 14, c, 3f, 0.12f, 0.45f, gravity: 9f);
    }

    private void Thrust(Vector3 from, Vector3 to, Color c, float size)
    {
        Vector3 d = to - from; float len = d.magnitude; if (len < 0.01f) { Smash(to, c, 0.7f); return; }
        Vector3 dir = d / len; float k = Cell;
        Vector3 start = from + dir * 0.35f * k, end = to + dir * 0.25f * k;
        Streak(start, end, Color.Lerp(c, Color.white, 0.5f), 0.09f * k * size, 0.22f);
        Streak(start, end, new Color(c.r, c.g, c.b, 0.6f), 0.22f * k * size, 0.28f);
        Ring(to, c, 0.15f, 0.9f * size, 0.22f);
        for (int i = 0; i < 10; i++) P(FxSprites.Shard, to, (dir * Random.Range(1f, 3f) + Rand2(1.2f)) * 2f * k, c, 0.25f, 0.09f * k, spin: 800f, drag: 3f, order: 269);
    }

    private void Pierce(Vector3 from, Vector3 to, List<Vector3> cells, Color c, float size)
    {
        Thrust(from, to, c, size * 1.15f);
        float k = Cell;
        foreach (Vector3 p in cells)
        {
            float delay = (p - from).magnitude / (12f * k);
            StartCoroutine(Later(delay, () => { CellFlash(p, new Color(c.r, c.g, c.b, 0.5f), 0.25f); Sparks(p, 5, c, 0.8f); }));
        }
    }

    private void Smash(Vector3 at, Color c, float size)
    {
        float k = Cell;
        Ring(at, Color.Lerp(c, Color.white, 0.3f), 0.2f, 2.2f * size, 0.32f);
        Ring(at, new Color(c.r, c.g, c.b, 0.6f), 0.1f, 1.5f * size, 0.42f);
        for (int i = 0; i < 12; i++)
        {
            Vector3 v = Dir2(Random.Range(0f, 360f)) * Random.Range(1.5f, 3.5f) * k * size;
            P(FxSprites.Soft, at, v, new Color(0.45f, 0.4f, 0.35f, 0.65f), Random.Range(0.45f, 0.75f), 0.4f * k, grow: 1.3f, drag: 3.5f, order: 240);
        }
        Burst(at, FxSprites.Shard, (int)(10 * size), Color.Lerp(c, new Color(0.4f, 0.35f, 0.3f), 0.5f), 4f * size, 0.13f, 0.55f, gravity: 10f);
        Particle crater = P(FxSprites.Soft, at, Vector3.zero, new Color(0.08f, 0.06f, 0.05f, 0.55f), 1.6f, 0.9f * k * size, order: 7);
        crater.T.localScale = new Vector3(crater.Scale.x * 1.3f, crater.Scale.y * 0.65f, 1f); crater.Scale = crater.T.localScale;
    }

    private IEnumerator Cleave(Vector3 me, List<Vector3> cells, Color c, float size)
    {
        // 휘두르는 방향 순서로 칸마다 베기
        var sorted = new List<Vector3>(cells);
        sorted.Sort((a, b) => Angle(a - me).CompareTo(Angle(b - me)));
        foreach (Vector3 p in sorted)
        {
            Vector3 d = p - me;
            float a = Angle(d) + 180f; // 휘두르는 결
            P(FxSprites.Slash, p, Vector3.zero, Color.Lerp(c, Color.white, 0.5f), 0.26f, 1.6f * Cell * size, rot: a, grow: 1.1f, order: 268);
            CellFlash(p, new Color(c.r, c.g, c.b, 0.35f), 0.22f);
            yield return new WaitForSecondsRealtime(0.035f);
        }
        Sparks(Centroid(cells), 10, c, 1.2f);
    }

    private IEnumerator CircleCleave(Vector3 me, Color c, float size)
    {
        float k = Cell;
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45f;
            Vector3 p = me + Dir2(a) * k;
            P(FxSprites.Slash, p, Vector3.zero, Color.Lerp(c, Color.white, 0.5f), 0.28f, 1.5f * k * size, rot: a, grow: 1f, order: 268);
            yield return new WaitForSecondsRealtime(0.03f);
        }
        Ring(me, c, 0.3f, 3.2f * size, 0.4f);
        Ring(me, Color.white, 0.2f, 2.6f, 0.3f);
    }

    private void Dash(List<Vector3> path, Vector3 me, Vector3 end, Color c, float size, int lines)
    {
        float k = Cell;
        Vector3 start = path.Count > 0 ? path[0] : me;
        Vector3 d = end - start;
        if (d.sqrMagnitude < 0.0001f && path.Count > 1) d = path[path.Count - 1] - start;
        Vector3 dir = d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.right;
        Vector3 perp = new Vector3(-dir.y, dir.x, 0f);
        foreach (Vector3 p in path)
            for (int i = 0; i < 4; i++)
                P(FxSprites.Soft, p + Rand2(0.2f * k), -dir * Random.Range(0.5f, 1.5f) * k + Rand2(0.5f * k), new Color(0.45f, 0.42f, 0.38f, 0.6f), 0.55f, 0.3f * k, grow: 1.3f, drag: 2.5f, order: 238);
        for (int i = 0; i < 6 * Mathf.Max(1, lines); i++)
        {
            Vector3 a = start + perp * Random.Range(-0.35f, 0.35f) * k;
            Vector3 b = end + perp * Random.Range(-0.35f, 0.35f) * k;
            if ((b - a).sqrMagnitude < 0.01f) b = a + dir * k;
            Streak(a, b, new Color(c.r, c.g, c.b, 0.55f), 0.035f * k, Random.Range(0.18f, 0.32f));
        }
        StartCoroutine(Later(0.08f, () => Smash(end + dir * 0.5f * k, c, 0.8f * size)));
    }

    private IEnumerator Leap(Vector3 from, Vector3 to, Color c)
    {
        float k = Cell; float t = 0f; const float time = 0.35f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / time);
            Vector3 p = Vector3.Lerp(from, to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 1.2f * k;
            P(FxSprites.Soft, p, Vector3.zero, new Color(c.r, c.g, c.b, 0.5f), 0.3f, 0.3f * k, order: 250);
            yield return null;
        }
        Smash(to, c, 1.1f);
    }

    private IEnumerator Projectile(Vector3 from, Vector3 to, Color c, float size, bool arrow, float time, List<Vector3> splash)
    {
        float k = Cell; float t = 0f;
        Vector3 d = to - from; float a = Angle(d);
        Particle head = P(arrow ? FxSprites.Shard : FxSprites.Soft, from, Vector3.zero, Color.Lerp(c, Color.white, 0.5f), time + 0.05f, (arrow ? 0.45f : 0.45f) * k * size, rot: a - 90f, order: 266);
        if (arrow) { head.T.localScale = new Vector3(head.Scale.x * 0.35f, head.Scale.y * 1.6f, 1f); head.Scale = head.T.localScale; }
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / time);
            Vector3 p = Vector3.Lerp(from, to, u);
            head.T.position = p;
            P(FxSprites.Soft, p, Rand2(0.3f * k), new Color(c.r, c.g, c.b, 0.55f), 0.25f, 0.22f * k * size, grow: -0.6f, order: 264);
            yield return null;
        }
        head.Life = head.Max;
        Ring(to, c, 0.15f, 1.3f * size, 0.25f);
        Burst(to, FxSprites.Soft, 12, c, 2.5f, 0.2f, 0.4f);
        if (splash != null) foreach (Vector3 p in splash) if (p != to) CellFlash(p, new Color(c.r, c.g, c.b, 0.35f), 0.3f);
    }

    private IEnumerator Lob(Vector3 from, Vector3 to, Color c, float size, List<Vector3> splash)
    {
        float k = Cell; float t = 0f; const float time = 0.32f;
        Particle head = P(FxSprites.Soft, from, Vector3.zero, Color.Lerp(c, Color.white, 0.2f), time + 0.05f, 0.5f * k * size, order: 266);
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / time);
            Vector3 p = Vector3.Lerp(from, to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 1.0f * k;
            head.T.position = p;
            if (Random.value < 0.6f) P(FxSprites.Soft, p, Vector3.down * 0.5f * k, new Color(c.r, c.g, c.b, 0.45f), 0.25f, 0.18f * k, order: 264);
            yield return null;
        }
        head.Life = head.Max;
        Splat(to, c, size);
        if (splash != null) foreach (Vector3 p in splash) if ((p - to).sqrMagnitude > 0.01f) Splat(p, c, 0.6f);
    }

    private void Splat(Vector3 at, Color c, float size)
    {
        float k = Cell;
        Burst(at, FxSprites.Soft, (int)(14 * size), c, 3f * size, 0.18f, 0.5f, gravity: 6f);
        Particle s = P(FxSprites.Soft, at, Vector3.zero, new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f, 0.6f), 1.8f, 0.8f * k * size, order: 8);
        s.T.localScale = new Vector3(s.Scale.x * 1.3f, s.Scale.y * 0.7f, 1f); s.Scale = s.T.localScale;
    }

    private IEnumerator AreaWave(Vector3 origin, List<Vector3> cells, Color c, float size, bool spikes)
    {
        float k = Cell;
        Ring(origin, c, 0.3f, 2.4f * size, 0.4f);
        var sorted = new List<Vector3>(cells);
        sorted.Sort((a, b) => (a - origin).sqrMagnitude.CompareTo((b - origin).sqrMagnitude));
        float last = 0f;
        foreach (Vector3 p in sorted)
        {
            float d = (p - origin).magnitude / k;
            float wait = d * 0.05f - last;
            if (wait > 0f) { yield return new WaitForSecondsRealtime(wait); last += wait; }
            CellFlash(p, new Color(c.r, c.g, c.b, 0.55f), 0.3f);
            if (spikes)
            {
                for (int i = 0; i < 3; i++)
                    P(FxSprites.Spike, p + new Vector3((i - 1) * 0.22f * k, -0.2f * k, 0f), Vector3.up * 2.4f * k, Color.Lerp(c, Color.white, 0.2f), 0.35f, 0.4f * k, gravity: 10f * k, drag: 4f, order: 262);
            }
            else
            {
                for (int i = 0; i < 4; i++)
                    P(FxSprites.Soft, p + Rand2(0.3f * k), Vector3.up * Random.Range(0.6f, 1.6f) * k + Rand2(0.4f * k), new Color(c.r, c.g, c.b, 0.6f), Random.Range(0.4f, 0.7f), 0.28f * k, grow: 0.8f, drag: 2f, order: 250);
            }
        }
    }

    private IEnumerator DelayedMark(Vector3 me, List<Vector3> cells, Color c, float size)
    {
        // 던지거나 내려칠 곳에 경고 문양 (실제 피해는 다음 적 턴 시작에 터진다)
        Vector3 center = Centroid(cells);
        yield return Lob(me, center, c, 0.7f, null);
        foreach (Vector3 p in cells)
        {
            CellFlash(p, new Color(c.r, c.g, c.b, 0.45f), 0.5f);
            Particle r = P(FxSprites.Ring, p, Vector3.zero, new Color(c.r, c.g, c.b, 0.9f), 0.6f, 1.1f * Cell, grow: -0.9f, order: 205);
        }
        Ring(center, c, 2.6f * size, 0.4f, 0.5f);
    }

    private void ShieldFx(Vector3 at, Color c, float size)
    {
        float k = Cell;
        Ring(at, Color.Lerp(c, Color.white, 0.4f), 1.6f * size, 0.9f, 0.35f);
        Ring(at, new Color(c.r, c.g, c.b, 0.7f), 0.5f, 1.4f * size, 0.45f);
        for (int i = 0; i < 6; i++)
        {
            Vector3 p = at + Dir2(i * 60f + 30f) * 0.55f * k;
            P(FxSprites.Square, p, Vector3.zero, new Color(c.r, c.g, c.b, 0.55f), 0.45f, 0.28f * k, rot: i * 60f + 30f, grow: 0.3f, order: 262);
        }
        Rise(at, c, 10);
    }

    private void StepFx(Vector3 from, Vector3 to, Color c, int n)
    {
        float k = Cell;
        Vector3 d = to - from; Vector3 dir = d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.left;
        foreach (Vector3 p in new[] { from, to })
            for (int i = 0; i < 6; i++)
                P(FxSprites.Soft, p + new Vector3(0f, -0.3f * k, 0f) + Rand2(0.2f * k), (-dir * Random.Range(0.4f, 1.2f) + Rand2(0.4f)) * k, new Color(0.5f, 0.47f, 0.42f, 0.55f), 0.5f, 0.25f * k, grow: 1.2f, drag: 3f, order: 236);
        if (n >= 2) for (int i = 0; i < 5; i++) Streak(from + Rand2(0.3f * k), to + Rand2(0.3f * k), new Color(c.r, c.g, c.b, 0.45f), 0.03f * k, 0.25f);
        if (n >= 3) { Ring(from, c, 0.2f, 1.2f, 0.3f); Ring(to, c, 0.2f, 1.2f, 0.3f); }
    }

    private void TrapFx(Vector3 at, Color c, int n)
    {
        float k = Cell;
        for (int i = 0; i < Mathf.Max(1, n); i++)
        {
            Vector3 p = at + (n > 1 ? Rand2(0.3f * k) : Vector3.zero);
            P(FxSprites.Shard, p + Vector3.up * 0.6f * k, Vector3.down * 3f * k, Color.Lerp(c, Color.white, 0.4f), 0.22f, 0.22f * k, spin: 720f, order: 263);
        }
        StartCoroutine(Later(0.18f, () =>
        {
            Burst(at, FxSprites.Soft, 8, new Color(0.45f, 0.38f, 0.3f, 0.7f), 1.5f, 0.25f, 0.5f);
            Sparks(at, 6, Color.white, 0.8f);
            CellFlash(at, new Color(c.r, c.g, c.b, 0.4f), 0.35f);
        }));
    }

    private void CloudFx(Vector3 at, Color c, int count)
    {
        float k = Cell;
        for (int i = 0; i < count; i++)
            P(FxSprites.Soft, at + Rand2(0.3f * k), Rand2(1.2f * k) + Vector3.up * 0.3f * k, new Color(c.r, c.g, c.b, 0.45f), Random.Range(0.9f, 1.4f), Random.Range(0.35f, 0.6f) * k, grow: 1.1f, drag: 2.2f, order: 248, fadeIn: true);
        CellFlash(at, new Color(c.r, c.g, c.b, 0.3f), 0.5f);
    }

    private void FireFx(Vector3 at)
    {
        float k = Cell;
        Color ember = Main(Theme.Ember);
        for (int i = 0; i < 14; i++)
            P(FxSprites.Soft, at + Rand2(0.35f * k), new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(1.2f, 2.6f), 0f) * k, Color.Lerp(ember, new Color(1f, 0.9f, 0.4f), Random.value), Random.Range(0.35f, 0.7f), 0.22f * k, gravity: -1f * k, order: 255);
        CellFlash(at, new Color(1f, 0.4f, 0.1f, 0.4f), 0.4f);
    }

    private void PowderFx(Vector3 at)
    {
        float k = Cell;
        for (int i = 0; i < 18; i++)
            P(FxSprites.Square, at + Vector3.up * 0.2f * k, Rand2(3f * k) + Vector3.up * 1.5f * k, new Color(1f, 0.85f, 0.4f), Random.Range(0.2f, 0.45f), 0.06f * k, gravity: 6f * k, order: 260);
        Burst(at, FxSprites.Soft, 8, new Color(0.25f, 0.22f, 0.2f, 0.7f), 1f, 0.35f, 0.9f);
    }

    private void BloodMarkFx(Vector3 at, float size)
    {
        float k = Cell;
        Color blood = Main(Theme.Blood);
        Ring(at, blood, 1.5f * size, 0.3f, 0.45f);
        Particle a = P(FxSprites.Square, at, Vector3.zero, new Color(0.9f, 0.1f, 0.1f, 0.85f), 0.7f, 0.5f * k * size, rot: 45f, order: 262);
        a.T.localScale = new Vector3(a.Scale.x, a.Scale.y * 0.12f, 1f); a.Scale = a.T.localScale;
        Particle b = P(FxSprites.Square, at, Vector3.zero, new Color(0.9f, 0.1f, 0.1f, 0.85f), 0.7f, 0.5f * k * size, rot: -45f, order: 262);
        b.T.localScale = new Vector3(b.Scale.x, b.Scale.y * 0.12f, 1f); b.Scale = b.T.localScale;
        for (int i = 0; i < 6; i++) P(FxSprites.Square, at + Rand2(0.25f * k), Vector3.down * 0.5f * k, blood, 0.6f, 0.06f * k, gravity: 3f * k, order: 261);
    }

    private void Drain(Vector3 from, Vector3 to, Color c, int count)
    {
        float k = Cell;
        for (int i = 0; i < count; i++)
        {
            Vector3 start = from + Rand2(0.4f * k);
            float life = Random.Range(0.4f, 0.65f);
            Vector3 v = (to - start) / life;
            P(FxSprites.Soft, start, v, new Color(c.r, c.g, c.b, 0.85f), life, 0.16f * k, order: 263, fadeIn: true);
        }
        StartCoroutine(Later(0.45f, () => { Ring(to, c, 1.4f, 0.4f, 0.3f); Rise(to, c, 8); }));
    }

    private void RageFx(Vector3 at, Color c, float size)
    {
        Ring(at, c, 0.3f, 2.2f * size, 0.35f);
        StartCoroutine(Later(0.15f, () => Ring(at, c, 0.3f, 2.6f * size, 0.4f)));
        float k = Cell;
        for (int i = 0; i < 18; i++)
            P(FxSprites.Soft, at + Rand2(0.45f * k), Vector3.up * Random.Range(1f, 2.2f) * k, new Color(c.r, c.g, c.b, 0.75f), Random.Range(0.4f, 0.8f), 0.2f * k, gravity: -1f * k, order: 256);
    }

    private IEnumerator Chain(Vector3 from, Vector3 to, Color c)
    {
        float k = Cell;
        Vector3 d = to - from; float len = d.magnitude; if (len < 0.01f) yield break;
        Vector3 dir = d / len; float a = Angle(d);
        int links = Mathf.Max(3, Mathf.RoundToInt(len / (0.22f * k)));
        var parts = new List<Particle>();
        for (int i = 0; i < links; i++)
        {
            Vector3 p = from + dir * (len * (i + 0.5f) / links);
            Particle l = P(FxSprites.Square, p, Vector3.zero, Color.Lerp(c, new Color(0.35f, 0.33f, 0.3f), 0.4f), 0.6f, 0.16f * k, rot: a + (i % 2 == 0 ? 0f : 90f), order: 262);
            l.T.localScale = new Vector3(l.Scale.x * 1.2f, l.Scale.y * 0.5f, 1f); l.Scale = l.T.localScale;
            parts.Add(l);
            if (i % 2 == 0) yield return null;
        }
        Sparks(to, 8, Color.white, 0.8f);
        yield return new WaitForSecondsRealtime(0.15f);
        // 끌어당기듯 감겨 들어간다
        foreach (Particle l in parts) l.Velocity = -dir * len * 2.5f;
    }

    private void SummonFx(Vector3 at, Color c)
    {
        float k = Cell;
        Particle circle = P(FxSprites.Ring, at, Vector3.zero, new Color(c.r, c.g, c.b, 0.9f), 0.9f, 0.3f * k, grow: 2.2f, order: 206);
        Particle disc = P(FxSprites.Soft, at, Vector3.zero, new Color(c.r * 0.3f, c.g * 0.3f, c.b * 0.3f, 0.7f), 1.0f, 1.2f * k, order: 9);
        for (int i = 0; i < 22; i++)
            P(FxSprites.Soft, at + Rand2(0.45f * k), Vector3.up * Random.Range(0.8f, 2f) * k, new Color(c.r, c.g, c.b, 0.6f), Random.Range(0.6f, 1.1f), 0.28f * k, gravity: -0.5f * k, drag: 0.5f, order: 255, fadeIn: true);
    }

    private void CoinsFx(Vector3 at, int n)
    {
        float k = Cell;
        Color gold = Main(Theme.Gold);
        for (int i = 0; i < 8 * n; i++)
            P(FxSprites.Square, at + Vector3.up * 0.2f * k, new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(2f, 3.6f), 0f) * k, Color.Lerp(gold, Color.white, Random.value * 0.4f), Random.Range(0.6f, 0.9f), 0.1f * k, gravity: 9f * k, spin: Random.Range(-720f, 720f), order: 263);
        Ring(at, gold, 0.3f, 1.6f, 0.35f);
    }

    private void BreathFx(Vector3 at, Color c)
    {
        float k = Cell;
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f;
            P(FxSprites.Soft, at + Dir2(a) * 0.55f * k, (Dir2(a + 100f) * 0.8f + Vector3.up * 0.4f) * k, new Color(c.r, c.g, c.b, 0.5f), 0.9f, 0.2f * k, drag: 1f, order: 256, fadeIn: true);
        }
        Ring(at, c, 1.2f, 0.4f, 0.6f);
    }

    private void InsightFx(Vector3 at, Color c)
    {
        float k = Cell;
        Ring(at, c, 0.2f, 1.4f, 0.4f);
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45f;
            Particle r = P(FxSprites.Square, at + Dir2(a) * 0.35f * k, Dir2(a) * 1.6f * k, new Color(c.r, c.g, c.b, 0.85f), 0.3f, 0.12f * k, rot: a, order: 262);
            r.T.localScale = new Vector3(r.Scale.x * 2.5f, r.Scale.y * 0.4f, 1f); r.Scale = r.T.localScale;
        }
        Sparks(at + Vector3.up * 0.4f * k, 6, Color.white, 0.6f);
    }

    private void AuraFx(Vector3 at, Color c)
    {
        Ring(at, c, 0.4f, 1.9f, 0.45f);
        Rise(at, c, 22);
        StartCoroutine(Later(0.2f, () => Ring(at, Color.Lerp(c, Color.white, 0.5f), 1.6f, 0.5f, 0.4f)));
    }

    private void WindLines(Vector3 at, Vector3 towards, Color c)
    {
        float k = Cell;
        Vector3 dir = towards.sqrMagnitude > 0.0001f ? towards.normalized : Vector3.right;
        Vector3 perp = new Vector3(-dir.y, dir.x, 0f);
        for (int i = 0; i < 6; i++)
        {
            Vector3 s = at + perp * Random.Range(-0.4f, 0.4f) * k - dir * 0.2f * k;
            Streak(s, s + dir * Random.Range(0.6f, 1.1f) * k, new Color(1f, 1f, 1f, 0.5f), 0.03f * k, 0.22f);
        }
    }

    private void Gather(Vector3 at, Color c, float time)
    {
        // 행동 전: 주변에서 기운이 모여든다
        float k = Cell;
        int n = Mathf.Clamp(Mathf.RoundToInt(time * 40f), 6, 20);
        for (int i = 0; i < n; i++)
        {
            Vector3 start = at + Dir2(Random.Range(0f, 360f)) * Random.Range(0.6f, 0.9f) * k;
            float life = Mathf.Max(0.15f, time * Random.Range(0.6f, 1f));
            P(FxSprites.Soft, start, (at - start) / life, new Color(c.r, c.g, c.b, 0.7f), life, 0.12f * k, order: 257, fadeIn: true);
        }
    }

    // ── 공용 조각 ──
    private void Ring(Vector3 at, Color c, float from, float to, float life)
    {
        float k = Cell;
        Particle p = P(FxSprites.Ring, at, Vector3.zero, c, life, from * k, order: 254);
        p.Grow = (to - from) / Mathf.Max(0.01f, from) / life;
    }

    private void Burst(Vector3 at, Sprite sprite, int n, Color c, float speed, float size, float life, float gravity = 0f)
    {
        float k = Cell;
        for (int i = 0; i < n; i++)
            P(sprite, at, Dir2(Random.Range(0f, 360f)) * Random.Range(0.4f, 1f) * speed * k, c, Random.Range(life * 0.6f, life), size * k, gravity: gravity * k, spin: Random.Range(-600f, 600f), drag: 2f, order: 259);
    }

    private void Sparks(Vector3 at, int n, Color c, float speed) => Burst(at, FxSprites.Shard, n, Color.Lerp(c, Color.white, 0.4f), 3.5f * speed, 0.09f, 0.3f);

    private void Rise(Vector3 at, Color c, int n)
    {
        float k = Cell;
        for (int i = 0; i < n; i++)
            P(FxSprites.Soft, at + Rand2(0.4f * k), new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.8f, 1.6f), 0f) * k, new Color(c.r, c.g, c.b, 0.75f), Random.Range(0.5f, 0.9f), 0.14f * k, gravity: -0.5f * k, order: 252, fadeIn: true);
    }

    private void CellFlash(Vector3 at, Color c, float life)
    {
        Particle p = P(FxSprites.Square, at, Vector3.zero, c, life, 0.94f * Cell, order: 62);
        p.Grow = -0.3f;
    }

    private void Streak(Vector3 a, Vector3 b, Color c, float thickness, float life)
    {
        Vector3 d = b - a; float len = d.magnitude; if (len < 0.001f) return;
        Particle p = P(FxSprites.Square, (a + b) * 0.5f, Vector3.zero, c, life, 1f, rot: Angle(d), order: 265);
        p.T.localScale = new Vector3(len, thickness, 1f); p.Scale = p.T.localScale;
    }

    // ───────────────────────── 파티클 ─────────────────────────

    private sealed class Particle
    {
        public Transform T; public SpriteRenderer R;
        public Vector3 Velocity, Scale; public Color Color;
        public float Life, Max, Gravity, Spin, Grow, Drag; public bool FadeIn;
    }

    private readonly List<Particle> _live = new List<Particle>();
    private readonly Stack<Particle> _pool = new Stack<Particle>();

    private Particle P(Sprite sprite, Vector3 pos, Vector3 velocity, Color color, float life, float size,
        float rot = 0f, float gravity = 0f, float spin = 0f, float grow = 0f, float drag = 0f, int order = 250, bool fadeIn = false)
    {
        Particle p;
        if (_pool.Count > 0) p = _pool.Pop();
        else
        {
            var go = new GameObject("Vfx");
            go.transform.SetParent(_root, false);
            p = new Particle { T = go.transform, R = go.AddComponent<SpriteRenderer>() };
        }
        p.T.gameObject.SetActive(true);
        p.R.sprite = sprite; p.R.sortingOrder = order;
        p.T.position = new Vector3(pos.x, pos.y, pos.z - 0.05f);
        p.T.rotation = Quaternion.Euler(0f, 0f, rot);
        p.Scale = Vector3.one * size; p.T.localScale = p.Scale;
        p.Velocity = velocity; p.Color = color; p.R.color = fadeIn ? new Color(color.r, color.g, color.b, 0f) : color;
        p.Life = 0f; p.Max = Mathf.Max(0.02f, life);
        p.Gravity = gravity; p.Spin = spin; p.Grow = grow; p.Drag = drag; p.FadeIn = fadeIn;
        _live.Add(p);
        return p;
    }

    private void StepParticles()
    {
        float dt = Time.unscaledDeltaTime;
        for (int i = _live.Count - 1; i >= 0; i--)
        {
            Particle p = _live[i];
            p.Life += dt;
            if (p.Life >= p.Max || p.T == null)
            {
                if (p.T != null) { p.T.gameObject.SetActive(false); _pool.Push(p); }
                _live.RemoveAt(i);
                continue;
            }
            float u = p.Life / p.Max;
            p.Velocity += Vector3.down * p.Gravity * dt;
            if (p.Drag > 0f) p.Velocity *= Mathf.Exp(-p.Drag * dt);
            p.T.position += p.Velocity * dt;
            if (p.Spin != 0f) p.T.Rotate(0f, 0f, p.Spin * dt);
            if (p.Grow != 0f) p.T.localScale = p.Scale * Mathf.Max(0.01f, 1f + p.Grow * p.Life);
            float a = p.FadeIn ? Mathf.Sin(u * Mathf.PI) : 1f - u * u;
            p.R.color = new Color(p.Color.r, p.Color.g, p.Color.b, p.Color.a * a);
        }
    }
}
