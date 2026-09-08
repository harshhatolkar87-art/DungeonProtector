using UnityEngine;

namespace GridSystem
{
    public class EnemyHealth : MonoBehaviour
    {
        [Header("Health Settings")]
        [SerializeField] private int maxHealth = 100;

        private int currentHealth;

        public int CurrentHealth => currentHealth;
        public int MaxHealth => maxHealth;
        public bool IsDead => currentHealth <= 0;

        private void Awake()
        {
            currentHealth = maxHealth;

            Debug.Log(
                $"[EnemyHealth] INITIALIZED on '{gameObject.name}' | " +
                $"HP = {currentHealth}/{maxHealth}",
                this
            );
        }

        public void TakeDamage(int damage)
        {
            Debug.Log(
                $"[EnemyHealth] TakeDamage() CALLED on '{gameObject.name}' | " +
                $"Damage = {damage}",
                this
            );

            if (IsDead)
            {
                Debug.LogWarning(
                    $"[EnemyHealth] '{gameObject.name}' is already dead.",
                    this
                );
                return;
            }

            if (damage <= 0)
            {
                Debug.LogWarning(
                    $"[EnemyHealth] Damage is {damage}. No damage applied.",
                    this
                );
                return;
            }

            int oldHealth = currentHealth;

            currentHealth -= damage;
            currentHealth = Mathf.Max(currentHealth, 0);

            Debug.Log(
                $"[EnemyHealth] '{gameObject.name}' HP changed: " +
                $"{oldHealth} -> {currentHealth}",
                this
            );

            if (currentHealth <= 0)
            {
                Die();
            }
        }

        private void Die()
        {
            Debug.Log(
                $"[EnemyHealth] '{gameObject.name}' DIED.",
                this
            );

            // Temporarily disable the object instead of destroying it.
            // This makes debugging easier.
            gameObject.SetActive(false);
        }

        public void Heal(int amount)
        {
            if (IsDead)
                return;

            if (amount <= 0)
                return;

            int oldHealth = currentHealth;

            currentHealth += amount;
            currentHealth = Mathf.Min(currentHealth, maxHealth);

            Debug.Log(
                $"[EnemyHealth] '{gameObject.name}' healed: " +
                $"{oldHealth} -> {currentHealth}",
                this
            );
        }

        public void ResetHealth()
        {
            currentHealth = maxHealth;

            Debug.Log(
                $"[EnemyHealth] '{gameObject.name}' health reset to " +
                $"{currentHealth}/{maxHealth}",
                this
            );
        }
    }
}