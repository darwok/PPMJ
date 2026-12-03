using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class TutorialManager : MonoBehaviour
{
    public static TutorialManager Instance { get; private set; }
    public static bool IsTutorialActive { get; private set; }

    private const string TUTORIAL_COMPLETED_KEY = "TREN2112_TUTORIAL_COMPLETED_V1";

    [Header("Configuración del Tutorial por Fases (Solo 1ra vez en Nivel 1)")]
    [Tooltip("Actívalo para que el tutorial escalonado se ejecute automáticamente la primera vez que juegas Nivel 1")]
    [SerializeField] private bool enableFirstTimeStagedTutorial = true;
    [Tooltip("SOLO PARA PRUEBAS: reinicia el progreso del tutorial al dar Play para volver a probarlo")]
    [SerializeField] private bool resetTutorialOnStartForTesting = false;

    [Header("Tiempos de Juego entre Bloques (segundos)")]
    [Range(0.2f, 5f)]
    [SerializeField] private float delayBeforeFirstPopup = 1.0f;
    [Range(2f, 15f)]
    [SerializeField] private float gameplaySecondsBetweenPopups = 5.0f;

    [Header("UI References (Panel de Tutorial en el Canvas)")]
    [SerializeField] private GameObject tutorialPanel;
    [SerializeField] private TextMeshProUGUI tutorialText;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button skipButton;

    [Header("Bloques del Tutorial (TREN 2112)")]
    [TextArea(2, 4)]
    [SerializeField]
    private string stage1MovementAndShoot =
        "<b>¡Bienvenido a TREN 2112!</b>\n" +
        "Usa <b>WASD</b> para caminar dentro de los vagones.\n" +
        "Apunta con el ratón, dispara con <b>Clic Izquierdo</b> y recarga con <b>X</b>.";

    [TextArea(2, 4)]
    [SerializeField]
    private string stage2CardsAndTrain =
        "<b>Cartas, Torretas y Vagones</b>\n" +
        "Cada pocos segundos recibirás cartas en tu mano. Presiona <b>1 - 4</b> (o da clic en la carta) y luego haz clic en el techo de un vagón para colocar torretas o acoplar nuevos vagones.\n" +
        "Usa <b>V</b> para cambiar la cámara, <b>Q</b> para alternar Aceleración / Sobrecarga y <b>G</b> para soltar el último vagón.";

    [TextArea(2, 4)]
    [SerializeField]
    private string stage3PauseAndGoal =
        "<b>Pausa y Objetivo</b>\n" +
        "Protege tus vagones hasta completar el recorrido. Puedes abrir el Menú de Pausa en cualquier momento con <b>ESC</b> o <b>P</b> para ajustar volumen o volver a ver este tutorial.";

    [TextArea(2, 4)]
    [SerializeField]
    private string stage4EnemyTrainEvent =
        "<b>¡Tren Enemigo Detectado!</b>\n" +
        "Mientras el Tren Enemigo esté en las vías paralelas, los zombies dejarán de aparecer.\n" +
        "Destrúyelo antes de que escape, acércate a la orilla norte y presiona <b>Espacio</b> para saltar, recoger su <b>Perk</b> junto a la locomotora y regresar a tu tren antes de que explote.";

    // Control interno
    private bool isReplayAllMode = false;
    private int currentReplayIndex = 0;
    private int stagedStepIndex = 0; // 0 = no iniciado, 1 = mov, 2 = cartas, 3 = pausa, 4 = tren enemigo
    private bool waitingForEnemyTrainStage = false;
    private Coroutine stagedRoutine;

    private string[] AllStages => new string[]
    {
        stage1MovementAndShoot,
        stage2CardsAndTrain,
        stage3PauseAndGoal,
        stage4EnemyTrainEvent
    };

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        IsTutorialActive = false;
    }

    private void Start()
    {
        if (resetTutorialOnStartForTesting)
        {
            PlayerPrefs.DeleteKey(TUTORIAL_COMPLETED_KEY);
            PlayerPrefs.Save();
        }

        if (continueButton != null)
        {
            continueButton.onClick.RemoveAllListeners();
            continueButton.onClick.AddListener(OnContinueClicked);
        }

        if (skipButton != null)
        {
            skipButton.onClick.RemoveAllListeners();
            skipButton.onClick.AddListener(OnSkipClicked);
        }

        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(false);
        }

        bool alreadyCompleted = PlayerPrefs.GetInt(TUTORIAL_COMPLETED_KEY, 0) == 1;
        bool isZoneOne = RunProgressionData.State.currentZoneLevel == 1;

        if (enableFirstTimeStagedTutorial && !alreadyCompleted && isZoneOne)
        {
            stagedStepIndex = 0;
            stagedRoutine = StartCoroutine(ShowStagedStepAfterDelay(1, delayBeforeFirstPopup));
        }
    }

    private void Update()
    {
        if (!IsTutorialActive) return;

        bool advancePressed = false;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.fKey.wasPressedThisFrame))
        {
            advancePressed = true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.F))
        {
            advancePressed = true;
        }
