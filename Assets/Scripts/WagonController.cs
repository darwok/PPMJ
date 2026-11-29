using System.Collections.Generic;
using UnityEngine;

public class WagonController : MonoBehaviour
{
    [Header("Configuración del Vagón")]
    [Tooltip("Marcar TRUE en la locomotora (no lleva torretas)")]
    [SerializeField] private bool isLocomotive;
    [SerializeField] private float maxHealth = 150f;
    [SerializeField] private float currentHealth;

    [Header("Posición del Vagón")]
    [Tooltip("Si está desactivado, se conserva la altura Y del prefab")]
    [SerializeField] private bool overrideYPosition = false;
    [SerializeField] private float targetYPosition = 0f;
    [SerializeField] private float targetZPosition = 0f;

    [Header("Altura de Torretas")]
    public float turretHeightOffset = 1.6f;

    [Header("Nodos de Colocación de Torretas")]
    public Transform[] turretSlots = new Transform[2];
    private Component[] installedTurrets = new Component[2];

    [Header("Vagón desprendido")]
    [Min(0.01f)]
    [SerializeField] private float detachedSpeed = 14f;
    [SerializeField] private float detachedDespawnX = -60f;

    private bool removed;
    private bool detached;
    private readonly HashSet<EnemyFSM> hitEnemies = new HashSet<EnemyFSM>();

    public bool IsLocomotive => isLocomotive;
    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;

    void Awake()
    {
        maxHealth += RunProgressionData.GetExtraMaxHealthForNewWagon();
        currentHealth = maxHealth;
        installedTurrets = new Component[2];

        if (!overrideYPosition)
            targetYPosition = transform.position.y;

        string lowerName = name.ToLower();
        if (lowerName.Contains("locomot") || lowerName.Contains("ejemplo"))
            isLocomotive = true;

        AlignChildMeshToZ(targetZPosition);

        if (isLocomotive)
            RemoveRoofSlots();
        else
            CreateOrRefreshRoofSlots();
    }

