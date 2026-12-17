#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// 2·3스테이지 기획서 내용(몬스터 12종 + 소환체 3종, 행동, 수치, 이미지, 방 데이터, 스테이지 목록)을 에셋으로 한 번에 만든다.
///
/// - 프로젝트를 열었을 때 Assets/prefab/Chapter3/Prefabs/BloodGrub.prefab 이 없으면 자동으로 한 번 실행된다.
/// - 메뉴 GreedDungeon → 2·3챕터 몬스터 만들기 로 언제든 다시 만들 수 있다 (같은 경로의 에셋은 값만 덮어쓴다).
///
/// 만드는 것
///  Assets/Art/Chapter2, Chapter3/      몬스터 픽셀 아트 (64x64 PNG 가 들어 있다. 파일이 없을 때만 코드로 임시 그림을 그린다)
///  Assets/Resources/GreedDungeon/      산성 지대 / 혈액 지대 이미지, StageRoomCatalog (스테이지별 방 목록)
///  Assets/prefab/Chapter2, Chapter3/   Actions / Selectors / Prefabs / Rooms
///
/// 스테이지 흐름
///  1스테이지(시체왕) → 보스 처치 → 보스방 포탈 → 2스테이지(대왕 슬라임) → 포탈 → 3스테이지(피구더기) → 처치 시 판 클리어
///  2·3스테이지는 1스테이지와 같은 방 프리팹(Room 1~12, Room Elite 1~2, 보스방)을 쓰고 방 내용(RoomData)만 바꾼다.
/// </summary>
[InitializeOnLoad]
public static class Chapter23Builder
{
    private const string ResourceDir = "Assets/Resources/GreedDungeon";
    private const string IconDir = "Assets/Art/Chapter1";
    private const string MonsterTemplate = "Assets/prefab/Monster.prefab";
    private const string WallPrefab = "Assets/prefab/Wall.prefab";
    private const string LockDoorsTrigger = "Assets/prefab/Roomdata/LockDoorsUntilCleared.asset";
    private const string CatalogPath = ResourceDir + "/StageRoomCatalog.asset";
    private const string DoneMarker = "Assets/prefab/Chapter3/Prefabs/BloodGrub.prefab";

    private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

    // 현재 만드는 챕터의 폴더
    private static string _root;
    private static string ActionDir => _root + "/Actions";
    private static string SelectorDir => _root + "/Selectors";
    private static string PrefabDir => _root + "/Prefabs";
    private static string RoomDir => _root + "/Rooms";

    static Chapter23Builder()
    {
        EditorApplication.delayCall += TryAutoBuild;
    }

