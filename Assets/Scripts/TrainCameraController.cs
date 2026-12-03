using UnityEngine;

public class TrainCameraController : MonoBehaviour
{
    public static TrainCameraController Instance { get; private set; }

    [Header("Objetivo a Seguir (Modo Cercano)")]
    [SerializeField] private Transform playerTarget;
    [SerializeField] private Vector3 followOffset = new Vector3(0f, 14f, -13f);
    [SerializeField] private Vector3 followRotationEuler = new Vector3(48f, 0f, 0f);
    [SerializeField] private float followFOV = 52f;

    [Header("Vista General / Overview (Ver todos los vagones)")]
    [SerializeField] private float overviewBaseHeightY = 24f;
    [SerializeField] private float overviewBaseDistanceZ = -22f;
    [SerializeField] private float extraHeightPerWagon = 3.2f;
    [SerializeField] private float extraDistanceZPerWagon = 2.8f;
    [SerializeField] private Vector3 overviewRotationEuler = new Vector3(52f, 0f, 0f);
    [SerializeField] private float overviewFOV = 58f;

    [Header("Efecto de Cámara Flotante / Viento (Ajustable en Inspector)")]
    [SerializeField] private bool enableWindFloat = true;
    [Range(0f, 0.8f)]
    [Tooltip("Qué tanto se desplaza suavemente la cámara por el viento")]
    [SerializeField] private float windPositionAmplitude = 0.18f;
    [Range(0f, 3f)]
    [Tooltip("Leve balanceo de rotación (grados) provocado por el viento")]
    [SerializeField] private float windRotationAmplitude = 0.45f;
    [Range(0.1f, 2f)]
    [Tooltip("Velocidad del vaivén del viento")]
    [SerializeField] private float windFrequency = 0.45f;

    [Header("Camera Shake (Explosiones y Pérdida de Vagones)")]
    [Range(0.1f, 1.5f)]
    [SerializeField] private float defaultShakeDuration = 0.45f;
    [Range(0.1f, 2.5f)]
    [SerializeField] private float defaultShakeMagnitude = 0.65f;

    [Header("Suavizado y Controles de Cambio de Vista")]
    [SerializeField] private float positionSmoothTime = 0.18f;
    [SerializeField] private float rotationLerpSpeed = 8f;
    [SerializeField] private KeyCode toggleViewKey = KeyCode.V;
    [SerializeField] private bool showOnScreenToggleButton = false;

    private bool isOverviewMode = false;
    private Vector3 currentVelocity;
    private Vector3 basePosition;
    private Quaternion baseRotation;
    private Camera cam;
    private GUIStyle camButtonStyle;

    private float shakeTimer = 0f;
    private float shakeDuration = 0.45f;
    private float shakeMagnitude = 0.65f;
    private float windTime = 0f;

    public bool IsOverviewMode => isOverviewMode;

