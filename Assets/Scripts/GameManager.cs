using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[System.Serializable]
public class TurretTuning
{
    [Min(0.1f)] public float fireRateMultiplier = 1f;
    [Min(0.1f)] public float damageMultiplier = 1f;
    [Min(0.1f)] public float rangeMultiplier = 1f;
    [Tooltip("Relative chance of this turret card appearing (0 = never)")]
    [Min(0f)] public float cardWeight = 1f;
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Referencias de Sistemas")]
    public CardDeckManager cardDeckManager;
    public Button continueSavedGameButton;

    [Header("Tren Inicial")]
    [SerializeField] private GameObject locomotivePrefab;
    [SerializeField] private GameObject startingCargoWagonPrefab;
    [Tooltip("Si está desactivado, la locomotora aparece en la posición de su prefab")]
    [SerializeField] private bool overrideLocomotivePosition = false;
    [SerializeField] private Vector3 locomotiveStartPosition = Vector3.zero;
    [Min(0f)]
    [SerializeField] private float startingCouplingGapX = 0.25f;

    [Header("Pisos Interiores")]
    [Tooltip("Texto que debe contener el nombre del hijo con el collider del piso (sin distinguir mayúsculas)")]
    [SerializeField] private string locomotiveFloorName = "Floor";
    [SerializeField] private string cargoFloorName = "Floor";

    [Header("Lista de Vagones Activos")]
    public List<WagonController> activeWagons = new List<WagonController>();
    public Transform currentTarget;

    [Header("BALANCE - Vagones")]
    [Min(1)] public int maxCargoWagons = 10;
    [Min(1)] public float wagonMaxHealth = 150f;
    [Min(1)] public float locomotiveMaxHealth = 150f;

    [Header("BALANCE - Cartas")]
    [Min(0.5f)] public float turretCardInterval = 6f;
    [Min(0.5f)] public float wagonCardInterval = 15f;
    [Range(1, 4)] public int maxCardsInHand = 4;
    [Range(0, 4)] public int startingCards = 2;
    public bool startingHandOnlyTurrets = false;

    [Header("BALANCE - Torretas (globales)")]
    [Min(0.1f)] public float globalFireRateMultiplier = 1f;
    [Min(0.1f)] public float globalDamageMultiplier = 1f;
    [Min(0.1f)] public float globalRangeMultiplier = 1f;
    [SerializeField] private float turretFireRateMultiplierWhenOvercharged = 1.5f;

    [Header("BALANCE - Torretas (por tipo)")]
    public TurretTuning turret1Area = new TurretTuning();
    public TurretTuning turret2Rapid = new TurretTuning();
    public TurretTuning turret3Heavy = new TurretTuning();
    public TurretTuning turret4Flamethrower = new TurretTuning();
    public TurretTuning turret5WaterHose = new TurretTuning();

    [Header("BALANCE - Ruta / Velocidad")]
    [SerializeField] private float routeDurationSeconds = 180f;
    [SerializeField] private float speedMultiplierWhenAccelerating = 1.35f;
    [SerializeField] private float speedMultiplierWhenOvercharged = 0.85f;

    private float currentRouteTime;
    private bool gameEnded;
    private bool showingInlineLevelSummary;

    public bool isPaused;

    [Header("Modo de energía (Tecla Q)")]
    public bool isWeaponOverchargeActive;

    [Header("Bonos Adicionales en Partida")]
    public float globalAttackSpeedBonus;
    public float globalAttackRangeBonus;

    [Header("Nombres de Escenas")]
    [SerializeField] private string startMenuScene = "StartMenu";
    [SerializeField] private string gameScene = "GameScene";
    [SerializeField] private string levelSummaryScene = "LevelSummary";
    [SerializeField] private string victoryScene = "Victory";
    [SerializeField] private string gameOverScene = "GameOver";

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        Time.timeScale = 1f;

