using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>저장 파일 내용 (JSON)</summary>
[Serializable]
public class RunSave
{
    public int version = SaveSystem.Version;
    public string savedAt;

    public int stage = 1;
    public bool stageCleared;
    public int hp;
    public int maxHp;
    public int gold;
    public int kills;
    public float playTime;

    /// <summary>던전 지도 난수 씨앗 (같은 씨앗 → 같은 지도)</summary>
    public int seed;
    /// <summary>플레이어가 있던 방 (지도 칸)</summary>
    public int roomX;
    public int roomY;

    /// <summary>카드 Id. 강화 카드는 끝에 + (예: strike+)</summary>
    public List<string> deck = new List<string>();
    /// <summary>이번 판에서 제거한 카드 (클리어 화면 표시용)</summary>
    public List<string> removed = new List<string>();
    public List<string> relics = new List<string>();
    public List<RoomSave> rooms = new List<RoomSave>();
}

/// <summary>방 하나의 진행 기록</summary>
[Serializable]
public class RoomSave
{
    public int x;
    public int y;
    public bool cleared;

    // RoomUsageData (휴식방 점화, 보물 상자, 유물 선택 ...)
    public bool hasUsage;
    public bool activated;
    public bool completed;
    public string result;
    public string selectedRelicId;
    public List<string> offers = new List<string>();
    public List<string> cardOffers = new List<string>();
    public int pickedCardIndex = -1;
}

/// <summary>
/// 판 저장 / 불러오기.
///  - 저장: 방에 들어갈 때, 전투가 끝났을 때, 설정의 '저장 후 종료', 게임을 끌 때 (자동)
///  - 불러오기: 타이틀의 '이어하기' → GameManager.ContinueRun → 게임 씬에서 같은 지도를 다시 만들고 그 방에서 시작
///  - 삭제: 죽거나 판을 클리어했을 때, '처음부터' 를 눌렀을 때
/// 파일: Application.persistentDataPath/greed_save.json
/// </summary>
public static class SaveSystem
{
    public const int Version = 1;
    private const string FileName = "greed_save.json";

    private static RunSave _pending;

    /// <summary>시연 모드(F5) 동안에는 저장도 삭제도 하지 않는다 (원래 저장을 지킨다)</summary>
    public static bool Suspended { get; set; }

    public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    public static bool HasSave
    {
        get
        {
            try { return File.Exists(FilePath); }
            catch { return false; }
        }
    }

    // ───────────────────────── 저장 ─────────────────────────

