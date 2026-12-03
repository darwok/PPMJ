using UnityEngine;

public class TurretFlow : MonoBehaviour
{
    [Header("Tipo de Torreta de Flujo (Lanzallamas o Manguera de Agua)")]
    [SerializeField] private EnumCardType turretType = EnumCardType.Turret4_Lanzallamas;
    [Tooltip("Activa esta casilla en el prefab de la Torreta 5 de Agua para que empuje enemigos sin hacer daño")]
    [SerializeField] private bool isWaterHoseKnockbackOnly = false;
    [Range(0.2f, 6f)]
    [SerializeField] private float baseWaterKnockbackForce = 1.2f;

    [Header("Atributos Base (Sliders de Balance)")]
    [Range(4f, 35f)]
    [SerializeField] private float range = 18f;
    [Range(0.03f, 0.5f)]
    [SerializeField] private float fireRate = 0.08f;
    [Range(0.5f, 30f)]
    [SerializeField] private float damage = 3f;
    [Range(0.15f, 2f)]
    [SerializeField] private float projectileLifetime = 0.5f;
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private Transform firePoint;

    [Header("Audio de Flujo Continuo (Nombres exactos en SoundList)")]
    [SerializeField] private string lavaStartSound = "LavaStart";
    [SerializeField] private string lavaLoopSound = "LavaLoop";
    [SerializeField] private string waterLoopSound = "WaterLoop";

    // Contadores compartidos para que varias torretas del mismo tipo no se corten ni dejen pegado el loop al destruirse
    private static int activeFireTurretsCount = 0;
    private static int activeWaterTurretsCount = 0;

    private float effectiveRange;
    private float effectiveFireRate;
    private float effectiveDamage;
    private float effectiveKnockback;
    private float nextFireTime;
    private bool isFiringAudioActive;

    private void Start()
    {
        if (name.ToLower().Contains("water") || name.ToLower().Contains("agua") || turretType == EnumCardType.Turret5_WaterHose)
        {
            turretType = EnumCardType.Turret5_WaterHose;
            isWaterHoseKnockbackOnly = true;
        }

        float speedMult = RunProgressionData.GetTotalAttackSpeedMultiplierForNewTurret(turretType);
        effectiveFireRate = fireRate / Mathf.Max(0.1f, speedMult);
        effectiveRange = range + RunProgressionData.GetTotalExtraRangeForNewTurret(turretType);

        if (isWaterHoseKnockbackOnly)
        {
            effectiveDamage = 0f;
            effectiveKnockback = RunProgressionData.GetWaterKnockbackForce(baseWaterKnockbackForce);
        }
        else
        {
            effectiveDamage = RunProgressionData.CalculateFinalDamageForNewTurret(turretType, damage);
            effectiveKnockback = 0f;
        }
    }

    private void OnDisable()
    {
        SetFiringAudioState(false);
    }

    private void OnDestroy()
    {
        SetFiringAudioState(false);
    }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.isPaused)
        {
            SetFiringAudioState(false);
            return;
        }

        EnemyFSM targetEnemy = FindNearestEnemy();
        if (targetEnemy == null)
        {
            SetFiringAudioState(false);
            return;
        }

        SetFiringAudioState(true);

        Vector3 enemyCenter = targetEnemy.GetTargetCenter();

        Vector3 flatDirection = enemyCenter - transform.position;
        flatDirection.y = 0f;

        if (flatDirection.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(flatDirection);

        float fireRateMult = GameManager.Instance != null
            ? GameManager.Instance.GetFireRateFor(turretType)
            : 1f;

        float currentInterval = effectiveFireRate / Mathf.Max(0.1f, fireRateMult);

        if (Time.time >= nextFireTime)
        {
            nextFireTime = Time.time + currentInterval;
            FireAt(enemyCenter);
        }
    }

    private void SetFiringAudioState(bool firing)
    {
        if (isFiringAudioActive == firing) return;
        isFiringAudioActive = firing;

        if (SoundList.Instance == null) return;

        if (isWaterHoseKnockbackOnly)
        {
            if (firing)
            {
                activeWaterTurretsCount++;
                if (activeWaterTurretsCount == 1)
                    SoundList.Instance.PlayLoopIfNotPlaying(waterLoopSound, 0.15f);
            }
            else
            {
                activeWaterTurretsCount = Mathf.Max(0, activeWaterTurretsCount - 1);
                if (activeWaterTurretsCount == 0)
                    SoundList.Instance.StopLoopWithFade(waterLoopSound, 0.2f);
            }
        }
        else
        {
            if (firing)
            {
                activeFireTurretsCount++;
                if (activeFireTurretsCount == 1)
                {
                    SoundList.Instance.PlaySound(lavaStartSound);
                    SoundList.Instance.PlayLoopIfNotPlaying(lavaLoopSound, 0.15f);
                }
            }
            else
            {
                activeFireTurretsCount = Mathf.Max(0, activeFireTurretsCount - 1);
                if (activeFireTurretsCount == 0)
                    SoundList.Instance.StopLoopWithFade(lavaLoopSound, 0.2f);
            }
        }
    }

    private EnemyFSM FindNearestEnemy()
    {
        float rangeMult = GameManager.Instance != null ? GameManager.Instance.GetRangeFor(turretType) : 1f;

        EnemyFSM nearest = null;
        float minDistance = effectiveRange * rangeMult;

        foreach (EnemyFSM enemy in FindObjectsByType<EnemyFSM>(FindObjectsSortMode.None))
        {
            float distance = Vector3.Distance(
                transform.position,
                enemy.GetTargetCenter()
            );

            if (distance <= minDistance)
            {
                minDistance = distance;
                nearest = enemy;
            }
        }

        return nearest;
    }

    private void FireAt(Vector3 enemyCenter)
    {
        Transform spawn = firePoint != null ? firePoint : transform;
        Vector3 spawnPosition = spawn.position + Vector3.up * 0.35f;

        Vector3 aimDirection = enemyCenter - spawnPosition;

        Quaternion shotRotation = aimDirection.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(aimDirection)
            : spawn.rotation;

        GameObject prefabToUse = bulletPrefab != null
            ? bulletPrefab
            : Bullet.GetOrCreateFallbackPrefab();

        float damageMult = GameManager.Instance != null ? GameManager.Instance.GetDamageFor(turretType) : 1f;

        Bullet.SpawnFromPool(
            prefabToUse,
            spawnPosition,
            shotRotation,
            customDamage: effectiveDamage * damageMult,
            isAreaCluster: false,
            explosionRadius: 0f,
            customLifetime: projectileLifetime,
            customKnockbackForce: effectiveKnockback
        );
    }
}