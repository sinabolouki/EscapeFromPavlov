using System;
using System.Collections.Generic;
using Random = UnityEngine.Random;

namespace MapGeneration
{
    public static class MapGenerator
    {
        // ================= CONFIG =================
        public const int SEED = 11;
        public const int W = 80, H = 34;

        const int BSP_MIN_LEAF_W = 8, BSP_MIN_LEAF_H = 6;
        const int BSP_MAX_DEPTH = 7;
        const double BSP_STOP_PROB_BASE = 0.02;

        const int ROOM_MIN_W = 5, ROOM_MIN_H = 4;
        const int ROOM_MAX_W = 14, ROOM_MAX_H = 9;
        const int ROOM_MARGIN = 1;

        const int EXTRA_EDGES = 7;

        const int CROSSOVER_D_MIN = 7, CROSSOVER_D_MAX = 12;
        const int CROSSOVER_JITTER = 2;

        const double ROOM_OBSTACLE_DENSITY = 0.10;
        const double CORRIDOR_OBSTACLE_DENSITY = 0.00; // kept for parity

        const string ID_CHARS = "abcdefghijklmnopqrstuvwxyz";
        const int PATROL_NPCS_PER_CHANNEL = 7;
        const int EXTRA_GUARDS = 2;

        const int CAMERA_COUNT = 6;
        static readonly int[] CAM_FOV_OPTIONS = { 60, 75, 90 };
        static readonly int[] CAM_RANGE_OPTIONS = { 10, 12, 14, 16 };
        static readonly int[] CAM_SCAN_SWEEP_OPTIONS = { 0, 30, 45, 60 };
        const int CAM_SCAN_SAMPLES = 9;

        const int NPC_FOV_DEG = 150;
        const int NPC_RANGE = 11;
        const double NPC_WEIGHT = 2.6;
        const int NPC_TIME_SAMPLES = 6;

        const double CAM_WEIGHT = 3.2;
        const double EXTREME_THREAT_T = 6.0;

        const int WARDROBES_PER_CLUSTER = 1;
        const int MAX_WARD_DIST_TO_CLUSTER = 6;

        const double DIFF_W_AVG = 1.0;
        const double DIFF_W_P95 = 0.8;
        const double DIFF_W_EXTREME_RATIO = 30.0;
        const double DIFF_W_NPC = 2.0;
        const double DIFF_W_CAM = 2.5;

        public const char WALL = '#';
        public const char ROOM_FLOOR = ' ';
        public const char CORR_FLOOR = '.';
        public const char OBST = 'O';
        public const char CAM = 'C';
        public const char HIDE = 'H';
        public const char START = 'S';
        public const char TARGET = 'T';

        // ================= OUTPUT TYPES =================
        public struct Point : IEquatable<Point>
        {
            public int X, Y;
            public Point(int x, int y) { X = x; Y = y; }
            public bool Equals(Point other) { return X == other.X && Y == other.Y; }
            public override bool Equals(object obj) { return obj is Point && Equals((Point)obj); }
            public override int GetHashCode() { unchecked { return (X * 397) ^ Y; } }
            public override string ToString() { return "(" + X + "," + Y + ")"; }
        }

        public struct Rect
        {
            public int X, Y, W, H;
            public Rect(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
            public int Cx { get { return X + W / 2; } }
            public int Cy { get { return Y + H / 2; } }
            public bool Contains(int px, int py)
            {
                return (X <= px && px < X + W && Y <= py && py < Y + H);
            }
        }

        public enum ChannelLabel : byte { None = 0, A = 1, B = 2, Div = 3 }

        public class Npc
        {
            public string Type; // "patrol" or "guard"
            public char Id;
            public Point Start;
            public List<Point> Waypoints = new List<Point>();
            public ChannelLabel Channel;
        }

        public class Camera
        {
            public Point Pos;
            public char Facing; // 'N','E','S','W'
            public int Fov;
            public int Range;
            public int ScanSweep;
        }

        public struct Difficulty
        {
            public double Avg, P95, ExtremeRatio, Score;
        }

        public class GeneratedMap
        {
            public char[,] Geom;
            public List<Rect> Rooms;
            public List<Npc> Npcs;
            public List<Camera> Cameras;
            public double[,] Threat;
            public Difficulty Diff;

            public string ToAscii()
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder(H * (W + 1));
                for (int y = 0; y < H; y++)
                {
                    for (int x = 0; x < W; x++) sb.Append(Geom[y, x]);
                    sb.Append('\n');
                }
                return sb.ToString();
            }
        }

        // ================= PUBLIC API =================
        public static GeneratedMap Generate(int seed = SEED)
        {
            // Save/restore Unity's global RNG state so other gameplay randomness isn't affected.
            Random.State old = Random.state;
            Random.InitState(seed);

            try
            {
                return GenerateInternal();
            }
            finally
            {
                Random.state = old;
            }
        }

        // ================= RNG HELPERS (Unity Random) =================
        static double NextDouble01() { return (double)Random.value; }

        // inclusive randint(a,b) like Python
        static int RandIntInclusive(int a, int b)
        {
            if (a > b) { int t = a; a = b; b = t; }
            // Unity int Range is [min, maxExclusive)
            return Random.Range(a, b + 1);
        }

        static T Choice<T>(List<T> items)
        {
            if (items == null || items.Count == 0) throw new Exception("Choice from empty list");
            return items[Random.Range(0, items.Count)];
        }

        static int Choice(int[] items)
        {
            if (items == null || items.Length == 0) throw new Exception("Choice from empty array");
            return items[Random.Range(0, items.Length)];
        }

