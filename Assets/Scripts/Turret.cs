using UnityEngine;

public class Turret : MonoBehaviour
{
    [SerializeField] private EnumCardType turretType = EnumCardType.Turret2_Rapid;

    [Header("Atributos Base de la Torreta (Sliders de Balance)")]
    [Range(4f, 40f)]
    [SerializeField] private float range = 18f;
    [Range(0.08f, 3.5f)]
    [SerializeField] private float fireRate = 0.4f;
    [Range(1f, 450f)]
    [SerializeField] private float damage = 15f;
    [SerializeField] private bool isAreaDamage;
    [Range(1.5f, 12f)]
    [SerializeField] private float areaRadius = 4.5f;
    [Range(0.5f, 10f)]
    [Tooltip("Fuerza de empuje en metros (usada cuando esta torreta es Turret5_WaterHose)")]
    [SerializeField] private float baseWaterKnockbackForce = 3.5f;
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private Transform firePoint;

    [Header("Audio (Nombres exactos en SoundList)")]
    [SerializeField] private string[] rapidShotSounds = new string[] { "Shot1T", "Shot2T", "Shot3T" };
    [SerializeField] private string heavyShotSound = "Sniper";

    private float effectiveRange;
    private float effectiveFireRate;
    private float effectiveDamage;
    private float effectiveKnockback;
    private float nextFireTime;

    private void Start()
    {
        if (turretType == EnumCardType.Turret1_Area)
            isAreaDamage = true;

        float speedMult = RunProgressionData.GetTotalAttackSpeedMultiplierForNewTurret(turretType);
        effectiveFireRate = fireRate / Mathf.Max(0.1f, speedMult);
        effectiveRange = range + RunProgressionData.GetTotalExtraRangeForNewTurret(turretType);

        if (turretType == EnumCardType.Turret5_WaterHose)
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

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.isPaused)
            return;

        EnemyFSM targetEnemy = FindNearestEnemy();
        if (targetEnemy == null)
            return;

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
            FireAt(targetEnemy, enemyCenter);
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

    private void FireAt(EnemyFSM target, Vector3 enemyCenter)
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

        bool areaShot = isAreaDamage || turretType == EnumCardType.Turret1_Area;

        float scaleMultiplier = areaShot
            ? 1.85f
            : turretType == EnumCardType.Turret3_Heavy ? 1.4f : 1f;

        float damageMult = GameManager.Instance != null ? GameManager.Instance.GetDamageFor(turretType) : 1f;

        Bullet.SpawnFromPool(
            prefabToUse,
            spawnPosition,
            shotRotation,
            customDamage: effectiveDamage * damageMult,
            isAreaCluster: areaShot,
            explosionRadius: areaShot ? areaRadius : 0f,
            scaleMultiplier: scaleMultiplier,
            homingTarget: target,
            customKnockbackForce: effectiveKnockback
        );

        PlayFireSound();
    }

    private void PlayFireSound()
    {
        if (SoundList.Instance == null) return;

        switch (turretType)
        {
            case EnumCardType.Turret2_Rapid:
                SoundList.Instance.PlayRandomSound(rapidShotSounds, 0.94f, 1.06f);
                break;
            case EnumCardType.Turret3_Heavy:
                SoundList.Instance.PlaySoundRandomPitch(heavyShotSound, 0.92f, 1.04f);
                break;
            case EnumCardType.Turret1_Area:
                // La explosión y las esquirlas suenan en Bullet.cs (AreaBoom + Shrapnel1..6);
                // aquí damos un disparo grave sutil para feedback de lanzamiento.
                SoundList.Instance.PlaySoundRandomPitch(heavyShotSound, 0.72f, 0.80f);
                break;
        }
    }
}