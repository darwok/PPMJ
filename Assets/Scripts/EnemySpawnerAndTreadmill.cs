using System.Collections.Generic;
using UnityEngine;

public class EnemySpawnerAndTreadmill : MonoBehaviour
{
    public static EnemySpawnerAndTreadmill Instance { get; private set; }

    [System.Serializable]
    private class EnemySpawnSettings
    {
        public GameObject enemyPrefab;

        [Range(0.25f, 15f)]
        [Tooltip("Segundos entre apariciones de este enemigo")]
        public float spawnInterval = 3.5f;

        [System.NonSerialized]
        public float nextSpawnTime;
    }

    private class ScrollGroup
    {
        public readonly List<Transform> items = new List<Transform>();
        public float span;
        public float wrapX;
    }

    [Header("Spawner de Oleadas")]
    [SerializeField]
    private List<EnemySpawnSettings> enemyTypes =
        new List<EnemySpawnSettings>();

    [Tooltip("Multiplicador global de frecuencia: 2 = el doble de enemigos, 0.5 = la mitad")]
    [Min(0.1f)]
    [SerializeField] private float spawnRateMultiplier = 1f;

    [Min(0.1f)]
    [SerializeField] private float spawnRadius = 25f;

    [Tooltip("Altura Y de la superficie del suelo en el mundo")]
    [SerializeField] private float groundWorldY = 0f;

    [Tooltip("Altura del pivot del enemigo respecto a la superficie del suelo")]
    [SerializeField] private float spawnHeightOffset = 0.5f;

    [Header("Oleada Final (cuando NO aparece el Tren Enemigo)")]
    [Range(0.70f, 0.95f)]
    [SerializeField] private float finalWaveTriggerRouteProgress = 0.85f;

    [Range(6, 40)]
    [SerializeField] private int finalWaveEnemyCount = 14;

    [Range(0.2f, 2.0f)]
    [SerializeField] private float finalWaveSpawnInterval = 0.55f;

    [Range(1.0f, 4.0f)]
    [SerializeField] private float healShowcaseDuration = 2.2f;

    [Header("Treadmill (objetos con tag 'Rail' y 'Tree')")]
    [SerializeField] private string railTag = "Rail";
    [SerializeField] private string treeTag = "Tree";
    [SerializeField] private float baseScrollSpeed = 14f;

    [Header("Suelo (sincronizado con los objetos)")]
    [SerializeField] private Renderer floorRendererToScrollUV;

    [Tooltip("Metros del mundo que cubre una repetición. 0 = cálculo automático")]
    [SerializeField] private float floorTileWorldLengthX = 0f;

    [Tooltip("Pon -1 si el suelo se mueve al revés que los objetos")]
    [SerializeField] private float floorScrollSign = 1f;

    private readonly List<ScrollGroup> groups = new List<ScrollGroup>();
    private float currentUVOffsetX;
    private float floorTileLength;
    private float levelSpawnMultiplier = 1f;

    private bool finalWaveScheduled;
    private bool finalWaveActive;
    private bool finalWaveFinished;
    private int finalWaveSpawnedCount;
    private float nextFinalWaveSpawnTime;
    private GUIStyle bannerStyle;

    public bool IsFinalWaveInProgress => finalWaveActive && !finalWaveFinished;

    private float EffectiveSpawnMultiplier =>
        Mathf.Max(0.1f, spawnRateMultiplier * levelSpawnMultiplier);

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (GetComponent<EnemyTrainController>() == null
            && FindFirstObjectByType<EnemyTrainController>() == null)
        {
            gameObject.AddComponent<EnemyTrainController>();
        }

