using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CardDeckManager : MonoBehaviour
{
    [System.Serializable]
    public class CardSlotUI
    {
        public Button button;
        public Image backgroundImage;
        public Image iconImage;
        public TextMeshProUGUI labelText;
        public TextMeshProUGUI hotkeyText;
    }

    [Header("Mano actual")]
    public List<EnumCardType> currentHand = new List<EnumCardType>();

    [Header("UI del Canvas (Deck de 4 Cartas y HUD)")]
    [SerializeField] private CardSlotUI[] cardSlots = new CardSlotUI[4];
    [SerializeField] private Color normalCardColor = new Color(0.16f, 0.19f, 0.25f, 0.92f);
    [SerializeField] private Color selectedCardColor = new Color(0.95f, 0.72f, 0.14f, 1f);
    [SerializeField] private Color emptyCardColor = new Color(0.10f, 0.11f, 0.14f, 0.45f);

    [Header("Iconos Opcionales de Cartas (Sprites)")]
    [SerializeField] private Sprite turret1AreaIcon;
    [SerializeField] private Sprite turret2RapidIcon;
    [SerializeField] private Sprite turret3HeavyIcon;
    [SerializeField] private Sprite turret4FlamethrowerIcon;
    [SerializeField] private Sprite turret5WaterIcon;
    [SerializeField] private Sprite newWagonIcon;

    [Header("Textos de Estado en el Canvas (Opcionales)")]
    [SerializeField] private TextMeshProUGUI wagonCountText;
    [SerializeField] private TextMeshProUGUI engineModeText;
    [SerializeField] private TextMeshProUGUI ammoText;
    [Tooltip("Texto de aviso temporal (ej. cuando intenta poner más de 5 vagones)")]
    [SerializeField] private TextMeshProUGUI warningBannerText;
    [Range(1f, 5f)]
    [SerializeField] private float warningDuration = 2.6f;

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
    [Tooltip("Desactivado por defecto ahora que el Deck vive en el Canvas")]
    [SerializeField] private bool showLegacyOnGuiHud = false;
    [SerializeField] private bool enableDebugKeys = true;

    private int selectedHandIndex = -1;
    private float turretCardTimer;
    private float wagonCardTimer;
    private float warningTimer;
    private Camera mainCam;
    private PlayerShoot cachedPlayerShoot;

    private int MaxCargoWagons =>
        GameManager.Instance != null ? GameManager.Instance.maxCargoWagons : 5;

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

    void Start()
    {
        mainCam = Camera.main;
        cachedPlayerShoot = FindFirstObjectByType<PlayerShoot>();

        WireCardSlotButtons();

        if (warningBannerText != null)
            warningBannerText.gameObject.SetActive(false);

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

        RefreshCanvasUI();
    }

    private void WireCardSlotButtons()
    {
        if (cardSlots == null) return;
        for (int i = 0; i < cardSlots.Length; i++)
        {
            int idx = i;
            if (cardSlots[i] != null && cardSlots[i].button != null)
            {
                cardSlots[i].button.onClick.RemoveAllListeners();
                cardSlots[i].button.onClick.AddListener(() => SelectCard(idx));
            }
        }
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.isPaused)
            return;

        if (mainCam == null)
            mainCam = Camera.main;

        UpdateCardTimers();
        UpdateWarningTimer();
        RefreshStatusTexts();

        if (enableDebugKeys)
        {
            if (Input.GetKeyDown(KeyCode.F1))
            {
                currentHand.Add(EnumCardType.NewWagon);
                RefreshCanvasUI();
            }

            if (Input.GetKeyDown(KeyCode.F2))
            {
                AddRandomTurretCard();
                RefreshCanvasUI();
            }

            if (Input.GetKeyDown(KeyCode.F3))
            {
                currentHand.Clear();
                selectedHandIndex = -1;
                RefreshCanvasUI();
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
        {
            selectedHandIndex = -1;
            RefreshCanvasUI();
        }

        bool pointerOverCanvasUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        if (Input.GetMouseButtonDown(0)
            && !pointerOverCanvasUI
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
            RefreshCanvasUI();
        }

        // Permitimos que salga carta de vagón incluso en el límite (para que el jugador decida si descartar con G o conservar)
        if (wagonCardTimer >= WagonCardInterval
            && currentHand.Count < MaxCardsInHand)
        {
            wagonCardTimer = 0f;
            currentHand.Add(EnumCardType.NewWagon);
            RefreshCanvasUI();
        }
    }

    private void UpdateWarningTimer()
    {
        if (warningTimer <= 0f) return;

        warningTimer -= Time.deltaTime;
        if (warningTimer <= 0f && warningBannerText != null)
        {
            warningBannerText.gameObject.SetActive(false);
        }
    }

    public void ShowWarningMessage(string message)
    {
        Debug.Log($"[Tren] {message}");
        if (warningBannerText == null) return;

        warningBannerText.text = message;
        warningBannerText.gameObject.SetActive(true);
        warningTimer = warningDuration;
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
            else
                selectedHandIndex = -1;

            RefreshCanvasUI();
            return;
        }

        RefreshCanvasUI();
    }

    private void RemoveCardAt(int index)
    {
        if (index < 0 || index >= currentHand.Count)
            return;

        currentHand.RemoveAt(index);
        selectedHandIndex = -1;
        RefreshCanvasUI();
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

        if (mainCam == null) return;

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

    private string GetFriendlyCardLabel(EnumCardType card)
    {
        switch (card)
        {
            case EnumCardType.Turret1_Area: return "Torreta Área";
            case EnumCardType.Turret2_Rapid: return "Torreta Rápida";
            case EnumCardType.Turret3_Heavy: return "Torreta Pesada";
            case EnumCardType.Turret4_Lanzallamas: return "Lanzallamas";
            case EnumCardType.Turret5_WaterHose: return "Torreta Agua";
            case EnumCardType.NewWagon: return "Nuevo Vagón";
            default: return card.ToString();
        }
    }

    private Sprite GetIconForCard(EnumCardType card)
    {
        switch (card)
        {
            case EnumCardType.Turret1_Area: return turret1AreaIcon;
            case EnumCardType.Turret2_Rapid: return turret2RapidIcon;
            case EnumCardType.Turret3_Heavy: return turret3HeavyIcon;
            case EnumCardType.Turret4_Lanzallamas: return turret4FlamethrowerIcon;
            case EnumCardType.Turret5_WaterHose: return turret5WaterIcon;
            case EnumCardType.NewWagon: return newWagonIcon;
            default: return null;
        }
    }

    public void RefreshCanvasUI()
    {
        if (cardSlots != null)
        {
            for (int i = 0; i < cardSlots.Length; i++)
            {
                CardSlotUI slot = cardSlots[i];
                if (slot == null) continue;

                bool hasCard = i < currentHand.Count;

                if (slot.button != null)
                    slot.button.interactable = hasCard;

                if (slot.hotkeyText != null)
                    slot.hotkeyText.text = $"[{i + 1}]";

                if (hasCard)
                {
                    EnumCardType card = currentHand[i];
                    bool selected = (i == selectedHandIndex);

                    if (slot.labelText != null)
                        slot.labelText.text = GetFriendlyCardLabel(card);

                    if (slot.backgroundImage != null)
                        slot.backgroundImage.color = selected ? selectedCardColor : normalCardColor;

                    if (slot.iconImage != null)
                    {
                        Sprite icon = GetIconForCard(card);
                        slot.iconImage.sprite = icon;
                        slot.iconImage.enabled = icon != null;
                    }
                }
                else
                {
                    if (slot.labelText != null)
                        slot.labelText.text = "Vacío";

                    if (slot.backgroundImage != null)
                        slot.backgroundImage.color = emptyCardColor;

                    if (slot.iconImage != null)
                        slot.iconImage.enabled = false;
                }
            }
        }

        RefreshStatusTexts();
    }

    private void RefreshStatusTexts()
    {
        if (wagonCountText != null)
            wagonCountText.text = $"Vagones: {GetCurrentCargoWagonCount()} / {MaxCargoWagons}";

        if (engineModeText != null && GameManager.Instance != null)
        {
            engineModeText.text = GameManager.Instance.isWeaponOverchargeActive
                ? "Modo [Q]: SOBRECARGA"
                : "Modo [Q]: ACELERACIÓN";
        }

        if (ammoText != null && cachedPlayerShoot != null)
        {
            ammoText.text = cachedPlayerShoot.IsReloading
                ? "Munición: RECARGANDO..."
                : $"Munición: {cachedPlayerShoot.CurrentAmmo} / {cachedPlayerShoot.MagSize}";
        }
    }

    private bool TryAttachNewWagon()
    {
        GameManager manager = GameManager.Instance;

        if (manager == null || cargoWagonPrefab == null || !cargoWagonPrefab.activeSelf)
            return false;

        if (!manager.CanAddCargoWagon())
        {
            ShowWarningMessage($"¡Límite máximo alcanzado ({manager.CargoWagonCount}/{MaxCargoWagons} vagones)! Descarta uno con [G] para acoplar otro.");
            return false;
        }

        WagonController locomotive = null;

        foreach (WagonController wagon in manager.activeWagons)
        {
            if (wagon == null || !wagon.gameObject.activeInHierarchy || !wagon.IsLocomotive)
                continue;

            if (locomotive == null || wagon.GetWorldBounds().min.x < locomotive.GetWorldBounds().min.x)
                locomotive = wagon;
        }

        if (locomotive == null) return false;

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
            if (wagon == null || wagon.IsLocomotive || !wagon.gameObject.activeInHierarchy)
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

        return true;
    }

    void OnGUI()
    {
        // Solo dibuja aviso de límite por OnGUI si todavía no asignaste warningBannerText en el Canvas
        if (warningTimer > 0f && warningBannerText == null)
        {
            GUIStyle warnStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            warnStyle.normal.textColor = new Color(1f, 0.85f, 0.2f, 1f);
            GUI.Box(new Rect((Screen.width - 700f) * 0.5f, Screen.height - 170f, 700f, 48f),
                $"¡Límite máximo alcanzado ({GetCurrentCargoWagonCount()}/{MaxCargoWagons} vagones)! Descarta uno con [G] para acoplar otro.",
                warnStyle);
        }

        if (!showLegacyOnGuiHud)
            return;
    }
}
