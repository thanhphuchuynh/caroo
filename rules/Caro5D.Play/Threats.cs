using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    static class BitsExtensions
    {
        public static int Count(this Bits bits) => Count(bits.Lo) + Count(bits.Hi);

        public static int FirstIndex(this Bits bits) => bits.Lo != 0 ? Count((bits.Lo - 1) & ~bits.Lo) : 64 + Count((bits.Hi - 1) & ~bits.Hi);

        /// <summary>How many bits are set. Unity does not have BitOperations, so this adds them up in groups of 2, 4 and 8.</summary>
        static int Count(ulong bits)
        {
            bits -= (bits >> 1) & 0x5555555555555555;
            bits = (bits & 0x3333333333333333) + ((bits >> 2) & 0x3333333333333333);
            return (int)((((bits + (bits >> 4)) & 0x0F0F0F0F0F0F0F0F) * 0x0101010101010101) >> 56);
        }

        public static Cell FirstCell(this Bits bits) => Bits.CellAt(bits.FirstIndex());

        public static Bits WithoutFirst(this Bits bits) =>
            bits.Lo != 0 ? new Bits(bits.Lo & (bits.Lo - 1), bits.Hi) : new Bits(0, bits.Hi & (bits.Hi - 1));

        /// <summary>Cells a stone may still be played on, from this board of this timeline.</summary>
        public static Bits FreeCells(this Timeline timeline, Board board) =>
            LineTable.Inside(board.Radius).Without(board.Taken | timeline.PlayedFrom(board.Number));
    }

    /// <summary>A line that needs at most one more stone on each of its boards. Timelines are indexes into the state.</summary>
    readonly struct Threat
    {
        public readonly int First;

        /// <summary>-1 when the line is on one board.</summary>
        public readonly int Second;

        public readonly Bits MissingOnFirst;
        public readonly Bits MissingOnSecond;
        public readonly Bits Cells;

        public Threat(int first, int second, Bits missingOnFirst, Bits missingOnSecond, Bits cells)
        {
            First = first;
            Second = second;
            MissingOnFirst = missingOnFirst;
            MissingOnSecond = missingOnSecond;
            Cells = cells;
        }
    }

    static class Threats
    {
        static readonly List<Threat> None = new List<Threat>();

        /// <summary>The side's threats on the latest boards, whoever is to move.</summary>
        public static IReadOnlyList<Threat> Of(GameState state, Side side)
        {
            List<Threat>? found = null;
            var timelines = state.Timelines;
            for (var i = 0; i < timelines.Count; i++)
            {
                AddOnOneBoard(timelines[i].Latest, i);
                if (i + 1 < timelines.Count) AddAcross(timelines[i].Latest, timelines[i + 1].Latest, i);
            }
            return found ?? None;

            void Add(Threat threat) => (found ??= new List<Threat>()).Add(threat);

            void AddOnOneBoard(Board board, int index)
            {
                var own = board.Of(side);
                var enemies = board.Of(side.Opponent());
                var count = LineTable.CountFor(board.Radius);
                for (var l = 0; l < count; l++)
                {
                    ref readonly var line = ref LineTable.Lines[l];
                    if ((line.All & enemies).Any) continue;
                    var missing = line.All.Without(own);
                    if (missing.AtMostOne) Add(new Threat(index, -1, missing, default, line.All));
                }
            }

            void AddAcross(Board first, Board second, int index)
            {
                var ownFirst = first.PlayedHere(side);
                var ownSecond = second.PlayedHere(side);
                if (!ownFirst.Any || !ownSecond.Any) return;

                // A missing cell has to be on the board and empty. An inherited stone of our own is in the way too.
                var closedFirst = first.Taken;
                var closedSecond = second.Taken;
                var insideFirst = LineTable.Inside(first.Radius);
                var insideSecond = LineTable.Inside(second.Radius);

                var both = ownFirst | ownSecond;
                var enemies = first.Of(side.Opponent()) | second.Of(side.Opponent());
                var count = LineTable.CountFor(Math.Max(first.Radius, second.Radius));
                for (var l = 0; l < count; l++)
                {
                    ref readonly var line = ref LineTable.Lines[l];
                    if ((line.All & enemies).Any || line.All.Without(both).Count() > 2) continue;
                    TrySplit(line.First3, line.Last2, line.All);
                    TrySplit(line.First2, line.Last3, line.All);
                    TrySplit(line.Last3, line.First2, line.All);
                    TrySplit(line.Last2, line.First3, line.All);
                }

                void TrySplit(Bits onFirst, Bits onSecond, Bits cells)
                {
                    var missingFirst = onFirst.Without(ownFirst);
                    var missingSecond = onSecond.Without(ownSecond);
                    if (!missingFirst.AtMostOne || !missingSecond.AtMostOne) return;
                    if ((missingFirst & closedFirst).Any || missingFirst.Without(insideFirst).Any) return;
                    if ((missingSecond & closedSecond).Any || missingSecond.Without(insideSecond).Any) return;
                    Add(new Threat(index, index + 1, missingFirst, missingSecond, cells));
                }
            }
        }

        /// <summary>
        /// True when the side has a threat that uses the timeline it made last, and that needs no more stones than this:
        /// two is any threat, one is a line that the next stone finishes.
        /// </summary>
        public static bool MadeWith(GameState after, Side side, int mostMissing = 2)
        {
            var made = side == Side.X ? after.Timelines.Count - 1 : 0;
            foreach (var threat in Of(after, side))
                if ((threat.First == made || threat.Second == made)
                    && threat.MissingOnFirst.Count() + threat.MissingOnSecond.Count() <= mostMissing) return true;
            return false;
        }

        /// <summary>True when every board that still needs a stone has a number in the given range.</summary>
        public static bool IsReady(GameState state, in Threat threat, int from, int to)
        {
            return InRange(threat.First, threat.MissingOnFirst) && InRange(threat.Second, threat.MissingOnSecond);

            bool InRange(int index, Bits missing)
            {
                if (!missing.Any) return true;
                var number = state.Timelines[index].Latest.Number;
                return number >= from && number <= to;
            }
        }

        /// <summary>The first move of a win that the side to move completes before its turn ends, or null.</summary>
        public static Move? WinningMove(GameState state, bool allowJumps = true)
        {
            var side = state.ToMove!.Value;
            var present = state.PresentNumber!.Value;
            foreach (var threat in Of(state, side))
            {
                if (!IsReady(state, threat, present, present)) continue;
                var onFirst = threat.MissingOnFirst.Any;
                var timeline = state.Timelines[onFirst ? threat.First : threat.Second];
                return new Move(timeline.Id, present, (onFirst ? threat.MissingOnFirst : threat.MissingOnSecond).FirstCell());
            }
            if (!allowJumps) return null;
            if (WinningJump(state, side) is Move jump) return jump;
            return state.EchoWins(side).FirstOrDefault() is EchoWin win ? win.First ?? win.Jump : null;
        }

        /// <summary>
        /// A jump back to a win that was missed. The new timeline holds one stone that counts across boards, so only a
        /// line on one board can be finished this way. With moves that happen again see <see cref="GameState.EchoWins"/>.
        /// </summary>
        static Move? WinningJump(GameState state, Side side)
        {
            foreach (var (timeline, board) in Past(state, side))
            {
                var own = board.Of(side);
                if (own.Count() < 4) continue;
                var enemies = board.Of(side.Opponent());
                var free = timeline.FreeCells(board);
                var count = LineTable.CountFor(board.Radius);
                for (var l = 0; l < count; l++)
                {
                    ref readonly var line = ref LineTable.Lines[l];
                    if ((line.All & enemies).Any) continue;
                    var missing = line.All.Without(own);
                    if (missing.AtMostOne && (missing & free).Any) return new Move(timeline.Id, board.Number, missing.FirstCell());
                }
            }
            return null;
        }

        /// <summary>
        /// Old boards the side can go back to, the latest of each timeline first: those that came after its last jump. None when
        /// it has no jump left.
        /// </summary>
        public static List<(Timeline Timeline, Board Board)> Past(GameState state, Side side)
        {
            var past = new List<(Timeline, Board)>();
            if (state.JumpsLeft(side) == 0) return past;
            foreach (var timeline in state.Timelines)
                for (var number = timeline.Latest.Number - 1; number >= timeline.FirstNumber; number--)
                    if (GameState.MoverOf(number) == side && state.Reaches(side, timeline.BoardAt(number)!)) past.Add((timeline, timeline.BoardAt(number)!));
            return past;
        }
    }
}
