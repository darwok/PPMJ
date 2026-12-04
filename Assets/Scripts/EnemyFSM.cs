using UnityEngine;

public enum EnemyStates
{
    Chase,
    Attack,
    Flee
}

public class EnemyFSM : MonoBehaviour
{
    [Header("Combate y movimiento (Sliders de Balance)")]
    [Range(0.8f, 6f)]
    [SerializeField] private float attackRange = 2.4f;
    [Range(2f, 50f)]
    [SerializeField] private float attackDamagePerSecond = 12f;
    [SerializeField] private float fleeDistance = 8f;
    [Range(1f, 60f)]
    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private float turnSpeed = 360f;

    [Header("Vida del Enemigo")]
    [Range(10f, 400f)]
    [SerializeField] private float maxHealth = 50f;
    [SerializeField] private float currentHealth;

    [Header("Audio de Zombies (Nombres exactos en SoundList)")]
    [SerializeField] private string deathSound = "ZombieDeath";
    [SerializeField] private string[] ambientVoiceSounds = new string[]
    {
        "ZombieGroan",
        "ZombieScream",
        "ZombieTalk"
    };

    public EnemyStates currentState = EnemyStates.Chase;
    public Transform target;

    private bool isEnemyTrainBossProxy;
    private EnemyTrainController enemyTrainBoss;
    private WagonController targetWagon;
    private Collider myCollider;
    private DamageHitFlash hitFlash;
    private bool isDead;

    private static float nextGlobalZombieVoiceTime;

    void Awake()
    {
        myCollider = GetComponentInChildren<Collider>();
        currentHealth = maxHealth;

        hitFlash = GetComponent<DamageHitFlash>();
        if (hitFlash == null) hitFlash = gameObject.AddComponent<DamageHitFlash>();
    }

    void Start()
    {
        if (!isEnemyTrainBossProxy)
        {
            ChangeTarget();
            TryPlayZombieVoice(0.35f);
        }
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
        if (isEnemyTrainBossProxy || isDead) return;
        if (GameManager.Instance != null && GameManager.Instance.isPaused) return;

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
                    TryPlayZombieVoice(0.55f);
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

    private void TryPlayZombieVoice(float chance)
    {
        if (SoundList.Instance == null || ambientVoiceSounds == null || ambientVoiceSounds.Length == 0)
            return;

        if (Time.time < nextGlobalZombieVoiceTime)
            return;

        if (Random.value <= chance)
        {
            nextGlobalZombieVoiceTime = Time.time + Random.Range(2.8f, 5.5f);
            SoundList.Instance.PlayRandomSound(ambientVoiceSounds, 0.88f, 1.12f);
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

        if (isDead || amount <= 0f) return;

        currentHealth -= amount;
        if (hitFlash != null)
            hitFlash.TriggerFlash();

        if (currentHealth <= 0f)
            Die();
    }

    public void KillByDetachedWagon()
    {
        if (!isEnemyTrainBossProxy && !isDead)
            Die();
    }

    private void Die()
    {
        isDead = true;
        if (SoundList.Instance != null)
            SoundList.Instance.PlaySoundAtPosition(deathSound, transform.position, 0.45f, 0.9f, 1.12f);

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
