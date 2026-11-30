
using UnityEngine;

namespace GridSystem
{
    public class HeroRangedAttack : MonoBehaviour
    {
        [Header("Ranged Attack")]
        [SerializeField] private int attackDamage = 10;

        [Tooltip("Attack distance measured in grid cells.")]
        [SerializeField] private float attackRangeInCells = 2.5f;

        [SerializeField] private float attackCooldown = 1.5f;

        private EnemyAI targetEnemy;
        private HeroAI heroAI;
        private float attackTimer;

        public float AttackRange
        {
            get
            {
                if (heroAI != null && heroAI.CurrentGrid != null)
                {
                    return heroAI.CurrentGrid.cellSize *
                           attackRangeInCells;
                }

                return attackRangeInCells;
            }
        }

        private void Awake()
        {
            heroAI = GetComponent<HeroAI>();
        }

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

            EnemyHealth health =
                targetEnemy.GetComponent<EnemyHealth>();

            if (health == null || health.IsDead)
                return;

            float distance = Vector3.Distance(
                transform.position,
                targetEnemy.transform.position
            );

            if (distance > AttackRange)
                return;

            FaceTarget();

            attackTimer -= Time.deltaTime;

            if (attackTimer > 0f)
                return;

            Attack(health);

            attackTimer = attackCooldown;
        }

        private void Attack(EnemyHealth health)
        {
            health.TakeDamage(attackDamage);

            Debug.Log(
                $"[HeroRangedAttack] {name} shot " +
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
