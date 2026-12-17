using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GreedDungeon.YeJun
{
    // 타이틀 화면 메뉴: [이어하기] [처음부터] [게임 종료]
    // 버튼·확인 창은 씬에 실제로 있다 (Hierarchy 에서 고칠 수 있음).
    // 메뉴 Tools → GreedDungeon → 타이틀 화면 초기화 를 누르면 기본 배치로 다시 만들어진다.
    public sealed class GDYeJunTitleMenu : MonoBehaviour
    {
        [Header("Optional: Set the exact gameplay scene name once the team confirms it")]
        public string gameplaySceneName = "";
        public Texture2D playerSheet;
        private CharacterPicker _picker;

        [Header("Generated UI References")]
        public GameObject helpPanel;
        public Text statusText;

        [Header("이어하기 / 처음부터 (Tools → GreedDungeon → 타이틀 화면 초기화 로 연결됨)")]
        [Tooltip("이어하기 버튼. 저장이 없으면 흐리게 눌리지 않는다")]
        public Button continueButton;
        [Tooltip("저장이 있을 때 '처음부터' 를 누르면 뜨는 확인 창 (평소에는 꺼 둔다)")]
        public GameObject newGameConfirmPanel;
        [Range(0f, 1f)] public float disabledAlpha = 0.35f;

        private Font _systemFont;

        private void Awake()
        {
            Time.timeScale = 1f;

            // The project can be opened on Windows without packaging any font files.
            // Korean glyphs render using the user's installed Windows fonts.
            try
            {
                _systemFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 32);
                if (_systemFont != null)
                {
                    foreach (Text label in FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        label.font = _systemFont;
                }
            }
            catch (Exception)
            {
                // Unity's built-in default font remains available as a fallback.
            }

            if (helpPanel != null) helpPanel.SetActive(false);
            if (statusText != null) statusText.text = "";
            if (newGameConfirmPanel != null) newGameConfirmPanel.SetActive(false);

            if (continueButton == null)
                Debug.LogWarning("[Title] 이어하기 버튼이 연결되지 않았습니다. 메뉴 Tools → GreedDungeon → 타이틀 화면 초기화 를 실행하세요.", this);

            RefreshContinue();
        }

        // ───────────────── 이어하기 ─────────────────

        /// <summary>저장이 있을 때만 이어하기 버튼을 누를 수 있게</summary>
        public void RefreshContinue()
        {
            if (continueButton == null) return;
            bool has = SaveSystem.Load() != null;
            continueButton.interactable = has;
            foreach (Text label in continueButton.GetComponentsInChildren<Text>(true))
            {
                Color c = label.color;
                c.a = has ? 1f : disabledAlpha;
                label.color = c;
            }
        }

        public void ContinueGame()
        {
            GameSfx.Play(Sfx.UiClick);
            if (!GameManager.Instance.ContinueRun())
            {
                ShowStatus("저장된 진행을 불러오지 못했습니다.");
                RefreshContinue();
            }
        }

        // ───────────────── 처음부터 ─────────────────

        /// <summary>'처음부터' 버튼. 저장된 진행이 있으면 지워도 되는지 한 번 물어본다</summary>
        public void StartGame()
        {
            GameSfx.Play(Sfx.UiClick);
            if (!TutorialUI.Done && !TutorialUI.SuppressAuto)
                TutorialUI.Show(OpenPicker);
            else
                OpenPicker();
        }

        private void OpenPicker()
        {
            if (this == null) return;
            if (_picker == null)
                _picker = CharacterPicker.Create(playerSheet, _systemFont, StartSelected);
            _picker.Show();
        }

        private void StartSelected()
        {
            if (newGameConfirmPanel != null && SaveSystem.Load() != null)
            {
                newGameConfirmPanel.SetActive(true);
                return;
            }
            BeginNewGame();
        }

        /// <summary>확인 창의 '처음부터'</summary>
        public void ConfirmNewGame()
        {
            GameSfx.Play(Sfx.UiClick);
            if (newGameConfirmPanel != null) newGameConfirmPanel.SetActive(false);
            BeginNewGame();
        }

        /// <summary>확인 창의 '취소'</summary>
        public void CancelNewGame()
        {
            GameSfx.Play(Sfx.UiClick);
            if (newGameConfirmPanel != null) newGameConfirmPanel.SetActive(false);
        }

        private void BeginNewGame()
        {
            // 기존 저장은 대기실에서 실제로 포탈을 이용할 때까지 유지한다.
            GameManager.Instance.PrepareLobby();

            if (!string.IsNullOrWhiteSpace(gameplaySceneName))
            {
                if (Application.CanStreamedLevelBeLoaded(gameplaySceneName))
                {
                    SceneManager.LoadScene(gameplaySceneName);
                    return;
                }

                ShowStatus("게임 씬 '" + gameplaySceneName + "'을(를) 빌드 목록에서 찾지 못했습니다.");
                return;
            }

            // To avoid accidentally opening a result or test scene, only auto-select
            // a stage when exactly one other scene is enabled in Build Settings.
            string candidate = null;
            int candidates = 0;
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(i);
                string sceneName = Path.GetFileNameWithoutExtension(path);
                if (string.Equals(sceneName, "GD_YeJun_Title", StringComparison.OrdinalIgnoreCase))
                    continue;
                candidates++;
                candidate = sceneName;
            }

            if (candidates == 1 && !string.IsNullOrEmpty(candidate))
            {
                SceneManager.LoadScene(candidate);
                return;
            }

            ShowStatus("게임 시작 연결 전: 팀장에게 1챕터 씬 이름을 확인해 주세요.");
        }

        // ───────────────── 기타 ─────────────────

        public void OpenHelp()
        {
            GameSfx.Play(Sfx.UiClick);
            if (helpPanel != null) helpPanel.SetActive(true);
        }

        public void CloseHelp()
        {
            GameSfx.Play(Sfx.UiClick);
            if (helpPanel != null) helpPanel.SetActive(false);
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ShowStatus(string message)
        {
            Debug.LogWarning("[YeJun Title] " + message);
            if (statusText != null) statusText.text = message;
        }
    }
}
