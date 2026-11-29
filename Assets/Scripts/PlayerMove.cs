using UnityEngine;

public enum TrainDeckZone
{
    PlayerTrain,
    EnemyTrainBoarding
}

public class PlayerMove : MonoBehaviour
{
    [Header("Movimiento Dentro de los Vagones (WASD)")]
    [SerializeField] private float speed = 7.5f;
    [SerializeField] private float interiorWallPadding = 0.55f;
    [SerializeField] private bool walkInsideWagonFloor = true;

    [Tooltip("Altura del root del jugador sobre el piso/techo si no tiene collider sólido")]
    [SerializeField] private float playerInteriorFloorOffsetY = 1.15f;

    [Tooltip("Separación entre el collider del jugador y el piso interior")]
    [Min(0f)]
    [SerializeField] private float floorClearance = 0.02f;

    [Header("Abordaje a Tren Enemigo Paralelo (Z = 10)")]
    public TrainDeckZone currentZone = TrainDeckZone.PlayerTrain;
    public bool canBoardEnemyTrain = false;
    public KeyCode jumpBetweenTrainsKey = KeyCode.Space;

    public Bounds enemyTrainRoofBounds = new Bounds(
        new Vector3(-5f, 1.1f, 10f),
        new Vector3(20f, 0.4f, 4.6f));

