using UnityEngine;

public enum EnemyTrainPhase
{
    Inactive,
    Approaching,       // Alcanzándonos por las vías paralelas (Z = 10)
    CombatActive,      // Emparejado: barra de vida + barra de tiempo para destruirlo; zombies pausados
    BoardingWindow,    // Sin vida: 15s para saltar al tren enemigo, ir al drop junto a su locomotora y regresar
    ExplodingAndLeft,  // Destruido y abordado: explota y se queda atrás (-X)
    EscapingAhead      // No lo matamos a tiempo: acelera y se va hacia adelante (+X)
}

public class EnemyTrainController : MonoBehaviour
{
    public static EnemyTrainController Instance { get; private set; }

    [Header("Probabilidad y Aparición en Vías Paralelas")]
    [Tooltip("Probabilidad (0 = nunca, 1 = siempre) de enfrentar al Tren Enemigo. Si NO sale, se activa la Oleada Final + Curación 100%")]
    [Range(0f, 1f)]
    [SerializeField] private float enemyTrainSpawnChance = 0.65f;
    [Tooltip("Porcentaje del recorrido (0.1 a 0.9) en el que se evalúa la aparición del Tren Enemigo")]
    [Range(0.1f, 0.9f)]
    [SerializeField] private float spawnAtRouteProgress = 0.45f;
    [Tooltip("Tecla rápida para forzar la aparición del tren enemigo durante pruebas")]
    [SerializeField] private KeyCode debugForceSpawnKey = KeyCode.B;

    [Header("Posiciones de Vías Paralelas")]
    [SerializeField] private float parallelTrackZ = 10f;
    [SerializeField] private float startApproachX = -55f;
    [SerializeField] private float alignedCombatX = -5f;
    [SerializeField] private float escapeTargetX = 65f;
    [SerializeField] private float approachAndLeaveSpeed = 18f;

    [Header("Balance de Combate y Tiempos (Sliders en Inspector)")]
    [Range(400f, 4000f)]
    [SerializeField] private float baseEnemyTrainMaxHealth = 1200f;
    [Range(100f, 1500f)]
    [SerializeField] private float extraHealthPerZoneLevel = 350f;
    [Range(15f, 90f)]
    [Tooltip("Segundos que tienes para destruir al tren enemigo antes de que se vaya")]
    [SerializeField] private float combatTimeLimitSeconds = 35f;
    [Range(8f, 40f)]
    [Tooltip("Segundos que tienes tras matarlo para saltar, recoger el perk junto a la locomotora y regresar")]
    [SerializeField] private float boardingTimeLimitSeconds = 15f;
    [Range(1.5f, 6f)]
    [SerializeField] private float pickupRadius = 2.8f;

    [Header("VFX de Explosión (Opcional)")]
    [Tooltip("Puedes arrastrar aquí el mismo prefab FX_WagonExplosion para que el tren enemigo también explote con partículas")]
    [SerializeField] private GameObject explosionParticlesPrefab;

    [Header("Audio del Tren Enemigo (Nombres en SoundList)")]
    [SerializeField] private string enemyTrainHornSound = "EnemyTrainHorn";
    [SerializeField] private string perkPickupSound = "PerkPickup";
    [SerializeField] private string enemyTrainExplodeSound = "EnemyTrainExplode";

    public EnemyTrainPhase currentPhase = EnemyTrainPhase.Inactive;

    private float maxHealth;
    private float currentHealth;
    private float phaseTimer;
    private bool hasRolledThisLevel = false;
    private bool perkCollected = false;

    private GameObject trainRoot;
    private GameObject dropVisualObj;
    private Vector3 dropLocalOffset;
    private Bounds enemyTrainWalkableBounds;
    private RolledPerkInfo currentRolledPerk;
    private EnemyFSM targetProxyFSM;

    private GUIStyle barBgStyle;
    private GUIStyle hpFillStyle;
    private GUIStyle timeFillStyle;
    private GUIStyle headerTextStyle;
    private GUIStyle popupBoxStyle;
    private GUIStyle boardButtonStyle;

    public bool IsEventActive => currentPhase != EnemyTrainPhase.Inactive;

    public bool IsPauseZombieSpawningActive =>
        currentPhase == EnemyTrainPhase.Approaching ||
        currentPhase == EnemyTrainPhase.CombatActive ||
        currentPhase == EnemyTrainPhase.BoardingWindow;

    void Awake()
    {
        Instance = this;
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.isPaused) return;

