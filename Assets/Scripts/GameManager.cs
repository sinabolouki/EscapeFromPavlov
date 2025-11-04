using UnityEngine;

public class GameManager : MonoBehaviour
{
    public PlayerContainer playerContainer;
    
    #region Singleton

    private static GameManager _instance;

    public static GameManager Instance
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
        //TODO: implement navmesh logic, (perhaps in seperate class if needed)
        
    }
    
}
