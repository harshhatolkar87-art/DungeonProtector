
using UnityEngine;

namespace GridSystem
{
    public class EnemyRangedAttack : MonoBehaviour
    {
        [Header("Ranged Attack")]
        [SerializeField] private int attackDamage = 10;
        [SerializeField] private float attackRange = 8f;
        [SerializeField] private float attackCooldown = 2f;

        [Header("Projectile")]
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private Transform firePoint;
        [SerializeField] private float projectileSpeed = 12f;

        [Header("Aiming")]
        [SerializeField]
        private Vector3 targetAimOffset =
            new Vector3(0f, 0.8f, 0f);

        [SerializeField] private float rotationSpeed = 540f;

        private float attackTimer;
        private EnemyAI enemyAI;

        private void Awake()
        {
            enemyAI = GetComponent<EnemyAI>();
        }

        private void Update()
        {
            if (enemyAI == null || !enemyAI.IsFollowingHero)
                return;

            PlacedObjectData target =
                enemyAI.CurrentHeroTarget;

            if (target == null ||
                target.instance == null ||
                !target.instance.activeInHierarchy)
                return;

            Vector3 targetPosition =
                target.instance.transform.position +
                targetAimOffset;

            float distance = Vector3.Distance(
                transform.position,
                target.instance.transform.position
            );

            if (distance > attackRange)
                return;

            RotateTowards(targetPosition);

            attackTimer -= Time.deltaTime;

            if (attackTimer > 0f)
                return;

            if (projectilePrefab == null)
            {
                Debug.LogWarning(
                    "[EnemyRangedAttack] Projectile prefab is missing!",
                    this
                );

                attackTimer = attackCooldown;
                return;
            }

            Shoot(targetPosition);

            attackTimer = attackCooldown;
        }

        private void Shoot(Vector3 targetPosition)
        {
            Vector3 spawnPosition = firePoint != null
                ? firePoint.position
                : transform.position + Vector3.up;

            Vector3 direction =
                (targetPosition - spawnPosition).normalized;

            if (direction.sqrMagnitude < 0.001f)
                return;

            GameObject projectile = Instantiate(
                projectilePrefab,
                spawnPosition,
                Quaternion.LookRotation(direction)
            );

            EnemyProjectile projectileScript =
                projectile.GetComponent<EnemyProjectile>();

            if (projectileScript == null)
            {
                Debug.LogError(
                    "[EnemyRangedAttack] Projectile prefab has no EnemyProjectile component!",
                    projectile
                );

                Destroy(projectile);
                return;
            }

            projectileScript.Initialize(
                direction,
                attackDamage,
                projectileSpeed,
                transform
            );
        }

        private void RotateTowards(Vector3 targetPosition)
        {
            Vector3 direction =
                targetPosition - transform.position;

            direction.y = 0f;

            if (direction.sqrMagnitude < 0.001f)
                return;

            Quaternion targetRotation =
                Quaternion.LookRotation(direction);

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                rotationSpeed * Time.deltaTime
            );
        }
    }
}
