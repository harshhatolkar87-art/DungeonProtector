using UnityEngine;
using UnityEngine.UI;

namespace GridSystem
{
    public class EnemyHealth : MonoBehaviour
    {
        [Header("Health")]
        [SerializeField] private int maxHealth = 100;

        private int currentHealth;

        [Header("Health Bar")]
        [SerializeField] private Slider healthBar;

        [SerializeField] private Transform healthBarTransform;

        [SerializeField] private bool healthBarAlwaysFaceCamera = true;

        public int CurrentHealth => currentHealth;
        public int MaxHealth => maxHealth;
        public bool IsDead => currentHealth <= 0;

        private Camera mainCamera;

        private void Awake()
        {
            currentHealth = maxHealth;

            mainCamera = Camera.main;

            if (healthBar == null)
            {
                Debug.LogWarning(
                    $"[EnemyHealth] No Health Bar assigned to '{gameObject.name}'.",
                    this
                );
            }

            UpdateHealthBar();

            Debug.Log(
                $"[EnemyHealth] Initialized '{gameObject.name}' | " +
                $"HP = {currentHealth}/{maxHealth}",
                this
            );
        }

        private void LateUpdate()
        {
            if (healthBarTransform == null)
                return;

            if (mainCamera == null)
                mainCamera = Camera.main;

            if (mainCamera == null)
                return;

            if (healthBarAlwaysFaceCamera)
            {
                healthBarTransform.rotation =
                    mainCamera.transform.rotation;
            }
        }

        public void TakeDamage(int damage)
        {
            Debug.Log(
                $"[EnemyHealth] TakeDamage called on '{gameObject.name}' | " +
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
                    $"[EnemyHealth] Invalid damage: {damage}",
                    this
                );

                return;
            }

            int oldHealth = currentHealth;

            currentHealth -= damage;

            currentHealth = Mathf.Max(currentHealth, 0);

            Debug.Log(
                $"[EnemyHealth] '{gameObject.name}' HP: " +
                $"{oldHealth} -> {currentHealth}",
                this
            );

            UpdateHealthBar();

            if (currentHealth <= 0)
            {
                Die();
            }
        }

        private void UpdateHealthBar()
        {
            if (healthBar == null)
                return;

            if (maxHealth <= 0)
            {
                healthBar.value = 0f;
                return;
            }

            float healthPercentage =
                (float)currentHealth / maxHealth;

            healthBar.value = healthPercentage;

            Debug.Log(
                $"[EnemyHealth] Health bar updated: " +
                $"{healthPercentage * 100f:F0}%",
                this
            );
        }

        private void Die()
        {
            Debug.Log(
                $"[EnemyHealth] '{gameObject.name}' DIED.",
                this
            );

            // Hide enemy for now.
            // Replace this with your death system later.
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

            currentHealth =
                Mathf.Min(currentHealth, maxHealth);

            Debug.Log(
                $"[EnemyHealth] '{gameObject.name}' healed: " +
                $"{oldHealth} -> {currentHealth}",
                this
            );

            UpdateHealthBar();
        }

        public void ResetHealth()
        {
            currentHealth = maxHealth;

            UpdateHealthBar();

            Debug.Log(
                $"[EnemyHealth] '{gameObject.name}' health reset.",
                this
            );
        }
    }
}