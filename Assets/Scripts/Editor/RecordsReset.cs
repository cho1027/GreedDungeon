using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 메뉴 Tools → GreedDungeon → 기록 지우기
///  - 모든 기록 지우기 : 저장(이어하기) + 튜토리얼 본 기록 + 설정(음량 등) 전부 → 맨 처음 설치한 상태
///  - 저장만 지우기    : 이어하기만 없앤다
///  - 튜토리얼 기록만 지우기 : 다음 게임 시작 때 튜토리얼이 다시 저절로 뜬다
/// </summary>
public static class RecordsReset
{
    private const string Menu = "Tools/GreedDungeon/기록 지우기/";

    [MenuItem(Menu + "모든 기록 지우기", priority = 0)]
    public static void DeleteAll()
    {
        if (!EditorUtility.DisplayDialog("모든 기록 지우기",
                "저장된 진행(이어하기), 튜토리얼 본 기록, 설정(음량 등)을 전부 지웁니다.\n되돌릴 수 없습니다.",
                "전부 지우기", "취소"))
            return;

        DeleteSaveFiles();
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
        Debug.Log("[기록 지우기] 저장, 튜토리얼 기록, 설정을 모두 지웠습니다. 다음 실행은 맨 처음 상태로 시작합니다.");
    }

    [MenuItem(Menu + "저장만 지우기", priority = 20)]
    public static void DeleteSaveOnly()
    {
        bool had = DeleteSaveFiles();
        Debug.Log(had ? "[기록 지우기] 저장된 진행을 지웠습니다." : "[기록 지우기] 지울 저장이 없습니다.");
    }

    [MenuItem(Menu + "튜토리얼 기록만 지우기", priority = 21)]
    public static void DeleteTutorialOnly()
    {
        PlayerPrefs.DeleteKey("gd.tutorialDone");
        PlayerPrefs.Save();
        Debug.Log("[기록 지우기] 튜토리얼 기록을 지웠습니다. 다음에 게임 화면에 들어가면 튜토리얼이 다시 뜹니다.");
    }

    [MenuItem(Menu + "저장 폴더 열기", priority = 40)]
    public static void OpenFolder()
    {
        EditorUtility.RevealInFinder(SaveSystem.HasSave ? SaveSystem.FilePath : Application.persistentDataPath);
    }

    /// <summary>저장 파일(+ 쓰다 남은 임시 파일)을 지운다. 있었으면 true</summary>
    private static bool DeleteSaveFiles()
    {
        bool had = SaveSystem.HasSave;
        SaveSystem.Delete();
        string temp = SaveSystem.FilePath + ".tmp";
        try { if (File.Exists(temp)) File.Delete(temp); }
        catch (IOException e) { Debug.LogWarning("[기록 지우기] 임시 파일 삭제 실패: " + e.Message); }
        return had;
    }
}