    void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
        basePosition = transform.position;
        baseRotation = transform.rotation;
    }

    void Start()
    {
        if (playerTarget == null)
        {
            PlayerMove pm = FindFirstObjectByType<PlayerMove>();
            if (pm != null) playerTarget = pm.transform;
            else
            {
                GameObject pObj = GameObject.FindGameObjectWithTag("Player");
                if (pObj != null) playerTarget = pObj.transform;
            }
        }
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.isPaused) return;

        if (Input.GetKeyDown(toggleViewKey) || Input.GetKeyDown(KeyCode.Tab))
        {
            ToggleCameraMode();
        }
    }

    void LateUpdate()
    {
        Vector3 targetPos;
        Quaternion targetRot;
        float targetFov;

        if (!isOverviewMode && playerTarget != null)
        {
            targetPos = playerTarget.position + followOffset;
            targetRot = Quaternion.Euler(followRotationEuler);
            targetFov = followFOV;
        }
        else
        {
            GetTrainOverviewTarget(out targetPos, out targetRot, out targetFov);
        }

        basePosition = Vector3.SmoothDamp(basePosition, targetPos, ref currentVelocity, positionSmoothTime);
        baseRotation = Quaternion.Slerp(baseRotation, targetRot, rotationLerpSpeed * Time.deltaTime);

        // 1. Flotación orgánica tipo viento (Perlin Noise)
        Vector3 windPosOffset = Vector3.zero;
        Quaternion windRotOffset = Quaternion.identity;
        if (enableWindFloat)
        {
            windTime += Time.deltaTime * windFrequency;
            float nx = (Mathf.PerlinNoise(windTime, 0.37f) - 0.5f) * 2f;
            float ny = (Mathf.PerlinNoise(0.73f, windTime) - 0.5f) * 2f;
            float nz = (Mathf.PerlinNoise(windTime + 11.4f, 4.2f) - 0.5f) * 2f;

            windPosOffset = new Vector3(nx * windPositionAmplitude, ny * windPositionAmplitude, 0f);
            windRotOffset = Quaternion.Euler(
                ny * windRotationAmplitude,
                nx * (windRotationAmplitude * 0.5f),
                nz * windRotationAmplitude
            );
        }

        // 2. Camera Shake (explosiones de vagones o tren enemigo)
        Vector3 shakeOffset = Vector3.zero;
        if (shakeTimer > 0f)
        {
            shakeTimer -= Time.deltaTime;
            float damper = Mathf.Clamp01(shakeTimer / Mathf.Max(0.01f, shakeDuration));
            shakeOffset = Random.insideUnitSphere * (shakeMagnitude * damper);
        }

        transform.position = basePosition + windPosOffset + shakeOffset;
        transform.rotation = baseRotation * windRotOffset;

        if (cam != null && !cam.orthographic)
        {
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, rotationLerpSpeed * Time.deltaTime);
        }
    }

    public void TriggerShake(float customDuration = -1f, float customMagnitude = -1f)
    {
        float newDuration = customDuration > 0f ? customDuration : defaultShakeDuration;
        float newMagnitude = customMagnitude > 0f ? customMagnitude : defaultShakeMagnitude;

        // Si ya hay un shake más fuerte activo, no lo pisamos con uno más débil
        if (shakeTimer > 0f && newMagnitude < shakeMagnitude * 0.7f)
            return;

        shakeDuration = newDuration;
        shakeMagnitude = newMagnitude;
        shakeTimer = shakeDuration;
    }

    private void GetTrainOverviewTarget(out Vector3 targetPos, out Quaternion targetRot, out float targetFov)
    {
        float centerX = -5f;
        float centerZ = 0f;
        int wagonCount = 2;

        if (GameManager.Instance != null && GameManager.Instance.activeWagons.Count > 0)
        {
            float minX = float.MaxValue;
            float maxX = float.MinValue;
            int validWagons = 0;

            foreach (WagonController w in GameManager.Instance.activeWagons)
            {
                if (w == null) continue;
                Bounds wb = w.GetWorldBounds();
                if (wb.min.x < minX) minX = wb.min.x;
                if (wb.max.x > maxX) maxX = wb.max.x;
                validWagons++;
            }

            if (validWagons > 0)
            {
                centerX = (minX + maxX) * 0.5f;
                wagonCount = validWagons;
            }
        }

        int extraWagons = Mathf.Max(0, wagonCount - 2);
        float heightY = overviewBaseHeightY + (extraWagons * extraHeightPerWagon);
        float distZ = overviewBaseDistanceZ - (extraWagons * extraDistanceZPerWagon);

        targetPos = new Vector3(centerX, heightY, centerZ + distZ);
        targetRot = Quaternion.Euler(overviewRotationEuler);
        targetFov = overviewFOV;
    }

    public void ToggleCameraMode()
    {
        isOverviewMode = !isOverviewMode;
        string modeText = isOverviewMode ? "VISTA GENERAL (Overview de Vagones)" : "SEGUIR AL PLAYER (Zoom Cercano)";
        Debug.Log($"[Cámara] Cambiada a: {modeText}");
    }

    public void SetOverviewMode(bool overview)
    {
        isOverviewMode = overview;
    }

    void OnGUI()
    {
        if (!showOnScreenToggleButton) return;
        if (GameManager.Instance != null && GameManager.Instance.isPaused) return;

        if (camButtonStyle == null)
        {
            camButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold
            };
            camButtonStyle.normal.textColor = Color.cyan;
            camButtonStyle.hover.textColor = Color.yellow;
        }

        string btnLabel = isOverviewMode
            ? "Vista Actual: OVERVIEW (Clic o [V] para Zoom al Player)"
            : "Vista Actual: PLAYER (Clic o [V] para ver Todos los Vagones)";

        float btnWidth = 540f;
        float btnHeight = 52f;
        Rect btnRect = new Rect(Screen.width - btnWidth - 20f, 20f, btnWidth, btnHeight);

        if (GUI.Button(btnRect, btnLabel, camButtonStyle))
        {
            ToggleCameraMode();
        }
    }
}