    /// <summary>지금 판을 저장한다. 게임 씬이 아니거나 판이 끝났으면 저장하지 않고 false</summary>
    public static bool Save()
    {
        if (Suspended || !GameManager.HasInstance) return false;
        GameManager gm = GameManager.Instance;
        if (gm.IsRunOver || gm.InLobby) return false;

        var generator = Object.FindAnyObjectByType<DungeonGenerator2D>();
        var rooms = Object.FindAnyObjectByType<RoomTransitionController>();
        if (generator == null || rooms == null || rooms.CurrentRoom == null) return false;
        if (_pending != null) return false; // 아직 불러오는 중

        var save = new RunSave
        {
            savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            stage = gm.Stage,
            stageCleared = gm.IsStageCleared,
            hp = gm.CurrentHealth,
            maxHp = gm.MaxHealth,
            gold = gm.Gold,
            kills = gm.KillCount,
            playTime = gm.PlayTime,
            seed = generator.Seed,
            roomX = rooms.CurrentRoom.MapCell.x,
            roomY = rooms.CurrentRoom.MapCell.y,
        };

        foreach (CardData card in gm.Deck)
        {
            string key = CardKey(card);
            if (!string.IsNullOrEmpty(key)) save.deck.Add(key);
        }

        foreach (CardData card in gm.RemovedCards)
        {
            string key = CardKey(card);
            if (!string.IsNullOrEmpty(key)) save.removed.Add(key);
        }

        if (RoomRunData.Relics != null)
            foreach (string id in RoomRunData.Relics.OwnedIds) save.relics.Add(id);

        foreach (DungeonRoom room in generator.AllRooms)
        {
            var rs = new RoomSave { x = room.MapCell.x, y = room.MapCell.y, cleared = room.IsCleared };
            if (RoomRunData.TryGet(RoomRunData.GetRoomId(room), out RoomUsageData u) && u != null)
            {
                rs.hasUsage = true;
                rs.activated = u.activated;
                rs.completed = u.completed;
                rs.result = u.result;
                rs.selectedRelicId = u.selectedRelicId;
                rs.pickedCardIndex = u.pickedCardIndex;
                if (u.offers != null)
                    foreach (RelicData r in u.offers) if (r != null) rs.offers.Add(r.relicId);
                if (u.cardOffers != null)
                    foreach (CardData c in u.cardOffers) rs.cardOffers.Add(CardKey(c) ?? "");
            }
            if (rs.cleared || rs.hasUsage) save.rooms.Add(rs);
        }

        try
        {
            string json = JsonUtility.ToJson(save, true);
            string path = FilePath;
            string temp = path + ".tmp";
            File.WriteAllText(temp, json);
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] 저장 실패: " + e.Message);
            return false;
        }
    }

    // ───────────────────────── 불러오기 ─────────────────────────

    public static RunSave Load()
    {
        try
        {
            string path = FilePath;
            if (!File.Exists(path)) return null;
            RunSave save = JsonUtility.FromJson<RunSave>(File.ReadAllText(path));
            if (save == null || save.version != Version || save.maxHp <= 0) return null;
            return save;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] 불러오기 실패: " + e.Message);
            return null;
        }
    }

    public static void Delete()
    {
        if (Suspended) return;
        _pending = null;
        try
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] 삭제 실패: " + e.Message);
        }
    }

    /// <summary>게임 씬의 던전 생성기가 가져갈 세이브 (이어하기)</summary>
    public static void SetPending(RunSave save) => _pending = save;

    /// <summary>던전 생성기가 처음 만들 때 한 번 가져간다 (없으면 null)</summary>
    public static RunSave TakePending()
    {
        RunSave s = _pending;
        _pending = null;
        return s;
    }

    public static bool IsLoading => _pending != null;

    /// <summary>방 사용 기록을 세이브에서 되돌린다</summary>
    public static void ApplyUsage(RoomSave rs, RoomUsageData u)
    {
        if (rs == null || u == null) return;
        u.activated = rs.activated;
        u.completed = rs.completed;
        u.result = rs.result;
        u.selectedRelicId = rs.selectedRelicId;
        u.pickedCardIndex = rs.pickedCardIndex;

        u.offers.Clear();
        if (rs.offers != null)
            foreach (string id in rs.offers)
            {
                RelicData r = RelicCatalog.Find(id);
                if (r != null) u.offers.Add(r);
            }

        u.cardOffers.Clear();
        if (rs.cardOffers != null)
        {
            Dictionary<string, CardData> lookup = BuildCardLookup();
            foreach (string key in rs.cardOffers)
            {
                CardData c = ResolveCard(key, lookup);
                if (c != null) u.cardOffers.Add(c);
            }
        }
    }

    // ───────────────────────── 카드 ─────────────────────────

    public static string CardKey(CardData card)
    {
        if (card == null) return null;
        CardData source = card.CostSource;
        if (source.IsDesigned) return source.DesignId + (source.Upgraded ? "+" : "");
        return "asset:" + source.name; // 기획서 Id 가 없는 예전 카드
    }

    /// <summary>지금 메모리에 있는 카드 에셋 (원본만): Id → 카드</summary>
    public static Dictionary<string, CardData> BuildCardLookup()
    {
        var map = new Dictionary<string, CardData>();
        foreach (CardData c in Resources.FindObjectsOfTypeAll<CardData>())
        {
            if (c == null || c.Upgraded || c.CostSource != c) continue;
            if (c.IsDesigned)
            {
                if (!map.ContainsKey(c.DesignId)) map[c.DesignId] = c;
            }
            else if (!string.IsNullOrEmpty(c.name))
            {
                string k = "asset:" + c.name;
                if (!map.ContainsKey(k)) map[k] = c;
            }
        }
        return map;
    }

    public static CardData ResolveCard(string key, Dictionary<string, CardData> lookup)
    {
        if (string.IsNullOrEmpty(key)) return null;

        bool upgraded = !key.StartsWith("asset:") && key.EndsWith("+");
        string id = upgraded ? key.Substring(0, key.Length - 1) : key;

        if (!lookup.TryGetValue(id, out CardData card) || card == null)
        {
            if (id.StartsWith("asset:")) return null;
            card = CardData.CreateRuntime(id); // 메모리에 에셋이 없으면 기획서로 만든다 (그림 없음)
            if (card == null) return null;
            lookup[id] = card;
        }

        if (upgraded)
        {
            CardData up = card.GetUpgraded();
            if (up != null) return up;
        }
        return card;
    }

    public static List<CardData> ResolveDeck(List<string> keys)
    {
        var result = new List<CardData>();
        if (keys == null) return result;
        Dictionary<string, CardData> lookup = BuildCardLookup();
        foreach (string key in keys)
        {
            CardData c = ResolveCard(key, lookup);
            if (c != null) result.Add(c);
            else Debug.LogWarning($"[SaveSystem] 카드 '{key}' 를 찾지 못해 덱에서 뺍니다.");
        }
        return result;
    }
}
