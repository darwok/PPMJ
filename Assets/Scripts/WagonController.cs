using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class WagonController : MonoBehaviour
{
    [Header("Configuración del Vagón")]
    [Tooltip("Marcar TRUE en la locomotora (no lleva torretas)")]
    [SerializeField] private bool isLocomotive;
    [Range(50f, 500f)]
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

    [Header("Vagón desprendido y Explosión (Particle System)")]
    [Range(5f, 30f)]
    [SerializeField] private float detachedSpeed = 14f;
    [SerializeField] private float detachedDespawnX = -60f;
    [Range(0.5f, 3.0f)]
    [Tooltip("Segundos tras descartar un vagón antes de que explote")]
    [SerializeField] private float detachedExplodeDelay = 1.5f;
    [Tooltip("Arrastra aquí tu Prefab del Particle System de explosión")]
    [SerializeField] private GameObject explosionParticlesPrefab;

    [Header("Barra de Vida Visible (World Space)")]
    [SerializeField] private bool showHealthBar = true;
    [SerializeField] private float healthBarHeightOffset = 1.15f;
    [SerializeField] private Vector2 healthBarWorldSize = new Vector2(4.2f, 0.45f);

    [Header("Audio (Nombres en SoundList)")]
    [SerializeField] private string detachSound = "WagonDetach";
    [SerializeField] private string explodeSound = "AreaBoom";

    private bool removed;
    private bool detached;
    private float detachedTimer;
    private readonly HashSet<EnemyFSM> hitEnemies = new HashSet<EnemyFSM>();

    private Canvas healthBarCanvas;
    private Image healthBarFill;
    private float healFlashTimer;
    private DamageHitFlash hitFlash;
    private float nextDamageFlashTime;

    public bool IsLocomotive => isLocomotive;
    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;

    void Awake()
    {
        installedTurrets = new Component[2];
        hitFlash = GetComponent<DamageHitFlash>();
        if (hitFlash == null) hitFlash = gameObject.AddComponent<DamageHitFlash>();

        if (!overrideYPosition)
            targetYPosition = transform.position.y;

        string lowerName = name.ToLower();
        if (lowerName.Contains("locomot") || lowerName.Contains("ejemplo"))
            isLocomotive = true;

        if (GameManager.Instance != null)
        {
            maxHealth = isLocomotive
                ? GameManager.Instance.locomotiveMaxHealth
                : GameManager.Instance.wagonMaxHealth;
        }

        maxHealth += RunProgressionData.GetExtraMaxHealthForNewWagon();
        currentHealth = maxHealth;

        AlignChildMeshToZ(targetZPosition);

        if (isLocomotive)
            RemoveRoofSlots();
        else
            CreateOrRefreshRoofSlots();

        if (showHealthBar)
            CreateWorldHealthBar();
    }

    void Start()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.RegisterWagon(this);

        UpdateHealthBarVisual();
    }

    private void CreateWorldHealthBar()
    {
        Bounds bounds = GetWorldBounds();

        GameObject canvasObj = new GameObject("WagonHealthBar_Canvas");
        canvasObj.transform.SetParent(transform, true);
        canvasObj.transform.position = new Vector3(
            bounds.center.x,
            bounds.max.y + healthBarHeightOffset,
            bounds.min.z - 0.35f
        );

        healthBarCanvas = canvasObj.AddComponent<Canvas>();
        healthBarCanvas.renderMode = RenderMode.WorldSpace;
        healthBarCanvas.sortingOrder = 25;

        RectTransform canvasRect = canvasObj.GetComponent<RectTransform>();
        canvasRect.sizeDelta = healthBarWorldSize;
        canvasRect.localScale = Vector3.one;

        GameObject bgObj = new GameObject("BG");
        bgObj.transform.SetParent(canvasObj.transform, false);
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = new Color(0.08f, 0.09f, 0.12f, 0.85f);
        RectTransform bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        GameObject fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(bgObj.transform, false);
        healthBarFill = fillObj.AddComponent<Image>();
        healthBarFill.color = new Color(0.22f, 0.82f, 0.36f, 1f);
        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.anchorMin = new Vector2(0f, 0f);
        fillRect.anchorMax = new Vector2(1f, 1f);
        fillRect.pivot = new Vector2(0f, 0.5f);
        fillRect.offsetMin = new Vector2(0.08f, 0.06f);
        fillRect.offsetMax = new Vector2(-0.08f, -0.06f);
    }

    private void UpdateHealthBarVisual()
    {
        if (healthBarFill == null) return;

        float pct = Mathf.Clamp01(currentHealth / Mathf.Max(1f, maxHealth));
        RectTransform fillRect = healthBarFill.rectTransform;
        fillRect.anchorMax = new Vector2(pct, 1f);

        if (healFlashTimer > 0f)
            healthBarFill.color = new Color(0.35f, 1f, 0.65f, 1f);
        else if (pct > 0.6f)
            healthBarFill.color = new Color(0.22f, 0.82f, 0.36f, 1f);
        else if (pct > 0.3f)
            healthBarFill.color = new Color(0.96f, 0.76f, 0.14f, 1f);
        else
            healthBarFill.color = new Color(0.92f, 0.22f, 0.22f, 1f);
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

        detachedTimer += Time.fixedDeltaTime;
        if (detachedTimer >= detachedExplodeDelay || transform.position.x <= detachedDespawnX)
        {
            if (TrainCameraController.Instance != null)
                TrainCameraController.Instance.TriggerShake(0.35f, 0.45f);

            SpawnExplosionEffect(bounds.center);
            Destroy(gameObject);
        }
    }

    private void SpawnExplosionEffect(Vector3 position)
    {
        if (explosionParticlesPrefab != null)
        {
            GameObject fx = Instantiate(explosionParticlesPrefab, position, Quaternion.identity);
            Destroy(fx, 4f);
        }

        if (SoundList.Instance != null)
        {
            string sfx = SoundList.Instance.HasSound("EnemyTrainExplode") ? "EnemyTrainExplode" : explodeSound;
            SoundList.Instance.PlaySoundAtPosition(sfx, position, 0.35f, 0.85f, 1.05f);
        }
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
                || child.GetComponent<TurretFlow>() != null
                || child.GetComponent<Canvas>() != null)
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

        if (healthBarCanvas != null && Camera.main != null)
        {
            healthBarCanvas.transform.rotation = Camera.main.transform.rotation;
        }

        if (healFlashTimer > 0f)
        {
            healFlashTimer -= Time.deltaTime;
            if (healFlashTimer <= 0f)
                UpdateHealthBarVisual();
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

            Vector3 padSize = new Vector3(
                bounds.size.x * 0.36f, 0.12f, bounds.size.z * 0.65f);
            pad.transform.localScale = padSize;
            pad.transform.SetParent(transform, true);

            Renderer padRenderer = pad.GetComponent<Renderer>();
            Material borderMaterial = padRenderer.material;
            borderMaterial.color = Color.white;
            borderMaterial.EnableKeyword("_EMISSION");
            borderMaterial.SetColor("_EmissionColor", Color.white * 0.3f);
            padRenderer.enabled = false;

            // Edge thickness in world units, converted to the pad's local scale.
            float thickness = Mathf.Min(0.025f, padSize.x, padSize.y, padSize.z);
            float tx = thickness / padSize.x;
            float ty = thickness / padSize.y;
            float tz = thickness / padSize.z;

            void AddEdge(Vector3 position, Vector3 scale)
            {
                GameObject edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
                edge.name = "Border";
                edge.transform.SetParent(pad.transform, false);
                edge.transform.localPosition = position;
                edge.transform.localScale = scale;
                edge.GetComponent<Renderer>().sharedMaterial = borderMaterial;
                edge.GetComponent<Collider>().enabled = false;
            }

            for (int a = -1; a <= 1; a += 2)
            {
                for (int b = -1; b <= 1; b += 2)
                {
                    AddEdge(new Vector3(0, a * (0.5f - ty / 2), b * (0.5f - tz / 2)),
                        new Vector3(1, ty, tz));
                    AddEdge(new Vector3(a * (0.5f - tx / 2), 0, b * (0.5f - tz / 2)),
                        new Vector3(tx, 1, tz));
                    AddEdge(new Vector3(a * (0.5f - tx / 2), b * (0.5f - ty / 2), 0),
                        new Vector3(tx, ty, 1));
                }
            }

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
        if (removed || amount <= 0f) return;

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        UpdateHealthBarVisual();

        // Feedback Fresnel rítmico sin parpadear cada frame
        if (hitFlash != null && Time.time >= nextDamageFlashTime)
        {
            nextDamageFlashTime = Time.time + 0.22f;
            hitFlash.TriggerFlash();
        }

        if (currentHealth <= 0f)
            DestroyOrDetachWagon();
    }

    public void HealWagon(float amount)
    {
        if (removed || amount <= 0f) return;

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        healFlashTimer = 0.8f;
        UpdateHealthBarVisual();
    }

    public void HealToFull(bool showHealFeedback = true)
    {
        if (removed) return;

        currentHealth = maxHealth;
        if (showHealFeedback)
            healFlashTimer = 2.0f;

        UpdateHealthBarVisual();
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

        Bounds bounds = GetWorldBounds();

        if (healthBarCanvas != null)
            healthBarCanvas.gameObject.SetActive(false);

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
            // Destruido por daño de enemigos: Camera Shake + Explosión inmediata
            if (TrainCameraController.Instance != null)
                TrainCameraController.Instance.TriggerShake();

            SpawnExplosionEffect(bounds.center);
            Destroy(gameObject);
            return;
        }

        // Descartado manualmente con [G]: sin Camera Shake, avanza hacia atrás y explota tras detachedExplodeDelay
        if (SoundList.Instance != null)
            SoundList.Instance.PlaySoundAtPosition(detachSound, bounds.center, 0.4f);

        detached = true;
        detachedTimer = 0f;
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