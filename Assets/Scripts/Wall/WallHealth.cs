
using UnityEngine;

namespace GridSystem
{
    public class WallHealth : MonoBehaviour
    {
        public int CurrentHealth { get; private set; }

        private bool initialized;

        public void Initialize(int maxHealth)
        {
            if (initialized)
                return;

            CurrentHealth = Mathf.Max(1, maxHealth);
            initialized = true;
        }

        public bool TakeDamage(int damage)
        {
            if (!initialized || CurrentHealth <= 0)
                return CurrentHealth <= 0;

            CurrentHealth -= Mathf.Max(0, damage);

            return CurrentHealth <= 0;
        }
    }
}
