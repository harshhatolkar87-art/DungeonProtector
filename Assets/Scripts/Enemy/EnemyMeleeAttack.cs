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
            if (enemyAI == null)
                return;

            HeroAI hero = FindClosestHero();

            if (hero == null)
                return;

            float distance =
                Vector3.Distance(
                    transform.position,
                    hero.transform.position);

            if (distance > attackRange)
                return;

            attackTimer -= Time.deltaTime;

            if (attackTimer > 0f)
                return;

            attackTimer = attackCooldown;

            Attack(hero);
        }

        private void Attack(HeroAI hero)
        {
            HeroHealth heroHealth =
                hero.GetComponent<HeroHealth>();

            if (heroHealth == null)
            {
                Debug.LogWarning(
                    $"[EnemyMeleeAttack] Hero '{hero.name}' has no HeroHealth component.",
                    hero);

                return;
            }

            heroHealth.TakeDamage(attackDamage);

            Debug.Log(
                $"[EnemyMeleeAttack] '{name}' attacked " +
                $"'{hero.name}' for {attackDamage} damage.",
                this);
        }

        private HeroAI FindClosestHero()
        {
            HeroAI[] heroes =
                FindObjectsByType<HeroAI>(
                    FindObjectsSortMode.None);

            HeroAI closest = null;

            float closestDistance =
                float.MaxValue;

            foreach (HeroAI hero in heroes)
            {
                if (hero == null)
                    continue;

                HeroHealth health =
                    hero.GetComponent<HeroHealth>();

                if (health != null && health.IsDead)
                    continue;

                float distance =
                    (hero.transform.position -
                     transform.position).sqrMagnitude;

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closest = hero;
                }
            }

            return closest;
        }
    }
}