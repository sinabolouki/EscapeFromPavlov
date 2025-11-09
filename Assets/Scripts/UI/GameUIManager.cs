using UnityEngine;
using UnityEngine.SceneManagement;

namespace UI
{
    public class GameUIManager : MonoBehaviour
    {
        [SerializeField] private GameObject pauseMenu;
        [SerializeField] private GameObject gameOverMenu;
        
        #region Singleton

        private static GameUIManager _instance;

        public static GameUIManager Instance
        {
            get => _instance;
            set => _instance = value;
        }

        private void Awake()
        {
            if (_instance) return;
            _instance = this;
        }

        #endregion

        public void TurnPauseMenu(bool open)
        {
            if (open)
            {
                Time.timeScale = 0;
            }
            else
            {
                Time.timeScale = 1;
            }
            pauseMenu.SetActive(open);
        }

        public void TurnGameOverMenu(bool open)
        {
            gameOverMenu.SetActive(open);
        }

        public void RestartGame()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void QuitGame()
        {
            Application.Quit();
        }
    }
}