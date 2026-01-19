using System.Collections.Generic;
using System.IO;
using FiniteStateMachine;
using MapGeneration;
using NavMeshPlus.Components;
using UnityEngine;
using UnityEngine.AI;

public class GameManager : MonoBehaviour
{
    [Header("Prefabs")]
    [SerializeField] private PlayerContainer playerPrefab;
    [SerializeField] private CameraSensor cameraSensorPrefab;
    [SerializeField] private List<EnemyContainer> npcPrefabs;
    // public Camera
    [Header("Scene References")]
    public PlayerContainer playerContainer;
    public MapParser mapParser;
    public NavMeshSurface navMesh;
    public Transform npcParent;
    public Transform cctvParent;
    
    private List<EnemyContainer> npcs = new();

    private void Start()
    {
        Time.timeScale = 1;
        //TODO: implement navmesh logic, (perhaps in seperate class if needed)
        mapParser.ParseMap(File.ReadAllText("Assets/Scripts/MapGeneration/map-sample.txt"));
        navMesh.transform.position = playerContainer.transform.position;
        navMesh.BuildNavMeshAsync();
    }
    
    public void SetPlayerSpawnPoint(Vector2 position)
    {
        if (playerContainer != null) return;
        var spawnPosition = new Vector3(position.x + 0.5f, position.y + 0.5f, 0);
        playerContainer = Instantiate(playerPrefab, spawnPosition, Quaternion.identity);
    }
    
    public void SpawnNpc(Vector2 position, int npcId)
    {
        var spawnPosition = new Vector3(position.x + 0.5f, position.y + 0.5f, 0);
        var npcPrefab = npcPrefabs[Random.Range(0, npcPrefabs.Count)];
        var npcInstance = Instantiate(npcPrefab, spawnPosition, Quaternion.identity, npcParent);
        npcInstance.id = npcId;
        npcs.Add(npcInstance);
    }
    
    public void SpawnCameraSensor(Vector2 position)
    {
        var spawnPosition = new Vector3(position.x + 0.5f, position.y + 0.5f, 0);
        var cameraInstance = Instantiate(cameraSensorPrefab, spawnPosition, Quaternion.identity);
        cameraInstance.transform.parent = cctvParent;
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