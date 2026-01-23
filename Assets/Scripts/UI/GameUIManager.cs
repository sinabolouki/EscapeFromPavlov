using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace UI
{
    public class GameUIManager : MonoBehaviour
    {
        [SerializeField] private GameObject dartHUD;
        [SerializeField] private GameObject dartUIPrefab;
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
            var actionMap = inputActionAsset.FindActionMap("UI", true);
            _pauseAction = actionMap.FindAction("Pause", true);
        }

        #endregion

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

        public void RestartGame(bool restartWithSameSeed = false)
        {
            SceneChangeManager.Instance.RestartScene(restartWithSameSeed);
        }
        
        public void QuitGame()
        {
            Application.Quit();
        }

        public void SetNumberOfDarts(int count)
        {
            foreach (Transform child in dartHUD.transform)
            {
                Destroy(child.gameObject);
            }

            for (int i = 0; i < count; i++)
            {
                Instantiate(dartUIPrefab, dartHUD.transform);
            }
        }
    }
}