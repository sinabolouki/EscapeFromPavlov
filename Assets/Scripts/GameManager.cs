using System.IO;
using MapGeneration;
using NavMeshPlus.Components;
using UnityEngine;
using UnityEngine.AI;

public class GameManager : MonoBehaviour
{
    public PlayerContainer playerPrefab;
    public PlayerContainer playerContainer;
    public MapParser mapParser;
    public NavMeshSurface navMesh;

    private void Start()
    {
        Time.timeScale = 1;
        //TODO: implement navmesh logic, (perhaps in seperate class if needed)
        mapParser.ParseMap(File.ReadAllText("Assets/Scripts/MapGeneration/map-sample.txt"));
        navMesh.transform.position = playerContainer.transform.position;
        navMesh.BuildNavMeshAsync();
    }
    
    public void SetPlayerSpawnPoint(Vector2 vector2)
    {
        if (playerContainer != null) return;
        var spawnPosition = new Vector3(vector2.x + 0.5f, vector2.y + 0.5f, 0);
        playerContainer = Instantiate(playerPrefab, spawnPosition, Quaternion.identity);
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