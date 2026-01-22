using System;
using UnityEngine;

namespace DefaultNamespace
{
    public class SceneChangeManager : MonoBehaviour
    {
        public int seed;
        public bool keepSeed = false;
        
        #region Singleton

        public static SceneChangeManager Instance;

        private void Awake()
        {
            if (Instance)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        #endregion

        public void RestartScene(bool restartWithSameSeed)
        {
            keepSeed = restartWithSameSeed;
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }
        
        public void GenerateNewSeed()
        {
            if (keepSeed)
            {
                keepSeed = false;
                return;
            }
            seed = DateTime.Now.GetHashCode();
        }
    }
}