    private Rigidbody rb;
    private bool pendingUiJump;
    private bool reportedFloorError;
    private float rootToBottom;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.useGravity = false;
            rb.isKinematic = true;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
        }

        CacheRootToBottom();
    }

    // Se mide una sola vez: collider.bounds queda desfasado tras mover el transform
    private void CacheRootToBottom()
    {
        Physics.SyncTransforms();

        float bottomY = float.MaxValue;
        bool found = false;

        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            if (!col.enabled || col.isTrigger || !col.gameObject.activeInHierarchy)
                continue;

            bottomY = Mathf.Min(bottomY, col.bounds.min.y);
            found = true;
        }

        rootToBottom = found
            ? Mathf.Max(0f, transform.position.y - bottomY)
            : playerInteriorFloorOffsetY;
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.isPaused)
            return;

        float moveX = 0f;
        float moveZ = 0f;

        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) moveX -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) moveX += 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) moveZ += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) moveZ -= 1f;

        Vector3 moveDir = new Vector3(moveX, 0f, moveZ);
        if (moveDir.sqrMagnitude > 1f)
            moveDir.Normalize();

        Vector3 nextPos = transform.position + moveDir * speed * Time.deltaTime;

        if (Input.GetKeyDown(jumpBetweenTrainsKey) || pendingUiJump)
        {
            pendingUiJump = false;
            TryExecuteTrainJump(ref nextPos);
        }

        if (currentZone == TrainDeckZone.PlayerTrain)
            ClampToPlayerTrainInterior(ref nextPos);
        else if (currentZone == TrainDeckZone.EnemyTrainBoarding)
            ClampToBounds(ref nextPos, enemyTrainRoofBounds);

        transform.position = nextPos;
    }

    public bool PlaceOnWagon(WagonController wagon)
    {
        if (wagon == null) return false;

        // El jugador solo puede estar sobre vagones de carga
        if (wagon.IsLocomotive)
        {
            wagon = FindWalkableWagonAtPosition(wagon.GetWorldBounds().center);
            if (wagon == null) return false;
        }

        Physics.SyncTransforms();

        Bounds bounds = wagon.GetWorldBounds();
        Vector3 position = transform.position;
        position.x = bounds.center.x;
        position.z = bounds.center.z;

        if (walkInsideWagonFloor)
        {
            if (!TrySetInteriorHeight(wagon, ref position))
                return false;
        }
        else
        {
            position.y = bounds.max.y + playerInteriorFloorOffsetY;
        }

        currentZone = TrainDeckZone.PlayerTrain;
        transform.position = position;
        return true;
    }

    private bool TrySetInteriorHeight(WagonController wagon, ref Vector3 position)
    {
        GameManager manager = GameManager.Instance;
        Collider floor = manager != null ? manager.GetWagonFloor(wagon) : null;

        if (floor == null)
        {
            if (!reportedFloorError)
            {
                Debug.LogError(
                    $"[Jugador] No se encontró el collider del piso de '{wagon.name}'. " +
                    "Revisa el nombre del piso en GameManager.",
                    wagon);
                reportedFloorError = true;
            }

            return false;
        }

        reportedFloorError = false;
        position.y = floor.bounds.max.y + rootToBottom + floorClearance;
        return true;
    }

    public bool IsNearBoardingEdge(out string actionLabel)
    {
        actionLabel = "";
        if (!canBoardEnemyTrain) return false;

        if (currentZone == TrainDeckZone.PlayerTrain)
        {
            if (TryGetWalkableBounds(out Bounds ourBounds))
            {
                float distance = Mathf.Abs(
                    transform.position.z - (ourBounds.max.z - interiorWallPadding));

                if (distance <= 1.6f)
                {
                    actionLabel = "🚀 SALTAR AL TREN ENEMIGO";
                    return true;
                }
            }
        }
        else if (currentZone == TrainDeckZone.EnemyTrainBoarding)
        {
            float distance = Mathf.Abs(
                transform.position.z - (enemyTrainRoofBounds.min.z + interiorWallPadding));

            if (distance <= 1.6f)
            {
                actionLabel = "🔙 SALTAR DE REGRESO A TU TREN";
                return true;
            }
        }

        return false;
    }

    public void TriggerBoardingJumpFromUI()
    {
        pendingUiJump = true;
    }

    private void TryExecuteTrainJump(ref Vector3 currentPos)
    {
        if (currentZone == TrainDeckZone.PlayerTrain && canBoardEnemyTrain)
        {
            if (TryGetWalkableBounds(out Bounds ourBounds))
            {
                float distance = Mathf.Abs(
                    currentPos.z - (ourBounds.max.z - interiorWallPadding));

                if (distance <= 1.8f)
                {
                    currentZone = TrainDeckZone.EnemyTrainBoarding;
                    currentPos.z = enemyTrainRoofBounds.min.z + interiorWallPadding + 0.2f;
                    currentPos.x = Mathf.Clamp(
                        currentPos.x, enemyTrainRoofBounds.min.x + 1f,
                        enemyTrainRoofBounds.max.x - 1f);

                    Debug.Log("[Abordaje] ¡Saltaste al tren enemigo!");
                }
            }
        }
        else if (currentZone == TrainDeckZone.EnemyTrainBoarding)
        {
            float distance = Mathf.Abs(
                currentPos.z - (enemyTrainRoofBounds.min.z + interiorWallPadding));

            if (distance <= 1.8f && TryGetWalkableBounds(out Bounds ourBounds))
            {
                currentZone = TrainDeckZone.PlayerTrain;
                currentPos.z = ourBounds.max.z - interiorWallPadding - 0.2f;
                currentPos.x = Mathf.Clamp(
                    currentPos.x, ourBounds.min.x + 1f, ourBounds.max.x - 1f);

                Debug.Log("[Abordaje] ¡Regresaste a salvo a tu tren!");
            }
        }
    }

    private void ClampToPlayerTrainInterior(ref Vector3 pos)
    {
        if (!TryGetWalkableBounds(out Bounds walkableBounds))
            return;

        ClampHorizontal(ref pos, walkableBounds);

        WagonController wagon = FindWalkableWagonAtPosition(pos);
        if (wagon == null) return;

        if (walkInsideWagonFloor)
            TrySetInteriorHeight(wagon, ref pos);
        else
            pos.y = wagon.GetWorldBounds().max.y + playerInteriorFloorOffsetY;
    }

    private WagonController FindWalkableWagonAtPosition(Vector3 position)
    {
        if (GameManager.Instance == null) return null;

        WagonController closest = null;
        float closestDistance = float.MaxValue;

        foreach (WagonController wagon in GameManager.Instance.activeWagons)
        {
            if (!IsWalkable(wagon)) continue;

            Bounds bounds = wagon.GetWorldBounds();
            float x = Mathf.Clamp(position.x, bounds.min.x, bounds.max.x);
            float z = Mathf.Clamp(position.z, bounds.min.z, bounds.max.z);
            float dx = position.x - x;
            float dz = position.z - z;
            float distance = dx * dx + dz * dz;

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = wagon;
            }
        }

        return closest;
    }

    private static bool IsWalkable(WagonController wagon)
    {
        return wagon != null && wagon.gameObject.activeInHierarchy && !wagon.IsLocomotive;
    }

    private void ClampToBounds(ref Vector3 pos, Bounds bounds)
    {
        ClampHorizontal(ref pos, bounds);

        if (walkInsideWagonFloor)
            pos.y = bounds.min.y + playerInteriorFloorOffsetY;
        else
            pos.y = bounds.max.y + playerInteriorFloorOffsetY;
    }

    private void ClampHorizontal(ref Vector3 pos, Bounds bounds)
    {
        pos.x = Mathf.Clamp(
            pos.x, bounds.min.x + interiorWallPadding, bounds.max.x - interiorWallPadding);
        pos.z = Mathf.Clamp(
            pos.z, bounds.min.z + interiorWallPadding, bounds.max.z - interiorWallPadding);
    }

    // Bounds combinados de los vagones de carga únicamente (sin locomotora)
    private bool TryGetWalkableBounds(out Bounds combinedBounds)
    {
        combinedBounds = new Bounds();

        if (GameManager.Instance == null || GameManager.Instance.activeWagons.Count == 0)
            return false;

        bool initialized = false;

        foreach (WagonController wagon in GameManager.Instance.activeWagons)
        {
            if (!IsWalkable(wagon)) continue;

            Bounds bounds = wagon.GetWorldBounds();
            if (!initialized)
            {
                combinedBounds = bounds;
                initialized = true;
            }
            else
            {
                combinedBounds.Encapsulate(bounds);
            }
        }

        return initialized;
    }

    public void SetEnemyTrainBoardingWindow(bool enabled, Bounds enemyBounds)
    {
        canBoardEnemyTrain = enabled;
        enemyTrainRoofBounds = enemyBounds;

        if (!enabled && currentZone == TrainDeckZone.EnemyTrainBoarding)
            currentZone = TrainDeckZone.PlayerTrain;
    }
}