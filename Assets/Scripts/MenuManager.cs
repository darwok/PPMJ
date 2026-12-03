using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuManager : MonoBehaviour
{
    [Header("Nombres de Escenas")]
    [SerializeField] private string startMenuScene = "StartMenu";
    [SerializeField] private string gameScene = "GameScene";
    [SerializeField] private string levelSummaryScene = "LevelSummary";
    [SerializeField] private string victoryScene = "Victory";
    [SerializeField] private string gameOverScene = "GameOver";

    [Header("Botón de Continuar Partida (Solo en StartMenu)")]
    [Tooltip("Arrastra aquí el botón 'Continuar' del Canvas para oscurecerlo y desactivarlo si no hay partida guardada")]
    [SerializeField] private Button continueButton;

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        RefreshContinueButton();
    }

    public void RefreshContinueButton()
    {
        if (continueButton == null) return;

        bool hasSave = RunProgressionData.HasSavedRun();
        continueButton.interactable = hasSave;

        ColorBlock cb = continueButton.colors;
        cb.disabledColor = new Color(0.25f, 0.25f, 0.25f, 0.55f);
        continueButton.colors = cb;
    }

    public void StartGame()
    {
        Time.timeScale = 1f;
        RunProgressionData.StartNewRun();
        SceneManager.LoadScene(gameScene);
    }

    public void ContinueGame()
    {
        if (!RunProgressionData.HasSavedRun()) return;
        Time.timeScale = 1f;
        RunProgressionData.LoadFromDisk();
        SceneManager.LoadScene(gameScene);
    }

    public void StartMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(startMenuScene);
    }

    public void OpenLevelSummary()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(levelSummaryScene);
    }

    public void Win()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(victoryScene);
    }

    public void Lose()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(gameOverScene);
    }

    public void ExitGame()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}