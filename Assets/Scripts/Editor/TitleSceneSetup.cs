using GreedDungeon.YeJun;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 메뉴 Tools → GreedDungeon → 타이틀 화면 초기화
/// 타이틀 씬(GD_YeJun_Title)의 메뉴를 기본 배치로 다시 만들어 씬에 저장한다.
///  - [이어하기] [처음부터] [게임 종료] 버튼 (이어하기는 '처음부터' 버튼을 복제해 만든다)
///  - '조작 설명' 버튼과 설명 창은 지운다
///  - 저장이 있을 때 '처음부터' 를 누르면 뜨는 확인 창 (New Game Confirm, 꺼진 상태)
///  - 버튼 연결(OnClick)과 GDYeJunTitleMenu 의 칸까지 채운다
/// 만든 뒤에는 Hierarchy 에서 위치·글자·색을 마음대로 고치면 된다. 다시 누르면 기본값으로 되돌아간다 (Ctrl+Z 가능).
/// </summary>
public static class TitleSceneSetup
{
    private const string ScenePath = "Assets/Scenes/GD_YeJun_Title.unity";
    private const float RowGap = 112f;

    [MenuItem("Tools/GreedDungeon/타이틀 화면 초기화")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("타이틀 화면 초기화", "플레이 중에는 할 수 없습니다. 플레이를 멈추고 다시 눌러 주세요.", "확인");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath);
        }

        GDYeJunTitleMenu menu = Object.FindAnyObjectByType<GDYeJunTitleMenu>(FindObjectsInactive.Include);
        if (menu == null)
        {
            EditorUtility.DisplayDialog("타이틀 화면 초기화", "씬에서 GDYeJunTitleMenu 를 찾지 못했습니다.", "확인");
            return;
        }

        Button start = FindByName<Button>(scene, "Start Button");
        Button quit = FindByName<Button>(scene, "Quit Button");
        if (start == null)
        {
            EditorUtility.DisplayDialog("타이틀 화면 초기화", "씬에서 'Start Button' 을 찾지 못했습니다.", "확인");
            return;
        }

        Undo.SetCurrentGroupName("타이틀 화면 초기화");
        int group = Undo.GetCurrentGroup();

        var startRect = (RectTransform)start.transform;
        float x = startRect.anchoredPosition.x;
        float quitY = quit != null ? ((RectTransform)quit.transform).anchoredPosition.y : startRect.anchoredPosition.y - RowGap * 2f;
        float topY = quitY + RowGap * 2f;
        float secondY = quitY + RowGap;

        // ── 이어하기 (있으면 지우고 새로) ──
        Button oldContinue = FindByName<Button>(scene, "Continue Button");
        if (oldContinue != null) Undo.DestroyObjectImmediate(oldContinue.gameObject);

        GameObject continueGo = Object.Instantiate(start.gameObject, start.transform.parent);
        Undo.RegisterCreatedObjectUndo(continueGo, "이어하기 버튼");
        continueGo.name = "Continue Button";
        continueGo.transform.SetSiblingIndex(start.transform.GetSiblingIndex());
        ((RectTransform)continueGo.transform).anchoredPosition = new Vector2(x, topY);
        Button continueButton = continueGo.GetComponent<Button>();
        SetOnlyListener(continueButton, menu.ContinueGame);
        SetLabel(continueButton, "이어하기");

        // ── 처음부터 ──
        Undo.RecordObject(startRect, "처음부터 버튼");
        startRect.anchoredPosition = new Vector2(x, secondY);
        SetOnlyListener(start, menu.StartGame);
        SetLabel(start, "시작하기");
        menu.playerSheet = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Image/PlayerImage.png");

        // ── 게임 종료 ──
        if (quit != null)
        {
            var quitRect = (RectTransform)quit.transform;
            Undo.RecordObject(quitRect, "게임 종료 버튼");
            quitRect.anchoredPosition = new Vector2(x, quitY);
            SetLabel(quit, "게임 종료");
        }

        // ── 조작 설명 지우기 ──
        Button help = FindByName<Button>(scene, "Help Button");
        if (help != null) Undo.DestroyObjectImmediate(help.gameObject);
        GameObject helpPanel = menu.helpPanel != null ? menu.helpPanel : FindByName<Transform>(scene, "Help Overlay")?.gameObject;
        if (helpPanel != null) Undo.DestroyObjectImmediate(helpPanel);

        // ── 처음부터 확인 창 (있으면 지우고 새로) ──
        Transform oldConfirm = FindByName<Transform>(scene, "New Game Confirm");
        if (oldConfirm != null) Undo.DestroyObjectImmediate(oldConfirm.gameObject);
        GameObject confirm = BuildConfirm(menu, start);

        // ── GDYeJunTitleMenu 칸 채우기 ──
        var so = new SerializedObject(menu);
        so.FindProperty("continueButton").objectReferenceValue = continueButton;
        so.FindProperty("newGameConfirmPanel").objectReferenceValue = confirm;
        so.FindProperty("helpPanel").objectReferenceValue = null;
        so.ApplyModifiedProperties();

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = continueGo;
        Debug.Log("[타이틀 화면 초기화] 이어하기 / 처음부터 / 게임 종료 버튼과 확인 창을 만들고 씬을 저장했습니다. Hierarchy 에서 자유롭게 고치세요.");
    }

    // ───────────────────────── 확인 창 ─────────────────────────

    private static GameObject BuildConfirm(GDYeJunTitleMenu menu, Button template)
    {
        Canvas canvas = template.GetComponentInParent<Canvas>();
        Transform root = canvas != null ? canvas.rootCanvas.transform : template.transform.parent;
        Text templateLabel = template.GetComponentInChildren<Text>(true);
        Font font = templateLabel != null && templateLabel.font != null
            ? templateLabel.font
            : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        RectTransform overlay = NewUI("New Game Confirm", root);
        overlay.anchorMin = Vector2.zero; overlay.anchorMax = Vector2.one;
        overlay.offsetMin = overlay.offsetMax = Vector2.zero;
        overlay.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f); // 뒤쪽 클릭 막기
        overlay.SetAsLastSibling();

        RectTransform border = NewUI("Border", overlay);
        border.sizeDelta = new Vector2(760, 330);
        border.gameObject.AddComponent<Image>().color = new Color(.55f, .4f, .2f, 1f);

        RectTransform panel = NewUI("Panel", border);
        panel.sizeDelta = new Vector2(752, 322);
        panel.gameObject.AddComponent<Image>().color = new Color(.07f, .055f, .045f, .98f);

        NewText("Title", panel, "처음부터 시작할까요?", 38, new Vector2(0, 95), new Color(1f, .82f, .5f), font);
        NewText("Message", panel, "저장된 진행이 사라집니다.", 26, new Vector2(0, 30), new Color(.9f, .82f, .7f), font);

        Button yes = CloneButton(template, panel, "Confirm Button", new Vector2(-150, -85));
        SetOnlyListener(yes, menu.ConfirmNewGame);
        SetLabel(yes, "처음부터");

        Button no = CloneButton(template, panel, "Cancel Button", new Vector2(150, -85));
        SetOnlyListener(no, menu.CancelNewGame);
        SetLabel(no, "취소");

        overlay.gameObject.SetActive(false);
        Undo.RegisterCreatedObjectUndo(overlay.gameObject, "처음부터 확인 창");
        return overlay.gameObject;
    }

    private static Button CloneButton(Button template, Transform parent, string name, Vector2 pos)
    {
        GameObject go = Object.Instantiate(template.gameObject, parent);
        go.name = name;
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(240, 70);
        rect.anchoredPosition = pos;
        return go.GetComponent<Button>();
    }

    // ───────────────────────── 부품 ─────────────────────────

    private static T FindByName<T>(Scene scene, string name) where T : Component
    {
        foreach (T c in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.gameObject.scene == scene && c.gameObject.name == name) return c;
        return null;
    }

    private static void SetOnlyListener(Button button, UnityAction action)
    {
        Undo.RecordObject(button, "버튼 연결");
        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(button.onClick, i);
        UnityEventTools.AddPersistentListener(button.onClick, action);
        EditorUtility.SetDirty(button);
    }

    private static void SetLabel(Button button, string value)
    {
        foreach (Text t in button.GetComponentsInChildren<Text>(true))
        {
            Undo.RecordObject(t, "버튼 글자");
            t.text = value;
            EditorUtility.SetDirty(t);
        }
    }

    private static RectTransform NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        return rect;
    }

    private static void NewText(string name, Transform parent, string value, int size, Vector2 pos, Color color, Font font)
    {
        RectTransform rect = NewUI(name, parent);
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(700, 60);
        var t = rect.gameObject.AddComponent<Text>();
        t.font = font;
        t.text = value;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
    }
}