        if (cardDeckManager == null)
            cardDeckManager = GetComponent<CardDeckManager>();
    }

    void Start()
    {
        if (cardDeckManager == null)
            cardDeckManager = FindFirstObjectByType<CardDeckManager>();

        RefreshContinueButtonState();

        if (SceneManager.GetActiveScene().name == gameScene)
            SpawnStartingTrain();

        if (activeWagons.Count == 0)
            activeWagons.AddRange(
                FindObjectsByType<WagonController>(FindObjectsSortMode.InstanceID));

        UpdatePrimaryTarget();
    }

    private void SpawnStartingTrain()
    {
        if (FindObjectsByType<WagonController>(FindObjectsSortMode.None).Length > 0)
        {
            Debug.LogError(
                "[Tren] Hay vagones en la escena. Elimínalos para generar el tren inicial.",
                this);
            return;
        }

        PlayerMove player = FindFirstObjectByType<PlayerMove>();

        if (player == null || locomotivePrefab == null || startingCargoWagonPrefab == null)
        {
            Debug.LogError(
                "[Tren] Asigna ambos prefabs en GameManager y añade PlayerMove a la escena.",
                this);
            return;
        }

        if (!locomotivePrefab.activeSelf || !startingCargoWagonPrefab.activeSelf)
        {
            Debug.LogError("[Tren] Ambos prefabs del tren deben estar activos.", this);
            return;
        }

        Vector3 locomotivePosition = overrideLocomotivePosition
            ? locomotiveStartPosition
            : locomotivePrefab.transform.position;

        GameObject locomotiveObject = Instantiate(
            locomotivePrefab, locomotivePosition, locomotivePrefab.transform.rotation);

        WagonController locomotive = locomotiveObject.GetComponent<WagonController>();

        if (locomotive == null || !locomotive.IsLocomotive)
        {
            Debug.LogError(
                "[Tren] La locomotora necesita WagonController con Is Locomotive activado.",
                locomotiveObject);
            Destroy(locomotiveObject);
            return;
        }

        Vector3 prefabPosition = startingCargoWagonPrefab.transform.position;
        GameObject cargoObject = Instantiate(
            startingCargoWagonPrefab,
            new Vector3(locomotiveObject.transform.position.x, prefabPosition.y, prefabPosition.z),
            startingCargoWagonPrefab.transform.rotation);

        WagonController cargo = cargoObject.GetComponent<WagonController>();

        if (cargo == null)
        {
            Debug.LogError(
                "[Tren] El prefab de carga necesita WagonController.", cargoObject);
            Destroy(cargoObject);
            Destroy(locomotiveObject);
            return;
        }

        cargo.SetAsCargoWagon();

        if (cargo.turretSlots == null || cargo.turretSlots.Length != 2
            || cargo.turretSlots[0] == null || cargo.turretSlots[1] == null)
        {
            cargo.CreateOrRefreshRoofSlots();
        }

        Bounds locomotiveBounds = locomotive.GetWorldBounds();
        Bounds cargoBounds = cargo.GetWorldBounds();

        float frontX = locomotiveBounds.min.x - Mathf.Max(0f, startingCouplingGapX);
        cargoObject.transform.position += Vector3.right * (frontX - cargoBounds.max.x);

        RegisterWagon(locomotive);
        RegisterWagon(cargo);

        if (!player.PlaceOnWagon(cargo))
        {
            Debug.LogError(
                "[Tren] No se pudo colocar al jugador sobre el piso del vagón.",
                this);
        }
    }

    public Collider GetWagonFloor(WagonController wagon)
    {
        if (wagon == null) return null;

        string floorName = (wagon.IsLocomotive ? locomotiveFloorName : cargoFloorName)
            .ToLowerInvariant();

        foreach (Collider col in wagon.GetComponentsInChildren<Collider>())
        {
            if (!col.enabled || !col.gameObject.activeInHierarchy
                || col.GetComponentInParent<TurretSlotMarker>() != null)
                continue;

            if (col.gameObject.name.ToLowerInvariant().Contains(floorName))
                return col;
        }

        return null;
    }

    public TurretTuning GetTuning(EnumCardType type)
    {
        switch (type)
        {
            case EnumCardType.Turret1_Area: return turret1Area;
            case EnumCardType.Turret2_Rapid: return turret2Rapid;
            case EnumCardType.Turret3_Heavy: return turret3Heavy;
            case EnumCardType.Turret4_Lanzallamas: return turret4Flamethrower;
            case EnumCardType.Turret5_WaterHose: return turret5WaterHose;
            default: return turret2Rapid;
        }
    }

    public float GetFireRateFor(EnumCardType type)
    {
        return GetTurretFireRateMultiplier() * globalFireRateMultiplier
            * GetTuning(type).fireRateMultiplier;
    }

    public float GetDamageFor(EnumCardType type)
    {
        return globalDamageMultiplier * GetTuning(type).damageMultiplier;
    }

    public float GetRangeFor(EnumCardType type)
    {
        return globalRangeMultiplier * GetTuning(type).rangeMultiplier;
    }

    public int CargoWagonCount
    {
        get
        {
            int count = 0;
            foreach (WagonController wagon in activeWagons)
                if (wagon != null && !wagon.IsLocomotive) count++;
            return count;
        }
    }

    public bool CanAddCargoWagon()
    {
        return CargoWagonCount < maxCargoWagons;
    }

    public WagonController GetRearActiveWagon()
    {
        WagonController rear = null;
        float minX = float.MaxValue;

        foreach (WagonController wagon in activeWagons)
        {
            if (wagon == null || !wagon.gameObject.activeInHierarchy) continue;

            float x = wagon.GetWorldBounds().min.x;
            if (x < minX)
            {
                minX = x;
                rear = wagon;
            }
        }

        return rear;
    }

    public void RefreshContinueButtonState()
    {
        if (continueSavedGameButton == null) return;

        continueSavedGameButton.interactable = RunProgressionData.HasSavedRun();
        ColorBlock colors = continueSavedGameButton.colors;
        colors.disabledColor = new Color(0.25f, 0.25f, 0.25f, 0.55f);
        continueSavedGameButton.colors = colors;
    }

    void Update()
    {
        if (gameEnded || showingInlineLevelSummary || isPaused) return;

        if (Input.GetKeyDown(KeyCode.Q))
        {
            isWeaponOverchargeActive = !isWeaponOverchargeActive;
            string mode = isWeaponOverchargeActive
                ? "SOBRECARGA DE TORRETAS"
                : "ACELERACIÓN DE LOCOMOTORA";
            Debug.Log($"[Locomotora] Modo de energía cambiado a: {mode}");
        }

        if (Input.GetKeyDown(KeyCode.G))
            DetachLastCargoWagon();

        float speedFactor = isWeaponOverchargeActive ? 1f : speedMultiplierWhenAccelerating;
        currentRouteTime += Time.deltaTime * speedFactor;

        if (currentRouteTime >= routeDurationSeconds)
            CompleteZoneAndOpenSummary();
    }

    public void TogglePause()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.TogglePause(!isPaused);
        else
        {
            isPaused = !isPaused;
            Time.timeScale = isPaused ? 0f : 1f;
        }
    }

    public float GetRouteProgressNormalized()
    {
        return Mathf.Clamp01(currentRouteTime / routeDurationSeconds);
    }

    public float GetTurretFireRateMultiplier()
    {
        float baseMultiplier = isWeaponOverchargeActive
            ? turretFireRateMultiplierWhenOvercharged
            : 1f;
        return baseMultiplier + globalAttackSpeedBonus;
    }

    public float GetTrainScrollSpeedMultiplier()
    {
        return isWeaponOverchargeActive
            ? speedMultiplierWhenOvercharged
            : speedMultiplierWhenAccelerating;
    }

    public void ApplyGlobalTrainPerk(float extraAttackSpeed, float extraAttackRange)
    {
        globalAttackSpeedBonus += extraAttackSpeed;
        globalAttackRangeBonus += extraAttackRange;
    }

    public void RegisterWagon(WagonController wagon)
    {
        if (wagon != null && !activeWagons.Contains(wagon))
        {
            activeWagons.Add(wagon);
            UpdatePrimaryTarget();
        }
    }

    public void OnWagonRemoved(WagonController removedWagon, bool wasLocomotive)
    {
        activeWagons.Remove(removedWagon);

        if (wasLocomotive || activeWagons.Count == 0 || CargoWagonCount == 0)
        {
            TriggerGameOver();
            return;
        }

        UpdatePrimaryTarget();
    }

    public void DetachLastCargoWagon()
    {
        WagonController rear = null;
        float minX = float.MaxValue;
        int cargoCount = 0;

        foreach (WagonController wagon in activeWagons)
        {
            if (wagon == null || wagon.IsLocomotive) continue;

            cargoCount++;
            float x = wagon.GetWorldBounds().min.x;
            if (x < minX)
            {
                minX = x;
                rear = wagon;
            }
        }

        if (cargoCount > 1 && rear != null)
            rear.DetachWagon();
    }

    public WagonController GetClosestActiveWagon(Vector3 position)
    {
        WagonController closest = null;
        float minDistance = float.MaxValue;

        foreach (WagonController wagon in activeWagons)
        {
            if (wagon == null || !wagon.gameObject.activeInHierarchy) continue;

            float distance = Vector3.Distance(position, wagon.GetWorldBounds().center);
            if (distance < minDistance)
            {
                minDistance = distance;
                closest = wagon;
            }
        }

        return closest;
    }

    public void UpdatePrimaryTarget()
    {
        WagonController rear = GetRearActiveWagon();
        currentTarget = rear != null ? rear.transform : null;

        foreach (EnemyFSM enemy in FindObjectsByType<EnemyFSM>(FindObjectsSortMode.None))
            enemy.ChangeTarget();
    }

    public void SetTarget(Transform newTarget)
    {
        currentTarget = newTarget;

        foreach (EnemyFSM enemy in FindObjectsByType<EnemyFSM>(FindObjectsSortMode.None))
            enemy.ChangeTarget();
    }

    public void CompleteZoneAndOpenSummary()
    {
        if (gameEnded) return;

        gameEnded = true;
        Time.timeScale = 1f;

        if (Application.CanStreamedLevelBeLoaded(levelSummaryScene))
            SceneManager.LoadScene(levelSummaryScene);
        else
        {
            showingInlineLevelSummary = true;
            Time.timeScale = 0f;

            if (GetComponent<LevelSummaryController>() == null)
                gameObject.AddComponent<LevelSummaryController>();
        }
    }

    public void TriggerVictory()
    {
        CompleteZoneAndOpenSummary();
    }

    public void TriggerGameOver()
    {
        if (gameEnded) return;

        gameEnded = true;
        Time.timeScale = 1f;
        RunProgressionData.ClearSavedRun();
        SceneManager.LoadScene(gameOverScene);
    }

    public void StartNewGameFromMenu()
    {
        Time.timeScale = 1f;
        RunProgressionData.StartNewRun();
        SceneManager.LoadScene(gameScene);
    }

    public void ContinueSavedGameFromMenu()
    {
        if (!RunProgressionData.HasSavedRun()) return;

        Time.timeScale = 1f;
        RunProgressionData.LoadFromDisk();
        SceneManager.LoadScene(gameScene);
    }

    public void LoadGameScene()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(gameScene);
    }

    public void LoadStartMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(startMenuScene);
    }

    public void QuitGame()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnGUI()
    {
        if (SceneManager.GetActiveScene().name != startMenuScene
            || continueSavedGameButton != null)
            return;

        bool hasSave = RunProgressionData.HasSavedRun();
        GUI.enabled = hasSave;

        GUIStyle buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold
        };

        float width = 380f;
        float height = 58f;
        float x = (Screen.width - width) * 0.5f;
        float y = Screen.height * 0.72f;

        string label = hasSave
            ? $"▶ Continuar Partida (Zona {RunProgressionData.State.currentZoneLevel})"
            : "🔒 Continuar Partida (Sin datos guardados)";

        if (GUI.Button(new Rect(x, y, width, height), label, buttonStyle))
            ContinueSavedGameFromMenu();

        GUI.enabled = true;
    }
}