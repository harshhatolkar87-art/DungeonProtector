
using UnityEngine;

namespace GridSystem
{
    /// <summary>
    /// Applies one burst of area damage when a SpellDefinition is placed.
    /// Uses horizontal XZ distance, ignoring elevation, so enemies on
    /// different grid levels can be damaged.
    /// </summary>
    public class SpellAreaDamage : MonoBehaviour
    {
        private bool hasActivated;

        public void Activate(SpellDefinition definition)
        {
            // Prevent the same spell instance from damaging enemies twice.
            if (hasActivated)
                return;

            if (definition == null)
            {
                Debug.LogError(
                    "[SpellAreaDamage] Cannot activate: SpellDefinition is null.",
                    this
                );
                return;
            }

            hasActivated = true;

            if (definition.damage <= 0)
            {
                Debug.LogWarning(
                    $"[SpellAreaDamage] '{definition.displayName}' has no positive damage.",
                    this
                );
                return;
            }

            float radius = Mathf.Max(0f, definition.areaOfEffectRadius);
            float radiusSquared = radius * radius;

            // Find active enemies throughout the scene, including enemies
            // belonging to different GridManager instances.
            EnemyHealth[] enemies = FindObjectsOfType<EnemyHealth>();

            int enemiesHit = 0;

            foreach (EnemyHealth enemyHealth in enemies)
            {
                if (enemyHealth == null)
                    continue;

                if (!enemyHealth.isActiveAndEnabled ||
                    !enemyHealth.gameObject.activeInHierarchy ||
                    enemyHealth.IsDead)
                {
                    continue;
                }

                // If EnemyHealth is on a child, use the EnemyAI root's
                // position when available.
                EnemyAI enemyAI = enemyHealth.GetComponentInParent<EnemyAI>();

                Vector3 enemyPosition = enemyAI != null
                    ? enemyAI.transform.position
                    : enemyHealth.transform.position;

                Vector3 difference = enemyPosition - transform.position;

                // Ignore height/elevation completely.
                difference.y = 0f;

                // Squared distance avoids an unnecessary square root.
                if (difference.sqrMagnitude <= radiusSquared)
                {
                    enemyHealth.TakeDamage(definition.damage);
                    enemiesHit++;
                }
            }

            Debug.Log(
                $"[SpellAreaDamage] '{definition.displayName}' activated. " +
                $"Damage: {definition.damage}, Radius: {radius}, " +
                $"Enemies hit: {enemiesHit}.",
                this
            );
        }
    }
}
