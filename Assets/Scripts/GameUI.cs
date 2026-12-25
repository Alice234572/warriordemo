using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 游戏流程界面：开始 / 暂停 / 失败 / 胜利 / 血条 / 任务目标。
/// 支持多关卡：非最终关清完敌人后由 LevelGate 负责切场景，最终关清完弹出胜利结算。
/// </summary>
public class GameUI : MonoBehaviour
{
    public PlayerHealth player;
    public PlayerController controller;
    public RectTransform hpFill;
    public Text hpText;
    public RectTransform guardFill;      // 格挡耐力条
    public Text questText;
    public Text victoryStatsText;
    public Text pressAnyKeyText;      // 开始界面的"按任意键开始"

    public GameObject startPanel;
    public GameObject pausePanel;
    public GameObject gameOverPanel;
    public GameObject victoryPanel;

    public Button startButton;
    public Button resumeButton;
    public Button pauseRestartButton;
    public Button pauseMenuButton;
    public Button gameOverRetryButton;
    public Button gameOverMenuButton;
    public Button victoryRetryButton;
    public Button victoryMenuButton;

    [Header("关卡配置")]
    public bool showStartPanel = true;      // 只有第一关显示开始界面
    public bool isFinalLevel = false;       // 最后一关清怪后弹胜利结算
    public string objectiveOpen = "OBJECTIVE: Defeat all enemies";
    public string objectiveClear = "OBJECTIVE: Go right to the exit ->";
    public string firstScene = "Level_1";

    private float fullWidth;
    private float fullGuardWidth;
    private UnityEngine.UI.Image guardFillImage;
    private EnemyHealth[] enemies;
    private bool started;
    private bool paused;
    private bool finished;
    private float runTime;

    void Awake()
    {
        if (startButton != null) startButton.onClick.AddListener(StartGame);
        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (pauseRestartButton != null) pauseRestartButton.onClick.AddListener(ReloadScene);
        if (pauseMenuButton != null) pauseMenuButton.onClick.AddListener(BackToMenu);
        if (gameOverRetryButton != null) gameOverRetryButton.onClick.AddListener(ReloadScene);
        if (gameOverMenuButton != null) gameOverMenuButton.onClick.AddListener(BackToMenu);
        if (victoryRetryButton != null) victoryRetryButton.onClick.AddListener(ReloadScene);
        if (victoryMenuButton != null) victoryMenuButton.onClick.AddListener(BackToMenu);
    }

    void Start()
    {
        fullWidth = hpFill != null ? hpFill.sizeDelta.x : 0f;
        if (guardFill != null)
        {
            fullGuardWidth = guardFill.sizeDelta.x;
            guardFillImage = guardFill.GetComponent<UnityEngine.UI.Image>();
        }
        enemies = FindObjectsOfType<EnemyHealth>();

        if (pausePanel != null) pausePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);

        started = !showStartPanel;
        paused = false;
        finished = false;
        runTime = 0f;

        if (startPanel != null) startPanel.SetActive(showStartPanel);
        Time.timeScale = showStartPanel ? 0f : 1f;

        RefreshBar();
        RefreshQuest();
    }

    void Update()
    {
        RefreshBar();
        RefreshQuest();

        if (started && !finished && !paused) runTime += Time.deltaTime;

        if (!started)
        {
            // 开始界面：提示闪烁 + 任意键开始（也允许鼠标左键）
            if (pressAnyKeyText != null)
            {
                Color c = pressAnyKeyText.color;
                c.a = 0.4f + 0.6f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
                pressAnyKeyText.color = c;
            }

            bool anyKey = (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
                       || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

            if (anyKey) StartGame();
            return;
        }

        bool esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

        if (!finished)
        {
            if (esc) TogglePause();

            if (player != null && player.IsDead)
            {
                finished = true;
                if (gameOverPanel != null) gameOverPanel.SetActive(true);
                Time.timeScale = 0f;
            }
            else if (isFinalLevel && Cleared())
            {
                finished = true;
                ShowVictory();
            }
        }
        else if (gameOverPanel != null && gameOverPanel.activeSelf)
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                ReloadScene();
        }
    }

    bool Cleared()
    {
        if (enemies == null) return false;
        for (int i = 0; i < enemies.Length; i++)
            if (enemies[i] != null && !enemies[i].IsDead) return false;
        return true;
    }

    void RefreshBar()
    {
        if (player == null) return;
        float ratio = Mathf.Clamp01((float)player.Hp / Mathf.Max(1, player.maxHp));
        if (hpFill != null) hpFill.sizeDelta = new Vector2(fullWidth * ratio, hpFill.sizeDelta.y);
        if (hpText != null) hpText.text = player.Hp + " / " + player.maxHp;

        // 格挡耐力条
        if (controller != null && guardFill != null)
        {
            guardFill.sizeDelta = new Vector2(fullGuardWidth * controller.GuardRatio, guardFill.sizeDelta.y);
            if (guardFillImage != null)
                guardFillImage.color = controller.GuardBroken
                    ? new Color(1f, 0.32f, 0.28f, 1f)
                    : new Color(0.45f, 0.75f, 1f, 1f);
        }
    }

    void RefreshQuest()
    {
        if (questText == null) return;

        if (Cleared())
        {
            questText.text = objectiveClear;
            return;
        }

        int total = (enemies != null) ? enemies.Length : 0;
        int dead = 0;
        if (enemies != null)
        {
            for (int i = 0; i < enemies.Length; i++)
                if (enemies[i] == null || enemies[i].IsDead) dead++;
        }

        questText.text = total > 0
            ? objectiveOpen + "   " + dead + " / " + total
            : objectiveOpen;
    }

    void ShowVictory()
    {
        if (victoryPanel != null) victoryPanel.SetActive(true);
        Time.timeScale = 0f;

        if (victoryStatsText != null)
        {
            int sec = Mathf.FloorToInt(runTime);
            int dmg = (player != null) ? player.TotalDamageTaken : 0;
            victoryStatsText.text =
                "用时   " + (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00") +
                "\n受到伤害   " + dmg;
        }
    }

    void StartGame()
    {
        started = true;
        paused = false;
        runTime = 0f;
        if (startPanel != null) startPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        Time.timeScale = 1f;
    }

    void TogglePause()
    {
        paused = !paused;
        if (pausePanel != null) pausePanel.SetActive(paused);
        Time.timeScale = paused ? 0f : 1f;
    }

    void Resume()
    {
        paused = false;
        if (pausePanel != null) pausePanel.SetActive(false);
        Time.timeScale = 1f;
    }

    void ReloadScene()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void BackToMenu()
    {
        Time.timeScale = 1f;
        if (!string.IsNullOrEmpty(firstScene)) SceneManager.LoadScene(firstScene);
        else SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}