        static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        static List<T> Sample<T>(List<T> population, int k)
        {
            if (k < 0 || k > population.Count) throw new ArgumentOutOfRangeException("k");
            // Small/simple: copy + shuffle + take
            List<T> tmp = new List<T>(population);
            Shuffle(tmp);
            List<T> outList = new List<T>(k);
            for (int i = 0; i < k; i++) outList.Add(tmp[i]);
            return outList;
        }

        // ================= GEOMETRY HELPERS =================
        static bool InBounds(int x, int y) { return (0 <= x && x < W && 0 <= y && y < H); }

        static readonly int[] N4DX = { 1, -1, 0, 0 };
        static readonly int[] N4DY = { 0, 0, 1, -1 };

        static double StopProb(int depth, int area)
        {
            double p = BSP_STOP_PROB_BASE + 0.045 * depth + Math.Max(0.0, (800.0 - area) / 12000.0);
            if (p < 0.0) p = 0.0;
            if (p > 0.30) p = 0.30;
            return p;
        }

        // ================= BSP =================
        class BSPNode
        {
            public Rect Rect;
            public int Depth;
            public BSPNode Left;
            public BSPNode Right;
            public BSPNode(Rect r, int d) { Rect = r; Depth = d; }
        }

        static void BspSplit(BSPNode node)
        {
            Rect r = node.Rect;

            if (r.W < 2 * BSP_MIN_LEAF_W || r.H < 2 * BSP_MIN_LEAF_H) return;
            if (node.Depth >= BSP_MAX_DEPTH) return;
            if (NextDouble01() < StopProb(node.Depth, r.W * r.H)) return;

            bool vertical;
            double ratioWH = (double)r.W / (double)r.H;
            double ratioHW = (double)r.H / (double)r.W;

            if (ratioWH > 1.25) vertical = true;
            else if (ratioHW > 1.25) vertical = false;
            else vertical = NextDouble01() < 0.5;

            if (vertical)
            {
                int lo = (int)(r.W * 0.35);
                int hi = (int)(r.W * 0.65);
                int split = RandIntInclusive(lo, hi);
                if (split < BSP_MIN_LEAF_W || (r.W - split) < BSP_MIN_LEAF_W) return;

                Rect leftRect = new Rect(r.X, r.Y, split, r.H);
                Rect rightRect = new Rect(r.X + split, r.Y, r.W - split, r.H);

                node.Left = new BSPNode(leftRect, node.Depth + 1);
                node.Right = new BSPNode(rightRect, node.Depth + 1);
            }
            else
            {
                int lo = (int)(r.H * 0.35);
                int hi = (int)(r.H * 0.65);
                int split = RandIntInclusive(lo, hi);
                if (split < BSP_MIN_LEAF_H || (r.H - split) < BSP_MIN_LEAF_H) return;

                Rect leftRect = new Rect(r.X, r.Y, r.W, split);
                Rect rightRect = new Rect(r.X, r.Y + split, r.W, r.H - split);

                node.Left = new BSPNode(leftRect, node.Depth + 1);
                node.Right = new BSPNode(rightRect, node.Depth + 1);
            }

            BspSplit(node.Left);
            BspSplit(node.Right);
        }

        static void CollectLeaves(BSPNode node, List<BSPNode> outLeaves)
        {
            if (node.Left == null && node.Right == null)
            {
                outLeaves.Add(node);
                return;
            }
            if (node.Left != null) CollectLeaves(node.Left, outLeaves);
            if (node.Right != null) CollectLeaves(node.Right, outLeaves);
        }

        static void CollectInternal(BSPNode node, List<BSPNode> outInternal)
        {
            if (node.Left != null && node.Right != null)
            {
                outInternal.Add(node);
                CollectInternal(node.Left, outInternal);
                CollectInternal(node.Right, outInternal);
            }
        }

        // ================= A* (custom heap) =================
        struct HeapNode
        {
            public Point P;
            public double G;
            public double F;
            public long Tie;
            public HeapNode(Point p, double g, double f, long tie) { P = p; G = g; F = f; Tie = tie; }
        }

        class MinHeap
        {
            private readonly List<HeapNode> _a = new List<HeapNode>();

            static bool Less(HeapNode x, HeapNode y)
            {
                if (x.F < y.F) return true;
                if (x.F > y.F) return false;
                if (x.G < y.G) return true;
                if (x.G > y.G) return false;
                return x.Tie < y.Tie;
            }

            public int Count { get { return _a.Count; } }

            public void Push(HeapNode n)
            {
                _a.Add(n);
                int i = _a.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (!Less(_a[i], _a[p])) break;
                    HeapNode tmp = _a[i]; _a[i] = _a[p]; _a[p] = tmp;
                    i = p;
                }
            }

            public HeapNode Pop()
            {
                int n = _a.Count;
                HeapNode root = _a[0];
                HeapNode last = _a[n - 1];
                _a.RemoveAt(n - 1);
                if (_a.Count == 0) return root;

                _a[0] = last;
                int i = 0;
                while (true)
                {
                    int l = 2 * i + 1;
                    int r = 2 * i + 2;
                    int smallest = i;

                    if (l < _a.Count && Less(_a[l], _a[smallest])) smallest = l;
                    if (r < _a.Count && Less(_a[r], _a[smallest])) smallest = r;
                    if (smallest == i) break;

                    HeapNode tmp = _a[i]; _a[i] = _a[smallest]; _a[smallest] = tmp;
                    i = smallest;
                }
                return root;
            }
        }

        delegate double? CostFn(int x, int y);

