using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using DefaultNamespace;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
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
        // [SerializeField] private Transform propsParent;
        [SerializeField] private MapTileSet tileset;
        
        // [Header("Map Generation Sets")]
        // [SerializeField] private Tileset tileset;
        // [SerializeField] private PropSet props;
        
        // [Header("Minimap")]
        // [SerializeField] private MiniMapController miniMapController;
        // Legend: # wall | space room-floor | . corridor | O obstacle | C camera | H hide | S start | T target | a-z NPC ids
        public static char WALL = '#';
        public static char CORRIDOR = '.';
        public static char FLOOR = ' ';
        public static char EXIT = 'T';
        public static char START = 'S';
        public static char OBSTACLE =  'O';
        public static char CAMERA = 'C';
        public static string NPCPATTERN = "^[a-z]$";
        
        private const int Width = 80;
        private const int Height = 34;
        private readonly Color _wallColor = new Color(163 / 255f, 110 / 255f, 52 / 255f);
        private readonly Color _floorColor = new Color(232 / 255f, 202 / 255f, 153 / 255f);
        private bool _testFlag = false;

        // TODO: update only for test, so delete it
        private void Update()
        {
            if (_testFlag)
            {
                _testFlag = true;
                StreamReader sr = new StreamReader("D:\\Project\\Game\\Unity\\HeavenOrHell\\heaven-or-heal-client\\Assets\\Scripts\\sample_map.txt");
                String msg = sr.ReadToEnd();
                sr.Close();
                ParseMap(msg);
            }
        }

        public void ParseMap(string msg)
        {
            
            //open sample_map.txt
            // var lines = 
            var lines = msg;
            // var decodedLines = DecompressRle(lines, Height, Width).Split('\n');
            var decodedLines = lines.Split('\n');
            //create a new tilemap with the given width and height
            wallTilemap.ClearAllTiles();
            floorTilemap.ClearAllTiles();
            
            //tilemap is three times the size of the map
            var map = new char[3 * Width][];
            for (var index = 0; index < 3 * Width; index++) map[index] = new char[3 * Height];
            var spawnPoints = new List<Vector2>();
            var scale = Consts.MapScale;
            for (var y = 0; y < Height; y++)
            {
                var linesArray = decodedLines[y];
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
                        // if (x % 3 == 0 && y % 3 == 0)
                        //     minimapTexture.SetPixel(x / 3, y / 3, _wallColor);
                    }
                    else if (map[x][y] == FLOOR)
                    {
                        floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                        // if (x % 3 == 0 && y % 3 == 0)
                        //     minimapTexture.SetPixel(x / 3, y / 3, _floorColor);
                    }
                    else if (map[x][y] == CORRIDOR)
                    {
                        floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                    } else if (map[x][y] == OBSTACLE)
                    {
                        floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                        //TODO: we have to somehow choose an obstacle to place based on size of the area
                    } else if (map[x][y] == CAMERA)
                    {
                        floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                        //TODO: place camera (connected to a wall?)
                    }
                    else if (map[x][y] == START)
                    {
                        floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                        //TODO: place player
                        
                        // if (x % 3 == 0 && y % 3 == 0)
                        //     minimapTexture.SetPixel(x / 3, y / 3, _floorColor);
                    } else if (Regex.IsMatch(map[x][y].ToString(), NPCPATTERN))
                    {
                        floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                        //TODO: place NPC with id map[x][y]
                    }
                    
                    else
                    {
                        floorTilemap.SetTile(new Vector3Int(x, y, 0), tileset.floor);
                        // if (x % 3 == 0 && y % 3 == 0)
                            // minimapTexture.SetPixel(x / 3, y / 3, _floorColor);
                    }
                }
            }
            
        }


        private static string DecompressRle(string input, int height = 31, int width = 31)
        {
            var output = new StringBuilder();
            var pattern = @"(\d+)(\#|\.|E|C|S|\$|R)|(\n)|(\#|\.|E|C|S|\$|R)(\n)";
            

            foreach (Match match in Regex.Matches(input, pattern))
                if (match.Groups[1].Success && match.Groups[2].Success)
                {
                    // Repeated character
                    var count = int.Parse(match.Groups[1].Value);
                    var ch = match.Groups[2].Value[0];
                    output.Append(new string(ch, count));
                }
                else if (match.Groups[3].Success)
                {
                    // Newline
                    output.Append('\n');
                } else if (match.Groups[4].Success && match.Groups[5].Success)
                {
                    // Single character followed by newline
                    output.Append(match.Groups[4].Value[0]);
                    output.Append('\n');
                }

            return output.ToString();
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

        if (GUILayout.Button("Parse Map")) mapParser.ParseMap(File.ReadAllText("Assets/Scripts/MapGeneration/map-sample.txt"));
    }
}
#endif
}