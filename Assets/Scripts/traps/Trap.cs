using UnityEngine;

namespace GridSystem
{
    public class TrapDamage : MonoBehaviour
    {
        [Header("Trap Definition")]
        [SerializeField] private TrapDefinition trapDefinition;

        [Header("Debug")]
        [SerializeField] private bool debugLogs = true;

        private float cooldownTimer = 0f;

        private void Awake()
        {
            if (trapDefinition == null)
            {
                Debug.LogError(
                    $"[TrapDamage] ERROR: No TrapDefinition assigned to '{gameObject.name}'!",
                    this
                );
            }
            else
            {
                Debug.Log(
                    $"[TrapDamage] Trap initialized on '{gameObject.name}' | " +
                    $"Damage = {trapDefinition.damage} | " +
                    $"Cooldown = {trapDefinition.triggerCooldown}",
                    this
                );
            }

            Collider col = GetComponent<Collider>();

            if (col == null)
            {
                Debug.LogError(
                    $"[TrapDamage] ERROR: '{gameObject.name}' has NO Collider!",
                    this
                );
            }
            else
            {
                Debug.Log(
                    $"[TrapDamage] Collider found on '{gameObject.name}' | " +
                    $"IsTrigger = {col.isTrigger}",
                    this
                );
            }
        }

        private void Update()
        {
            if (cooldownTimer > 0f)
            {
                cooldownTimer -= Time.deltaTime;

                if (cooldownTimer < 0f)
                    cooldownTimer = 0f;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            Debug.Log(
                $"[TrapDamage] OnTriggerEnter detected: " +
                $"'{other.gameObject.name}' entered '{gameObject.name}'",
                this
            );

            TryDamageEnemy(other);
        }

        private void OnCollisionEnter(Collision collision)
        {
            Debug.Log(
                $"[TrapDamage] OnCollisionEnter detected: " +
                $"'{collision.gameObject.name}' hit '{gameObject.name}'",
                this
            );

            TryDamageEnemy(collision.collider);
        }

        private void TryDamageEnemy(Collider other)
        {
            if (other == null)
            {
                Debug.LogWarning(
                    "[TrapDamage] Collider is NULL.",
                    this
                );
                return;
            }

            Debug.Log(
                $"[TrapDamage] Checking object: '{other.gameObject.name}'",
                this
            );

            // First check the object that was hit.
            EnemyHealth enemyHealth =
                other.GetComponent<EnemyHealth>();

            // If not found, check parent objects.
            if (enemyHealth == null)
            {
                enemyHealth =
                    other.GetComponentInParent<EnemyHealth>();
            }

            if (enemyHealth == null)
            {
                Debug.LogWarning(
                    $"[TrapDamage] NO EnemyHealth found on " +
                    $"'{other.gameObject.name}' or its parents.",
                    this
                );

                return;
            }

            Debug.Log(
                $"[TrapDamage] EnemyHealth FOUND on " +
                $"'{enemyHealth.gameObject.name}'!",
                this
            );

            if (trapDefinition == null)
            {
                Debug.LogError(
                    $"[TrapDamage] TrapDefinition is NULL on " +
                    $"'{gameObject.name}'. Cannot deal damage.",
                    this
                );

                return;
            }

            if (cooldownTimer > 0f)
            {
                Debug.Log(
                    $"[TrapDamage] Trap is on cooldown. " +
                    $"Remaining = {cooldownTimer:F2}s",
                    this
                );

                return;
            }

            int damage = trapDefinition.damage;

            Debug.Log(
                $"[TrapDamage] DEALING DAMAGE! " +
                $"Enemy = '{enemyHealth.gameObject.name}' | " +
                $"Damage = {damage}",
                this
            );

            enemyHealth.TakeDamage(damage);

            cooldownTimer = trapDefinition.triggerCooldown;

            Debug.Log(
                $"[TrapDamage] Damage applied successfully. " +
                $"Cooldown started: {cooldownTimer}s",
                this
            );

            if (trapDefinition.destroyAfterTrigger)
            {
                Debug.Log(
                    $"[TrapDamage] Trap is being destroyed after trigger.",
                    this
                );

                Destroy(gameObject);
            }
        }
    }
}