
using UnityEngine;

namespace GridSystem
{
    public class HeroMeleeAttack : MonoBehaviour
    {
        [Header("Melee Attack")]
        [SerializeField] private int attackDamage = 15;
        [SerializeField] private float attackRange = 1.5f;
        [SerializeField] private float attackCooldown = 1f;

        private EnemyAI targetEnemy;
        private float attackTimer;

        public float AttackRange => attackRange;

        public void SetTarget(EnemyAI target)
        {
            if (targetEnemy == target)
                return;

            targetEnemy = target;
            attackTimer = 0f;
        }

        private void Update()
        {
            if (targetEnemy == null)
                return;

            if (targetEnemy.GetComponent<EnemyHealth>() == null)
                return;

            float distance = Vector3.Distance(
                transform.position,
                targetEnemy.transform.position
            );

            if (distance > attackRange)
                return;

            FaceTarget();

            attackTimer -= Time.deltaTime;

            if (attackTimer > 0f)
                return;

            Attack();
            attackTimer = attackCooldown;
        }

        private void Attack()
        {
            EnemyHealth health =
                targetEnemy.GetComponent<EnemyHealth>();

            if (health == null || health.IsDead)
                return;

            health.TakeDamage(attackDamage);

            Debug.Log(
                $"[HeroMeleeAttack] {name} attacked " +
                $"{targetEnemy.name} for {attackDamage} damage.",
                this
            );
        }

        private void FaceTarget()
        {
            Vector3 direction =
                targetEnemy.transform.position - transform.position;

            direction.y = 0f;

            if (direction.sqrMagnitude < 0.001f)
                return;

            transform.rotation = Quaternion.LookRotation(direction);
        }
    }
}