        static List<Point> AStar(Point start, Point goal, CostFn costFn)
        {
            int gx = goal.X, gy = goal.Y;

            MinHeap open = new MinHeap();
            Dictionary<Point, double> bestG = new Dictionary<Point, double>();
            Dictionary<Point, Point> cameFrom = new Dictionary<Point, Point>();
            HashSet<Point> closed = new HashSet<Point>();

            long tie = 0;

            double h0 = Math.Abs(start.X - gx) + Math.Abs(start.Y - gy);
            open.Push(new HeapNode(start, 0.0, h0, tie++));
            bestG[start] = 0.0;

            while (open.Count > 0)
            {
                HeapNode cur = open.Pop();
                if (closed.Contains(cur.P)) continue;
                closed.Add(cur.P);

                if (cur.P.Equals(goal))
                {
                    // reconstruct
                    List<Point> path = new List<Point>();
                    Point p = goal;
                    path.Add(p);
                    while (!p.Equals(start))
                    {
                        p = cameFrom[p];
                        path.Add(p);
                    }
                    path.Reverse();
                    return path;
                }

                for (int k = 0; k < 4; k++)
                {
                    int nx = cur.P.X + N4DX[k];
                    int ny = cur.P.Y + N4DY[k];
                    if (!InBounds(nx, ny)) continue;

                    double? c = costFn(nx, ny);
                    if (!c.HasValue) continue;

                    Point nb = new Point(nx, ny);
                    double ng = cur.G + c.Value;

                    double old;
                    if (bestG.TryGetValue(nb, out old) && ng >= old) continue;

                    bestG[nb] = ng;
                    cameFrom[nb] = cur.P;

                    double h = Math.Abs(nx - gx) + Math.Abs(ny - gy);
                    double f = ng + h;
                    open.Push(new HeapNode(nb, ng, f, tie++));
                }
            }

            return null;
        }

        // ================= LOS + THREAT =================
        static IEnumerable<Point> Bresenham(int x0, int y0, int x1, int y1)
        {
            int dx = Math.Abs(x1 - x0);
            int dy = -Math.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1;
            int sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;

            int x = x0, y = y0;
            while (true)
            {
                yield return new Point(x, y);
                if (x == x1 && y == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x += sx; }
                if (e2 <= dx) { err += dx; y += sy; }
            }
        }

        static bool HasLos(char[,] geom, int x0, int y0, int x1, int y1)
        {
            bool first = true;
            foreach (Point p in Bresenham(x0, y0, x1, y1))
            {
                if (first) { first = false; continue; }
                if (geom[p.Y, p.X] == WALL) return false;
            }
            return true;
        }

        static double AngleDeg(int dx, int dy) { return (180.0 / Math.PI) * Math.Atan2(dy, dx); }

        static double NormAngle(double a)
        {
            while (a <= -180) a += 360;
            while (a > 180) a -= 360;
            return a;
        }

        static double Falloff(double dist) { return 1.0 / (1.0 + 0.09 * dist); }

        struct LosTile
        {
            public int X, Y;
            public double Dist;
            public double Af;
            public LosTile(int x, int y, double dist, double af) { X = x; Y = y; Dist = dist; Af = af; }
        }

        static List<LosTile> LosConeTiles(char[,] geom, Point origin, double facingDeg, double fovDeg, int maxRange)
        {
            int ox = origin.X, oy = origin.Y;
            List<LosTile> tiles = new List<LosTile>();
            int r = maxRange;

            int yMin = Math.Max(0, oy - r);
            int yMax = Math.Min(H - 1, oy + r);
            int xMin = Math.Max(0, ox - r);
            int xMax = Math.Min(W - 1, ox + r);

            double half = fovDeg / 2.0;

            for (int y = yMin; y <= yMax; y++)
            {
                for (int x = xMin; x <= xMax; x++)
                {
                    if (x == ox && y == oy) continue;
                    if (geom[y, x] == WALL) continue;

                    int dx = x - ox;
                    int dy = y - oy;
                    double dist = Math.Sqrt(dx * dx + dy * dy);
                    if (dist > r + 0.001) continue;

                    double ang = NormAngle(AngleDeg(dx, dy) - facingDeg);
                    if (Math.Abs(ang) <= half && HasLos(geom, ox, oy, x, y))
                    {
                        double af = 1.0 - 0.35 * (Math.Abs(ang) / half);
                        tiles.Add(new LosTile(x, y, dist, af));
                    }
                }
            }
            return tiles;
        }

        // ================= ROOMS / LAYERS =================
        static Rect SampleRoomInside(Rect leaf)
        {
            int maxw = Math.Min(ROOM_MAX_W, leaf.W - 2 * ROOM_MARGIN);
            int maxh = Math.Min(ROOM_MAX_H, leaf.H - 2 * ROOM_MARGIN);

            if (maxw < ROOM_MIN_W || maxh < ROOM_MIN_H)
            {
                int rw = Math.Max(3, leaf.W - 2);
                int rh = Math.Max(3, leaf.H - 2);
                return new Rect(leaf.X + 1, leaf.Y + 1, rw, rh);
            }

            int rw2 = RandIntInclusive(ROOM_MIN_W, maxw);
            int rh2 = RandIntInclusive(ROOM_MIN_H, maxh);
            int rx = RandIntInclusive(leaf.X + ROOM_MARGIN, leaf.X + leaf.W - rw2 - ROOM_MARGIN);
            int ry = RandIntInclusive(leaf.Y + ROOM_MARGIN, leaf.Y + leaf.H - rh2 - ROOM_MARGIN);
            return new Rect(rx, ry, rw2, rh2);
        }