        BuildGroup(railTag);
        BuildGroup(treeTag);
        ComputeFloorTileLength();
    }

    // Lo usa Level2 para subir la dificultad por nivel
    public void SetLevelSpawnMultiplier(float multiplier)
    {
        levelSpawnMultiplier = Mathf.Max(0.1f, multiplier);
    }

    public void ScheduleFinalWaveInsteadOfEnemyTrain()
    {
        finalWaveScheduled = true;
    }

    public bool TryForceStartScheduledFinalWave()
    {
        if (finalWaveScheduled && !finalWaveActive && !finalWaveFinished)
        {
            StartFinalWave();
            return true;
        }

        return false;
    }

    private void StartFinalWave()
    {
        finalWaveActive = true;
        finalWaveSpawnedCount = 0;
        nextFinalWaveSpawnTime = Time.time + 0.2f;

        Debug.Log(
            $"[Oleada Final] ¡Comienza la oleada final de {finalWaveEnemyCount} enemigos!");
    }

    private void BuildGroup(string tag)
    {
        GameObject[] found;

        try
        {
            found = GameObject.FindGameObjectsWithTag(tag);
        }
        catch (UnityException)
        {
            Debug.LogWarning(
                $"[Treadmill] El tag '{tag}' no existe. Créalo en Tags & Layers.");
            return;
        }

        if (found.Length == 0)
        {
            Debug.LogWarning($"[Treadmill] No hay objetos con el tag '{tag}'.");
            return;
        }

        ScrollGroup group = new ScrollGroup();
        List<float> positionsX = new List<float>();

        foreach (GameObject obj in found)
        {
            group.items.Add(obj.transform);
            positionsX.Add(obj.transform.position.x);
        }

        positionsX.Sort();

        float minX = positionsX[0];
        float maxX = positionsX[positionsX.Count - 1];
        float step = 0f;

        for (int i = 1; i < positionsX.Count; i++)
        {
            float gap = positionsX[i] - positionsX[i - 1];

            if (gap > 0.01f && (step <= 0f || gap < step))
                step = gap;
        }

        if (step <= 0f)
            step = 4.5f;

        group.span = maxX - minX + step;
        group.wrapX = minX - step * 0.5f;
        groups.Add(group);
    }

    private void ComputeFloorTileLength()
    {
        if (floorRendererToScrollUV == null)
            return;

        if (floorTileWorldLengthX > 0.01f)
        {
            floorTileLength = floorTileWorldLengthX;
            return;
        }

        float tilingX = Mathf.Abs(
            floorRendererToScrollUV.material.mainTextureScale.x);

        float worldWidth = floorRendererToScrollUV.bounds.size.x;

        floorTileLength = tilingX > 0.0001f
            ? worldWidth / tilingX
            : worldWidth;
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.isPaused)
            return;

        CheckFinalWaveTrigger();

        if (finalWaveActive)
            HandleFinalWave();
        else
            HandleEnemySpawning();

        HandleTreadmillScrolling();
    }

    private void CheckFinalWaveTrigger()
    {
        if (!finalWaveScheduled || finalWaveActive || finalWaveFinished)
            return;

        float progress = GameManager.Instance != null
            ? GameManager.Instance.GetRouteProgressNormalized()
            : 0f;

        if (progress >= finalWaveTriggerRouteProgress)
            StartFinalWave();
    }

    private void HandleFinalWave()
    {
        if (finalWaveFinished)
            return;

        if (finalWaveSpawnedCount < finalWaveEnemyCount
            && Time.time >= nextFinalWaveSpawnTime)
        {
            nextFinalWaveSpawnTime =
                Time.time + finalWaveSpawnInterval / EffectiveSpawnMultiplier;

            GameObject prefab = GetRandomValidEnemyPrefab();
            if (prefab != null)
                SpawnSingleEnemyAroundTrain(prefab);

            finalWaveSpawnedCount++;
        }

        if (finalWaveSpawnedCount >= finalWaveEnemyCount
            && CountAliveNormalEnemies() == 0)
        {
            finalWaveFinished = true;
            finalWaveActive = false;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.HealAllActiveWagonsToFullAndFinish(
                    healShowcaseDuration);
            }
        }
    }

    private int CountAliveNormalEnemies()
    {
        EnemyFSM[] allEnemies =
            FindObjectsByType<EnemyFSM>(FindObjectsSortMode.None);

        int count = 0;

        foreach (EnemyFSM enemy in allEnemies)
        {
            if (enemy != null && enemy.gameObject.activeInHierarchy)
                count++;
        }

        return count;
    }

    private GameObject GetRandomValidEnemyPrefab()
    {
        List<GameObject> valid = new List<GameObject>();

        foreach (EnemySpawnSettings settings in enemyTypes)
        {
            if (settings != null && settings.enemyPrefab != null)
                valid.Add(settings.enemyPrefab);
        }

        if (valid.Count == 0)
            return null;

        return valid[Random.Range(0, valid.Count)];
    }

    private void HandleEnemySpawning()
    {
        if (EnemyTrainController.Instance != null
            && EnemyTrainController.Instance.IsPauseZombieSpawningActive)
            return;

        int zone = RunProgressionData.State.currentZoneLevel;
        float difficulty = Mathf.Max(0.5f, 1f - (zone - 1) * 0.10f);

        foreach (EnemySpawnSettings enemy in enemyTypes)
        {
            if (enemy == null || enemy.enemyPrefab == null
                || Time.time < enemy.nextSpawnTime)
                continue;

            float interval = enemy.spawnInterval * difficulty / EffectiveSpawnMultiplier;
            enemy.nextSpawnTime = Time.time + Mathf.Max(0.1f, interval);

            SpawnSingleEnemyAroundTrain(enemy.enemyPrefab);
        }
    }

    private void SpawnSingleEnemyAroundTrain(GameObject prefab)
    {
        GameManager manager = GameManager.Instance;
        WagonController rear = manager != null
            ? manager.GetRearActiveWagon()
            : null;

        if (rear == null)
            return;

        Bounds trainBounds = rear.GetWorldBounds();

        foreach (WagonController wagon in manager.activeWagons)
        {
            if (wagon != null && wagon.gameObject.activeInHierarchy)
                trainBounds.Encapsulate(wagon.GetWorldBounds());
        }

        Vector2 direction = Random.insideUnitCircle.normalized;

        if (direction.sqrMagnitude < 0.001f)
            direction = Vector2.right;

        float distance = trainBounds.extents.magnitude
            + Random.Range(spawnRadius * 0.75f, spawnRadius);

        Vector3 spawnPosition = new Vector3(
            trainBounds.center.x + direction.x * distance,
            groundWorldY + spawnHeightOffset,
            trainBounds.center.z + direction.y * distance
        );

        Instantiate(prefab, spawnPosition, Quaternion.identity);
    }

    private void HandleTreadmillScrolling()
    {
        float speedMultiplier = GameManager.Instance != null
            ? GameManager.Instance.GetTrainScrollSpeedMultiplier()
            : 1f;

        float currentSpeed = baseScrollSpeed * speedMultiplier;
        Vector3 delta = Vector3.left * currentSpeed * Time.deltaTime;

        foreach (ScrollGroup group in groups)
        {
            foreach (Transform item in group.items)
            {
                if (item == null)
                    continue;

                item.Translate(delta, Space.World);

                if (item.position.x < group.wrapX)
                    item.position += Vector3.right * group.span;
            }
        }

        if (floorRendererToScrollUV != null && floorTileLength > 0.01f)
        {
            currentUVOffsetX +=
                floorScrollSign * currentSpeed / floorTileLength * Time.deltaTime;

            currentUVOffsetX = Mathf.Repeat(currentUVOffsetX, 1f);

            floorRendererToScrollUV.material.mainTextureOffset = new Vector2(
                currentUVOffsetX,
                floorRendererToScrollUV.material.mainTextureOffset.y
            );
        }
    }

    void OnGUI()
    {
        if (!finalWaveActive
            || (GameManager.Instance != null && GameManager.Instance.isPaused))
            return;

        if (bannerStyle == null)
        {
            bannerStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            bannerStyle.normal.textColor = new Color(1f, 0.85f, 0.25f, 1f);
        }

        int pendingToSpawn = Mathf.Max(
            0, finalWaveEnemyCount - finalWaveSpawnedCount);

        int remainingTotal = pendingToSpawn + CountAliveNormalEnemies();

        float width = 540f;
        float height = 50f;

        GUI.Box(
            new Rect((Screen.width - width) * 0.5f, 85f, width, height),
            $"¡OLEADA FINAL! Elimina a los enemigos restantes: {remainingTotal}",
            bannerStyle
        );
    }
}