        // Tecla B para pruebas rápidas
        if (currentPhase == EnemyTrainPhase.Inactive && Input.GetKeyDown(debugForceSpawnKey))
        {
            hasRolledThisLevel = true;
            StartEnemyTrainEvent();
        }
        else if (!hasRolledThisLevel && currentPhase == EnemyTrainPhase.Inactive)
        {
            float progress = GameManager.Instance != null ? GameManager.Instance.GetRouteProgressNormalized() : 0f;
            if (progress >= spawnAtRouteProgress)
            {
                hasRolledThisLevel = true;
                float roll = Random.value;
                if (roll <= enemyTrainSpawnChance)
                {
                    StartEnemyTrainEvent();
                }
                else
                {
                    Debug.Log($"[Evento de Nivel] Probabilidad ({roll:F2} > {enemyTrainSpawnChance:F2}): NO aparece Tren Enemigo. Se programa Oleada Final + Curación 100%.");
                    if (EnemySpawnerAndTreadmill.Instance != null)
                    {
                        EnemySpawnerAndTreadmill.Instance.ScheduleFinalWaveInsteadOfEnemyTrain();
                    }
                }
            }
        }

        switch (currentPhase)
        {
            case EnemyTrainPhase.Approaching:
                UpdateApproaching();
                break;
            case EnemyTrainPhase.CombatActive:
                UpdateCombatActive();
                break;
            case EnemyTrainPhase.BoardingWindow:
                UpdateBoardingWindow();
                break;
            case EnemyTrainPhase.ExplodingAndLeft:
                UpdateLeaving(-approachAndLeaveSpeed * 1.3f, startApproachX - 15f, finishLevelAfterLeave: perkCollected);
                break;
            case EnemyTrainPhase.EscapingAhead:
                UpdateLeaving(approachAndLeaveSpeed * 1.4f, escapeTargetX, finishLevelAfterLeave: false);
                break;
        }
    }

    public void StartEnemyTrainEvent()
    {
        if (currentPhase != EnemyTrainPhase.Inactive) return;

        perkCollected = false;

        int zone = RunProgressionData.State.currentZoneLevel;
        maxHealth = baseEnemyTrainMaxHealth + (zone - 1) * extraHealthPerZoneLevel;
        currentHealth = maxHealth;

        currentRolledPerk = RunProgressionData.GenerateRandomPerk();

        BuildEnemyTrainVisualsAndDrop();

        if (SoundList.Instance != null) SoundList.Instance.PlaySound(enemyTrainHornSound);
        currentPhase = EnemyTrainPhase.Approaching;

        // Disparar el Paso 4 del tutorial escalonado si es la primera vez en Nivel 1
        if (TutorialManager.Instance != null)
        {
            TutorialManager.Instance.TriggerEnemyTrainTutorialIfNeeded();
        }

        Debug.Log($"[Tren Enemigo] ¡Apareció en Z={parallelTrackZ} con {maxHealth:F0} HP y Drop: {currentRolledPerk.displayTitle}!");
    }

    private void BuildEnemyTrainVisualsAndDrop()
    {
        if (trainRoot != null) Destroy(trainRoot);

        trainRoot = new GameObject("EnemyTrain_Boss");
        trainRoot.transform.position = new Vector3(startApproachX, 0.9f, parallelTrackZ);

        CreateHollowWagonModel("Enemy_Locomotive", new Vector3(5.25f, 0f, 0f), new Color(0.45f, 0.12f, 0.12f, 1f));
        CreateHollowWagonModel("Enemy_SecondWagon", new Vector3(-5.25f, 0f, 0f), new Color(0.35f, 0.15f, 0.15f, 1f));

        BoxCollider bossCol = trainRoot.AddComponent<BoxCollider>();
        bossCol.center = new Vector3(0f, 2.5f, 0f);
        bossCol.size = new Vector3(20.5f, 5f, 5f);

        targetProxyFSM = trainRoot.AddComponent<EnemyFSM>();
        targetProxyFSM.ConfigureAsEnemyTrainTarget(this);

        dropVisualObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        dropVisualObj.name = "PerkDrop_FloatingCrystal";
        dropVisualObj.transform.SetParent(trainRoot.transform, false);
        dropLocalOffset = new Vector3(-0.3f, 1.35f, 0f);
        dropVisualObj.transform.localPosition = dropLocalOffset;
        dropVisualObj.transform.localScale = new Vector3(0.9f, 0.9f, 0.9f);
        dropVisualObj.transform.localRotation = Quaternion.Euler(35f, 45f, 35f);
        Destroy(dropVisualObj.GetComponent<Collider>());

        Renderer dropRend = dropVisualObj.GetComponent<Renderer>();
        if (dropRend != null)
        {
            dropRend.material.color = new Color(1f, 0.85f, 0.1f, 1f);
        }
    }

    private GameObject CreateHollowWagonModel(string partName, Vector3 localOffset, Color bodyColor)
    {
        GameObject root = new GameObject(partName);
        root.transform.SetParent(trainRoot.transform, false);
        root.transform.localPosition = localOffset;

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Piso";
        floor.transform.SetParent(root.transform, false);
        floor.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        floor.transform.localScale = new Vector3(10f, 0.4f, 5f);
        floor.GetComponent<Renderer>().material.color = bodyColor;

        Vector3[] corners = new Vector3[]
        {
            new Vector3(-4.7f, 2.5f, -2.2f),
            new Vector3(-4.7f, 2.5f,  2.2f),
            new Vector3( 4.7f, 2.5f, -2.2f),
            new Vector3( 4.7f, 2.5f,  2.2f)
        };
        for (int i = 0; i < corners.Length; i++)
        {
            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pillar.name = $"Pilar_{i + 1}";
            pillar.transform.SetParent(root.transform, false);
            pillar.transform.localPosition = corners[i];
            pillar.transform.localScale = new Vector3(0.4f, 4.4f, 0.4f);
            pillar.GetComponent<Renderer>().material.color = bodyColor * 0.8f;
            Destroy(pillar.GetComponent<Collider>());
        }

        GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
        roof.name = "Techo_Vidrio";
        roof.transform.SetParent(root.transform, false);
        roof.transform.localPosition = new Vector3(0f, 4.8f, 0f);
        roof.transform.localScale = new Vector3(10f, 0.2f, 5f);
        Destroy(roof.GetComponent<Collider>());

        Renderer roofRend = roof.GetComponent<Renderer>();
        if (roofRend != null)
        {
            roofRend.material.color = new Color(0.15f, 0.2f, 0.25f, 0.35f);
        }

        return root;
    }

    private void UpdateApproaching()
    {
        if (trainRoot == null) return;

        RotateFloatingDrop();

        Vector3 pos = trainRoot.transform.position;
        pos.x = Mathf.MoveTowards(pos.x, alignedCombatX, approachAndLeaveSpeed * Time.deltaTime);
        trainRoot.transform.position = pos;

        if (Mathf.Abs(pos.x - alignedCombatX) <= 0.05f)
        {
            currentPhase = EnemyTrainPhase.CombatActive;
            phaseTimer = combatTimeLimitSeconds;
            Debug.Log("[Tren Enemigo] ¡Emparejado! Destrúyelo antes de que termine el tiempo.");
        }
    }

    private void UpdateCombatActive()
    {
        if (trainRoot == null) return;

        RotateFloatingDrop();
        phaseTimer -= Time.deltaTime;

        if (phaseTimer <= 0f)
        {
            currentPhase = EnemyTrainPhase.EscapingAhead;
            if (targetProxyFSM != null) Destroy(targetProxyFSM);
            Debug.Log("[Tren Enemigo] Se agotó el tiempo de combate. El tren enemigo escapa.");
        }
    }

    public void ReceiveDamageFromBullet(float amount)
    {
        if (currentPhase != EnemyTrainPhase.CombatActive) return;

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        if (currentHealth <= 0f)
        {
            EnterBoardingPhase();
        }
    }

    private void EnterBoardingPhase()
    {
        currentPhase = EnemyTrainPhase.BoardingWindow;
        phaseTimer = boardingTimeLimitSeconds;

        if (targetProxyFSM != null)
            Destroy(targetProxyFSM);

        UpdateEnemyWalkableBounds();
        PlayerMove pm = FindFirstObjectByType<PlayerMove>();
        if (pm != null)
            pm.SetEnemyTrainBoardingWindow(true, enemyTrainWalkableBounds);

        Debug.Log($"[Tren Enemigo] ¡Derrotado! Tienes {boardingTimeLimitSeconds}s para saltar, recoger el Perk y regresar.");
    }

    private void UpdateBoardingWindow()
    {
        if (trainRoot == null) return;

        RotateFloatingDrop();
        UpdateEnemyWalkableBounds();

        phaseTimer -= Time.deltaTime;

        PlayerMove pm = FindFirstObjectByType<PlayerMove>();
        if (pm != null)
        {
            if (!perkCollected && dropVisualObj != null && pm.currentZone == TrainDeckZone.EnemyTrainBoarding)
            {
                float distToDrop = Vector2.Distance(
                    new Vector2(pm.transform.position.x, pm.transform.position.z),
                    new Vector2(dropVisualObj.transform.position.x, dropVisualObj.transform.position.z)
                );

                if (distToDrop <= pickupRadius)
                {
                    perkCollected = true;
                    if (SoundList.Instance != null) SoundList.Instance.PlaySound(perkPickupSound);
                    RunProgressionData.ApplyCollectedPerk(currentRolledPerk);
                    dropVisualObj.SetActive(false);
                    Debug.Log("[Tren Enemigo] ¡Recolectaste el Drop! Regresa a tu tren.");
                }
            }

            if (perkCollected && pm.currentZone == TrainDeckZone.PlayerTrain)
            {
                TriggerEnemyTrainExplosion();
                return;
            }
        }

        if (phaseTimer <= 0f)
        {
            if (pm != null)
                pm.SetEnemyTrainBoardingWindow(false, enemyTrainWalkableBounds);
            TriggerEnemyTrainExplosion();
        }
    }

    private void TriggerEnemyTrainExplosion()
    {
        PlayerMove pm = FindFirstObjectByType<PlayerMove>();
        if (pm != null)
            pm.SetEnemyTrainBoardingWindow(false, enemyTrainWalkableBounds);

        if (trainRoot != null)
        {
            foreach (Renderer r in trainRoot.GetComponentsInChildren<Renderer>())
                r.material.color = new Color(0.12f, 0.12f, 0.12f, 1f);
        }

        if (TrainCameraController.Instance != null)
            TrainCameraController.Instance.TriggerShake(0.75f, 0.95f);

        if (explosionParticlesPrefab != null && trainRoot != null)
        {
            GameObject fx = Instantiate(explosionParticlesPrefab, trainRoot.transform.position + Vector3.up * 2f, Quaternion.identity);
            Destroy(fx, 4f);
        }

        if (SoundList.Instance != null) SoundList.Instance.PlaySound(enemyTrainExplodeSound);
        currentPhase = EnemyTrainPhase.ExplodingAndLeft;
    }

    private void UpdateLeaving(float speedX, float targetLimitX, bool finishLevelAfterLeave)
    {
        if (trainRoot == null) return;

        trainRoot.transform.Translate(Vector3.right * speedX * Time.deltaTime, Space.World);

        bool reachedEnd = (speedX < 0f && trainRoot.transform.position.x <= targetLimitX) ||
                          (speedX > 0f && trainRoot.transform.position.x >= targetLimitX);

        if (reachedEnd)
        {
            Destroy(trainRoot);
            currentPhase = EnemyTrainPhase.Inactive;

            if (finishLevelAfterLeave && GameManager.Instance != null)
                GameManager.Instance.CompleteZoneAndOpenSummary();
        }
    }

    private void UpdateEnemyWalkableBounds()
    {
        if (trainRoot != null)
        {
            enemyTrainWalkableBounds = new Bounds(
                new Vector3(trainRoot.transform.position.x, trainRoot.transform.position.y + 0.2f, parallelTrackZ),
                new Vector3(20f, 0.4f, 4.6f)
            );
        }
    }

    private void RotateFloatingDrop()
    {
        if (dropVisualObj != null && dropVisualObj.activeSelf)
        {
            dropVisualObj.transform.Rotate(Vector3.up * 90f * Time.deltaTime, Space.World);
            float bobY = dropLocalOffset.y + Mathf.Sin(Time.time * 3.5f) * 0.25f;
            dropVisualObj.transform.localPosition = new Vector3(dropLocalOffset.x, bobY, dropLocalOffset.z);
        }
    }

    private void InitStyles()
    {
        if (barBgStyle != null) return;

        barBgStyle = new GUIStyle(GUI.skin.box);

        Texture2D redTex = new Texture2D(1, 1);
        redTex.SetPixel(0, 0, new Color(0.85f, 0.18f, 0.18f, 0.95f));
        redTex.Apply();
        hpFillStyle = new GUIStyle(GUI.skin.box);
        hpFillStyle.normal.background = redTex;

        Texture2D amberTex = new Texture2D(1, 1);
        amberTex.SetPixel(0, 0, new Color(0.95f, 0.65f, 0.12f, 0.95f));
        amberTex.Apply();
        timeFillStyle = new GUIStyle(GUI.skin.box);
        timeFillStyle.normal.background = amberTex;

        headerTextStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        headerTextStyle.normal.textColor = Color.white;

        popupBoxStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        popupBoxStyle.normal.textColor = Color.yellow;

        boardButtonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold
        };
        boardButtonStyle.normal.textColor = Color.yellow;
    }

    void OnGUI()
    {
        if (currentPhase == EnemyTrainPhase.Inactive) return;
        if (GameManager.Instance != null && GameManager.Instance.isPaused) return;

        InitStyles();

        if (dropVisualObj != null && dropVisualObj.activeSelf && Camera.main != null && currentRolledPerk != null)
        {
            Vector3 worldPopupPos = dropVisualObj.transform.position + Vector3.up * 2.2f;
            Vector3 screenPos = Camera.main.WorldToScreenPoint(worldPopupPos);
            if (screenPos.z > 0f)
            {
                float guiX = screenPos.x - 150f;
                float guiY = Screen.height - screenPos.y - 60f;
                string stateHint = (currentPhase == EnemyTrainPhase.BoardingWindow)
                    ? "¡LISTO PARA RECOGER!"
                    : "(Destruye el tren para abordar)";

                GUI.Box(new Rect(guiX, guiY, 300f, 64f), $"DROP: {currentRolledPerk.displayPopupShort}\n{stateHint}", popupBoxStyle);
            }
        }

        if (currentPhase == EnemyTrainPhase.CombatActive || currentPhase == EnemyTrainPhase.BoardingWindow)
        {
            float boxW = 540f;
            float boxH = 115f;
            float boxX = (Screen.width - boxW) * 0.5f;
            float boxY = 85f;

            GUI.Box(new Rect(boxX, boxY, boxW, boxH), "", barBgStyle);

            if (currentPhase == EnemyTrainPhase.CombatActive)
            {
                float hpPct = Mathf.Clamp01(currentHealth / Mathf.Max(1f, maxHealth));
                float timePct = Mathf.Clamp01(phaseTimer / Mathf.Max(1f, combatTimeLimitSeconds));

                GUI.Label(new Rect(boxX, boxY + 6f, boxW, 24f), "TREN ENEMIGO EMPAREJADO — ¡DESTRÚYELO!", headerTextStyle);

                GUI.Box(new Rect(boxX + 20f, boxY + 36f, boxW - 40f, 28f), "");
                GUI.Box(new Rect(boxX + 20f, boxY + 36f, (boxW - 40f) * hpPct, 28f), "", hpFillStyle);
                GUI.Label(new Rect(boxX + 20f, boxY + 38f, boxW - 40f, 24f), $"Vida del Tren Enemigo: {currentHealth:F0} / {maxHealth:F0}", headerTextStyle);

                GUI.Box(new Rect(boxX + 20f, boxY + 72f, boxW - 40f, 28f), "");
                GUI.Box(new Rect(boxX + 20f, boxY + 72f, (boxW - 40f) * timePct, 28f), "", timeFillStyle);
                GUI.Label(new Rect(boxX + 20f, boxY + 74f, boxW - 40f, 24f), $"Tiempo antes de que escape: {phaseTimer:F1} s", headerTextStyle);
            }
            else if (currentPhase == EnemyTrainPhase.BoardingWindow)
            {
                float timePct = Mathf.Clamp01(phaseTimer / Mathf.Max(1f, boardingTimeLimitSeconds));
                string titleMsg = perkCollected
                    ? "¡PERK RECOLECTADO! Regresa a la orilla inferior y salta a tu tren"
                    : "¡TREN INMOVILIZADO! Salta al otro tren y corre hacia su locomotora";

                GUI.Label(new Rect(boxX, boxY + 8f, boxW, 26f), titleMsg, headerTextStyle);

                GUI.Box(new Rect(boxX + 20f, boxY + 42f, boxW - 40f, 32f), "");
                GUI.Box(new Rect(boxX + 20f, boxY + 42f, (boxW - 40f) * timePct, 32f), "", timeFillStyle);
                GUI.Label(new Rect(boxX + 20f, boxY + 46f, boxW - 40f, 24f), $"Tiempo antes de que explote: {phaseTimer:F1} s", headerTextStyle);

                PlayerMove pm = FindFirstObjectByType<PlayerMove>();
                if (pm != null && pm.IsNearBoardingEdge(out string actionLabel))
                {
                    if (GUI.Button(new Rect(boxX + 60f, boxY + 125f, boxW - 120f, 55f), $"{actionLabel} [ESPACIO o CLIC AQUÍ]", boardButtonStyle))
                    {
                        pm.TriggerBoardingJumpFromUI();
                    }
                }
            }
        }
    }
}