#endif

        if (advancePressed)
        {
            OnContinueClicked();
        }
    }

    private IEnumerator ShowStagedStepAfterDelay(int stepNumber, float delaySeconds)
    {
        float elapsed = 0f;
        while (elapsed < delaySeconds)
        {
            // Solo contar tiempo mientras el juego NO esté pausado
            if (GameManager.Instance == null || !GameManager.Instance.isPaused)
            {
                elapsed += Time.deltaTime;
            }
            yield return null;
        }

        stagedStepIndex = stepNumber;
        isReplayAllMode = false;

        string message = "";
        switch (stepNumber)
        {
            case 1: message = stage1MovementAndShoot; break;
            case 2: message = stage2CardsAndTrain; break;
            case 3: message = stage3PauseAndGoal; break;
            case 4: message = stage4EnemyTrainEvent; break;
        }

        ShowPopup(message);
    }

    /// <summary>
    /// Llamado automáticamente por EnemyTrainController la primera vez que aparece el Tren Enemigo en la partida.
    /// </summary>
    public void TriggerEnemyTrainTutorialIfNeeded()
    {
        bool alreadyCompleted = PlayerPrefs.GetInt(TUTORIAL_COMPLETED_KEY, 0) == 1;
        if (alreadyCompleted || !waitingForEnemyTrainStage || IsTutorialActive) return;

        waitingForEnemyTrainStage = false;
        stagedStepIndex = 4;
        isReplayAllMode = false;
        ShowPopup(stage4EnemyTrainEvent);
    }

    /// <summary>
    /// Llamado desde el botón "Tutorial" dentro del Menú de Pausa: muestra todos los bloques seguidos.
    /// </summary>
    public void StartTutorialFromPause()
    {
        if (stagedRoutine != null) StopCoroutine(stagedRoutine);

        isReplayAllMode = true;
        currentReplayIndex = 0;

        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.ResumeGame();
        }

        ShowPopup(AllStages[currentReplayIndex]);
    }

    private void ShowPopup(string message)
    {
        IsTutorialActive = true;

        if (tutorialPanel != null) tutorialPanel.SetActive(true);
        if (tutorialText != null) tutorialText.text = message;

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        LockPlayer(true);
    }

    public void OnContinueClicked()
    {
        if (!IsTutorialActive) return;

        if (isReplayAllMode)
        {
            currentReplayIndex++;
            if (currentReplayIndex < AllStages.Length)
            {
                ShowPopup(AllStages[currentReplayIndex]);
            }
            else
            {
                ClosePopupAndResume();
                isReplayAllMode = false;
            }
            return;
        }

        // Modo escalonado (1ra vez en Nivel 1)
        ClosePopupAndResume();

        if (stagedStepIndex == 1)
        {
            stagedRoutine = StartCoroutine(ShowStagedStepAfterDelay(2, gameplaySecondsBetweenPopups));
        }
        else if (stagedStepIndex == 2)
        {
            stagedRoutine = StartCoroutine(ShowStagedStepAfterDelay(3, gameplaySecondsBetweenPopups));
        }
        else if (stagedStepIndex == 3)
        {
            // Queda listo para dispararse automáticamente cuando aparezca el Tren Enemigo
            waitingForEnemyTrainStage = true;
        }
        else if (stagedStepIndex == 4)
        {
            MarkTutorialCompletedPermanently();
        }
    }

    public void OnSkipClicked()
    {
        if (stagedRoutine != null) StopCoroutine(stagedRoutine);
        waitingForEnemyTrainStage = false;
        isReplayAllMode = false;
        MarkTutorialCompletedPermanently();
        ClosePopupAndResume();
    }

    private void MarkTutorialCompletedPermanently()
    {
        PlayerPrefs.SetInt(TUTORIAL_COMPLETED_KEY, 1);
        PlayerPrefs.Save();
    }

    private void ClosePopupAndResume()
    {
        IsTutorialActive = false;
        if (tutorialPanel != null) tutorialPanel.SetActive(false);
        LockPlayer(false);
    }

    private void LockPlayer(bool lockInput)
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.isPaused = lockInput;
        }

        Time.timeScale = lockInput ? 0f : 1f;

        PlayerMove pMove = Object.FindFirstObjectByType<PlayerMove>();
        if (pMove != null) pMove.enabled = !lockInput;

        PlayerShoot pShoot = Object.FindFirstObjectByType<PlayerShoot>();
        if (pShoot != null) pShoot.enabled = !lockInput;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public static void ResetTutorialProgress()
    {
        PlayerPrefs.DeleteKey(TUTORIAL_COMPLETED_KEY);
        PlayerPrefs.Save();
    }
}