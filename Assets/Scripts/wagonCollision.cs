
using UnityEngine;

public class WagonExplosion : MonoBehaviour
{
    [SerializeField] private Collider explosionCollider;
    [SerializeField] private float damage = 500f;

    public void Explode()
    {
        explosionCollider.enabled = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        EnemyFSM enemy = other.GetComponentInParent<EnemyFSM>();

        if (enemy != null)
            enemy.TakeDamage(damage);
    }
}
