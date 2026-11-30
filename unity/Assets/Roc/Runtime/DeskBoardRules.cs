using System;
using System.Collections.Generic;
using System.Linq;

namespace Roc
{
    [Serializable]
    public sealed class DeskBoardState
    {
        public long seed;
        public int[] faces;
        public bool[] removed;
        public List<int> tray = new List<int>();
        public List<int> reserve = new List<int>();
        public int matches;
        public int investigationMatches;
        public int lastPick = -1;
        public int lastReserveIndex = -1;
        public bool removeUsed;
        public bool undoUsed;
        public bool shuffleUsed;
        public DeskBoardStatus status;
    }

    public enum DeskBoardStatus { Playing, Failed, Cleared }
    public enum DeskBoardTool { Remove, Undo, Shuffle }
    public enum DeskTileRegion { Center, Buffer, Left, Right }

    public readonly struct DeskTilePosition
    {
        public readonly double X, Y;
        public readonly int Z;
        public readonly DeskTileRegion Region;
        public DeskTilePosition(double x, double y, int z, DeskTileRegion region)
        {
            X = x;
            Y = y;
            Z = z;
            Region = region;
        }
    }

    public static class DeskBoardRules
    {
        public const double LogicalWidth = 12.4;
        public const double LogicalHeight = 7.5;
        public const int Capacity = 7;
        const double Epsilon = 0.00000001;

        public static readonly string[] FaceIds = {
            "cash", "coin", "lens", "phone", "folder", "ledger", "shield", "letter",
            "stock", "bond", "bank", "contract", "abacus", "stamp"
        };
        public static readonly string[] FaceLabels = {
            "钞票", "金币", "调查", "电话", "档案", "账本", "风控", "函件",
            "股票", "债券", "银行", "合约", "算盘", "印章"
        };
        public static readonly DeskTilePosition[] Positions = BuildGeometry();
        public static readonly int[] LayerOrder = Enumerable.Range(0, Positions.Length)
            .OrderBy(id => Positions[id].Z).ToArray();
        static readonly int[][] Covering = BuildEdges(false);
        static readonly int[][] Releasing = BuildEdges(true);

        struct RandomSequence
        {
            uint value;
            public RandomSequence(uint seed) { value = seed; }
            public double Next()
            {
                unchecked
                {
                    value += 0x6D2B79F5u;
                    uint n = value;
                    n = (n ^ (n >> 15)) * (n | 1);
                    n ^= n + (n ^ (n >> 7)) * (n | 61);
                    return (n ^ (n >> 14)) / 4294967296.0;
                }
            }
        }

        static DeskTilePosition[] BuildGeometry()
        {
            var result = new List<DeskTilePosition>(240);
            int[][] layers = {
                new[] { 6, 6, 6, 6, 6 }, new[] { 6, 6, 6, 6, 6 },
                new[] { 4, 6, 6, 4, 4 }, new[] { 4, 6, 6, 4, 4 }, new[] { 4, 6, 4, 6, 4 },
                new[] { 4, 6, 4, 4 }, new[] { 4, 4, 6, 4 }, new[] { 4, 4, 4 }
            };
            for (var depth = 0; depth < layers.Length; depth++)
            {
                var layer = layers[depth];
                for (var row = 0; row < layer.Length; row++)
                {
                    var width = layer[row];
                    for (var col = 0; col < width; col++)
                    {
                        double x = 3.05 + (6 - width) / 2.0 + col + (depth % 2 == 1 ? 0.4 : 0);
                        double y = 0.2 + (5 - layer.Length) / 2.0 + row + (depth % 3) * 0.1;
                        result.Add(new DeskTilePosition(x, y, depth, DeskTileRegion.Center));
                    }
                }
            }

            for (var col = 0; col < 6; col++)
                result.Add(new DeskTilePosition(3.25 + col, 6.2, 0, DeskTileRegion.Buffer));
            foreach (var region in new[] { DeskTileRegion.Left, DeskTileRegion.Right })
            {
                for (var depth = 0; depth < 27; depth++)
                {
                    double x = region == DeskTileRegion.Left ? 0.55 + depth * 0.018 : 10.8 - depth * 0.018;
                    result.Add(new DeskTilePosition(x, 1.6 + depth * 0.075, depth, region));
                }
            }
            return result.ToArray();
        }

