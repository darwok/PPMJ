using System.Collections.Generic;
using UnityEngine;

public class CardDeckManager : MonoBehaviour
{
    [Header("Mano actual")]
    public List<EnumCardType> currentHand = new List<EnumCardType>();

    [Header("Prefabs")]
    [SerializeField] private GameObject turret1AreaPrefab;
    [SerializeField] private GameObject turret2RapidPrefab;
    [SerializeField] private GameObject turret3HeavyPrefab;
    [SerializeField] private GameObject turret4LanzallamasPrefab;
    [SerializeField] private GameObject turret5WaterHosePrefab;
    [SerializeField] private GameObject cargoWagonPrefab;

    [Header("Ajustes de Spawneo de Vagones")]
    [SerializeField] private float couplingGapX = 0.25f;
    [SerializeField] private float targetWagonZ = 0f;

    [Header("Audio (Nombres en SoundList)")]
    [SerializeField] private string placeTurretSound = "CardPlace";
    [SerializeField] private string attachWagonSound = "WagonAttach";

    [Header("HUD Legacy y Debug")]
    [Tooltip("Desactívalo cuando ya tengas las cartas conectadas en el Canvas")]
    [SerializeField] private bool showLegacyOnGuiHud = true;
    [SerializeField] private bool enableDebugKeys = true;

    private int selectedHandIndex = -1;
    private float turretCardTimer;
    private float wagonCardTimer;
    private Camera mainCam;
    private int lastGuiButtonClickFrame = -1;

    private int MaxCargoWagons =>
        GameManager.Instance != null ? GameManager.Instance.maxCargoWagons : 10;

    private int MaxCardsInHand =>
        GameManager.Instance != null ? GameManager.Instance.maxCardsInHand : 4;

    private float TurretCardInterval =>
        GameManager.Instance != null ? GameManager.Instance.turretCardInterval : 6f;

    private float WagonCardInterval =>
        GameManager.Instance != null ? GameManager.Instance.wagonCardInterval : 15f;

    private readonly EnumCardType[] allTurretCards =
    {
        EnumCardType.Turret1_Area,
        EnumCardType.Turret2_Rapid,
        EnumCardType.Turret3_Heavy,
        EnumCardType.Turret4_Lanzallamas,
        EnumCardType.Turret5_WaterHose
    };

    private GUIStyle boxStyle;
    private GUIStyle titleStyle;
    private GUIStyle labelStyle;
    private GUIStyle controlsStyle;
    private GUIStyle buttonStyle;
    private GUIStyle selectedButtonStyle;

    void Start()
    {
        mainCam = Camera.main;

        int startingCards = GameManager.Instance != null
            ? GameManager.Instance.startingCards
            : 2;

        bool onlyTurrets = GameManager.Instance != null
            && GameManager.Instance.startingHandOnlyTurrets;

        for (int i = 0; i < startingCards; i++)
        {
            if (onlyTurrets)
                AddRandomTurretCard();
            else
                AddRandomCardToHand();
        }
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.isPaused)
            return;

        if (mainCam == null)
            mainCam = Camera.main;

        UpdateCardTimers();