    void Start()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.RegisterWagon(this);
    }

    void FixedUpdate()
    {
        if (!detached || (GameManager.Instance != null && GameManager.Instance.isPaused))
            return;

        Bounds bounds = GetWorldBounds();
        float distance = detachedSpeed * Time.fixedDeltaTime;

        foreach (Collider col in Physics.OverlapBox(
            bounds.center, bounds.extents, Quaternion.identity, ~0,
            QueryTriggerInteraction.Collide))
            HitEnemy(col);

        foreach (RaycastHit hit in Physics.BoxCastAll(
            bounds.center, bounds.extents, Vector3.left, Quaternion.identity,
            distance, ~0, QueryTriggerInteraction.Collide))
            HitEnemy(hit.collider);

        transform.position += Vector3.left * distance;

        if (transform.position.x <= detachedDespawnX)
            Destroy(gameObject);
    }

    private void HitEnemy(Collider col)
    {
        EnemyFSM enemy = col.GetComponentInParent<EnemyFSM>();
        if (enemy != null && hitEnemies.Add(enemy))
            enemy.KillByDetachedWagon();
    }

    public void SetAsCargoWagon()
    {
        isLocomotive = false;
    }

    public void AlignChildMeshToZ(float targetZ)
    {
        Vector3 position = transform.position;
        position.y = targetYPosition;
        position.z = targetZ;
        transform.position = position;

        foreach (Transform child in transform)
        {
            if (child.GetComponent<TurretSlotMarker>() != null
                || child.GetComponent<Turret>() != null
                || child.GetComponent<TurretFlow>() != null)
                continue;

            if (Mathf.Abs(child.localPosition.z) > 2.8f)
            {
                Vector3 localPosition = child.localPosition;
                localPosition.z = 0f;
                child.localPosition = localPosition;
            }
        }
    }

    void Update()
    {
        if (!detached && !Mathf.Approximately(transform.position.y, targetYPosition))
        {
            Vector3 position = transform.position;
            position.y = targetYPosition;
            transform.position = position;
        }

        if (installedTurrets == null || turretSlots == null) return;

        for (int i = 0; i < installedTurrets.Length && i < turretSlots.Length; i++)
        {
            if (installedTurrets[i] != null && turretSlots[i] != null)
            {
                installedTurrets[i].transform.position =
                    turretSlots[i].position + Vector3.up * turretHeightOffset;
            }
        }
    }

    public Bounds GetWorldBounds()
    {
        MeshFilter[] meshFilters = GetComponentsInChildren<MeshFilter>();
        bool hasBounds = false;
        Bounds combined = new Bounds(transform.position, new Vector3(10f, 5f, 5f));

        foreach (MeshFilter meshFilter in meshFilters)
        {
            if (meshFilter == null || meshFilter.sharedMesh == null) continue;
            if (meshFilter.GetComponent<TurretSlotMarker>() != null
                || meshFilter.GetComponentInParent<Turret>() != null
                || meshFilter.GetComponentInParent<TurretFlow>() != null)
                continue;

            Transform itemTransform = meshFilter.transform;
            Bounds localBounds = meshFilter.sharedMesh.bounds;
            Vector3 center = itemTransform.TransformPoint(localBounds.center);
            Vector3 size = Vector3.Scale(localBounds.size, itemTransform.lossyScale);
            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));

            Bounds worldBounds = new Bounds(center, size);
            if (!hasBounds)
            {
                combined = worldBounds;
                hasBounds = true;
            }
            else
            {
                combined.Encapsulate(worldBounds);
            }
        }

        return combined;
    }

    private void RemoveRoofSlots()
    {
        foreach (TurretSlotMarker marker in GetComponentsInChildren<TurretSlotMarker>())
        {
            if (Application.isPlaying)
                Destroy(marker.gameObject);
            else
                DestroyImmediate(marker.gameObject);
        }

        turretSlots = new Transform[2];
        installedTurrets = new Component[2];
    }

    public void CreateOrRefreshRoofSlots()
    {
        RemoveRoofSlots();

        if (isLocomotive) return;

        Bounds bounds = GetWorldBounds();
        float quarterLength = bounds.extents.x * 0.5f;
        float[] xPositions =
        {
            bounds.center.x - quarterLength,
            bounds.center.x + quarterLength
        };
        float roofTopY = bounds.max.y + 0.08f;

        for (int i = 0; i < 2; i++)
        {
            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.name = $"TurretSlot_{i + 1}";
            pad.transform.position = new Vector3(xPositions[i], roofTopY, bounds.center.z);
            pad.transform.rotation = Quaternion.identity;
            pad.transform.localScale =
                new Vector3(bounds.size.x * 0.36f, 0.12f, bounds.size.z * 0.65f);
            pad.transform.SetParent(transform, true);

            Renderer padRenderer = pad.GetComponent<Renderer>();
            if (padRenderer != null)
                padRenderer.material.color = new Color(0.22f, 0.28f, 0.34f, 0.6f);

            BoxCollider boxCollider = pad.GetComponent<BoxCollider>();
            if (boxCollider != null)
                boxCollider.isTrigger = false;

            pad.AddComponent<TurretSlotMarker>().Setup(this, i);
            turretSlots[i] = pad.transform;
        }
    }

    public int GetClosestSlotIndex(Vector3 worldPoint)
    {
        return worldPoint.x < GetWorldBounds().center.x ? 0 : 1;
    }

    public bool PlaceTurret(int slotIndex, GameObject turretPrefab, bool replaceExisting = true)
    {
        if (isLocomotive || turretSlots == null || slotIndex < 0
            || slotIndex >= turretSlots.Length || turretSlots[slotIndex] == null
            || turretPrefab == null)
            return false;

        if (installedTurrets[slotIndex] != null)
        {
            if (!replaceExisting) return false;
            Destroy(installedTurrets[slotIndex].gameObject);
        }

        Vector3 spawnPosition =
            turretSlots[slotIndex].position + Vector3.up * turretHeightOffset;
        GameObject turretObject =
            Instantiate(turretPrefab, spawnPosition, Quaternion.identity, transform);

        Component turret = turretObject.GetComponent<Turret>();
        if (turret == null) turret = turretObject.GetComponent<TurretFlow>();
        if (turret == null) turret = turretObject.AddComponent<Turret>();

        installedTurrets[slotIndex] = turret;
        Debug.Log($"[Vagón {name}] Torreta {turretPrefab.name} colocada en espacio {slotIndex + 1}/2.");
        return true;
    }

    public void TakeDamage(float amount)
    {
        currentHealth -= amount;
        if (currentHealth <= 0f)
            DestroyOrDetachWagon();
    }

    public void HealWagon(float amount)
    {
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
    }

    public void DestroyOrDetachWagon()
    {
        RemoveWagon(false);
    }

    public void DetachWagon()
    {
        RemoveWagon(true);
    }

    private void RemoveWagon(bool detach)
    {
        if (removed) return;
        removed = true;

        if (installedTurrets != null)
        {
            foreach (Component turret in installedTurrets)
            {
                if (turret == null) continue;
                turret.gameObject.SetActive(false);
                Destroy(turret.gameObject);
            }
        }

        PlayerMove player = FindFirstObjectByType<PlayerMove>();
        GameManager manager = GameManager.Instance;

        if (player != null && manager != null)
        {
            Bounds bounds = GetWorldBounds();
            if (Vector3.Distance(player.transform.position, bounds.center) < bounds.extents.x + 3f)
            {
                foreach (WagonController wagon in manager.activeWagons)
                {
                    if (wagon == null || wagon == this) continue;

                    player.PlaceOnWagon(wagon);
                    break;
                }
            }
        }

        if (manager != null)
            manager.OnWagonRemoved(this, isLocomotive);

        if (!detach)
        {
            Destroy(gameObject);
            return;
        }

        detached = true;
        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            if (col.GetComponentInParent<TurretSlotMarker>() != null) continue;
            col.enabled = true;
            col.isTrigger = false;
        }
    }
}

public class TurretSlotMarker : MonoBehaviour
{
    public WagonController ParentWagon { get; private set; }
    public int SlotIndex { get; private set; }

    public void Setup(WagonController wagon, int index)
    {
        ParentWagon = wagon;
        SlotIndex = index;
    }
}