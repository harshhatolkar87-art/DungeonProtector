
using UnityEngine;

namespace GridSystem
{
    [RequireComponent(typeof(Rigidbody))]
    public class EnemyProjectile : MonoBehaviour
    {
        [Header("Projectile")]
        [SerializeField] private float lifetime = 5f;

        private Rigidbody rb;

        private int damage;
        private Transform owner;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
        }

        public void Initialize(
            Vector3 direction,
            int projectileDamage,
            float speed,
            Transform projectileOwner)
        {
            damage = projectileDamage;
            owner = projectileOwner;

            rb.linearVelocity = direction.normalized * speed;

            Destroy(gameObject, lifetime);
        }

        private void OnTriggerEnter(Collider other)
        {
            // Ignore the enemy that fired this projectile.
            if (owner != null &&
                (other.transform == owner ||
                 other.transform.IsChildOf(owner)))
            {
                return;
            }

            HeroHealth heroHealth =
                other.GetComponentInParent<HeroHealth>();

            if (heroHealth != null && !heroHealth.IsDead)
            {
                heroHealth.TakeDamage(damage);
            }

            // Destroy on contact with a hero or another obstacle.
            Destroy(gameObject);
        }
    }
}
