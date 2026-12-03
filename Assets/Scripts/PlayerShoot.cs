using UnityEngine;

public class PlayerShoot : MonoBehaviour
{
    [Header("Balance de Disparo (Sliders en Inspector)")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private Transform firePoint;
    [Range(0.05f, 1.0f)]
    [SerializeField] private float fireRate = 0.15f;
    [Range(5f, 100f)]
    [SerializeField] private float bulletDamage = 25f;

    [Header("Balance de Munición")]
    [Range(5, 60)]
    [SerializeField] private int magSize = 20;
    [Range(0.3f, 4.0f)]
    [SerializeField] private float reloadTime = 1.5f;

    [Header("Audio del Jugador (Nombres en SoundList)")]
    [SerializeField] private string shootSound = "PlayerShoot";
    [SerializeField] private string reloadSound = "PlayerReload";

    private int currentAmmo;
    private bool isReloading;
    private float reloadEndTime;
    private float nextFireTime;
    private Camera cam;
    private Vector3 currentAimPoint;

    public int CurrentAmmo => currentAmmo;
    public int MagSize => magSize;
    public bool IsReloading => isReloading;

    void Start()
    {
        cam = Camera.main;
        currentAmmo = magSize;
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.isPaused) return;
        if (cam == null) cam = Camera.main;
        RotateAndAimToMouse();

        if (isReloading)
        {
            if (Time.time >= reloadEndTime) FinishReload();
            return;
        }

        if (Input.GetKeyDown(KeyCode.X) && currentAmmo < magSize)
        {
            Reload();
            return;
        }

        bool mouseOverHud = Input.mousePosition.x < 900f && (Screen.height - Input.mousePosition.y) < 270f;
        bool mouseOverCamBtn = Input.mousePosition.x > (Screen.width - 570f) && (Screen.height - Input.mousePosition.y) < 85f;

        if (Input.GetMouseButton(0) && !mouseOverHud && !mouseOverCamBtn && Time.time >= nextFireTime)
        {
            if (currentAmmo > 0) Shoot();
            else Reload();
        }
    }

    void RotateAndAimToMouse()
    {
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        bool foundTargetPoint = false;

        RaycastHit[] hits = Physics.RaycastAll(ray, 200f, ~0, QueryTriggerInteraction.Collide);
        foreach (RaycastHit hit in hits)
        {
            EnemyFSM enemy = hit.collider.GetComponentInParent<EnemyFSM>();
            if (enemy != null)
            {
                currentAimPoint = enemy.GetTargetCenter();
                foundTargetPoint = true;
                break;
            }
        }

        if (!foundTargetPoint)
        {
            Plane groundAimPlane = new Plane(Vector3.up, new Vector3(0f, 1.0f, 0f));
            if (groundAimPlane.Raycast(ray, out float distance))
            {
                currentAimPoint = ray.GetPoint(distance);

                EnemyFSM closestNearCursor = FindEnemyNearPoint(currentAimPoint, 2.2f);
                if (closestNearCursor != null)
                {
                    currentAimPoint = closestNearCursor.GetTargetCenter();
                }
                foundTargetPoint = true;
            }
        }

        if (foundTargetPoint)
        {
            Vector3 flatDir = currentAimPoint - transform.position;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(flatDir);
            }
        }
    }

    private EnemyFSM FindEnemyNearPoint(Vector3 point, float maxRadius)
    {
        EnemyFSM best = null;
        float minDist = maxRadius;
        foreach (EnemyFSM enemy in FindObjectsByType<EnemyFSM>(FindObjectsSortMode.None))
        {
            Vector3 ePos = enemy.GetTargetCenter();
            float distXZ = Vector2.Distance(new Vector2(point.x, point.z), new Vector2(ePos.x, ePos.z));
            if (distXZ < minDist)
            {
                minDist = distXZ;
                best = enemy;
            }
        }
        return best;
    }

    void Shoot()
    {
        nextFireTime = Time.time + fireRate;
        currentAmmo--;

        Transform spawn = firePoint != null ? firePoint : transform;
        Vector3 aimDir3D = currentAimPoint - spawn.position;
        Quaternion shotRotation = aimDir3D.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(aimDir3D.normalized)
            : spawn.rotation;

        Bullet.SpawnFromPool(bulletPrefab, spawn.position, shotRotation, bulletDamage);

        if (SoundList.Instance != null)
        {
            // Usa PlayerShoot si ya lo agregaste; si todavía no, usa Shot1T como respaldo temporal
            if (SoundList.Instance.HasSound(shootSound))
                SoundList.Instance.PlaySoundRandomPitch(shootSound, 0.92f, 1.08f);
            else
                SoundList.Instance.PlaySoundRandomPitch("Shot1T", 1.05f, 1.18f);
        }
    }

    void Reload()
    {
        isReloading = true;
        reloadEndTime = Time.time + reloadTime;
        if (SoundList.Instance != null)
            SoundList.Instance.PlaySound(reloadSound);
    }

    void FinishReload()
    {
        currentAmmo = magSize;
        isReloading = false;
    }
}