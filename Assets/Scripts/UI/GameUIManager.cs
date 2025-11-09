using System;
using TMPro;
using Unity.Android.Gradle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace UI
{
    public class GameUIManager : MonoBehaviour
    {
        [SerializeField] private GameObject pauseMenu;
        [SerializeField] private GameObject gameOverMenu;
        [SerializeField] private InputActionAsset inputActionAsset;
        
        [Header("Game Over Menu Elements")]
        [SerializeField] private TextMeshProUGUI gameOverText;
        [SerializeField] private string winText = "You Win!";
        [SerializeField] private string loseText = "Game Over:(";
        
        
        private InputAction _pauseAction;
        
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

        private void Start()
        {
            var actionMap = inputActionAsset.FindActionMap("UI", true);
            _pauseAction = actionMap.FindAction("Pause", true);
        }

        private void OnEnable()
        {
            _pauseAction.Enable();
            _pauseAction.performed += OnPausePerformed;
        }
        
        private void OnDisable()
        {
            _pauseAction.Disable();
            _pauseAction.performed -= OnPausePerformed;
        }

        private void OnPausePerformed(InputAction.CallbackContext ctx)
        {
            TurnPauseMenu(!pauseMenu.activeSelf);
        }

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

        public void TurnGameOverMenu(bool open, bool won)
        {
            gameOverMenu.SetActive(open);
            gameOverText.text = won ? winText : loseText;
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