        static bool Overlaps(DeskTilePosition lower, DeskTilePosition upper)
        {
            return upper.Z > lower.Z &&
                upper.X < lower.X + 1 - Epsilon && upper.X + 1 > lower.X + Epsilon &&
                upper.Y < lower.Y + 1 - Epsilon && upper.Y + 1 > lower.Y + Epsilon;
        }

        static int[][] BuildEdges(bool reverse)
        {
            var size = Positions.Length;
            var edges = new List<int>[size];
            for (var id = 0; id < size; id++) edges[id] = new List<int>();
            for (var lower = 0; lower < size; lower++)
            for (var upper = 0; upper < size; upper++)
            {
                if (!Overlaps(Positions[lower], Positions[upper])) continue;
                if (reverse) edges[upper].Add(lower);
                else edges[lower].Add(upper);
            }
            return edges.Select(edge => edge.ToArray()).ToArray();
        }

        static int CountForFace(int id) => id == 8 || id == 10 ? 30 : 15;
        public static bool IsInvestigationFace(int id) => id >= 2 && id <= 5;

        static int[] RemovalOrder(ref RandomSequence random)
        {
            int[] blockers = Covering.Select(links => links.Length).ToArray();
            var available = Enumerable.Range(0, Positions.Length).Where(i => blockers[i] == 0).ToList();
            var result = new List<int>(Positions.Length);
            while (available.Count > 0)
            {
                int index = (int)(random.Next() * available.Count);
                int id = available[index];
                available.RemoveAt(index);
                result.Add(id);
                foreach (int lower in Releasing[id])
                    if (--blockers[lower] == 0) available.Add(lower);
            }
            return result.ToArray();
        }

        struct PressureChoice
        {
            public int Id;
            public double Weight;
            public bool Avoid;
        }

        static bool HoldsPairAfter(int[] held, int selected, bool ignoreSelected)
        {
            for (var i = 0; i < held.Length; i++)
            {
                if (i == selected && ignoreSelected) continue;
                var count = i == selected ? (held[i] + 1) % 3 : held[i];
                if (count == 2) return true;
            }
            return false;
        }

        static int[] PressureSequence(ref RandomSequence random)
        {
            var remaining = Enumerable.Range(0, FaceIds.Length).Select(CountForFace).ToArray();
            var held = new int[FaceIds.Length];
            var result = new int[Positions.Length];
            var candidates = new List<PressureChoice>(FaceIds.Length);
            var occupied = 0;
            for (var position = 0; position < result.Length; position++)
            {
                candidates.Clear();
                for (var face = 0; face < remaining.Length; face++)
                {
                    if (remaining[face] == 0) continue;
                    int current = held[face];
                    int next = current == 2 ? occupied - 2 : occupied + 1;
                    if (next >= Capacity || next == 6 && !HoldsPairAfter(held, face, false)) continue;
                    if (position < 5 && current != 0 || position == 5 && current != 1 || position == 6 && current != 2) continue;
                    double weight = current == 0 ? (occupied < 5 ? 8 : 0.5) :
                        current == 1 ? 2.5 : occupied >= 5 ? 12 : 0.6;
                    bool avoid = position >= 2 && result[position - 1] == face && result[position - 2] == face;
                    avoid |= current == 1 && next == 6 && result[position - 1] == face && !HoldsPairAfter(held, face, true);
                    candidates.Add(new PressureChoice { Id = face, Weight = weight * remaining[face], Avoid = avoid });
                }
                if (candidates.Count == 0) return null;
                if (candidates.Any(item => !item.Avoid)) candidates.RemoveAll(item => item.Avoid);
                double point = random.Next() * candidates.Sum(item => item.Weight);
                int chosen = candidates[candidates.Count - 1].Id;
                foreach (var option in candidates)
                {
                    point -= option.Weight;
                    if (point >= 0) continue;
                    chosen = option.Id;
                    break;
                }
                occupied += held[chosen] == 2 ? -2 : 1;
                held[chosen] = (held[chosen] + 1) % 3;
                remaining[chosen]--;
                result[position] = chosen;
            }
            return occupied == 0 ? result : null;
        }

