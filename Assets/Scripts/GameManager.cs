using UnityEngine;

public class GameManager : MonoBehaviour
{
    public PlayerContainer playerContainer;

    private void Start()
    {
        //TODO: implement navmesh logic, (perhaps in seperate class if needed)
    }

    #region Singleton

    public static GameManager Instance { get; set; }

    private void Awake()
    {
        if (Instance) return;
        Instance = this;
        Application.targetFrameRate = 300;
    }

    #endregion
}