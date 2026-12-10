using System.Collections.Generic;

namespace PlayMates
{
    /// <summary>
    /// The rules of one Slide 8 board, in plain C# (no Unity), so it can be tested and later synced.
    /// Cells are numbered row by row from the top-left. Each tile's id is the cell it belongs in, and
    /// the gap is the last id (it belongs bottom-right). A scramble is made by sliding tiles from the
    /// solved board, so it can always be solved, and the same seed always gives the same scramble.
    /// </summary>
    public class SlideBoard
    {
        public readonly int Cols, Rows;
        /// <summary>The id at each cell. Ids are home cells; <see cref="GapId"/> is the gap.</summary>
        public readonly int[] Cells;
        /// <summary>The gap's cell, step by step through the scramble (start first). Undo it backwards to solve.</summary>
        public readonly int[] ScramblePath;

        public int Count => Cols * Rows;
        public int GapId => Count - 1;
        public int GapCell { get; private set; }

        SlideBoard(int cols, int rows, int[] path)
        {
            Cols = cols;
            Rows = rows;
            Cells = new int[cols * rows];
            for (int i = 0; i < Cells.Length; i++) Cells[i] = i;
            GapCell = Cells.Length - 1;
            ScramblePath = path ?? new int[0];
        }

        /// <summary>A copy that slides independently (each player gets their own).</summary>
        public SlideBoard Clone()
        {
            var b = new SlideBoard(Cols, Rows, ScramblePath);
            System.Array.Copy(Cells, b.Cells, Count);
            b.GapCell = GapCell;
            return b;
        }

        public bool Solved
        {
            get
            {
                for (int i = 0; i < Cells.Length; i++) if (Cells[i] != i) return false;
                return true;
            }
        }

        /// <summary>How many tiles (not counting the gap) sit in their own cell.</summary>
        public int InPlace
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Cells.Length; i++) if (Cells[i] == i && i != GapId) n++;
                return n;
            }
        }

        public bool Adjacent(int a, int b)
        {
            int ac = a % Cols, ar = a / Cols, bc = b % Cols, br = b / Cols;
            return (ac == bc && System.Math.Abs(ar - br) == 1) || (ar == br && System.Math.Abs(ac - bc) == 1);
        }

        /// <summary>One move: the tile at <paramref name="cell"/> (next to the gap) slides into it.</summary>
        public bool Step(int cell)
        {
            if (cell < 0 || cell >= Count || !Adjacent(cell, GapCell)) return false;
            Cells[GapCell] = Cells[cell];
            Cells[cell] = GapId;
            GapCell = cell;
            return true;
        }

        /// <summary>
        /// A tap on <paramref name="cell"/>: if it is in the gap's row or column, every tile between it and
        /// the gap slides one place towards the gap. Returns the moves made, nearest the gap first, as
        /// (tile id, from cell, to cell); empty if the tap can't slide anything.
        /// </summary>
        public List<(int tile, int from, int to)> Tap(int cell)
        {
            var moves = new List<(int, int, int)>();
            if (cell < 0 || cell >= Count || cell == GapCell) return moves;
            int cc = cell % Cols, cr = cell / Cols, gc = GapCell % Cols, gr = GapCell / Cols;
            if (cc != gc && cr != gr) return moves;
            int step = cc == gc ? (cr > gr ? Cols : -Cols) : (cc > gc ? 1 : -1);
            while (GapCell != cell)
            {
                int next = GapCell + step;
                int tile = Cells[next];
                moves.Add((tile, next, GapCell));
                Step(next);
            }
            return moves;
        }

        /// <summary>
        /// A scrambled board: <paramref name="moves"/> random slides from solved, never straight back,
        /// and never left solved.
        /// </summary>
        public static SlideBoard Scrambled(int seed, int cols, int rows, int moves)
        {
            var rnd = new System.Random(seed);
            var path = new List<int>();
            var b = new SlideBoard(cols, rows, null);
            path.Add(b.GapCell);
            var options = new List<int>(4);
            int prev = -1;
            for (int k = 0; k < moves || b.Solved || b.InPlace > b.Count - 3; k++)
            {
                if (k > moves + 200) break;   // can't happen on a real board; just never loop forever
                options.Clear();
                int g = b.GapCell, gc = g % cols, gr = g / cols;
                if (gr > 0) options.Add(g - cols);
                if (gr < rows - 1) options.Add(g + cols);
                if (gc > 0) options.Add(g - 1);
                if (gc < cols - 1) options.Add(g + 1);
                options.Remove(prev);
                int pick = options[rnd.Next(options.Count)];
                prev = g;
                b.Step(pick);
                path.Add(pick);
            }
            var done = new SlideBoard(cols, rows, path.ToArray());
            System.Array.Copy(b.Cells, done.Cells, b.Count);
            done.GapCell = b.GapCell;
            return done;
        }

        /// <summary>
        /// The classic parity test: can these cells be slid back to solved? (Every scramble made here
        /// can; this is how the tests prove it independently.)
        /// </summary>
        public static bool Solvable(int[] cells, int cols, int rows)
        {
            int gap = cells.Length - 1, inversions = 0, gapCell = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i] == gap) { gapCell = i; continue; }
                for (int j = i + 1; j < cells.Length; j++)
                    if (cells[j] != gap && cells[j] < cells[i]) inversions++;
            }
            if (cols % 2 == 1) return inversions % 2 == 0;
            int rowFromBottom = rows - gapCell / cols;   // 1 = bottom row
            return (inversions % 2 == 0) == (rowFromBottom % 2 == 1);
        }
    }
}