        public static DeskBoardState Create(uint seed, out int[] solution)
        {
            var random = new RandomSequence(seed);
            solution = RemovalOrder(ref random);
            var sequence = PressureSequence(ref random);
            for (var attempt = 0; sequence == null && attempt < 8; attempt++)
                sequence = PressureSequence(ref random);
            if (sequence == null)
            {
                var groups = new List<int>();
                for (var face = 0; face < FaceIds.Length; face++)
                    for (var count = 0; count < CountForFace(face) / 3; count++) groups.Add(face);
                Shuffle(groups, ref random);
                sequence = groups.SelectMany(face => new[] { face, face, face }).ToArray();
            }
            var state = new DeskBoardState {
                seed = seed, faces = new int[Positions.Length], removed = new bool[Positions.Length]
            };
            for (var i = 0; i < solution.Length; i++)
                state.faces[solution[i]] = sequence[i];
            return state;
        }

        static void Shuffle<T>(IList<T> values, ref RandomSequence random)
        {
            for (int i = values.Count - 1; i > 0; i--)
            {
                int j = (int)(random.Next() * (i + 1));
                T value = values[i];
                values[i] = values[j];
                values[j] = value;
            }
        }

        public static bool CanPick(DeskBoardState board, int id)
        {
            if (board.status != DeskBoardStatus.Playing || id < 0 || id >= Positions.Length || board.removed[id])
                return false;
            foreach (int blocker in Covering[id])
                if (!board.removed[blocker]) return false;
            return true;
        }

        public static bool Pick(DeskBoardState board, int id)
        {
            if (!CanPick(board, id)) return false;
            board.removed[id] = true;
            AddToTray(board, id, -1);
            return true;
        }

        public static bool Recall(DeskBoardState board, int id)
        {
            int index = board.reserve.IndexOf(id);
            if (board.status != DeskBoardStatus.Playing || index < 0) return false;
            board.reserve.RemoveAt(index);
            AddToTray(board, id, index);
            return true;
        }

        static void AddToTray(DeskBoardState board, int id, int reserveIndex)
        {
            board.tray.Add(id);
            int face = board.faces[id];
            bool matched = board.tray.Count(candidate => board.faces[candidate] == face) == 3;
            if (matched)
            {
                board.tray.RemoveAll(candidate => board.faces[candidate] == face);
                board.matches++;
                if (IsInvestigationFace(face)) board.investigationMatches++;
            }

            if (board.tray.Count >= Capacity) board.status = DeskBoardStatus.Failed;
            else if (board.tray.Count == 0 && board.reserve.Count == 0 && Array.TrueForAll(board.removed, removed => removed))
                board.status = DeskBoardStatus.Cleared;
            board.lastPick = matched || board.status != DeskBoardStatus.Playing ? -1 : id;
            board.lastReserveIndex = board.lastPick < 0 ? -1 : reserveIndex;
        }

        public static bool CanUse(DeskBoardState board, DeskBoardTool tool)
        {
            if (board.status != DeskBoardStatus.Playing) return false;
            switch (tool)
            {
                case DeskBoardTool.Remove: return !board.removeUsed && board.tray.Count != 0 && board.reserve.Count == 0;
                case DeskBoardTool.Undo: return !board.undoUsed && board.lastPick >= 0 && board.tray.Count != 0 && board.tray[board.tray.Count - 1] == board.lastPick;
                case DeskBoardTool.Shuffle:
                    if (board.shuffleUsed) return false;
                    int face = -1;
                    for (var i = 0; i < Positions.Length; i++)
                    {
                        if (board.removed[i]) continue;
                        if (face != -1 && face != board.faces[i]) return true;
                        face = board.faces[i];
                    }
                    return false;
                default: return false;
            }
        }

