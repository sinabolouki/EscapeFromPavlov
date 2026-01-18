using UnityEngine;
using UnityEngine.Tilemaps;

namespace MapGeneration
{
    [CreateAssetMenu(fileName = "MapTileSet", menuName = "Map Tile set", order = 0)]
    public class MapTileSet : ScriptableObject
    {
        public RuleTile wallTile;
        public Tile floor;
        
    }
}