        static void CarveRoom(char[,] geom, Rect room)
        {
            for (int y = room.Y; y < room.Y + room.H; y++)
            {
                for (int x = room.X; x < room.X + room.W; x++)
                {
                    if (0 < x && x < W - 1 && 0 < y && y < H - 1)
                        geom[y, x] = ROOM_FLOOR;
                }
            }
        }

        static int[,] ComputeRoomLayer(char[,] geom, List<Rect> rooms)
        {
            int[,] layer = new int[H, W];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                layer[y, x] = -1;

            for (int i = 0; i < rooms.Count; i++)
            {
                Rect r = rooms[i];
                for (int y = r.Y; y < r.Y + r.H; y++)
                for (int x = r.X; x < r.X + r.W; x++)
                    if (geom[y, x] != WALL)
                        layer[y, x] = i;
            }
            return layer;
        }

        // ================= CORRIDORS =================
        static double? CorridorCostFn(char[,] geom, int[,] roomLayer, int x, int y)
        {
            char c = geom[y, x];
            if (c == OBST) return null;

            double baseCost = 1.0;
            if (c == WALL) baseCost += 1.5;
            if (roomLayer[y, x] != -1) baseCost += 1.6;
            return baseCost;
        }

        static void CarveTwinCorridor(char[,] geom, ChannelLabel[,] channel, List<Point> centerPath)
        {
            for (int i = 0; i < centerPath.Count; i++)
            {
                int x = centerPath[i].X;
                int y = centerPath[i].Y;

                int dx, dy;
                if (i < centerPath.Count - 1)
                {
                    int nx = centerPath[i + 1].X;
                    int ny = centerPath[i + 1].Y;
                    dx = nx - x; dy = ny - y;
                }
                else if (i > 0)
                {
                    int px = centerPath[i - 1].X;
                    int py = centerPath[i - 1].Y;
                    dx = x - px; dy = y - py;
                }
                else { dx = 1; dy = 0; }

                // normal to direction (dx,dy)
                int npx = -dy;
                int npy = dx;

                int ax = x + npx, ay = y + npy;
                int bx = x - npx, by = y - npy;

                channel[y, x] = ChannelLabel.Div;
                geom[y, x] = WALL; // divider wall

                if (InBounds(ax, ay))
                {
                    if (geom[ay, ax] == WALL) geom[ay, ax] = CORR_FLOOR;
                    channel[ay, ax] = ChannelLabel.A;
                }

                if (InBounds(bx, by))
                {
                    if (geom[by, bx] == WALL) geom[by, bx] = CORR_FLOOR;
                    channel[by, bx] = ChannelLabel.B;
                }
            }
        }

        static void PunchCrossovers(char[,] geom, ChannelLabel[,] channel, List<Point> centerPath)
        {
            int d = 0;
            int nextAt = RandIntInclusive(CROSSOVER_D_MIN, CROSSOVER_D_MAX);

            for (int i = 0; i < centerPath.Count; i++)
            {
                if (i == 0) continue;
                d++;

                if (d >= nextAt)
                {
                    int j = RandIntInclusive(-CROSSOVER_JITTER, CROSSOVER_JITTER);
                    int idx = i + j;
                    if (idx < 0) idx = 0;
                    if (idx >= centerPath.Count) idx = centerPath.Count - 1;

                    int cx = centerPath[idx].X;
                    int cy = centerPath[idx].Y;

                    geom[cy, cx] = CORR_FLOOR;
                    if (channel[cy, cx] == ChannelLabel.Div)
                        channel[cy, cx] = ChannelLabel.None;

                    d = 0;
                    nextAt = RandIntInclusive(CROSSOVER_D_MIN, CROSSOVER_D_MAX);
                }
            }
        }

        // ================= CONNECTIVITY =================
        static bool ConnectedAllWalkable(char[,] geom)
        {
            List<Point> walk = new List<Point>(W * H);
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (geom[y, x] != WALL)
                    walk.Add(new Point(x, y));

            if (walk.Count == 0) return true;

            Queue<Point> q = new Queue<Point>();
            HashSet<Point> seen = new HashSet<Point>();

            Point start = walk[0];
            q.Enqueue(start);
            seen.Add(start);

            while (q.Count > 0)
            {
                Point p = q.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    int nx = p.X + N4DX[k];
                    int ny = p.Y + N4DY[k];
                    if (!InBounds(nx, ny)) continue;
                    if (geom[ny, nx] == WALL) continue;

                    Point nb = new Point(nx, ny);
                    if (seen.Contains(nb)) continue;

                    seen.Add(nb);
                    q.Enqueue(nb);
                }
            }