        if (enableDebugKeys)
        {
            if (Input.GetKeyDown(KeyCode.F1))
                currentHand.Add(EnumCardType.NewWagon);

            if (Input.GetKeyDown(KeyCode.F2))
                AddRandomTurretCard();

            if (Input.GetKeyDown(KeyCode.F3))
            {
                currentHand.Clear();
                selectedHandIndex = -1;
            }
        }

        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
            SelectCard(0);
        else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
            SelectCard(1);
        else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
            SelectCard(2);
        else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4))
            SelectCard(3);

        if (Input.GetMouseButtonDown(1))
            selectedHandIndex = -1;

        bool overHud = showLegacyOnGuiHud
            && Input.mousePosition.x < 900f
            && Screen.height - Input.mousePosition.y < 270f;

        bool overCameraButton = Input.mousePosition.x > Screen.width - 570f
            && Screen.height - Input.mousePosition.y < 85f;

        if (Input.GetMouseButtonDown(0)
            && !overHud
            && !overCameraButton
            && Time.frameCount > lastGuiButtonClickFrame
            && selectedHandIndex >= 0
            && selectedHandIndex < currentHand.Count)
        {
            TryUseSelectedCard();
        }
    }

    private void UpdateCardTimers()
    {
        turretCardTimer += Time.deltaTime;
        wagonCardTimer += Time.deltaTime;

        if (turretCardTimer >= TurretCardInterval
            && currentHand.Count < MaxCardsInHand)
        {
            turretCardTimer = 0f;
            AddRandomTurretCard();
        }

        if (wagonCardTimer >= WagonCardInterval
            && currentHand.Count < MaxCardsInHand
            && GetCurrentCargoWagonCount() < MaxCargoWagons)
        {
            wagonCardTimer = 0f;
            currentHand.Add(EnumCardType.NewWagon);
        }
    }

    private int GetCurrentCargoWagonCount()
    {
        return GameManager.Instance != null
            ? GameManager.Instance.CargoWagonCount
            : 0;
    }

    private void AddRandomCardToHand()
    {
        bool canAddWagon = GetCurrentCargoWagonCount() < MaxCargoWagons;

        float wagonRate = 1f / Mathf.Max(0.1f, WagonCardInterval);
        float turretRate = 1f / Mathf.Max(0.1f, TurretCardInterval);
        float wagonChance = wagonRate / (wagonRate + turretRate);

        if (canAddWagon && Random.value < wagonChance)
            currentHand.Add(EnumCardType.NewWagon);
        else
            AddRandomTurretCard();
    }

    private void AddRandomTurretCard()
    {
        float totalWeight = 0f;

        if (GameManager.Instance != null)
        {
            foreach (EnumCardType type in allTurretCards)
                totalWeight += GameManager.Instance.GetTuning(type).cardWeight;
        }

        if (totalWeight <= 0f)
        {
            currentHand.Add(allTurretCards[Random.Range(0, allTurretCards.Length)]);
            return;
        }

        float roll = Random.value * totalWeight;
        EnumCardType picked = allTurretCards[allTurretCards.Length - 1];

        foreach (EnumCardType type in allTurretCards)
        {
            roll -= GameManager.Instance.GetTuning(type).cardWeight;

            if (roll <= 0f)
            {
                picked = type;
                break;
            }
        }

        currentHand.Add(picked);
    }

    public void SelectCard(int handIndex)
    {
        if (handIndex < 0 || handIndex >= currentHand.Count)
            return;

        selectedHandIndex = handIndex;
        EnumCardType chosen = currentHand[handIndex];

        if (chosen == EnumCardType.NewWagon)
        {
            if (TryAttachNewWagon())
                RemoveCardAt(handIndex);

            return;
        }

        Debug.Log(
            $"[Mazo] Carta seleccionada [{handIndex + 1}]: {chosen}. " +
            "Haz clic sobre el techo de un vagón para colocarla."
        );
    }

    private void RemoveCardAt(int index)
    {
        if (index < 0 || index >= currentHand.Count)
            return;

        currentHand.RemoveAt(index);
        selectedHandIndex = -1;
    }

    private void TryUseSelectedCard()
    {
        if (selectedHandIndex < 0 || selectedHandIndex >= currentHand.Count)
            return;

        EnumCardType card = currentHand[selectedHandIndex];

        if (card == EnumCardType.NewWagon)
        {
            SelectCard(selectedHandIndex);
            return;
        }

        if (mainCam == null)
        {
            Debug.LogWarning("[Mazo] No se encontró una cámara principal.");
            return;
        }

        Ray ray = mainCam.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(
            ray, 300f, ~0, QueryTriggerInteraction.Collide);

        foreach (RaycastHit hit in hits)
        {
            TurretSlotMarker marker = hit.collider.GetComponent<TurretSlotMarker>();

            if (marker == null || marker.ParentWagon == null
                || marker.ParentWagon.IsLocomotive)
                continue;

            GameObject prefab = GetPrefabForCard(card);

            if (prefab != null
                && marker.ParentWagon.PlaceTurret(marker.SlotIndex, prefab))
            {
                if (SoundList.Instance != null)
                    SoundList.Instance.PlaySoundRandomPitch(placeTurretSound, 0.94f, 1.06f);
                RemoveCardAt(selectedHandIndex);
                return;
            }
        }

        foreach (RaycastHit hit in hits)
        {
            WagonController wagon =
                hit.collider.GetComponentInParent<WagonController>();

            if (wagon == null || wagon.IsLocomotive)
                continue;

            GameObject prefab = GetPrefabForCard(card);
            int slotIndex = wagon.GetClosestSlotIndex(hit.point);

            if (prefab != null && wagon.PlaceTurret(slotIndex, prefab))
            {
                if (SoundList.Instance != null)
                    SoundList.Instance.PlaySoundRandomPitch(placeTurretSound, 0.94f, 1.06f);
                RemoveCardAt(selectedHandIndex);
                return;
            }
        }
    }

    private GameObject GetPrefabForCard(EnumCardType card)
    {
        switch (card)
        {
            case EnumCardType.Turret1_Area: return turret1AreaPrefab;
            case EnumCardType.Turret2_Rapid: return turret2RapidPrefab;
            case EnumCardType.Turret3_Heavy: return turret3HeavyPrefab;
            case EnumCardType.Turret4_Lanzallamas: return turret4LanzallamasPrefab;
            case EnumCardType.Turret5_WaterHose: return turret5WaterHosePrefab;
            default: return null;
        }
    }

    private bool TryAttachNewWagon()
    {
        GameManager manager = GameManager.Instance;

        if (manager == null)
        {
            Debug.LogWarning("[Tren] No se encontró GameManager.");
            return false;
        }

        if (cargoWagonPrefab == null)
        {
            Debug.LogWarning("[Tren] Asigna Cargo Wagon Prefab en CardDeckManager.");
            return false;
        }

        if (!cargoWagonPrefab.activeSelf)
        {
            Debug.LogWarning("[Tren] El prefab de vagón debe estar activo.");
            return false;
        }

        if (!manager.CanAddCargoWagon())
        {
            Debug.Log(
                $"[Tren] Límite máximo de vagones alcanzado " +
                $"({manager.CargoWagonCount}/{MaxCargoWagons})."
            );
            return false;
        }

        WagonController locomotive = null;

        foreach (WagonController wagon in manager.activeWagons)
        {
            if (wagon == null || !wagon.gameObject.activeInHierarchy
                || !wagon.IsLocomotive)
                continue;

            if (locomotive == null
                || wagon.GetWorldBounds().min.x < locomotive.GetWorldBounds().min.x)
            {
                locomotive = wagon;
            }
        }

        if (locomotive == null)
        {
            Debug.LogWarning(
                "[Tren] No se encontró una locomotora activa. " +
                "Marca Is Locomotive en su WagonController."
            );
            return false;
        }

        int newNumber = manager.CargoWagonCount + 1;
        float gap = Mathf.Max(0f, couplingGapX);

        GameObject newObject = Instantiate(
            cargoWagonPrefab,
            locomotive.transform.position,
            locomotive.transform.rotation
        );

        newObject.name = $"{cargoWagonPrefab.name} ({newNumber})";

        WagonController newWagon = newObject.GetComponent<WagonController>();
        if (newWagon == null)
            newWagon = newObject.AddComponent<WagonController>();

        newWagon.SetAsCargoWagon();
        newWagon.AlignChildMeshToZ(targetWagonZ);

        if (newWagon.turretSlots == null
            || newWagon.turretSlots.Length != 2
            || newWagon.turretSlots[0] == null
            || newWagon.turretSlots[1] == null)
        {
            newWagon.CreateOrRefreshRoofSlots();
        }

        Bounds newBounds = newWagon.GetWorldBounds();
        Bounds locomotiveBounds = locomotive.GetWorldBounds();

        float newFrontX = locomotiveBounds.min.x - gap;
        float newRearX = newFrontX - newBounds.size.x;
        float shiftDistance = newBounds.size.x + gap;

        PlayerMove player = FindFirstObjectByType<PlayerMove>();
        bool movePlayer = false;

        foreach (WagonController wagon in manager.activeWagons)
        {
            if (wagon == null || wagon.IsLocomotive
                || !wagon.gameObject.activeInHierarchy)
                continue;

            Bounds bounds = wagon.GetWorldBounds();

            if (player != null && !player.transform.IsChildOf(wagon.transform))
            {
                Vector3 p = player.transform.position;

                if (p.x >= bounds.min.x && p.x <= bounds.max.x
                    && p.z >= bounds.min.z && p.z <= bounds.max.z
                    && p.y >= bounds.min.y && p.y <= bounds.max.y + 3f)
                {
                    movePlayer = true;
                }
            }

            wagon.transform.position += Vector3.left * shiftDistance;
        }

        if (movePlayer)
            player.transform.position += Vector3.left * shiftDistance;

        newObject.transform.position += Vector3.right * (newRearX - newBounds.min.x);

        manager.RegisterWagon(newWagon);

        if (SoundList.Instance != null)
            SoundList.Instance.PlaySound(attachWagonSound);

        Debug.Log(
            $"[Tren] Vagón #{newNumber} creado detrás de {locomotive.name} " +
            $"en {newObject.transform.position}."
        );

        return true;
    }

    private void InitStyles()
    {
        if (boxStyle != null)
            return;

        boxStyle = new GUIStyle(GUI.skin.box);

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        titleStyle.normal.textColor = Color.white;

        labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            wordWrap = false
        };
        labelStyle.normal.textColor = Color.white;

        controlsStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Normal,
            wordWrap = false
        };
        controlsStyle.normal.textColor = new Color(0.85f, 0.92f, 1f, 1f);

        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold
        };
        buttonStyle.normal.textColor = Color.white;

        selectedButtonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 19,
            fontStyle = FontStyle.Bold
        };
        selectedButtonStyle.normal.textColor = Color.yellow;
        selectedButtonStyle.hover.textColor = Color.yellow;
    }

    void OnGUI()
    {
        if (!showLegacyOnGuiHud)
            return;

        if (GameManager.Instance != null && GameManager.Instance.isPaused)
            return;

        InitStyles();
        GUIUtility.keyboardControl = 0;

        GUI.Box(new Rect(15, 15, 900, 260), "", boxStyle);
        GUI.Label(
            new Rect(25, 20, 880, 30),
            "TREN 2112 — HUD DE GREYBOX",
            titleStyle
        );

        if (GameManager.Instance != null)
        {
            float progress = GameManager.Instance.GetRouteProgressNormalized() * 100f;
            string mode = GameManager.Instance.isWeaponOverchargeActive
                ? "SOBRECARGA TORRETAS"
                : "ACELERACIÓN";

            GUI.Label(
                new Rect(30, 54, 860, 26),
                $"Progreso a San Paula: {progress:F0}%   |   Modo [Q]: {mode}   |   Cámara [V]: Cambiar Vista",
                labelStyle
            );

            GUI.Label(
                new Rect(30, 82, 860, 26),
                $"Sacrificar último vagón: [G]   |   Vagones de carga: {GetCurrentCargoWagonCount()}/{MaxCargoWagons}   |   Pausa: [ESC]",
                labelStyle
            );
        }

        string debugHint = enableDebugKeys
            ? "   |   DEBUG: [F1] +Vagón  [F2] +Torreta  [F3] Vaciar"
            : "";

        GUI.Label(
            new Rect(30, 112, 860, 24),
            "CONTROLES: [WASD] Moverse  |  [Click Izq] Disparar  |  [X] Recargar  |  [V] Vista General" + debugHint,
            controlsStyle
        );

        GUI.Label(
            new Rect(30, 140, 860, 26),
            "Cartas en mano (Presiona [1-4] o haz clic en el botón):",
            labelStyle
        );

        for (int i = 0; i < currentHand.Count; i++)
        {
            string cardLabel = currentHand[i] == EnumCardType.NewWagon
                ? "Nuevo Vagón"
                : currentHand[i].ToString().Split('_')[0];

            bool selected = i == selectedHandIndex;
            string prefix = selected ? ">> [" : "[";
            string suffix = selected ? "] <<" : "]";
            GUIStyle style = selected ? selectedButtonStyle : buttonStyle;

            if (GUI.Button(
                new Rect(30 + i * 210, 174, 200, 62),
                $"{prefix}{i + 1}: {cardLabel}{suffix}",
                style))
            {
                lastGuiButtonClickFrame = Time.frameCount;
                SelectCard(i);
            }
        }
    }
}