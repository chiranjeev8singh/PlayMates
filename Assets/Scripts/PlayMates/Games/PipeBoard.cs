using System.Collections.Generic;

namespace PlayMates
{
    /// <summary>
    /// The rules of one Pipe Twist board, in plain C# (no Unity), so it can be tested and later synced.
    /// A grid of pipe pieces, row 0 at the top. Water comes in from the tap above the top-left cell and
    /// must reach the bucket under the bottom-right cell. Each piece is a set of openings (N, E, S, W)
    /// that one tap turns a quarter turn clockwise.
    /// The board is built from a random path first (so it can always be solved), then every tile is
    /// given a random turn. The same seed always makes the same board.
    /// </summary>
    public class PipeBoard
    {
        public const int N = 1, E = 2, S = 4, W = 8;
        /// <summary>Piece shapes at no turns: a straight (N-S), an elbow (N-E) and a tee (N-E-S).</summary>
        public const int Straight = N | S, Elbow = N | E, Tee = N | E | S;

        public readonly int Cols, Rows;
        /// <summary>Each cell's piece at no turns (one of <see cref="Straight"/>, <see cref="Elbow"/>, <see cref="Tee"/>).</summary>
        public readonly int[] Shape;
        /// <summary>Each cell's quarter turns clockwise, 0..3. The only thing a player changes.</summary>
        public readonly int[] Turns;
        /// <summary>The openings each cell of the built path needs (0 for cells off the path).</summary>
        public readonly int[] Need;
        /// <summary>The seed the board was built from (all a remote phone would need to rebuild it).</summary>
        public readonly int Seed;

        public int Count => Cols * Rows;
        /// <summary>The cell under the tap (top-left) and the cell over the bucket (bottom-right).</summary>
        public int Start => 0;
        public int End => Count - 1;

        PipeBoard(int seed, int cols, int rows)
        {
            Seed = seed;
            Cols = cols;
            Rows = rows;
            Shape = new int[cols * rows];
            Turns = new int[cols * rows];
            Need = new int[cols * rows];
        }

        /// <summary>A copy that turns independently (each player gets their own).</summary>
        public PipeBoard Clone()
        {
            var b = new PipeBoard(Seed, Cols, Rows);
            System.Array.Copy(Shape, b.Shape, Count);
            System.Array.Copy(Turns, b.Turns, Count);
            System.Array.Copy(Need, b.Need, Count);
            return b;
        }

        /// <summary>Openings <paramref name="mask"/> turned <paramref name="turns"/> quarter turns clockwise (N→E→S→W).</summary>
        public static int Rotate(int mask, int turns)
        {
            turns &= 3;
            for (int k = 0; k < turns; k++) mask = ((mask << 1) | (mask >> 3)) & 15;
            return mask;
        }

        public static int Opposite(int dir) => Rotate(dir, 2);

        /// <summary>The openings of a cell as it is turned now.</summary>
        public int Openings(int cell) => Rotate(Shape[cell], Turns[cell]);

        /// <summary>One tap: a quarter turn clockwise.</summary>
        public void Turn(int cell) => Turns[cell] = (Turns[cell] + 1) & 3;

        /// <summary>True if this cell is part of the path the board was built from.</summary>
        public bool OnPath(int cell) => Need[cell] != 0;

        /// <summary>A path cell turned so it has every opening the built path needs.</summary>
        public bool RightWay(int cell) => (Openings(cell) & Need[cell]) == Need[cell];

        /// <summary>The neighbouring cell through side <paramref name="dir"/>, or -1 off the board.</summary>
        public int Neighbour(int cell, int dir)
        {
            int c = cell % Cols, r = cell / Cols;
            switch (dir)
            {
                case N: return r > 0 ? cell - Cols : -1;
                case S: return r < Rows - 1 ? cell + Cols : -1;
                case E: return c < Cols - 1 ? cell + 1 : -1;
                default: return c > 0 ? cell - 1 : -1;
            }
        }

        static readonly int[] Dirs = { N, E, S, W };

        /// <summary>True when water can run from the tap to the bucket.</summary>
        public bool Connected => FlowPath() != null;

        /// <summary>The cells the water runs through, tap to bucket (shortest way), or null if it can't get there.</summary>
        public List<int> FlowPath()
        {
            if ((Openings(Start) & N) == 0) return null;
            var from = new int[Count];
            for (int i = 0; i < Count; i++) from[i] = -2;
            var queue = new Queue<int>();
            queue.Enqueue(Start);
            from[Start] = -1;
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                int open = Openings(cur);
                if (cur == End && (open & S) != 0)
                {
                    var path = new List<int>();
                    for (int at = cur; at >= 0; at = from[at]) path.Add(at);
                    path.Reverse();
                    return path;
                }
                foreach (int d in Dirs)
                {
                    if ((open & d) == 0) continue;
                    int nb = Neighbour(cur, d);
                    if (nb < 0 || from[nb] != -2 || (Openings(nb) & Opposite(d)) == 0) continue;
                    from[nb] = cur;
                    queue.Enqueue(nb);
                }
            }
            return null;
        }

