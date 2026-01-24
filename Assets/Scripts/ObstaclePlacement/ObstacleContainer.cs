using UnityEngine;

namespace ObstaclePlacement
{
    public class ObstacleContainer : MonoBehaviour
    {
        [Min(1)] public int width = 1;   // footprint in cells (x)
        [Min(1)] public int height = 1;  // footprint in cells (y)

        [Tooltip("If true, also consider width/height swapped (90° rotation).")]
        public bool allowRotate90 = true;
        
    }
}