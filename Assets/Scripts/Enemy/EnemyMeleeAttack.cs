
using UnityEngine;

namespace GridSystem
{
    public class EnemyMeleeAttack : MonoBehaviour
    {
        [Header("Melee Attack")]
        [SerializeField] private int attackDamage = 10;
        [SerializeField] private float attackRange = 1.5f;
        [SerializeField] private float attackCooldown = 1f;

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

            float distance = Vector3.Distance(
                transform.position,
                target.instance.transform.position
            );

            if (distance > attackRange)
                return;

            attackTimer -= Time.deltaTime;

            if (attackTimer > 0f)
                return;

            Attack(target.instance);

            attackTimer = attackCooldown;
        }

        private void Attack(GameObject target)
        {
            HeroHealth heroHealth =
                target.GetComponentInParent<HeroHealth>();

            if (heroHealth == null || heroHealth.IsDead)
                return;

            heroHealth.TakeDamage(attackDamage);

            Debug.Log(
                $"[EnemyMeleeAttack] '{name}' attacked " +
                $"'{target.name}' for {attackDamage} damage.",
                this
            );
        }
    }
}