        /// <summary>
        /// A new scrambled board. <paramref name="tees"/> (PRO) mixes tee pieces in, on and off the path.
        /// The path from the tap to the bucket is a random walk that leans towards the bucket, so it bends
        /// a few times without filling the whole grid.
        /// </summary>
        public static PipeBoard Generate(int seed, int cols, int rows, bool tees)
        {
            var rnd = new System.Random(seed);
            var b = new PipeBoard(seed, cols, rows);
            var path = RandomPath(rnd, cols, rows);
            // Openings each path cell needs: back to where the water came from, on to where it goes.
            for (int k = 0; k < path.Count; k++)
            {
                int cell = path[k];
                int need = k == 0 ? N : DirTo(b, cell, path[k - 1]);
                need |= k == path.Count - 1 ? S : DirTo(b, cell, path[k + 1]);
                b.Need[cell] = need;
            }
            for (int cell = 0; cell < b.Count; cell++)
            {
                int need = b.Need[cell];
                if (need != 0)
                {
                    bool straight = need == (N | S) || need == (E | W);
                    // PRO: now and then a path piece is a tee. A tee has three of the four sides open, so
                    // some turn of it always covers the two openings the path needs.
                    b.Shape[cell] = tees && rnd.NextDouble() < 0.25 ? Tee : straight ? Straight : Elbow;
                }
                else
                {
                    double roll = rnd.NextDouble();
                    b.Shape[cell] = tees && roll < 0.3 ? Tee : roll < 0.62 ? Elbow : Straight;
                }
                b.Turns[cell] = rnd.Next(4);
            }
            // Never hand out a board that is already joined up: keep turning path pieces until it isn't.
            int guard = 0;
            while (b.Connected && guard++ < 64)
            {
                int cell = path[rnd.Next(path.Count)];
                b.Turn(cell);
            }
            return b;
        }

        /// <summary>The side of <paramref name="cell"/> that faces its neighbour <paramref name="other"/>.</summary>
        static int DirTo(PipeBoard b, int cell, int other)
        {
            foreach (int d in Dirs)
                if (b.Neighbour(cell, d) == other) return d;
            return 0;
        }

        /// <summary>A self-avoiding walk from the top-left cell to the bottom-right one.</summary>
        static List<int> RandomPath(System.Random rnd, int cols, int rows)
        {
            int count = cols * rows, end = count - 1;
            // Ask for a little wandering on bigger boards so the shortest staircase isn't the answer every time.
            int want = cols + rows - 1 + (count >= 12 ? 2 : 0);
            List<int> best = null;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                var path = new List<int> { 0 };
                var seen = new bool[count];
                seen[0] = true;
                if (Walk(rnd, cols, rows, path, seen, end) && (best == null || path.Count > best.Count))
                {
                    best = new List<int>(path);
                    if (best.Count >= want) break;
                }
            }
            return best;
        }

        /// <summary>Depth-first walk with shuffled steps that lean towards the bucket.</summary>
        static bool Walk(System.Random rnd, int cols, int rows, List<int> path, bool[] seen, int end)
        {
            int cur = path[path.Count - 1];
            if (cur == end) return true;
            int c = cur % cols, r = cur / cols;
            var steps = new List<int>(4);
            if (r > 0) steps.Add(cur - cols);
            if (r < rows - 1) steps.Add(cur + cols);
            if (c > 0) steps.Add(cur - 1);
            if (c < cols - 1) steps.Add(cur + 1);
            // Random order, then a stable nudge: steps towards the bucket (down or right) usually come first.
            var keys = new double[steps.Count];
            for (int k = 0; k < steps.Count; k++)
            {
                int s = steps[k];
                bool toward = s == cur + cols || s == cur + 1;
                keys[k] = rnd.NextDouble() + (toward ? 0.45 : 0);
            }
            for (int a = 0; a < steps.Count; a++)
                for (int z = a + 1; z < steps.Count; z++)
                    if (keys[z] > keys[a])
                    {
                        (keys[a], keys[z]) = (keys[z], keys[a]);
                        (steps[a], steps[z]) = (steps[z], steps[a]);
                    }
            foreach (int s in steps)
            {
                if (seen[s]) continue;
                seen[s] = true;
                path.Add(s);
                if (Walk(rnd, cols, rows, path, seen, end)) return true;
                path.RemoveAt(path.Count - 1);
                // Left marked as seen: a dead end stays a dead end, so the walk never re-explores it.
            }
            return false;
        }
    }
}
