using UnityEngine;

public enum EnemyStates
{
    Chase,
    Attack,
    Flee
}

public class EnemyFSM : MonoBehaviour
{
    [Header("Combate y movimiento")]
    [SerializeField] private float attackRange = 2.4f;
    [SerializeField] private float attackDamagePerSecond = 12f;
    [SerializeField] private float fleeDistance = 8f;
    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private float turnSpeed = 360f;

    [Header("Vida del Enemigo")]
    [SerializeField] private float maxHealth = 50f;
    [SerializeField] private float currentHealth;

    public EnemyStates currentState = EnemyStates.Chase;
    public Transform target;

    private bool isEnemyTrainBossProxy;
    private EnemyTrainController enemyTrainBoss;
    private WagonController targetWagon;
    private Collider myCollider;

    void Awake()
    {
        myCollider = GetComponentInChildren<Collider>();
        currentHealth = maxHealth;
    }

    void Start()
    {
        if (!isEnemyTrainBossProxy)
            ChangeTarget();
    }

    public void ConfigureAsEnemyTrainTarget(EnemyTrainController bossController)
    {
        isEnemyTrainBossProxy = true;
        enemyTrainBoss = bossController;
        myCollider = GetComponent<Collider>();
    }

    public Vector3 GetTargetCenter()
    {
        return myCollider != null
            ? myCollider.bounds.center
            : transform.position + Vector3.up * 1.2f;
    }

    void Update()
    {
        if (isEnemyTrainBossProxy) return;

        if (target == null || !target.gameObject.activeInHierarchy || targetWagon == null)
            ChangeTarget();

        if (targetWagon == null)
            return;

        Bounds wagonBounds = targetWagon.GetWorldBounds();
        Vector3 closestPoint = wagonBounds.ClosestPoint(transform.position);
        Vector3 toTarget = closestPoint - transform.position;
        toTarget.y = 0f;

        float distance = toTarget.magnitude;

        switch (currentState)
        {
            case EnemyStates.Chase:
                if (distance <= attackRange)
                {
                    currentState = EnemyStates.Attack;
                    break;
                }

                MoveHorizontal(toTarget);
                break;

            case EnemyStates.Attack:
                Face(toTarget);

                if (distance <= attackRange)
                    targetWagon.TakeDamage(attackDamagePerSecond * Time.deltaTime);
                else
                    currentState = EnemyStates.Chase;
                break;

            case EnemyStates.Flee:
                Vector3 away = transform.position - closestPoint;
                away.y = 0f;

                if (away.sqrMagnitude < 0.001f)
                    away = -transform.forward;

                MoveHorizontal(away.normalized, fleeDistance);
                break;
        }
    }

    private void MoveHorizontal(Vector3 direction, float distance = -1f)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;

        direction.Normalize();
        Face(direction);

        float step = distance > 0f
            ? Mathf.Min(moveSpeed * Time.deltaTime, distance)
            : moveSpeed * Time.deltaTime;

        transform.position += direction * step;
    }

    private void Face(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;

        Quaternion rotation = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, rotation, turnSpeed * Time.deltaTime);
    }

    public void ChangeTarget()
    {
        if (isEnemyTrainBossProxy) return;

        targetWagon = GameManager.Instance != null
            ? GameManager.Instance.GetRearActiveWagon()
            : null;
        target = targetWagon != null ? targetWagon.transform : null;
        currentState = EnemyStates.Chase;
    }

    public void TakeDamage(float amount)
    {
        if (isEnemyTrainBossProxy && enemyTrainBoss != null)
        {
            enemyTrainBoss.ReceiveDamageFromBullet(amount);
            return;
        }

        if (amount <= 0f) return;

        currentHealth -= amount;
        if (currentHealth <= 0f)
            Destroy(gameObject);
    }

    public void KillByDetachedWagon()
    {
        if (!isEnemyTrainBossProxy)
            Destroy(gameObject);
    }

    public void ApplyKnockback(Vector3 pushDirection, float pushForce)
    {
        if (isEnemyTrainBossProxy || pushForce <= 0f) return;

        pushDirection.y = 0f;
        if (pushDirection.sqrMagnitude < 0.001f)
            pushDirection = -transform.forward;

        transform.position += pushDirection.normalized * pushForce;
    }

    public void ChangeState(EnemyStates newState)
    {
        currentState = newState;
    }
}