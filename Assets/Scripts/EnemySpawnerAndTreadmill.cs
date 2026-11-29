using System.Collections.Generic;
using UnityEngine;

public class EnemySpawnerAndTreadmill : MonoBehaviour
{
    [System.Serializable]
    private class EnemySpawnSettings
    {
        public GameObject enemyPrefab;

        [Min(0.01f)]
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

    [Min(0.1f)]
    [SerializeField] private float spawnRadius = 25f;

    [SerializeField] private float spawnHeightOffset = 0.5f;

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
                $"[Treadmill] El tag '{tag}' no existe. Créalo en Tags & Layers."
            );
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
            floorRendererToScrollUV.material.mainTextureScale.x
        );

        float worldWidth = floorRendererToScrollUV.bounds.size.x;

        floorTileLength = tilingX > 0.0001f
            ? worldWidth / tilingX
            : worldWidth;
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.isPaused)
            return;

        HandleEnemySpawning();
        HandleTreadmillScrolling();
    }

    private void HandleEnemySpawning()
    {
        if (EnemyTrainController.Instance != null
            && EnemyTrainController.Instance.IsPauseZombieSpawningActive)
            return;

        GameManager manager = GameManager.Instance;
        WagonController rear = manager != null
            ? manager.GetRearActiveWagon()
            : null;

        int zone = RunProgressionData.State.currentZoneLevel;
        float difficulty = Mathf.Max(0.5f, 1f - (zone - 1) * 0.10f);

        foreach (EnemySpawnSettings enemy in enemyTypes)
        {
            if (enemy == null || enemy.enemyPrefab == null
                || Time.time < enemy.nextSpawnTime)
                continue;

            enemy.nextSpawnTime =
                Time.time + Mathf.Max(0.25f, enemy.spawnInterval * difficulty);

            if (rear == null)
                continue;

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
                trainBounds.min.y + spawnHeightOffset,
                trainBounds.center.z + direction.y * distance
            );

            Instantiate(enemy.enemyPrefab, spawnPosition, Quaternion.identity);
        }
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
}