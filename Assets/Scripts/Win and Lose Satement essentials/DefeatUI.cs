
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GridSystem
{
    public class DefeatUI : MonoBehaviour
    {
        [Header("UI")]
        [SerializeField]
        private GameObject defeatPanel;

        [Header("Optional Main Menu")]
        [SerializeField]
        private string mainMenuSceneName = "";

        private void Awake()
        {
            if (defeatPanel != null)
            {
                defeatPanel.SetActive(false);
            }
        }

        public void ShowDefeat()
        {
            if (defeatPanel != null)
            {
                defeatPanel.SetActive(true);
            }
            else
            {
                Debug.LogWarning(
                    "[DefeatUI] No defeat panel assigned.",
                    this);
            }
        }

        public void RestartLevel()
        {
            Time.timeScale = 1f;

            SceneManager.LoadScene(
                SceneManager.GetActiveScene().buildIndex);
        }

        public void ReturnToMainMenu()
        {
            if (string.IsNullOrWhiteSpace(mainMenuSceneName))
            {
                Debug.LogWarning(
                    "[DefeatUI] Main menu scene name is not assigned.",
                    this);
                return;
            }

            Time.timeScale = 1f;

            SceneManager.LoadScene(mainMenuSceneName);
        }
    }
}