    private static void TryAutoBuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += TryAutoBuild;
            return;
        }
        if (File.Exists(DoneMarker)) return;
        if (!File.Exists(MonsterTemplate) && !File.Exists("Assets/prefab/Chapter1/Prefabs/CorpseKing.prefab"))
        {
            // 1챕터 빌더가 먼저 돌아야 아이콘이 생긴다 → 다음 기회에
            EditorApplication.delayCall += TryAutoBuild;
            return;
        }

        Debug.Log("[Chapter23Builder] 2·3챕터 몬스터 에셋이 없어 자동으로 만듭니다.");
        Build();
    }

    // ───────────────────────── 메뉴 ─────────────────────────

    [MenuItem("GreedDungeon/2·3챕터 몬스터 만들기 (다시 만들기)", priority = 1)]
    public static void Build()
    {
        Selection.activeObject = null;
        EnsureFolder("Assets/Art/Chapter2");
        EnsureFolder("Assets/Art/Chapter3");
        EnsureFolder(ResourceDir);
        foreach (string root in new[] { "Assets/prefab/Chapter2", "Assets/prefab/Chapter3" })
        {
            EnsureFolder(root + "/Actions");
            EnsureFolder(root + "/Selectors");
            EnsureFolder(root + "/Prefabs");
            EnsureFolder(root + "/Rooms");
        }

        WriteArtFiles();
        AssetDatabase.Refresh();
        ConfigureSprites();

        try
        {
            StageRoomCatalog.StageRooms stage2 = BuildChapter2();
            StageRoomCatalog.StageRooms stage3 = BuildChapter3();
            BuildCatalog(stage2, stage3);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Chapter23Builder] 완료: Assets/prefab/Chapter2, Chapter3 (몬스터 15종, 방 데이터 18개), " + CatalogPath);
        }
        catch (Exception e)
        {
            Debug.LogError($"[Chapter23Builder] 만드는 중 오류: {e}");
        }
    }

    // ───────────────────────── 이미지 ─────────────────────────

    private static string ArtPath(string folder, string name)
    {
        switch (folder)
        {
            case "Art2": return $"Assets/Art/Chapter2/{name}.png";
            case "Art3": return $"Assets/Art/Chapter3/{name}.png";
            default: return $"{ResourceDir}/{name}.png";
        }
    }

    private static void WriteArtFiles()
    {
        foreach (var e in Chapter23Art.Entries)
        {
            string path = ArtPath(e.folder, e.name);
            if (File.Exists(path)) continue;
            Texture2D tex = e.draw();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }

    private static void ConfigureSprites()
    {
        Sprites.Clear();
        var paths = new List<(string name, string path)>();
        foreach (var e in Chapter23Art.Entries) paths.Add((e.name, ArtPath(e.folder, e.name)));
        foreach (string icon in new[] { "Icon_Attack", "Icon_Buff", "Icon_Defend", "Icon_Drain", "Icon_HeavyAttack",
                                        "Icon_Magic", "Icon_Pierce", "Icon_Ranged", "Icon_Rot", "Icon_Summon", "Icon_Warning" })
            paths.Add((icon, $"{IconDir}/{icon}.png"));

        foreach (var (name, path) in paths)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;

            // 이미지 크기와 상관없이 항상 1칸(1 유닛) 크기가 되도록 (32x32 = 32, 64x64 = 64)
            // → 머리 위 예고 아이콘·체력 표시 크기가 1챕터 몬스터와 같다
            importer.GetSourceTextureWidthAndHeight(out int texW, out int texH);
            float ppu = Mathf.Max(32, Mathf.Max(texW, texH));

            bool dirty = importer.textureType != TextureImporterType.Sprite ||
                         importer.spriteImportMode != SpriteImportMode.Single ||
                         Math.Abs(importer.spritePixelsPerUnit - ppu) > 0.01f ||
                         importer.filterMode != FilterMode.Point ||
                         importer.textureCompression != TextureImporterCompression.Uncompressed;
            if (dirty)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = ppu;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null) Sprites[name] = sprite;
        }
    }

    private static Sprite S(string name)
    {
        if (Sprites.TryGetValue(name, out Sprite s)) return s;
        Debug.LogWarning($"[Chapter23Builder] 이미지 '{name}' 을 찾지 못했습니다.");
        return null;
    }

    // ───────────────────────── 2스테이지: 대왕 슬라임 ─────────────────────────

    private static StageRoomCatalog.StageRooms BuildChapter2()
    {
        _root = "Assets/prefab/Chapter2";

        // ── 소환체 / 분열체 (먼저 만들어야 소환 행동에 연결할 수 있다)
        var smallHit = Act<Ch1LineAttack>("SmallSlime_Hit", "몸통 박치기", "Icon_Attack",
            F("_damage", 3), F("_minRange", 1), F("_maxRange", 1));
        var smallSel = Sel<SequenceActionSelector>("SmallSlime_Selector", F("_sequence", L(smallHit)), F("_loop", true));
        GameObject smallSlime = MakeMonster("SmallSlime", "작은 슬라임", "Small_Slime", 6, smallSel, EnemyRank.Normal, EnemyPostMove.Chase, null);

        var mutantBitHit = Act<Ch1LineAttack>("MutantBit_Hit", "몸통 박치기", "Icon_Attack",
            F("_damage", 3), F("_minRange", 1), F("_maxRange", 1));
        var mutantBitSel = Sel<SequenceActionSelector>("MutantBit_Selector", F("_sequence", L(mutantBitHit)), F("_loop", true));
        GameObject mutantBit = MakeMonster("MutantBit", "변이 조각", "Mutant_Bit", 8, mutantBitSel, EnemyRank.Normal, EnemyPostMove.Chase, null);

        var kingBitHit = Act<Ch1LineAttack>("KingBit_Hit", "몸통 박치기", "Icon_Attack",
            F("_damage", 4), F("_minRange", 1), F("_maxRange", 1));
        var kingBitSel = Sel<SequenceActionSelector>("KingBit_Selector", F("_sequence", L(kingBitHit)), F("_loop", true));
        GameObject kingBit = MakeMonster("KingSlimeBit", "분리된 점액", "King_Bit", 12, kingBitSel, EnemyRank.Normal, EnemyPostMove.Chase, null);

        // ── 분열 슬라임 (체력 24): 점액 던지기 ↔ 몸체 튀기기, 처치 시 작은 슬라임 2마리
        var splitThrow = Act<Ch23DelayedArea>("SplitSlime_Throw", "점액 던지기", "Icon_Warning",
            F("_damage", 5), F("_center", Ch1AreaCenter.Player), F("_shape", Ch23AreaShape.Square), F("_radius", 1));
        var splitBounce = Act<Ch23CrossAttack>("SplitSlime_Bounce", "몸체 튀기기", "Icon_Attack",
            F("_damage", 6), F("_radius", 2));
        var splitSel = Sel<SequenceActionSelector>("SplitSlime_Selector", F("_sequence", L(splitThrow, splitBounce)), F("_loop", true));
        GameObject splitSlime = MakeMonster("SplitSlime", "분열 슬라임", "Split_Slime", 24, splitSel, EnemyRank.Normal, EnemyPostMove.Chase,
            go =>
            {
                SplitOnDeath split = go.GetComponent<SplitOnDeath>();
                if (split == null) split = go.AddComponent<SplitOnDeath>();
                Edit(split, so => { Set(so, "_prefab", smallSlime); Set(so, "_count", 2); Set(so, "_fill", 0.7f); });
            });

        // ── 산성 슬라임 (체력 20): 직선이면 탄환/관통포(연속 불가), 아니면 산성 폭발. 거리 유지
        var acidShot = Act<Ch23LineAttack>("AcidSlime_Shot", "산성 탄환", "Icon_Ranged",
            F("_damage", 6), F("_minRange", 1), F("_maxRange", 5), F("_stopAtObstacles", true),
            F("_extras.zone", HazardZoneKind.Acid), F("_extras.zoneTurns", 2), F("_extras.zoneDamage", 2), F("_extras.zoneOnlyLastCell", true));
        var acidCannon = Act<Ch23LineAttack>("AcidSlime_Cannon", "산성 관통포", "Icon_Pierce",
            F("_damage", 9), F("_minRange", 1), F("_maxRange", 5), F("_stopAtObstacles", false));
        var acidBurst = Act<Ch23DelayedArea>("AcidSlime_Burst", "산성 폭발", "Icon_Warning",
            F("_damage", 5), F("_center", Ch1AreaCenter.Player), F("_radius", 1),
            F("_zone", HazardZoneKind.Acid), F("_zoneTurns", 2), F("_zoneDamage", 2));
        var acidSel = Sel<Ch1ArcherSelector>("AcidSlime_Selector",
            F("_normalShot", acidShot), F("_pierceShot", acidCannon), F("_diagonalShot", acidBurst), F("_range", 5));
        GameObject acidSlime = MakeMonster("AcidSlime", "산성 슬라임", "Acid_Slime", 20, acidSel, EnemyRank.Normal, EnemyPostMove.KeepDistance, null);

        // ── 점착 슬라임 (체력 30): 점액 사슬(끌어당기기) / 점액 분출(점착)
        var stickyChain = Act<Ch23LineAttack>("StickySlime_Chain", "점액 사슬", "Icon_Ranged",
            F("_damage", 4), F("_minRange", 1), F("_maxRange", 4), F("_stopAtObstacles", true), F("_extras.pullCells", 2));
        var stickySpew = Act<Ch23AreaAttack>("StickySlime_Spew", "점액 분출", "Icon_Attack",
            F("_damage", 5), F("_center", Ch1AreaCenter.Self), F("_radius", 1), F("_extras.stickyTurns", 1));
        var stickySel = Sel<Ch23StickySelector>("StickySlime_Selector",
            F("_chain", stickyChain), F("_spew", stickySpew), F("_chainRange", 4));
        GameObject stickySlime = MakeMonster("StickySlime", "점착 슬라임", "Sticky_Slime", 30, stickySel, EnemyRank.Normal, EnemyPostMove.Chase, null);

        // ── 응고된 슬라임 (엘리트, 체력 85): [점액 갑옷 / 지면 진동] → [몸체 강타 / 응고 충격파]
        var hardArmor = Act<Ch1Guard>("HardSlime_Armor", "점액 갑옷", "Icon_Defend",
            F("_shield", 10), F("_shieldTurns", 1), F("_armorGain", 0));
        var hardQuake = Act<Ch23DelayedArea>("HardSlime_Quake", "지면 진동", "Icon_Warning",
            F("_damage", 7), F("_center", Ch1AreaCenter.Self), F("_radius", 1));
        var hardSlam = Act<Ch23LineAttack>("HardSlime_Slam", "몸체 강타", "Icon_HeavyAttack",
            F("_damage", 11), F("_minRange", 1), F("_maxRange", 2), F("_stopAtObstacles", true));
        var hardShock = Act<Ch23CrossAttack>("HardSlime_Shockwave", "응고 충격파", "Icon_Attack",
            F("_damage", 9), F("_radius", 3));
        var hardSel = Sel<Ch1AlternatingSelector>("HardSlime_Selector",
            F("_groupA", L(hardArmor, hardQuake)), F("_groupB", L(hardSlam, hardShock)));
        GameObject hardSlime = MakeMonster("HardenedSlime", "응고된 슬라임", "Hard_Slime", 85, hardSel, EnemyRank.Elite, EnemyPostMove.Chase, null);

        // ── 변이 슬라임 (엘리트, 체력 65): 기본(점액 포격) → 가시(가시 분출) → 분열(소환) 순서
        var mutantBarrage = Act<Ch23DelayedArea>("MutantSlime_Barrage", "점액 포격", "Icon_Warning",
            F("_damage", 7), F("_center", Ch1AreaCenter.Player), F("_radius", 1));
        var mutantSpike = Act<Ch23CrossAttack>("MutantSlime_Spike", "가시 분출", "Icon_Pierce",
            F("_damage", 9), F("_radius", 2));
        var mutantSplit = Act<Ch23Summon>("MutantSlime_Split", "분열", "Icon_Summon",
            F("_prefabs", L(mutantBit)), F("_count", 1), F("_maxAlive", 2), F("_fill", 0.7f));
        var mutantSel = Sel<SequenceActionSelector>("MutantSlime_Selector",
            F("_sequence", L(mutantBarrage, mutantSpike, mutantSplit)), F("_loop", true));
        GameObject mutantSlime = MakeMonster("MutantSlime", "변이 슬라임", "Mutant_Slime", 65, mutantSel, EnemyRank.Elite, EnemyPostMove.Chase,
            go =>
            {
                Ch23FormView view = go.GetComponent<Ch23FormView>();
                if (view == null) view = go.AddComponent<Ch23FormView>();
                Edit(view, so => SetForms(so,
                    ("기본 형태", L(mutantBarrage), S("Mutant_Slime")),
                    ("가시 형태", L(mutantSpike), S("Mutant_Slime_Spike")),
                    ("분열 형태", L(mutantSplit), S("Mutant_Slime_Split"))));
            });

        // ── 대왕 슬라임 (보스, 체력 240): 이동하지 않음
        var kingSlam = Act<Ch23LineAttack>("KingSlime_Slam", "점액 강타", "Icon_HeavyAttack",
            F("_damage", 10), F("_minRange", 1), F("_maxRange", 3), F("_stopAtObstacles", false));
        var kingBlast = Act<Ch23DelayedArea>("KingSlime_Blast", "점액 폭발", "Icon_Warning",
            F("_damage", 12), F("_center", Ch1AreaCenter.Self), F("_radius", 2));
        var kingSpray = Act<Ch23AreaAttack>("KingSlime_AcidSpray", "산성 분출", "Icon_Rot",
            F("_damage", 6), F("_center", Ch1AreaCenter.Self), F("_radius", 2), F("_diamond", true), // 마름모 12칸
            F("_extras.zone", HazardZoneKind.Acid), F("_extras.zoneTurns", 2), F("_extras.zoneDamage", 2));
        var kingSplit = Act<Ch23Summon>("KingSlime_Split", "슬라임 분열", "Icon_Summon",
            F("_prefabs", L(kingBit)), F("_count", 2), F("_maxAlive", 2), F("_fill", 0.75f));
        var kingDrop = Act<Ch23DelayedArea>("KingSlime_Drop", "점액 낙하", "Icon_Warning",
            F("_damage", 10), F("_center", Ch1AreaCenter.Player), F("_radius", 1));
        // 점액 낙하는 따로 한 턴을 쓴다 (1턴에 1행동). 예전 버전의 '행동 + 낙하' 콤보 에셋은 지운다
        foreach (string old in new[] { "KingSlime_Slam+Drop", "KingSlime_Blast+Drop", "KingSlime_Spray+Drop", "KingSlime_Split+Drop" })
            if (File.Exists($"{ActionDir}/{old}.asset")) AssetDatabase.DeleteAsset($"{ActionDir}/{old}.asset");
        var kingSel = Sel<Ch23KingSlimeSelector>("KingSlime_Selector",
            F("_groupA", L(kingSlam, kingBlast)), F("_groupB", L(kingSpray, kingSplit)),
            F("_drop", kingDrop), F("_dropInterval", 3));
        GameObject kingSlime = MakeMonster("KingSlime", "대왕 슬라임", "King_Slime", 240, kingSel, EnemyRank.Boss, EnemyPostMove.None,
            go =>
            {
                KillMinionsOnDeath kill = go.GetComponent<KillMinionsOnDeath>();
                if (kill == null) kill = go.AddComponent<KillMinionsOnDeath>();
                Edit(kill, so => Set(so, "_onlySummoned", true));
                Edit(go.GetComponent<EnemyController>(), so => Set(so, "_isBoss", true));
            });

        // ── 방 데이터 (바닥 11x7, 문 앞 칸 (0,3) (10,3) (5,0) (5,6) 은 비워 둔다)
        var normals = new List<RoomData>
        {
            Room("Ch2_Normal_1", RoomType.Normal, M(splitSlime, 3, 4), M(splitSlime, 7, 2), M(acidSlime, 8, 5)),
            Room("Ch2_Normal_2", RoomType.Normal, M(acidSlime, 2, 5), M(acidSlime, 8, 1), M(stickySlime, 5, 3), W(4, 1), W(6, 5)),
            Room("Ch2_Normal_3", RoomType.Normal, M(stickySlime, 3, 2), M(splitSlime, 7, 4), W(5, 2), W(5, 4)),
            Room("Ch2_Normal_4", RoomType.Normal, M(splitSlime, 4, 4), M(stickySlime, 7, 2), M(acidSlime, 9, 5), W(2, 2), W(8, 4)),
            Room("Ch2_Normal_5", RoomType.Normal, M(acidSlime, 2, 1), M(acidSlime, 8, 5), M(splitSlime, 5, 3),
                 W(4, 2), W(4, 4), W(6, 2), W(6, 4)),
            Room("Ch2_Normal_6", RoomType.Normal, M(stickySlime, 3, 5), M(stickySlime, 7, 1), M(acidSlime, 9, 4), W(5, 1), W(5, 5)),
        };
        var elites = new List<RoomData>
        {
            Room("Ch2_Elite_Hardened", RoomType.Elite, M(hardSlime, 6, 3, 1f), M(acidSlime, 9, 5), W(3, 1), W(3, 5)),
            Room("Ch2_Elite_Mutant", RoomType.Elite, M(mutantSlime, 6, 3, 1f), M(splitSlime, 8, 5)),
        };
        RoomData boss = Room("Ch2_Boss_KingSlime", RoomType.Boss, M(kingSlime, 5, 3, 1f));

        return new StageRoomCatalog.StageRooms
        {
            name = "2스테이지 - 대왕 슬라임",
            stage = 2,
            title = "대왕 슬라임의 점액굴",
            normalRooms = normals,
            eliteRooms = elites,
            bossRoom = boss
        };
    }

    // ───────────────────────── 3스테이지: 피구더기 ─────────────────────────

    private static StageRoomCatalog.StageRooms BuildChapter3()
    {
        _root = "Assets/prefab/Chapter3";

        // ── 흡혈 구더기 (체력 25): 포식 돌진 / 몸부림 / 흡혈
        var maggotCharge = Act<Ch23LineAttack>("BloodMaggot_Charge", "포식 돌진", "Icon_HeavyAttack",
            F("_damage", 7), F("_minRange", 1), F("_maxRange", 3), F("_stopAtObstacles", true), F("_moveTowardAfter", 2));
        var maggotThrash = Act<Ch23AreaAttack>("BloodMaggot_Thrash", "몸부림", "Icon_Attack",
            F("_damage", 5), F("_center", Ch1AreaCenter.Self), F("_radius", 1));
        var maggotDrain = Act<Ch23LineAttack>("BloodMaggot_Drain", "흡혈", "Icon_Drain",
            F("_damage", 5), F("_minRange", 1), F("_maxRange", 2), F("_stopAtObstacles", true), F("_lifeSteal", true));
        var maggotSel = Sel<Ch23MaggotSelector>("BloodMaggot_Selector",
            F("_charge", maggotCharge), F("_thrash", maggotThrash), F("_drain", maggotDrain), F("_chargeRange", 3), F("_drainRange", 2));
        GameObject bloodMaggot = MakeMonster("BloodMaggot", "흡혈 구더기", "Blood_Maggot", 25, maggotSel, EnemyRank.Normal, EnemyPostMove.Chase, null);

        // ── 기생충 (체력 18): 도약 공격 / 기생 부착(기생 표식). 2칸씩 이동
        var parasiteLeap = Act<Ch23LeapAttack>("Parasite_Leap", "도약 공격", "Icon_Attack",
            F("_damage", 5), F("_maxJump", 3), F("_radius", 1));
        var parasiteAttach = Act<Ch23LineAttack>("Parasite_Attach", "기생 부착", "Icon_Drain",
            F("_damage", 3), F("_minRange", 1), F("_maxRange", 2), F("_stopAtObstacles", true),
            F("_extras.markTurns", 2), F("_extras.markDamage", 2));
        var parasiteSel = Sel<Ch23ParasiteSelector>("Parasite_Selector",
            F("_leap", parasiteLeap), F("_attach", parasiteAttach), F("_attachRange", 2));
        GameObject parasite = MakeMonster("Parasite", "기생충", "Parasite", 18, parasiteSel, EnemyRank.Normal, EnemyPostMove.Chase,
            go => Edit(go.GetComponent<EnemyController>(), so => Set(so, "_chaseSteps", 2)));

        // ── 혈액 포자 (체력 20): 혈액 탄환 / 혈액 폭격 / 혈액 분출(혈액 지대). 거리 유지
        var sporeShot = Act<Ch23LineAttack>("BloodSpore_Shot", "혈액 탄환", "Icon_Ranged",
            F("_damage", 5), F("_minRange", 1), F("_maxRange", 5), F("_stopAtObstacles", true));
        var sporeBomb = Act<Ch23DelayedArea>("BloodSpore_Bomb", "혈액 폭격", "Icon_Warning",
            F("_damage", 8), F("_center", Ch1AreaCenter.Player), F("_radius", 1));
        var sporeGush = Act<Ch23CrossAttack>("BloodSpore_Gush", "혈액 분출", "Icon_Rot",
            F("_damage", 6), F("_radius", 3), F("_extras.zone", HazardZoneKind.Blood), F("_extras.zoneTurns", 2), F("_extras.zoneDamage", 2));
        var sporeSel = Sel<Ch23SporeSelector>("BloodSpore_Selector",
            F("_shot", sporeShot), F("_bomb", sporeBomb), F("_gush", sporeGush), F("_gushDistance", 2), F("_shotRange", 5));
        GameObject bloodSpore = MakeMonster("BloodSpore", "혈액 포자", "Blood_Spore", 20, sporeSel, EnemyRank.Normal, EnemyPostMove.KeepDistance,
            go => Edit(go.GetComponent<EnemyController>(), so => { Set(so, "_retreatDistance", 2); Set(so, "_retreatSteps", 1); }));

        // ── 기생 숙주 (엘리트, 체력 80): 소환 → 공격 2회 → 소환/강화. 죽으면 소환한 기생충도 사망
        var hostSweep = Act<Ch23ConeAttack>("ParasiteHost_Sweep", "육체 휩쓸기", "Icon_HeavyAttack",
            F("_damage", 10), F("_length", 3));
        var hostRot = Act<Ch23DelayedArea>("ParasiteHost_RotSpew", "부패 분출", "Icon_Warning",
            F("_damage", 6), F("_center", Ch1AreaCenter.Self), F("_radius", 2));
        var hostSummon = Act<Ch23Summon>("ParasiteHost_Summon", "기생충 소환", "Icon_Summon",
            F("_prefabs", L(parasite)), F("_count", 1), F("_maxAlive", 2), F("_fill", 0.85f));
        var hostBuff = Act<Ch23BuffSummons>("ParasiteHost_Empower", "기생 강화", "Icon_Buff",
            F("_amount", 2), F("_turns", 2));
        var hostSel = Sel<Ch23HostSelector>("ParasiteHost_Selector",
            F("_summon", hostSummon), F("_buff", hostBuff), F("_attacks", L(hostSweep, hostRot)), F("_attacksBeforeSupport", 2));
        GameObject host = MakeMonster("ParasiteHost", "기생 숙주", "Parasite_Host", 80, hostSel, EnemyRank.Elite, EnemyPostMove.Chase,
            go =>
            {
                KillMinionsOnDeath kill = go.GetComponent<KillMinionsOnDeath>();
                if (kill == null) kill = go.AddComponent<KillMinionsOnDeath>();
                Edit(kill, so => Set(so, "_onlySummoned", true));
            });

        // ── 거대 구더기 (엘리트, 체력 95): 난폭한 돌진 → 탈진 / 몸통 휩쓸기 / 몸부림
        var giantSweep = Act<Ch23ConeAttack>("GiantMaggot_Sweep", "몸통 휩쓸기", "Icon_HeavyAttack",
            F("_damage", 11), F("_length", 3));
        var giantRush = Act<Ch23LineAttack>("GiantMaggot_Rush", "난폭한 돌진", "Icon_Pierce",
            F("_damage", 12), F("_minRange", 1), F("_maxRange", 5), F("_stopAtObstacles", false), F("_moveTowardAfter", 3));
        var giantThrash = Act<Ch23AreaAttack>("GiantMaggot_Thrash", "몸부림", "Icon_Attack",
            F("_damage", 8), F("_center", Ch1AreaCenter.Self), F("_radius", 1));
        var giantExhaust = Act<Ch1Guard>("GiantMaggot_Exhausted", "탈진", "Icon_Defend",
            F("_shield", 5), F("_shieldTurns", 1), F("_armorGain", 0));
        var giantSel = Sel<Ch23GiantMaggotSelector>("GiantMaggot_Selector",
            F("_rush", giantRush), F("_exhaust", giantExhaust), F("_thrash", giantThrash), F("_sweep", giantSweep), F("_rushRange", 5));
        GameObject giantMaggot = MakeMonster("GiantMaggot", "거대 구더기", "Giant_Maggot", 95, giantSel, EnemyRank.Elite, EnemyPostMove.Chase,
            go => Edit(go.GetComponent<EnemyController>(), so => Set(so, "_nearDistance", 99))); // 탈진 중에는 움직이지 않는다

        // ── 피구더기 (최종 보스, 체력 300)
        var grubBite = Act<Ch23LineAttack>("BloodGrub_Bite", "물어뜯기", "Icon_Attack",
            F("_damage", 10), F("_minRange", 1), F("_maxRange", 2), F("_stopAtObstacles", false), F("_extras.bonusOnBloodZone", 3));
        var grubSweep = Act<Ch23ConeAttack>("BloodGrub_Sweep", "몸통 휩쓸기", "Icon_HeavyAttack",
            F("_damage", 12), F("_length", 3));
        var grubGush = Act<Ch23AreaAttack>("BloodGrub_BloodGush", "혈액 분출", "Icon_Rot",
            F("_damage", 6), F("_center", Ch1AreaCenter.Self), F("_radius", 2),
            F("_extras.zone", HazardZoneKind.Blood), F("_extras.zoneTurns", 2), F("_extras.zoneDamage", 2));
        var grubDrainCharge = Act<Ch23LineAttack>("BloodGrub_DrainCharge", "흡혈 돌진", "Icon_Drain",
            F("_damage", 8), F("_minRange", 1), F("_maxRange", 4), F("_stopAtObstacles", false), F("_lifeSteal", true), F("_moveTowardAfter", 2));
        var grubPhase1 = Sel<Ch1AlternatingSelector>("BloodGrub_Phase1_Selector",
            F("_groupA", L(grubBite, grubSweep)), F("_groupB", L(grubGush, grubDrainCharge)));

        var grubRush = Act<Ch23LineAttack>("BloodGrub_Rush", "난폭한 돌진", "Icon_Pierce",
            F("_damage", 14), F("_minRange", 1), F("_maxRange", 5), F("_stopAtObstacles", false), F("_moveTowardAfter", 3));
        var grubParaSpew = Act<Ch23CrossAttack>("BloodGrub_ParasiteSpew", "기생 분출", "Icon_Magic",
            F("_damage", 8), F("_radius", 3), F("_extras.markTurns", 2), F("_extras.markDamage", 2));
        var grubBurst = Act<Ch23DelayedArea>("BloodGrub_BloodBurst", "혈액 폭발", "Icon_Warning",
            F("_damage", 12), F("_center", Ch1AreaCenter.Player), F("_radius", 1));
        var grubFeast = Act<Ch23ConeAttack>("BloodGrub_Feast", "포식", "Icon_Drain",
            F("_damage", 15), F("_length", 2), F("_extras.lifeStealRatio", 0.5f), F("_extras.bonusOnBloodZone", 3));
        var grubPhase2 = Sel<Ch1AlternatingSelector>("BloodGrub_Phase2_Selector",
            F("_groupA", L(grubRush, grubParaSpew)), F("_groupB", L(grubBurst, grubFeast)));

        var grubFrenzy = Act<Ch23Frenzy>("BloodGrub_Frenzy", "폭주", "Icon_Warning",
            F("_radius", 3), F("_chance", 0.55f), F("_zone", HazardZoneKind.Blood), F("_zoneTurns", 2), F("_zoneDamage", 2), F("_chaseSteps", 2));
        var grubRage = Act<Ch1Rage>("BloodGrub_Rage", "광폭화", "Icon_Buff", F("_amount", 3), F("_turns", 2));
        var grubSel = Sel<Ch23BloodGrubSelector>("BloodGrub_Selector",
            F("_phase1", grubPhase1), F("_phase2", grubPhase2), F("_frenzy", grubFrenzy), F("_rage", grubRage),
            F("_phase2HealthRatio", 0.5f), F("_rageHealthRatio", 0.25f));
        // 보스: 공격 후 추가 이동 없음. 공격이 닿지 않는 턴은 이동만 한다 (1턴에 1행동)
        GameObject bloodGrub = MakeMonster("BloodGrub", "피구더기", "Blood_Grub", 300, grubSel, EnemyRank.Boss, EnemyPostMove.None,
            go =>
            {
                Edit(go.GetComponent<EnemyController>(), so =>
                {
                    Set(so, "_isBoss", true);
                    Set(so, "_bossCanBeDisplaced", true); // 피구더기는 밀치기·당기기에 움직인다
                    Set(so, "_moveWhenOutOfRange", true);
                    Set(so, "_chaseSteps", 1);
                });
                Ch23FormView view = go.GetComponent<Ch23FormView>();
                if (view == null) view = go.AddComponent<Ch23FormView>();
                Edit(view, so => SetForms(so,
                    ("굶주린 포식자", L(grubBite, grubSweep, grubGush, grubDrainCharge), S("Blood_Grub")),
                    ("피의 폭식자", L(grubFrenzy, grubRush, grubParaSpew, grubBurst, grubFeast, grubRage), S("Blood_Grub_Frenzy"))));
            });

        // ── 방 데이터
        var normals = new List<RoomData>
        {
            Room("Ch3_Normal_1", RoomType.Normal, M(bloodMaggot, 3, 4), M(bloodMaggot, 7, 2), M(bloodSpore, 9, 5)),
            Room("Ch3_Normal_2", RoomType.Normal, M(parasite, 4, 5), M(parasite, 6, 1), M(bloodSpore, 8, 4), W(2, 2), W(2, 4)),
            Room("Ch3_Normal_3", RoomType.Normal, M(bloodSpore, 2, 5), M(bloodSpore, 8, 1), M(bloodMaggot, 5, 3), W(4, 2), W(6, 4)),
            Room("Ch3_Normal_4", RoomType.Normal, M(parasite, 3, 2), M(bloodMaggot, 7, 4), M(bloodSpore, 9, 1), W(5, 2), W(5, 4)),
            Room("Ch3_Normal_5", RoomType.Normal, M(bloodMaggot, 2, 1), M(parasite, 8, 5), M(parasite, 5, 3),
                 W(4, 2), W(4, 4), W(6, 2), W(6, 4)),
            Room("Ch3_Normal_6", RoomType.Normal, M(bloodSpore, 3, 5), M(bloodSpore, 7, 1), M(bloodMaggot, 8, 4), W(5, 1), W(5, 5)),
        };
        var elites = new List<RoomData>
        {
            Room("Ch3_Elite_ParasiteHost", RoomType.Elite, M(host, 6, 3, 1f), M(bloodSpore, 9, 5), W(3, 1), W(3, 5)),
            Room("Ch3_Elite_GiantMaggot", RoomType.Elite, M(giantMaggot, 6, 3, 1f), M(parasite, 8, 1)),
        };
        RoomData boss = Room("Ch3_Boss_BloodGrub", RoomType.Boss, M(bloodGrub, 6, 3, 1f));

        return new StageRoomCatalog.StageRooms
        {
            name = "3스테이지 - 피구더기",
            stage = 3,
            title = "피구더기의 둥지",
            normalRooms = normals,
            eliteRooms = elites,
            bossRoom = boss
        };
    }

    // ───────────────────────── 스테이지 목록 ─────────────────────────

    private static void BuildCatalog(params StageRoomCatalog.StageRooms[] stages)
    {
        Asset<StageRoomCatalog>(CatalogPath, so =>
        {
            SerializedProperty list = so.FindProperty("_stages");
            list.arraySize = stages.Length;
            for (int i = 0; i < stages.Length; i++)
            {
                StageRoomCatalog.StageRooms s = stages[i];
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("name").stringValue = s.name;
                e.FindPropertyRelative("stage").intValue = s.stage;
                e.FindPropertyRelative("title").stringValue = s.title;
                WriteObjects(e.FindPropertyRelative("normalRooms"), s.normalRooms);
                WriteObjects(e.FindPropertyRelative("eliteRooms"), s.eliteRooms);
                e.FindPropertyRelative("bossRoom").objectReferenceValue = s.bossRoom;
            }
        });
    }

    private static void WriteObjects<T>(SerializedProperty array, IList<T> items) where T : Object
    {
        array.arraySize = items.Count;
        for (int i = 0; i < items.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    // ───────────────────────── 에셋 도우미 (Chapter1Builder 와 같은 방식) ─────────────────────────

    private readonly struct Field
    {
        public readonly string Key;
        public readonly object Value;

        public Field(string key, object value)
        {
            Key = key;
            Value = value;
        }
    }

    private static Field F(string key, object value) => new Field(key, value);

    private static Object[] L(params Object[] items) => items;

    private static T Act<T>(string file, string displayName, string icon, params Field[] fields) where T : EnemyAction
    {
        return Asset<T>($"{ActionDir}/{file}.asset", so =>
        {
            Set(so, "_displayName", displayName);
            Set(so, "_icon", S(icon));
            Set(so, "_showValue", true);
            foreach (Field f in fields) Set(so, f.Key, f.Value);
        });
    }

    private static Ch23Combo Combo(string file, string displayName, string icon, EnemyAction main, EnemyAction followUp)
    {
        return Act<Ch23Combo>(file, displayName, icon, F("_main", main), F("_followUp", followUp));
    }

    private static T Sel<T>(string file, params Field[] fields) where T : EnemyActionSelector
    {
        return Asset<T>($"{SelectorDir}/{file}.asset", so =>
        {
            foreach (Field f in fields) Set(so, f.Key, f.Value);
        });
    }

    private static T Asset<T>(string path, Action<SerializedObject> setup) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
        }
        Edit(asset, setup);
        return asset;
    }

    private static void Edit(Object target, Action<SerializedObject> setup)
    {
        if (target == null) return;
        var so = new SerializedObject(target);
        setup(so);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }

    private static void Set(SerializedObject so, string name, object value)
    {
        SerializedProperty p = so.FindProperty(name);
        if (p == null)
        {
            Debug.LogWarning($"[Chapter23Builder] {so.targetObject.GetType().Name} 에 '{name}' 필드가 없습니다.");
            return;
        }

        if (value == null) p.objectReferenceValue = null;
        else if (value is Enum e)
        {
            if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = Convert.ToInt32(e);
            else p.intValue = Convert.ToInt32(e);
        }
        else if (value is int i) p.intValue = i;
        else if (value is bool b) p.boolValue = b;
        else if (value is float f) p.floatValue = f;
        else if (value is string s) p.stringValue = s;
        else if (value is Vector2Int v) p.vector2IntValue = v;
        else if (value is Color c) p.colorValue = c;
        else if (value is Object o) p.objectReferenceValue = o;
        else if (value is IList list)
        {
            p.arraySize = list.Count;
            for (int k = 0; k < list.Count; k++)
                p.GetArrayElementAtIndex(k).objectReferenceValue = list[k] as Object;
        }
        else Debug.LogWarning($"[Chapter23Builder] '{name}' 에 넣을 수 없는 값: {value}");
    }

    /// <summary>Ch23FormView 의 형태 목록</summary>
    private static void SetForms(SerializedObject so, params (string name, Object[] actions, Sprite sprite)[] forms)
    {
        SerializedProperty list = so.FindProperty("_forms");
        list.arraySize = forms.Length;
        for (int i = 0; i < forms.Length; i++)
        {
            SerializedProperty e = list.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("name").stringValue = forms[i].name;
            SerializedProperty actions = e.FindPropertyRelative("actions");
            actions.arraySize = forms[i].actions.Length;
            for (int k = 0; k < forms[i].actions.Length; k++)
                actions.GetArrayElementAtIndex(k).objectReferenceValue = forms[i].actions[k];
            e.FindPropertyRelative("sprite").objectReferenceValue = forms[i].sprite;
            e.FindPropertyRelative("color").colorValue = Color.white;
        }
    }

    // ───────────────────────── 프리팹 ─────────────────────────

    private static GameObject MakeMonster(string file, string displayName, string sprite, int health,
                                          EnemyActionSelector selector, EnemyRank rank, EnemyPostMove postMove,
                                          Action<GameObject> extra)
    {
        string path = $"{PrefabDir}/{file}.prefab";
        bool fromTemplate = File.Exists(MonsterTemplate);
        GameObject go = fromTemplate ? PrefabUtility.LoadPrefabContents(MonsterTemplate) : CreateBareMonster();

        try
        {
            go.name = file;

            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = S(sprite);
            sr.color = Color.white;

            EnemyHealth hp = go.GetComponent<EnemyHealth>();
            if (hp == null) hp = go.AddComponent<EnemyHealth>();
            Edit(hp, so => Set(so, "_maxHealth", health));

            if (go.GetComponent<DamageShield>() == null) go.AddComponent<DamageShield>();

            EnemyController ec = go.GetComponent<EnemyController>();
            if (ec == null) ec = go.AddComponent<EnemyController>();
            Edit(ec, so =>
            {
                Set(so, "_selector", selector);
                Set(so, "_rank", rank);
                Set(so, "_postMove", postMove);
                Set(so, "_chaseSteps", 1);
                Set(so, "_nearDistance", 1);
                Set(so, "_retreatDistance", 3);
                Set(so, "_retreatSteps", 2);
                Set(so, "_isBoss", false);
                Set(so, "_moveWhenOutOfRange", false);
                Set(so, "_bodySprite", sr);
            });

            extra?.Invoke(go);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            Debug.Log($"[Chapter23Builder] {displayName} (체력 {health}) → {path}");
            return saved;
        }
        finally
        {
            if (fromTemplate) PrefabUtility.UnloadPrefabContents(go);
            else Object.DestroyImmediate(go);
        }
    }

    private static GameObject CreateBareMonster()
    {
        Debug.LogWarning($"[Chapter23Builder] {MonsterTemplate} 이 없어 최소 구성 몬스터로 만듭니다 (예고 아이콘·체력 표시 없음).");
        var go = new GameObject("Monster");
        go.AddComponent<SpriteRenderer>().sortingOrder = 3;
        go.AddComponent<EnemyHealth>();
        go.AddComponent<DamageShield>();
        go.AddComponent<EnemyController>();
        return go;
    }

    // ───────────────────────── 방 ─────────────────────────

    private readonly struct Spawn
    {
        public readonly RoomSpawnKind Kind;
        public readonly GameObject Prefab;
        public readonly Vector2Int Cell;
        public readonly float Fill;

        public Spawn(RoomSpawnKind kind, GameObject prefab, Vector2Int cell, float fill)
        {
            Kind = kind;
            Prefab = prefab;
            Cell = cell;
            Fill = fill;
        }
    }

    /// <summary>몬스터 배치</summary>
    private static Spawn M(GameObject prefab, int x, int y, float fill = 0.9f) =>
        new Spawn(RoomSpawnKind.Monster, prefab, new Vector2Int(x, y), fill);

    /// <summary>장애물(벽) 배치 (Assets/prefab/Wall.prefab 이 없으면 건너뜀)</summary>
    private static Spawn W(int x, int y) =>
        new Spawn(RoomSpawnKind.Obstacle, AssetDatabase.LoadAssetAtPath<GameObject>(WallPrefab), new Vector2Int(x, y), 1f);

    private static RoomData Room(string file, RoomType type, params Spawn[] spawns)
    {
        Object lockDoors = AssetDatabase.LoadAssetAtPath<Object>(LockDoorsTrigger);
        var valid = new List<Spawn>();
        foreach (Spawn s in spawns) if (s.Prefab != null) valid.Add(s);

        return Asset<RoomData>($"{RoomDir}/{file}.asset", so =>
        {
            Set(so, "_roomType", type);
            Set(so, "_clearedOnEnter", false);

            SerializedProperty list = so.FindProperty("_spawns");
            list.arraySize = valid.Count;
            for (int i = 0; i < valid.Count; i++)
            {
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("kind").enumValueIndex = (int)valid[i].Kind;
                e.FindPropertyRelative("prefab").objectReferenceValue = valid[i].Prefab;
                e.FindPropertyRelative("cell").vector2IntValue = valid[i].Cell;
                e.FindPropertyRelative("blocksMovement").boolValue = true;
                e.FindPropertyRelative("fitToCell").boolValue = true;
                e.FindPropertyRelative("fillRatio").floatValue = valid[i].Fill;
            }

            Set(so, "_enterTriggers", lockDoors != null ? new Object[] { lockDoors } : new Object[0]);
        });
    }

    // ───────────────────────── 폴더 ─────────────────────────

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
#endif
