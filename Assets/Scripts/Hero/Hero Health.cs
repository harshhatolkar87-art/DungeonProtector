using UnityEngine;
using UnityEngine.UI;

namespace GridSystem
{
    public class HeroHealth : MonoBehaviour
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

            UpdateHealthBar();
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
            if (IsDead)
                return;

            if (damage <= 0)
                return;

            currentHealth -= damage;

            currentHealth =
                Mathf.Max(currentHealth, 0);

            UpdateHealthBar();

            Debug.Log(
                $"[HeroHealth] '{gameObject.name}' HP: " +
                $"{currentHealth}/{maxHealth}",
                this
            );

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

            healthBar.value =
                (float)currentHealth / maxHealth;
        }

        private void Die()
        {
            Debug.Log(
                $"[HeroHealth] '{gameObject.name}' DIED.",
                this
            );

            // Replace with your hero death system later.
            gameObject.SetActive(false);
        }

        public void Heal(int amount)
        {
            if (IsDead || amount <= 0)
                return;

            currentHealth += amount;

            currentHealth =
                Mathf.Min(currentHealth, maxHealth);

            UpdateHealthBar();
        }

        public void ResetHealth()
        {
            currentHealth = maxHealth;

            UpdateHealthBar();
        }
    }
}