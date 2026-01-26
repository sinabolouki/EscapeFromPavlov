using System.Collections.Generic;
using System.IO;
using System.Threading;
using FiniteStateMachine;
using MapGeneration;
using Minimap;
using NavMeshPlus.Components;
using UnityEngine;
using Prompts;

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

    private Dictionary<int, List<Vector2>> _npcIdPatrols = new();
    private List<EnemyContainer> npcs = new();

    private void Start()
    {
        Time.timeScale = 1;
        SceneChangeManager.Instance.GenerateNewSeed();
        Random.InitState(SceneChangeManager.Instance.seed);
        var generatedMap = MapGenerator.Generate(SceneChangeManager.Instance.seed);
        var mapAscii = generatedMap.ToAscii();
        print(mapAscii);
        File.WriteAllText(Path.Combine(Application.dataPath, "map.txt"), mapAscii);
        //TODO: implement navmesh logic, (perhaps in seperate class if needed)
        mapParser.ParseMap(mapAscii);
        navMesh.transform.position = playerContainer.transform.position;
        navMesh.BuildNavMeshAsync();
        MiniMapController.Instance.InitializeMinimapDarkMask(playerContainer);
        Interlocked.Exchange(ref NpcChatController.IsPreviousChaseChatFinished, 1);
        Interlocked.Exchange(ref NpcChatController.IsPreviousChatFinished, 1);
        SpawnNpcs();
    }

    public void SetPlayerSpawnPoint(Vector2 position)
    {
        if (playerContainer != null) return;
        var spawnPosition = new Vector3(position.x + 0.5f, position.y + 0.5f, 0);
        playerContainer = Instantiate(playerPrefab, spawnPosition, Quaternion.identity);
    }

    public void AddNpcPatrolPoint(Vector2 position, int npcId)
    {
        var spawnPosition = new Vector3(position.x + 0.5f, position.y + 0.5f, 0);
        if (!_npcIdPatrols.ContainsKey(npcId)) _npcIdPatrols[npcId] = new List<Vector2>();
        _npcIdPatrols[npcId].Add(position);
    }

    private void SpawnNpcs()
    {
        foreach (var npcPatrolPoint in _npcIdPatrols)
        {
            var startingPoints = npcPatrolPoint.Value;

            // If NPC has only one patrol point, create a second point 1 unit away in random direction
            if (startingPoints.Count == 1)
            {
                var originalPoint = startingPoints[0];
                var randomAngle = Random.Range(0f, 2f * Mathf.PI);
                var offset = new Vector2(Mathf.Cos(randomAngle), Mathf.Sin(randomAngle));
                var secondPoint = originalPoint + offset;
                startingPoints.Add(secondPoint);
            }
            var selectedStartingPointId = Random.Range(0, startingPoints.Count);
            var selectedStartingPoint = startingPoints[selectedStartingPointId];

            var npcPrefab = npcPrefabs[Random.Range(0, npcPrefabs.Count)];
            var npcInstance = Instantiate(npcPrefab, selectedStartingPoint, Quaternion.identity, npcParent);
            npcInstance.id = npcPatrolPoint.Key;
            var npcName = Prompts.PromptParams.npcNames[npcInstance.id % PromptParams.namesCount];
            var npcPrompt = Prompts.PromptParams.npcPrompts[npcInstance.id % PromptParams.namesCount];
            var voiceID = Prompts.PromptParams.voiceIDs[npcInstance.id % PromptParams.namesCount];
            npcInstance.GetComponent<NpcChatController>().SetUserParameters(
                npcName,
                npcPrompt,
                voiceID
            );
            npcs.Add(npcInstance);
            //set patrol points
            var npcController = npcInstance.GetComponent<NpcController>();
            npcController.patrolPoints = npcPatrolPoint.Value.ConvertAll(point => new Vector3(point.x, point.y , 0)).ToArray();
            npcController.PatrolIndex = (selectedStartingPointId + 1) % startingPoints.Count;
        }
    }

    public void SpawnCameraSensor(Vector2 position, Vector2 wallDirection)
    {
        var spawnPosition = new Vector3(position.x, position.y, 0);
        var cameraInstance = Instantiate(cameraSensorPrefab, spawnPosition, Quaternion.identity);
        cameraInstance.SetPosAndWallRot(spawnPosition, wallDirection);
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