            return seen.Count == walk.Count;
        }

        // ================= OBSTACLES =================
        static void PlaceObstacles(char[,] geom)
        {
            List<Point> roomTiles = new List<Point>();
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (geom[y, x] == ROOM_FLOOR)
                    roomTiles.Add(new Point(x, y));

            Shuffle(roomTiles);

            int target = (int)(roomTiles.Count * ROOM_OBSTACLE_DENSITY);
            int placed = 0;

            for (int i = 0; i < roomTiles.Count && placed < target; i++)
            {
                Point p = roomTiles[i];
                geom[p.Y, p.X] = OBST;

                if (!ConnectedAllWalkable(geom))
                    geom[p.Y, p.X] = ROOM_FLOOR;
                else
                    placed++;
            }
        }

        // ================= START/TARGET =================
        static void PickFarthestRooms(List<Rect> rooms, out int bestI, out int bestJ)
        {
            bestI = 0; bestJ = 1;
            int bestD = -1;

            for (int i = 0; i < rooms.Count; i++)
            {
                for (int j = i + 1; j < rooms.Count; j++)
                {
                    int d = Math.Abs(rooms[i].Cx - rooms[j].Cx) + Math.Abs(rooms[i].Cy - rooms[j].Cy);
                    if (d > bestD) { bestD = d; bestI = i; bestJ = j; }
                }
            }
        }

        // ================= ENTITY PLACEMENT =================
        static bool SampleWallAdjacentToWalkable(char[,] geom, HashSet<Point> avoid, out int outX, out int outY, out char outFacing)
        {
            List<int> xs = new List<int>();
            List<int> ys = new List<int>();
            List<char> fs = new List<char>();

            for (int y = 1; y < H - 1; y++)
            {
                for (int x = 1; x < W - 1; x++)
                {
                    if (geom[y, x] != WALL) continue;
                    if (avoid.Contains(new Point(x, y))) continue;

                    // If adjacent to any walkable, this is a candidate.
                    // facing indicates which direction the camera faces (from wall into walkable)
                    // right neighbor walkable => facing W, left => facing E, down => N, up => S
                    if (geom[y, x + 1] != WALL) { xs.Add(x); ys.Add(y); fs.Add('W'); continue; }
                    if (geom[y, x - 1] != WALL) { xs.Add(x); ys.Add(y); fs.Add('E'); continue; }
                    if (geom[y + 1, x] != WALL) { xs.Add(x); ys.Add(y); fs.Add('N'); continue; }
                    if (geom[y - 1, x] != WALL) { xs.Add(x); ys.Add(y); fs.Add('S'); continue; }
                }
            }

            if (xs.Count == 0)
            {
                outX = outY = 0; outFacing = 'N';
                return false;
            }

            int idx = Random.Range(0, xs.Count);
            outX = xs[idx];
            outY = ys[idx];
            outFacing = fs[idx];
            return true;
        }

        static List<int> RoomsAdjacentToChannel(List<Rect> rooms, ChannelLabel[,] channel, ChannelLabel label)
        {
            List<int> adj = new List<int>();

            for (int i = 0; i < rooms.Count; i++)
            {
                Rect r = rooms[i];
                bool found = false;

                for (int y = r.Y; y < r.Y + r.H && !found; y++)
                for (int x = r.X; x < r.X + r.W; x++)
                    if (channel[y, x] == label) { found = true; break; }

                if (!found)
                {
                    for (int y = r.Y; y < r.Y + r.H && !found; y++)
                    {
                        for (int x = r.X; x < r.X + r.W && !found; x++)
                        {
                            for (int k = 0; k < 4; k++)
                            {
                                int nx = x + N4DX[k];
                                int ny = y + N4DY[k];
                                if (InBounds(nx, ny) && channel[ny, nx] == label) { found = true; break; }
                            }
                        }
                    }
                }

                if (found) adj.Add(i);
            }

            return adj;
        }

        static double? WalkableCost(char[,] geom, int x, int y)
        {
            char c = geom[y, x];
            if (c == WALL || c == OBST) return null;
            return 1.0;
        }

        static bool PickCrossoverTile(char[,] geom, ChannelLabel[,] channel, out Point p)
        {
            List<Point> cands = new List<Point>();
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (geom[y, x] != WALL && channel[y, x] == ChannelLabel.None)
                    cands.Add(new Point(x, y));

            if (cands.Count == 0) { p = new Point(0, 0); return false; }
            p = cands[Random.Range(0, cands.Count)];
            return true;
        }

        static Npc PlacePatrolNpc(
            char[,] geom,
            ChannelLabel[,] channel,
            List<Rect> rooms,
            HashSet<Point> occupied,
            char npcId,
            ChannelLabel ch,
            ChannelLabel other)
        {
            List<int> side1 = RoomsAdjacentToChannel(rooms, channel, ch);
            List<int> side2 = RoomsAdjacentToChannel(rooms, channel, other);
            if (side1.Count == 0 || side2.Count == 0) return null;

            List<Point> starts = new List<Point>();
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (geom[y, x] != WALL &&
                    channel[y, x] == ch &&
                    geom[y, x] != OBST &&
                    !occupied.Contains(new Point(x, y)))
                    starts.Add(new Point(x, y));

            if (starts.Count == 0) return null;
            Point start = starts[Random.Range(0, starts.Count)];

            Rect r1 = rooms[side1[Random.Range(0, side1.Count)]];
            Rect r2 = rooms[side2[Random.Range(0, side2.Count)]];
            Point wp1 = new Point(r1.Cx, r1.Cy);

            Point wp2;
            if (!PickCrossoverTile(geom, channel, out wp2)) wp2 = start;

            Point wp3 = new Point(r2.Cx, r2.Cy);

            // ensure waypoints are walkable
            Point[] wps = { wp1, wp2, wp3 };
            for (int i = 0; i < wps.Length; i++)
            {
                Point p = wps[i];
                if (geom[p.Y, p.X] == WALL) geom[p.Y, p.X] = ROOM_FLOOR;
                if (geom[p.Y, p.X] == OBST) geom[p.Y, p.X] = ROOM_FLOOR;
            }

            // verify reachability of route segments
            Point[] route = { start, wp1, wp2, wp3, start };
            for (int i = 0; i < route.Length - 1; i++)
            {
                CostFn cost = (x, y) => WalkableCost(geom, x, y);
                List<Point> path = AStar(route[i], route[i + 1], cost);
                if (path == null) return null;
            }

            // place NPC marker on start and waypoints (best-effort)
            geom[start.Y, start.X] = npcId;
            occupied.Add(start);

            for (int i = 0; i < wps.Length; i++)
            {
                Point p = wps[i];
                if (p.Equals(start)) continue;
                if (occupied.Contains(p)) continue;

                char c = geom[p.Y, p.X];
                if (c == ROOM_FLOOR || c == CORR_FLOOR)
                {
                    geom[p.Y, p.X] = npcId;
                    occupied.Add(p);
                }
            }

            Npc npc = new Npc();
            npc.Type = "patrol";
            npc.Id = npcId;
            npc.Start = start;
            npc.Waypoints.Add(wp1);
            npc.Waypoints.Add(wp2);
            npc.Waypoints.Add(wp3);
            npc.Channel = ch;
            return npc;
        }

        static Npc PlaceGuardNpc(char[,] geom, HashSet<Point> occupied, char npcId)
        {
            List<Point> cands = new List<Point>();
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                char c = geom[y, x];
                Point p = new Point(x, y);
                if ((c == ROOM_FLOOR || c == CORR_FLOOR) && !occupied.Contains(p))
                    cands.Add(p);
            }

            if (cands.Count == 0) return null;
            Point pos = cands[Random.Range(0, cands.Count)];
            geom[pos.Y, pos.X] = npcId;
            occupied.Add(pos);

            Npc npc = new Npc();
            npc.Type = "guard";
            npc.Id = npcId;
            npc.Start = pos;
            return npc;
        }

        // ================= THREAT =================
        static double[,] ComputeThreat(char[,] geom, List<Npc> npcs, List<Camera> cameras)
        {
            double[,] threat = new double[H, W];

            // NPC threat
            for (int iNpc = 0; iNpc < npcs.Count; iNpc++)
            {
                Npc npc = npcs[iNpc];

                if (npc.Type == "patrol")
                {
                    List<Point> pts = new List<Point>();
                    pts.Add(npc.Start);
                    for (int i = 0; i < npc.Waypoints.Count; i++) pts.Add(npc.Waypoints[i]);
                    pts.Add(npc.Start);

                    List<double> headings = new List<double>();
                    for (int i = 0; i < pts.Count - 1; i++)
                    {
                        Point a = pts[i];
                        Point b = pts[i + 1];
                        int dx = b.X - a.X;
                        int dy = b.Y - a.Y;
                        if (dx == 0 && dy == 0) continue;
                        headings.Add(AngleDeg(dx, dy));
                    }
                    if (headings.Count == 0) headings.Add(0.0);

                    // sample up to NPC_TIME_SAMPLES
                    if (headings.Count > NPC_TIME_SAMPLES)
                    {
                        // shuffle + take
                        List<double> tmp = new List<double>(headings);
                        Shuffle(tmp);
                        headings = new List<double>();
                        for (int j = 0; j < NPC_TIME_SAMPLES; j++) headings.Add(tmp[j]);
                    }

                    double wgt = NPC_WEIGHT / headings.Count;
                    for (int h = 0; h < headings.Count; h++)
                    {
                        List<LosTile> tiles = LosConeTiles(geom, npc.Start, headings[h], NPC_FOV_DEG, NPC_RANGE);
                        for (int t = 0; t < tiles.Count; t++)
                        {
                            LosTile lt = tiles[t];
                            threat[lt.Y, lt.X] += wgt * Falloff(lt.Dist) * lt.Af;
                        }
                    }
                }
                else
                {
                    double[] heads = { 0, 60, 120, 180, -120, -60 };
                    double wgt = NPC_WEIGHT / heads.Length;

                    for (int h = 0; h < heads.Length; h++)
                    {
                        List<LosTile> tiles = LosConeTiles(geom, npc.Start, heads[h], 120, NPC_RANGE);
                        for (int t = 0; t < tiles.Count; t++)
                        {
                            LosTile lt = tiles[t];
                            threat[lt.Y, lt.X] += wgt * Falloff(lt.Dist) * lt.Af;
                        }
                    }
                }
            }

            // Camera threat
            for (int iCam = 0; iCam < cameras.Count; iCam++)
            {
                Camera cam = cameras[iCam];

                double baseDeg;
                if (cam.Facing == 'N') baseDeg = -90;
                else if (cam.Facing == 'E') baseDeg = 0;
                else if (cam.Facing == 'S') baseDeg = 90;
                else if (cam.Facing == 'W') baseDeg = 180;
                else baseDeg = 0;

                List<double> headings = new List<double>();
                if (cam.ScanSweep == 0)
                {
                    headings.Add(baseDeg);
                }
                else
                {
                    for (int i = 0; i < CAM_SCAN_SAMPLES; i++)
                    {
                        double t = (double)i / (double)(CAM_SCAN_SAMPLES - 1);
                        double hd = baseDeg + (-cam.ScanSweep + (2.0 * cam.ScanSweep) * t);
                        headings.Add(hd);
                    }
                }

                double wgt = CAM_WEIGHT / headings.Count;
                for (int h = 0; h < headings.Count; h++)
                {
                    List<LosTile> tiles = LosConeTiles(geom, cam.Pos, headings[h], cam.Fov, cam.Range);
                    for (int t = 0; t < tiles.Count; t++)
                    {
                        LosTile lt = tiles[t];
                        threat[lt.Y, lt.X] += wgt * Falloff(lt.Dist) * lt.Af;
                    }
                }
            }

            return threat;
        }

        // ================= HIDES =================
        static void Components(List<Point> points, List<List<Point>> outComps)
        {
            HashSet<Point> pts = new HashSet<Point>(points);

            while (pts.Count > 0)
            {
                // get an arbitrary element
                Point st = default(Point);
                foreach (Point p in pts) { st = p; break; }

                pts.Remove(st);
                Queue<Point> q = new Queue<Point>();
                q.Enqueue(st);

                List<Point> comp = new List<Point>();
                comp.Add(st);

                while (q.Count > 0)
                {
                    Point p = q.Dequeue();
                    for (int k = 0; k < 4; k++)
                    {
                        Point nb = new Point(p.X + N4DX[k], p.Y + N4DY[k]);
                        if (pts.Remove(nb))
                        {
                            q.Enqueue(nb);
                            comp.Add(nb);
                        }
                    }
                }

                outComps.Add(comp);
            }
        }

        static void PlaceHides(char[,] geom, double[,] threat, HashSet<Point> occupied)
        {
            List<Point> extreme = new List<Point>();
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                char c = geom[y, x];
                if ((c == ROOM_FLOOR || c == CORR_FLOOR) &&
                    threat[y, x] >= EXTREME_THREAT_T &&
                    !occupied.Contains(new Point(x, y)))
                    extreme.Add(new Point(x, y));
            }

            if (extreme.Count == 0) return;

            List<List<Point>> comps = new List<List<Point>>();
            Components(extreme, comps);

            for (int ci = 0; ci < comps.Count; ci++)
            {
                List<Point> comp = comps[ci];
                HashSet<Point> compSet = new HashSet<Point>(comp);

                for (int k = 0; k < WARDROBES_PER_CLUSTER; k++)
                {
                    bool hasBest = false;
                    Point best = default(Point);
                    int bestD = int.MaxValue;

                    for (int i = 0; i < comp.Count; i++)
                    {
                        Point c = comp[i];
                        for (int dy = -MAX_WARD_DIST_TO_CLUSTER; dy <= MAX_WARD_DIST_TO_CLUSTER; dy++)
                        {
                            for (int dx = -MAX_WARD_DIST_TO_CLUSTER; dx <= MAX_WARD_DIST_TO_CLUSTER; dx++)
                            {
                                int x = c.X + dx;
                                int y = c.Y + dy;
                                if (!InBounds(x, y)) continue;

                                Point p = new Point(x, y);
                                if (occupied.Contains(p) || compSet.Contains(p)) continue;

                                char tile = geom[y, x];
                                if (tile != ROOM_FLOOR && tile != CORR_FLOOR) continue;

                                double t = threat[y, x];
                                if (t < 0.35 * EXTREME_THREAT_T || t > 0.95 * EXTREME_THREAT_T) continue;

                                int d = Math.Abs(dx) + Math.Abs(dy);
                                if (d < bestD)
                                {
                                    bestD = d;
                                    best = p;
                                    hasBest = true;
                                }
                            }
                        }
                    }

                    if (hasBest)
                    {
                        geom[best.Y, best.X] = HIDE;
                        occupied.Add(best);
                    }
                }
            }
        }

        // ================= DIFFICULTY =================
        static Difficulty DifficultyMetrics(char[,] geom, double[,] threat, List<Npc> npcs, List<Camera> cameras)
        {
            List<double> vals = new List<double>();
            int extreme = 0;
            int walk = 0;

            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                if (geom[y, x] == WALL) continue;
                walk++;
                double v = threat[y, x];
                vals.Add(v);
                if (v >= EXTREME_THREAT_T) extreme++;
            }

            vals.Sort();

            double sum = 0.0;
            for (int i = 0; i < vals.Count; i++) sum += vals[i];

            Difficulty d = new Difficulty();
            d.Avg = (vals.Count > 0) ? (sum / vals.Count) : 0.0;
            d.P95 = (vals.Count > 0) ? vals[(int)(0.95 * (vals.Count - 1))] : 0.0;
            d.ExtremeRatio = (double)extreme / Math.Max(1, walk);

            d.Score =
                DIFF_W_AVG * d.Avg +
                DIFF_W_P95 * d.P95 +
                DIFF_W_EXTREME_RATIO * d.ExtremeRatio +
                DIFF_W_NPC * npcs.Count +
                DIFF_W_CAM * cameras.Count;

            return d;
        }

        // ================= GENERATION =================
        struct Edge
        {
            public Point A, B;
            public Edge(Point a, Point b) { A = a; B = b; }
        }

        static GeneratedMap GenerateInternal()
        {
            char[,] geom = new char[H, W];
            ChannelLabel[,] channel = new ChannelLabel[H, W];

            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                geom[y, x] = WALL;
                channel[y, x] = ChannelLabel.None;
            }

            BSPNode root = new BSPNode(new Rect(0, 0, W, H), 0);
            BspSplit(root);

            List<BSPNode> leaves = new List<BSPNode>();
            CollectLeaves(root, leaves);

            List<Rect> rooms = new List<Rect>();
            for (int i = 0; i < leaves.Count; i++)
            {
                Rect room = SampleRoomInside(leaves[i].Rect);
                CarveRoom(geom, room);
                rooms.Add(room);
            }

            int[,] roomLayer = ComputeRoomLayer(geom, rooms);

            // Build edges from internal BSP nodes
            List<BSPNode> internals = new List<BSPNode>();
            CollectInternal(root, internals);

            List<Edge> edges = new List<Edge>();

            for (int ni = 0; ni < internals.Count; ni++)
            {
                BSPNode node = internals[ni];

                Rect rL = PickRepresentativeRoom(node.Left, rooms);
                Rect rR = PickRepresentativeRoom(node.Right, rooms);

                edges.Add(new Edge(new Point(rL.Cx, rL.Cy), new Point(rR.Cx, rR.Cy)));
            }

            // Extra random edges
            for (int i = 0; i < EXTRA_EDGES; i++)
            {
                if (rooms.Count < 2) break;
                int a = Random.Range(0, rooms.Count);
                int b = Random.Range(0, rooms.Count);
                while (b == a) b = Random.Range(0, rooms.Count);

                Rect ra = rooms[a];
                Rect rb = rooms[b];
                edges.Add(new Edge(new Point(ra.Cx, ra.Cy), new Point(rb.Cx, rb.Cy)));
            }

            // Carve corridors using A* (twin corridors)
            for (int i = 0; i < edges.Count; i++)
            {
                Edge e = edges[i];
                CostFn cost = (x, y) => CorridorCostFn(geom, roomLayer, x, y);
                List<Point> path = AStar(e.A, e.B, cost);
                if (path == null) continue;

                CarveTwinCorridor(geom, channel, path);
                PunchCrossovers(geom, channel, path);
            }

            // obstacles
            PlaceObstacles(geom);

            // place start/target
            if (rooms.Count >= 2)
            {
                int si, ti;
                PickFarthestRooms(rooms, out si, out ti);

                int sx = rooms[si].Cx, sy = rooms[si].Cy;
                int tx = rooms[ti].Cx, ty = rooms[ti].Cy;

                if (geom[sy, sx] == WALL || geom[sy, sx] == OBST) geom[sy, sx] = ROOM_FLOOR;
                if (geom[ty, tx] == WALL || geom[ty, tx] == OBST) geom[ty, tx] = ROOM_FLOOR;

                geom[sy, sx] = START;
                geom[ty, tx] = TARGET;
            }

            // occupied tracking
            HashSet<Point> occupied = new HashSet<Point>();
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (geom[y, x] == START || geom[y, x] == TARGET)
                    occupied.Add(new Point(x, y));

            // NPC placement
            List<Npc> npcs = new List<Npc>();
            int idIndex = 0;

            // channel A patrols
            int placed = 0, attempts = 0;
            while (placed < PATROL_NPCS_PER_CHANNEL && attempts < 250 && idIndex < ID_CHARS.Length)
            {
                attempts++;
                char npcId = ID_CHARS[idIndex++];
                Npc npc = PlacePatrolNpc(geom, channel, rooms, occupied, npcId, ChannelLabel.A, ChannelLabel.B);
                if (npc != null) { npcs.Add(npc); placed++; }
            }

            // channel B patrols
            placed = 0; attempts = 0;
            while (placed < PATROL_NPCS_PER_CHANNEL && attempts < 250 && idIndex < ID_CHARS.Length)
            {
                attempts++;
                char npcId = ID_CHARS[idIndex++];
                Npc npc = PlacePatrolNpc(geom, channel, rooms, occupied, npcId, ChannelLabel.B, ChannelLabel.A);
                if (npc != null) { npcs.Add(npc); placed++; }
            }

            // extra guards
            for (int k = 0; k < EXTRA_GUARDS && idIndex < ID_CHARS.Length; k++)
            {
                char npcId = ID_CHARS[idIndex++];
                Npc g = PlaceGuardNpc(geom, occupied, npcId);
                if (g != null) npcs.Add(g);
            }

            // Cameras
            List<Camera> cameras = new List<Camera>();
            for (int k = 0; k < CAMERA_COUNT; k++)
            {
                int wx, wy; char facing;
                if (!SampleWallAdjacentToWalkable(geom, occupied, out wx, out wy, out facing))
                    break;

                geom[wy, wx] = CAM;
                occupied.Add(new Point(wx, wy));

                Camera cam = new Camera();
                cam.Pos = new Point(wx, wy);
                cam.Facing = facing;
                cam.Fov = Choice(CAM_FOV_OPTIONS);
                cam.Range = Choice(CAM_RANGE_OPTIONS);
                cam.ScanSweep = Choice(CAM_SCAN_SWEEP_OPTIONS);
                cameras.Add(cam);
            }

            // Threat + hides + difficulty
            double[,] threat = ComputeThreat(geom, npcs, cameras);
            PlaceHides(geom, threat, occupied);
            Difficulty diff = DifficultyMetrics(geom, threat, npcs, cameras);

            GeneratedMap gm = new GeneratedMap();
            gm.Geom = geom;
            gm.Rooms = rooms;
            gm.Npcs = npcs;
            gm.Cameras = cameras;
            gm.Threat = threat;
            gm.Diff = diff;
            return gm;
        }

        static Rect PickRepresentativeRoom(BSPNode sub, List<Rect> rooms)
        {
            // pick a room whose center lies inside any leaf of 'sub'; fallback: nearest to sub center
            List<BSPNode> subLeaves = new List<BSPNode>();
            CollectLeaves(sub, subLeaves);

            List<Rect> candidates = new List<Rect>();
            for (int i = 0; i < rooms.Count; i++)
            {
                Rect r = rooms[i];
                bool ok = false;
                for (int j = 0; j < subLeaves.Count; j++)
                {
                    if (subLeaves[j].Rect.Contains(r.Cx, r.Cy)) { ok = true; break; }
                }
                if (ok) candidates.Add(r);
            }

            if (candidates.Count > 0)
                return candidates[Random.Range(0, candidates.Count)];

            int cx = sub.Rect.Cx, cy = sub.Rect.Cy;
            Rect best = rooms[0];
            int bestD = int.MaxValue;
            for (int i = 0; i < rooms.Count; i++)
            {
                Rect rr = rooms[i];
                int d = Math.Abs(rr.Cx - cx) + Math.Abs(rr.Cy - cy);
                if (d < bestD) { bestD = d; best = rr; }
            }
            return best;
        }
    }
}
