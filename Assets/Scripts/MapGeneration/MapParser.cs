using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Minimap;
using ObstaclePlacement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Utils;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace MapGeneration
{
    
    public class MapParser : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private Tilemap wallTilemap;
        [SerializeField] private Tilemap floorTilemap;
        [SerializeField] private Tilemap winZoneTilemap;
        [SerializeField] private MapTileSet tileset;
        
        // Legend: # wall | space room-floor | . corridor | O obstacle | C camera | H hide | S start | T target | a-z NPC ids
        public static char WALL = '#';
        public static char CORRIDOR = '.';
        public static char FLOOR = ' ';
        public static char EXIT = 'T';
        public static char START = 'S';
        public static char OBSTACLE =  'O';
        public static char CAMERA = 'C';
        public static string NPCPATTERN = "^[a-z]$";
        
        private const int Width = Consts.MapWidth;
        private const int Height = Consts.MapHeight;
        private readonly Color _wallColor = new Color(163 / 255f, 110 / 255f, 52 / 255f);
        private readonly Color _floorColor = new Color(232 / 255f, 202 / 255f, 153 / 255f);
        private bool _testFlag = false;



        public void ParseMap(string msg)
        {
            
            //open sample_map.txt
            // var lines = 
            var lines = msg;
            // var decodedLines = DecompressRle(lines, Height, Width).Split('\n');
            var decodedLines = lines.Split('\n').Select(s => s.ToCharArray()).ToArray();
            //create a new tilemap with the given width and height
            wallTilemap.ClearAllTiles();
            floorTilemap.ClearAllTiles();
            winZoneTilemap.ClearAllTiles();
            
            //tilemap is "scale" times the size of the map
            var scale = Consts.MapScale;
            var map = new char[scale * Width][];
            for (var index = 0; index < scale * Width; index++) map[index] = new char[scale * Height];
            var spawnPoints = new List<Vector2>();
            
            //run 1: fix camera position
            for (var y = 0; y < Height; y++)
            {
                var linesArray = decodedLines[Height - y - 1];
                for (var x = 0; x < Width; x++)
                {
                    if (linesArray[x] == CAMERA)
                    {
                        //Check if three sides are walls, if so, change to wall, put camera on open side
                        var checkWallDirections = new[] {Vector2.right, Vector2.up, Vector2.down, Vector2.left};
                        var emptySide = Vector2.zero;
                        var wallCount = 0;
                        foreach (var direction in checkWallDirections)
                        {
                            var checkPos = new Vector2Int(x, y) + Vector2Int.RoundToInt(direction);
                            if (decodedLines[Height - checkPos.y - 1][checkPos.x] == WALL)
                            {
                                wallCount++;
                            }
                            else
                            {
                                emptySide = direction;
                            }
                        }
                        if (wallCount == 3)
                        {
                            linesArray[x] = WALL;
                            var emptyPosCheck = new Vector2Int(x, y) + Vector2Int.RoundToInt(emptySide);
                            decodedLines[Height - emptyPosCheck.y - 1][emptyPosCheck.x] = CAMERA;
                            break;
                        }
                    }
                }
            }
            
            for (var y = 0; y < Height; y++)
            {
                var linesArray = decodedLines[Height - y - 1];
                for (var x = 0; x < Width; x++)
                {
                    for (var i = scale * x ; i < scale * (x + 1); i++)
                    {
                        for (var j = scale * y; j < scale * (y + 1); j++)
                        {
                            map[i][j] = linesArray[x];
                        }
                    }
                }
            }
            
            var minimapTexture = new Texture2D(Width, Height);
            for (var x = -scale; x <= scale * Width + scale - 1; x++)
            {
                for (var y = -scale; y <= scale * Height + scale - 1; y++)
                {
                    if (x < 0 || y < 0 || x >= scale * Width || y >= scale * Height)
                    {
                        wallTilemap.SetTile(new Vector3Int(x, y, 0), tileset.wallTile);
                    }
                    else if (map[x][y] == WALL)
                    {
                        wallTilemap.SetTile(new Vector3Int(x, y, 0), tileset.wallTile);
                        if (x % scale == 0 && y % scale == 0)
                            minimapTexture.SetPixel(x/scale, y/scale, _wallColor);
                    }
                    else if (map[x][y] == FLOOR)
                    {
                        floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                        if (x % scale == 0 && y % scale == 0)
                            minimapTexture.SetPixel(x/scale, y/scale, _floorColor);
                    }
                    else if (map[x][y] == CORRIDOR)
                    {
                        floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                        if (x % scale == 0 && y % scale == 0)
                            minimapTexture.SetPixel(x/scale, y/scale, _floorColor);
                    } else if (map[x][y] == OBSTACLE)
                    {
                        floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                        if (x % scale == 0 && y % scale == 0)
                            minimapTexture.SetPixel(x/scale, y/scale, _floorColor);
                    } else if (map[x][y] == CAMERA)
                    {
                        floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                        if (x % scale == 0 && y % scale == 0)
                            minimapTexture.SetPixel(x/scale, y/scale, _floorColor);
                        if (x % scale == 0 && y % scale == 0 && GameManager.Instance)
                        {
                            //Check which wall is closest
                            var checkWallDirections = new[] {scale * Vector2.right, scale * Vector2.up, Vector2.down, Vector2.left};
                            var cameraPositions = new[] {new Vector2(scale, scale / 2f), new Vector2(scale/2f, scale), new Vector2(scale / 2f, 0), new Vector2(0, scale / 2f)};
                            var closestWallDir = Vector2.zero;
                            var selectedCameraPos = Vector2.zero;
                            foreach (var direction in checkWallDirections)
                            {
                                var checkPos = new Vector2Int(x, y) + Vector2Int.RoundToInt(direction);
                                if (map[checkPos.x][checkPos.y] == WALL)
                                {
                                    //place camera facing that wall
                                    closestWallDir = direction;
                                    selectedCameraPos = cameraPositions[System.Array.IndexOf(checkWallDirections, direction)];
                                    break;
                                }
                            }
                            GameManager.Instance.SpawnCameraSensor(new Vector2(x, y) + selectedCameraPos, closestWallDir);

                        }
                    }
                    else if (map[x][y] == START)
                    {
                        floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                        if (x % scale == 0 && y % scale == 0)
                            minimapTexture.SetPixel(x/scale, y/scale, _floorColor);
                        if (x % scale == 0 && y % scale == 0 && GameManager.Instance)
                            GameManager.Instance.SetPlayerSpawnPoint(new Vector2(x, y));
                    } else if (Regex.IsMatch(map[x][y].ToString(), NPCPATTERN))
                    {
                        floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                        if (x % scale == 0 && y % scale == 0)
                            minimapTexture.SetPixel(x/scale, y/scale, _floorColor);

                        if (x % scale == 0 && y % scale == 0 && GameManager.Instance)
                            GameManager.Instance.AddNpcPatrolPoint(new Vector2Int(x, y), map[x][y] - 'a');
                    } else if (map[x][y] == EXIT)
                    {
                        if (x % scale == 0 && y % scale == 0)
                            minimapTexture.SetPixel(x/scale, y/scale, _floorColor);
                        if (x % scale == 0 && y % scale == 0)
                            winZoneTilemap.SetTile(new Vector3Int(x, y, 0), tileset.stairs);
                        else
                            floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                    }
                    else
                    {
                        if (x % scale == 0 && y % scale == 0)
                            minimapTexture.SetPixel(x/scale, y/scale, _floorColor);
                        floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                    }
                }
            }
            if (ObstaclePlacer.Instance) ObstaclePlacer.Instance.GenerateFromCharMap(map);
            minimapTexture.Apply();
            minimapTexture.filterMode = FilterMode.Point;
            MiniMapController.Instance?.SetMinimapTexture(minimapTexture);
        }
    }



#if UNITY_EDITOR
[CustomEditor(typeof(MapParser))]
public class MapParserEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var mapParser = (MapParser)target;

        if (GUILayout.Button("Parse Map"))
        {
            var generatedMap = MapGenerator.Generate(Random.Range(0,10000));
            mapParser.ParseMap(generatedMap.ToAscii());
        }
    }
}
#endif
}