        public static bool Use(DeskBoardState board, DeskBoardTool tool)
        {
            if (!CanUse(board, tool)) return false;
            switch (tool)
            {
                case DeskBoardTool.Remove:
                    int count = Math.Min(3, board.tray.Count);
                    board.reserve.AddRange(board.tray.GetRange(0, count));
                    board.tray.RemoveRange(0, count);
                    board.removeUsed = true;
                    if (board.reserve.Contains(board.lastPick)) ResetPick(board);
                    break;
                case DeskBoardTool.Undo:
                    if (board.lastReserveIndex < 0) board.removed[board.lastPick] = false;
                    else board.reserve.Insert(Math.Min(board.lastReserveIndex, board.reserve.Count), board.lastPick);
                    board.tray.RemoveAt(board.tray.Count - 1);
                    ResetPick(board);
                    board.undoUsed = true;
                    break;
                case DeskBoardTool.Shuffle:
                    var available = Enumerable.Range(0, Positions.Length).Where(id => !board.removed[id]).ToArray();
                    var faces = available.Select(id => board.faces[id]).ToArray();
                    var random = new RandomSequence(unchecked((uint)board.seed ^ 0xA4F316D7u ^
                        (uint)board.matches * 0x9E3779B1u));
                    Shuffle(faces, ref random);
                    if (faces.SequenceEqual(available.Select(id => board.faces[id])))
                    {
                        int other = Array.FindIndex(faces, face => face != faces[0]);
                        int first = faces[0];
                        faces[0] = faces[other];
                        faces[other] = first;
                    }
                    for (var i = 0; i < available.Length; i++) board.faces[available[i]] = faces[i];
                    board.shuffleUsed = true;
                    break;
            }
            return true;
        }

        static void ResetPick(DeskBoardState board)
        {
            board.lastPick = -1;
            board.lastReserveIndex = -1;
        }

        public static bool Valid(DeskBoardState board)
        {
            if (board == null || board.seed < 0 || board.seed > uint.MaxValue ||
                board.faces == null || board.faces.Length != Positions.Length ||
                board.removed == null || board.removed.Length != Positions.Length ||
                board.tray == null || board.tray.Count > Capacity || board.reserve == null ||
                board.reserve.Count > 3 || board.reserve.Count > 0 && !board.removeUsed)
                return false;
            var live = new HashSet<int>();
            foreach (int id in board.tray.Concat(board.reserve))
                if (id < 0 || id >= Positions.Length || !board.removed[id] || !live.Add(id)) return false;
            var inventory = new int[FaceIds.Length];
            var matched = new int[FaceIds.Length];
            var inTray = new int[FaceIds.Length];
            for (var i = 0; i < Positions.Length; i++)
            {
                int face = board.faces[i];
                if (face < 0 || face >= inventory.Length) return false;
                inventory[face]++;
                if (board.removed[i] && !live.Contains(i)) matched[face]++;
            }
            foreach (int entry in board.tray)
                if (++inTray[board.faces[entry]] > 2) return false;
            for (var face = 0; face < inventory.Length; face++)
                if (inventory[face] != CountForFace(face) || matched[face] % 3 != 0) return false;
            bool cleared = Array.TrueForAll(board.removed, taken => taken) && live.Count == 0;
            var expected = cleared ? DeskBoardStatus.Cleared :
                board.tray.Count >= Capacity ? DeskBoardStatus.Failed : DeskBoardStatus.Playing;
            if (board.status != expected || board.matches != matched.Sum() / 3 ||
                board.investigationMatches != matched.Where((count, face) => IsInvestigationFace(face)).Sum() / 3)
                return false;
            return board.lastPick == -1 ||
                board.status == DeskBoardStatus.Playing && board.tray.Count != 0 &&
                board.tray[board.tray.Count - 1] == board.lastPick && board.lastReserveIndex >= -1 &&
                board.lastReserveIndex <= board.reserve.Count;
        }
    }
}

