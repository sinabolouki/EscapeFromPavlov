using System;
using System.Collections.Generic;
using MapGeneration;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ObstaclePlacement
{
    public class ObstaclePlacer : MonoBehaviour
    {
        [SerializeField] private Transform obstacleParent;
        [SerializeField] private List<ObstacleContainer> obstacles = new();
        [SerializeField] private float cellSize = 1f;

        #region Singleton

        public static ObstaclePlacer Instance;

        private void Awake()
        {
            if (Instance) return;
            Instance = this;
        }

        #endregion  



        /// <summary>
        ///     Call this with your map. 'O' means "obstacle cell".
        ///     Greedily places the biggest obstacles first; ties are randomized.
        /// </summary>
        public void GenerateFromCharMap(char[][] map)
        {
            var width = map.Length;
            var height = map[0].Length;

            // Sort by area descending so we can stop early once we found max area candidates.
            obstacles.Sort((a, b) =>
            {
                var areaA = a.width * a.height;
                var areaB = b.width * b.height;
                return areaB.CompareTo(areaA);
            });

            var used = new bool[width, height];

            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                if (used[x, y]) continue;
                if (map[x][y] != MapParser.OBSTACLE) continue;

                if (TryPickBestRandomAt(map, used, x, y, out var picked))
                {
                    Place(picked.def, x, y, picked.w, picked.h, picked.rotated);
                    MarkUsed(used, x, y, picked.w, picked.h);
                }
                else
                {
                    Debug.LogWarning($"No obstacle fits at cell ({x},{y}). Add a 1x1 obstacle?");
                }
            }
        }

        private bool TryPickBestRandomAt(
            char[][] map,
            bool[,] used,
            int anchorX,
            int anchorY,
            out Candidate picked)
        {
            picked = default;

            var mapW = map.Length;
            var mapH = map[0].Length;

            // Collect all candidates with maximal area that fit.
            List<Candidate> best = null;
            var bestArea = -1;

            foreach (var def in obstacles)
            {
                if (def == null) continue;

                // Because obstacles are sorted by area desc:
                // once we already have bestArea and current area < bestArea, we can stop.
                var baseArea = def.width * def.height;
                if (bestArea != -1 && baseArea < bestArea)
                    break;

                // Try default orientation
                TryAddCandidateIfFits(def, def.width, def.height, false);

                // Try rotated 90°
                if (def.allowRotate90 && def.width != def.height)
                    TryAddCandidateIfFits(def, def.height, def.width, true);

                void TryAddCandidateIfFits(ObstacleContainer d, int w, int h, bool rotated)
                {
                    var area = w * h;

                    // If we've already found bestArea, only consider same-area candidates.
                    if (bestArea != -1 && area < bestArea) return;

                    if (!Fits(map, used, anchorX, anchorY, w, h, mapW, mapH)) return;

                    if (area > bestArea)
                    {
                        bestArea = area;
                        best = new List<Candidate>(4);
                    }

                    best.Add(new Candidate
                    {
                        def = d,
                        w = w,
                        h = h,
                        rotated = rotated,
                        area = area
                    });
                }
            }

            if (best == null || best.Count == 0)
                return false;

            picked = best[Random.Range(0, best.Count)];
            return true;
        }

        private bool Fits(
            char[][] map,
            bool[,] used,
            int x0,
            int y0,
            int w,
            int h,
            int mapW,
            int mapH)
        {
            if (x0 + w > mapW) return false;
            if (y0 + h > mapH) return false;

            for (var y = y0; y < y0 + h; y++)
            for (var x = x0; x < x0 + w; x++)
            {
                if (used[x, y]) return false;
                if (map[x][y] != MapParser.OBSTACLE) return false;
            }

            return true;
        }

        private void MarkUsed(bool[,] used, int x0, int y0, int w, int h)
        {
            for (var y = y0; y < y0 + h; y++)
            for (var x = x0; x < x0 + w; x++)
                used[x, y] = true;
        }

        private void Place(ObstacleContainer def, int anchorX, int anchorY, int w, int h, bool rotated)
        {
            // Place at center of footprint (assumes prefab pivot is centered).
            var centerCell = new Vector2(anchorX + w * 0.5f, anchorY + h * 0.5f);
            var worldPos = centerCell * cellSize;

            var rot = rotated ? Quaternion.Euler(0, 0, 90f) : Quaternion.identity;

            Instantiate(def, new Vector3(worldPos.x, worldPos.y, 0f), rot, obstacleParent);
        }

        [Serializable]
        private struct Candidate
        {
            public ObstacleContainer def;
            public int w;
            public int h;
            public bool rotated;
            public int area;
        }
    }
}