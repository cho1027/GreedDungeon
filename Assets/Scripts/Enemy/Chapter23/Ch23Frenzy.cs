using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 피구더기 페이즈 전환 "폭주": 몸을 웅크린 뒤 주변으로 혈액을 분출해 전투 공간에 혈액 지대를 만들고,
/// 이후 더 빠르게 움직인다 (행동 뒤 이동 칸 수 증가).
/// </summary>
[CreateAssetMenu(menuName = "GridDungeon/Enemy/Ch23/Frenzy", fileName = "Ch23Frenzy")]
public class Ch23Frenzy : EnemyAction
{
    [Header("혈액 지대")]
    [Tooltip("자기 주변 이 반지름 안의 칸에 혈액 지대 (3 = 7x7)")]
    [Min(1)][SerializeField] private int _radius = 3;
    [Tooltip("범위 안 칸마다 지대가 생길 확률")]
    [Range(0f, 1f)][SerializeField] private float _chance = 0.55f;
    [SerializeField] private HazardZoneKind _zone = HazardZoneKind.Blood;
    [Min(1)][SerializeField] private int _zoneTurns = 2;
    [Min(0)][SerializeField] private int _zoneDamage = 2;

    [Header("이동 속도")]
    [Tooltip("폭주 후 이동 턴에 움직이는 칸 수 (0 = 그대로). 공격 후 추가 이동은 없다 (1턴에 1행동)")]
    [Min(0)][SerializeField] private int _chaseSteps = 2;

    [Header("연출")]
    [Min(0f)][SerializeField] private float _crouchTime = 0.5f;

    public override void Plan(EnemyController enemy, EnemyIntent intent)
    {
        intent.Facing = enemy.Facing;
        intent.Value = 0;
        intent.ValueLabel = "!";
    }

    public override IEnumerator Execute(EnemyController enemy, EnemyIntent intent)
    {
        if (enemy.ActionDelay > 0f) yield return new WaitForSeconds(enemy.ActionDelay);
        if (enemy.Room == null) yield break;

        // 몸을 웅크린다
        Transform t = enemy.transform;
        Vector3 scale = t.localScale;
        float time = 0f;
        while (time < _crouchTime)
        {
            time += Time.deltaTime;
            float k = Mathf.Sin(Mathf.Clamp01(time / _crouchTime) * Mathf.PI);
            t.localScale = new Vector3(scale.x * (1f + 0.15f * k), scale.y * (1f - 0.25f * k), scale.z);
            yield return null;
        }
        t.localScale = scale;

        // 주변으로 혈액 분출
        RoomGrid grid = enemy.Room.Grid;
        HazardZones zones = HazardZones.Get(enemy.Room);
        int made = 0;
        for (int x = -_radius; x <= _radius; x++)
        {
            for (int y = -_radius; y <= _radius; y++)
            {
                if (x == 0 && y == 0) continue;
                Vector2Int c = enemy.Cell + new Vector2Int(x, y);
                if (!grid.InBounds(c) || !grid.IsTerrainWalkable(c)) continue;
                bool ring = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) == 1; // 바로 주변은 항상
                if (!ring && Random.value > _chance) continue;
                zones.AddZone(c, _zoneTurns, _zoneDamage, _zone);
                made++;
            }
        }
        zones.AddZone(enemy.Cell, _zoneTurns, _zoneDamage, _zone); // 자기 칸 (혈액 지대 위 강화)

        // 더 빠르게: 공격이 닿지 않는 턴에 한 번에 더 멀리 움직인다 (공격 + 이동을 한 턴에 하지는 않는다)
        if (_chaseSteps > 0) enemy.SetMoveWhenOutOfRange(true, _chaseSteps);

        if (GameFx.Instance != null)
            GameFx.Instance.Banner(DisplayName, "피의 폭식자", new Color(0.85f, 0.1f, 0.15f, 1f), 1.2f);

        Debug.Log($"[Enemy] {enemy.name} {DisplayName} → 혈액 지대 {made + 1}칸, 이동 {_chaseSteps}칸", enemy);
    }
}
