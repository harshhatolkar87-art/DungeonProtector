
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Deals damage every second to enemies inside the spell's horizontal
    /// XZ radius. Works across multiple grid levels.
    /// </summary>
    public class SpellAreaDamage : MonoBehaviour
    {
        private SpellDefinition definition;
        private float damageTimer;
        private bool initialized;

        public void Activate(SpellDefinition spellDefinition)
        {
            if (initialized)
                return;

            if (spellDefinition == null)
            {
                Debug.LogError(
                    "[SpellAreaDamage] Spell Definition is missing.", this);
                return;
            }

            definition = spellDefinition;
            initialized = true;

            // Apply the first damage tick immediately.
            ApplyDamageTick();
            damageTimer = 1f;
        }

        private void Update()
        {
            if (!initialized || definition == null)
                return;

            damageTimer -= Time.deltaTime;

            if (damageTimer <= 0f)
            {
                ApplyDamageTick();

                // Preserve the interval if a frame runs late.
                damageTimer += 1f;

                // Avoid multiple rapid ticks after a long frame stall.
                if (damageTimer <= 0f)
                    damageTimer = 1f;
            }
        }

        private void ApplyDamageTick()
        {
            if (definition == null)
                return;

            float radius = Mathf.Max(0f, definition.areaOfEffectRadius);
            float radiusSquared = radius * radius;

            EnemyHealth[] enemies = FindObjectsOfType<EnemyHealth>();

            foreach (EnemyHealth enemy in enemies)
            {
                if (enemy == null ||
                    !enemy.isActiveAndEnabled ||
                    !enemy.gameObject.activeInHierarchy ||
                    enemy.IsDead)
                {
                    continue;
                }

                EnemyAI enemyAI = enemy.GetComponentInParent<EnemyAI>();

                Vector3 enemyPosition = enemyAI != null
                    ? enemyAI.transform.position
                    : enemy.transform.position;

                Vector3 difference = enemyPosition - transform.position;
                difference.y = 0f;

                if (difference.sqrMagnitude <= radiusSquared)
                {
                    enemy.TakeDamage(definition.damage);
                }
            }
        }
    }
}
