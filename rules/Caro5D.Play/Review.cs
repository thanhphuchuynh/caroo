using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>Where a lost game slipped away.</summary>
    public sealed class Slip
    {
        /// <summary>The start of the loser's turn that let the game go.</summary>
        public GameState Before { get; }

        /// <summary>
        /// A whole turn that would have held, one stone for each board to play, and never the turn that was played. Nothing
        /// when none was found.
        /// </summary>
        public IReadOnlyList<Move> Better { get; }

        /// <summary>The number of the boards that were played in that turn.</summary>
        public int Board => Before.PresentNumber!.Value;

        internal Slip(GameState before, IReadOnlyList<Move> better) => (Before, Better) = (before, better);
    }

    /// <summary>
    /// Looks at a game that somebody lost: from which of the loser's turns on could the winner force the win? It is the
    /// search for a strike that says so, and that sees two turns ahead. Before that turn the game may have been worse than it
    /// looked, but nothing was decided as far as this search can tell.
    /// </summary>
    public static class Review
    {
        /// <summary>No game is looked at further back than this many turns of the loser.</summary>
        const int MostTurns = 6;

        /// <summary>
        /// How many moves the first look at a turn may try. Where the loser has to stop a line and has no board for it, or
        /// few cells, this shows the loss at once. Where it does not, a bigger budget rarely does either.
        /// </summary>
        const long QuickBudget = 20_000;

        /// <summary>
        /// Null when nobody won, or when the loser never had a turn. With three or more boards to play the better turn is
        /// mostly missing: to say that the winner has no strike after a turn takes about a million moves there.
        /// </summary>
        /// <param name="budget">How many moves the search for a better turn may try, at each turn it looks at.</param>
        public static Slip? Find(GameState end, long budget = 600_000)
        {
            if (!(end.WinningLine?.Side is Side winner)) return null;

            var starts = new List<GameState>();
            var state = GameState.Start(end.Setup);
            Side? mover = null;
            foreach (var move in end.History)
            {
                if (state.ToMove != mover && state.ToMove != winner) starts.Add(state);
                mover = state.ToMove;
                state = state.TryApply(move).State;
            }
            if (starts.Count == 0) return null;

            // Back from the end, past every turn that began with the game already lost: no turn holds there. The turn that
            // was played does not count, whatever a search of two turns says about it, because it led to the turn after
            // it, where the game was lost. A search that ran out of budget says nothing, and the walk stops there.
            var oldest = Math.Max(0, starts.Count - MostTurns);
            for (var slipped = starts.Count - 1; ; slipped--)
            {
                var before = starts[slipped];
                var quick = new StrikeSearch(Math.Min(budget, QuickBudget));
                if (slipped > oldest && quick.Hold(before, winner, TurnSearch.Turns) == Verdict.Win) continue;

                var played = new List<Move>();
                for (var next = before; next.ToMove == before.ToMove; next = next.TryApply(end.History[next.History.Count]).State)
                    played.Add(end.History[next.History.Count]);

                var search = new TurnSearch(before, winner, budget, played);
                var better = search.Find();
                if (better.Count > 0 || search.GaveUp || slipped == oldest) return new Slip(before, better);
            }
        }

        /// <summary>
        /// A whole turn of ordinary stones, one for each board to play, after which the winner has no win by force within two
        /// turns. Empty when no turn holds, and when the budget ran out. The same game gives the same turn.
        /// </summary>
        /// <param name="before">The loser is to move.</param>
        /// <param name="budget">How many moves may be tried.</param>
        internal static IReadOnlyList<Move> Better(GameState before, Side winner, long budget) => new TurnSearch(before, winner, budget).Find();
    }

    /// <summary>
    /// Looks for a whole turn of ordinary stones that holds: after it the winner has no strike. Every stone on every board
    /// is far too many turns to try, so each strike that beats a turn says where to look next. Another turn gets past that
    /// strike only with a stone in its way, on a cell the winner played or on a line it then threatened with, or with a
    /// threat of its own that the winner did not have to answer. Every other turn loses to the same strike, and is not tried.
    /// </summary>
    sealed class TurnSearch
    {
        /// <summary>How many turns of the winner a strike may take.</summary>
        public const int Turns = 2;

        /// <summary>A strike that beat a turn, and what another turn needs to get past it.</summary>
        sealed class Strike
        {
            /// <summary>By board to play: the cells of the winner's stones. They are tried first.</summary>
            public readonly Bits[] Stones;

            /// <summary>By board to play: every cell where a stone of the loser is in the way.</summary>
            public readonly Bits[] Zone;

            /// <summary>The loser's threats that the strike got past. Null when the winner won at once, whatever was threatened.</summary>
            public IReadOnlyList<Threat>? Answered;

            public Strike(int boards) => (Stones, Zone) = (new Bits[boards], new Bits[boards]);
        }

        readonly GameState before;
        readonly Side winner;
        readonly Side loser;

        /// <summary>The timelines to play, as indexes into the state. A board to play is an index into this list.</summary>
        readonly int[] boards;

        /// <summary>By board to play: the cells where a stone can give the loser a new threat, alone or with the others of the turn.</summary>
        readonly Bits[] makes;

        /// <summary>By board to play: the cells of a turn that is known to lose and is not looked at, or null.</summary>
        readonly int[]? played;

        readonly List<Strike> strikes = new List<Strike>();
        long left;

        /// <summary>True when the search stopped without knowing: the budget ran out, or a board filled up in the middle of the turn.</summary>
        public bool GaveUp { get; private set; }

        /// <param name="budget">How many moves may be tried, the ones of the search for a strike included.</param>
        /// <param name="played">The turn that was played from here and lost.</param>
        public TurnSearch(GameState before, Side winner, long budget, IReadOnlyList<Move>? played = null)
        {
            (this.before, this.winner, loser, left) = (before, winner, winner.Opponent(), budget);
            var timelines = before.Timelines;
            boards = Enumerable.Range(0, timelines.Count).Where(i => before.PlayableTimelines.Contains(timelines[i].Id)).ToArray();
            makes = Makes();
            this.played = CellsOf(played);
        }

        /// <summary>The turn. Nothing when no turn holds, and when the search gave up.</summary>
        public IReadOnlyList<Move> Find()
        {
            if (before.ToMove != loser) return new Move[0];

            // A win at hand is the best turn there is.
            var state = before;
            while (state.ToMove == loser && Threats.WinningMove(state, allowJumps: false) is Move winning) state = state.TryApply(winning).State;
            if (state.WinningLine?.Side == loser) return TurnTo(state);

            var cells = new int[boards.Length];
            for (var b = 0; b < cells.Length; b++) cells[b] = -1;
            return Search(before, cells) is GameState held ? TurnTo(held) : new Move[0];
        }

        Move[] TurnTo(GameState after) => after.History.Skip(before.History.Count).ToArray();

        /// <summary>By board to play, the cells of a turn of one ordinary stone on each. Null for any other turn.</summary>
        int[]? CellsOf(IReadOnlyList<Move>? turn)
        {
            if (turn == null || turn.Count != boards.Length) return null;
            var cells = new int[boards.Length];
            for (var b = 0; b < boards.Length; b++)
            {
                var timeline = before.Timelines[boards[b]];
                var move = turn.FirstOrDefault(m => m.Timeline == timeline.Id);
                if (move == null || move.Board != timeline.Latest.Number || move.Card != Card.None) return null;
                cells[b] = Bits.Index(move.Cell);
            }
            return cells;
        }

        /// <summary>The state after a stone on this cell of a board to play. Null when it cannot be played, and when the budget is spent.</summary>
        GameState? Apply(GameState state, int board, int cell)
        {
            if (left <= 0)
            {
                GaveUp = true;
                return null;
            }
            left--;
            var timeline = before.Timelines[boards[board]];
            var result = state.TryApply(new Move(timeline.Id, timeline.Latest.Number, Bits.CellAt(cell)));
            return result.Error == MoveError.None ? result.State : null;
        }

        Bits Free(GameState state, int board)
        {
            var timeline = state.Timelines[boards[board]];
            return timeline.FreeCells(timeline.Latest);
        }

        /// <summary>
        /// The state after a turn that holds and has the stones chosen so far, or null. The stones are in the state, and in
        /// cells by board to play, with -1 where none is chosen.
        /// </summary>
        GameState? Search(GameState state, int[] cells)
        {
            var threats = Threats.Of(state, loser);
            Strike? open = null;
            foreach (var strike in strikes)
            {
                if (GetsPast(strike, cells, threats)) continue;
                open = strike;
                break;
            }

            if (open == null)
            {
                // Nothing known beats these stones. The other boards get a stone that does nothing, and the search says.
                var whole = (int[])cells.Clone();
                var after = state;
                for (var b = 0; b < boards.Length && after.ToMove == loser; b++)
                {
                    if (whole[b] >= 0) continue;
                    whole[b] = Idle(after, b);
                    var next = Apply(after, b, whole[b]);
                    if (next == null)
                    {
                        GaveUp = true;
                        return null;
                    }
                    after = next;
                }

                // A board filled up and the turn goes on with others: nothing here knows about that.
                if (after.ToMove == loser)
                {
                    GaveUp = true;
                    return null;
                }

                // The turn that is known to lose is not asked about. A game that is over was not won by the winner.
                if (played != null && whole.SequenceEqual(played)) return null;
                if (after.ToMove == null) return after;

                open = Beating(after);
                if (GaveUp) return null;
                if (open == null) return after;
                strikes.Add(open);
            }

            // Every turn from here that holds has one more stone that gets it past the strike: in its way, where the
            // winner's own stones are the likeliest cells, or making a threat.
            if (state.ToMove != loser) return null;
            for (var b = 0; b < boards.Length; b++)
            {
                if (cells[b] >= 0) continue;
                var free = Free(state, b);
                foreach (var part in new[] { open.Stones[b], open.Zone[b].Without(open.Stones[b]), makes[b].Without(open.Zone[b]) })
                    for (var tries = part & free; tries.Any; tries = tries.WithoutFirst())
                    {
                        var next = Apply(state, b, tries.FirstIndex());
                        if (GaveUp) return null;
                        if (next == null) continue;
                        if (next.ToMove == null) return next;

                        cells[b] = tries.FirstIndex();
                        var held = Search(next, cells);
                        cells[b] = -1;
                        if (held != null || GaveUp) return held;
                    }
            }
            return null;
        }

        /// <summary>
        /// A free cell of a board to play where a stone does as little as it can: in the way of no strike known so far,
        /// making no threat, and not the one of the turn that is known to lose.
        /// </summary>
        int Idle(GameState state, int board)
        {
            var free = Free(state, board);
            if (played != null && free.Without(Bits.At(played[board])).Any) free = free.Without(Bits.At(played[board]));
            Bits zones = default;
            foreach (var strike in strikes) zones |= strike.Zone[board];
            var quiet = free.Without(makes[board]);
            var idle = quiet.Without(zones);
            return (idle.Any ? idle : quiet.Any ? quiet : free).FirstIndex();
        }

        /// <summary>
        /// True when the strike does not beat every turn with these stones: one of them is in its way, or the loser now
        /// threatens something that the strike did not have to answer.
        /// </summary>
        static bool GetsPast(Strike strike, int[] cells, IReadOnlyList<Threat> threats)
        {
            for (var b = 0; b < cells.Length; b++)
                if (cells[b] >= 0 && (strike.Zone[b] & Bits.At(cells[b])).Any) return true;
            if (strike.Answered == null) return false;
            foreach (var threat in threats)
            {
                var answered = false;
                foreach (var old in strike.Answered) answered |= Same(threat, old);
                if (!answered) return true;
            }
            return false;
        }

        static bool Same(in Threat a, in Threat b) => a.First == b.First && a.Second == b.Second && Same(a.Cells, b.Cells)
            && Same(a.MissingOnFirst, b.MissingOnFirst) && Same(a.MissingOnSecond, b.MissingOnSecond);

        static bool Same(Bits a, Bits b) => a.Lo == b.Lo && a.Hi == b.Hi;

        /// <summary>
        /// The winner is to move after a whole turn of the loser. The strike that beats that turn, or null when it holds, and
        /// when the budget ran out.
        /// </summary>
        Strike? Beating(GameState after)
        {
            var strike = new Strike(boards.Length);

            // Under each timeline is the board to play whose stone it carries: its own, or the one a jump of the winner
            // copied. Boards from this number on carry the stones of the turn.
            var under = new Dictionary<int, int>();
            for (var b = 0; b < boards.Length; b++) under[before.Timelines[boards[b]].Id] = b;
            var withStone = before.PresentNumber!.Value + 1;
            var turned = false;

            // The search gives the first stone of a win. The rest of the winner's turn is asked for stone by stone.
            var end = after;
            while (end.ToMove == winner)
            {
                var search = new StrikeSearch(Math.Max(0, left));
                var verdict = search.Attack(end, Turns);
                left -= search.Used;
                if (verdict == Verdict.No && end == after) return null;
                if (verdict != Verdict.Win)
                {
                    GaveUp = true;
                    return null;
                }

                var move = search.FirstMove!;
                var next = end.TryApply(move).State;
                if (move.Board >= withStone && under.TryGetValue(move.Timeline, out var board))
                {
                    // After a jump from such a board the new timeline, at the winner's end of the list, carries the stone too.
                    strike.Stones[board] |= Bits.Of(move.Cell);
                    var made = next.Timelines[winner == Side.X ? next.Timelines.Count - 1 : 0];
                    if (next.Timelines.Count > end.Timelines.Count) under[made.Id] = board;
                }
                turned |= move.Card.IsRotation();
                end = next;
            }

            void InTheWay(int timeline, Bits cells)
            {
                if (under.TryGetValue(timeline, out var board)) strike.Zone[board] |= cells;
            }

            if (end.WinningLine is Line line)
            {
                // The winner won at once: only a stone on that line stops it, whatever the loser threatens.
                Bits cells = default;
                foreach (var cell in line.Cells) cells |= Bits.Of(cell.Cell);
                foreach (var cell in line.Cells) InTheWay(cell.Timeline, cells);
            }
            else
            {
                // A stone of the loser on either board of a line takes the line away, so both boards count.
                strike.Answered = Threats.Of(after, loser);
                foreach (var threat in Threats.Of(end, winner))
                {
                    InTheWay(end.Timelines[threat.First].Id, threat.Cells);
                    if (threat.Second >= 0) InTheWay(end.Timelines[threat.Second].Id, threat.Cells);
                }
            }

            // A board that was turned carries its stones elsewhere, and what it may be turned into depends on every stone:
            // then any other stone may get past.
            for (var b = 0; b < boards.Length; b++)
                strike.Zone[b] = turned ? LineTable.Inside(5) : strike.Zone[b] | strike.Stones[b];
            return strike;
        }

        /// <summary>
        /// The cells where a stone can give the loser a threat it does not have yet: on a line of its own that this turn
        /// can bring to one missing stone on each of its boards.
        /// </summary>
        Bits[] Makes()
        {
            var cells = new Bits[boards.Length];
            var timelines = before.Timelines;
            var boardOf = new int[timelines.Count];
            for (var i = 0; i < timelines.Count; i++) boardOf[i] = Array.IndexOf(boards, i);

            for (var b = 0; b < boards.Length; b++)
            {
                var board = timelines[boards[b]].Latest;
                var own = board.Of(loser);
                var enemies = board.Of(winner);
                var count = LineTable.CountFor(board.Radius);
                for (var l = 0; l < count; l++)
                {
                    ref readonly var line = ref LineTable.Lines[l];
                    if ((line.All & enemies).Any) continue;
                    var missing = line.All.Without(own);
                    if (missing.Count() <= 2) cells[b] |= missing;
                }
            }

            for (var i = 0; i + 1 < timelines.Count; i++)
            {
                var (onFirstBoard, onSecondBoard) = (boardOf[i], boardOf[i + 1]);
                if (onFirstBoard < 0 && onSecondBoard < 0) continue;
                var (first, second) = (timelines[i].Latest, timelines[i + 1].Latest);
                var (ownFirst, ownSecond) = (first.PlayedHere(loser), second.PlayedHere(loser));
                var enemies = first.Of(winner) | second.Of(winner);
                var count = LineTable.CountFor(Math.Max(first.Radius, second.Radius));
                for (var l = 0; l < count; l++)
                {
                    ref readonly var line = ref LineTable.Lines[l];
                    if ((line.All & enemies).Any) continue;
                    TrySplit(line.First3, line.Last2);
                    TrySplit(line.First2, line.Last3);
                    TrySplit(line.Last3, line.First2);
                    TrySplit(line.Last2, line.First3);
                }

                // As for a threat, but a board that is still to play may miss two stones: one of them comes this turn.
                void TrySplit(Bits onFirst, Bits onSecond)
                {
                    var missingFirst = onFirst.Without(ownFirst);
                    var missingSecond = onSecond.Without(ownSecond);
                    if (missingFirst.Count() > (onFirstBoard >= 0 ? 2 : 1) || missingSecond.Count() > (onSecondBoard >= 0 ? 2 : 1)) return;
                    if ((missingFirst & first.Taken).Any || missingFirst.Without(LineTable.Inside(first.Radius)).Any) return;
                    if ((missingSecond & second.Taken).Any || missingSecond.Without(LineTable.Inside(second.Radius)).Any) return;
                    if (onFirstBoard >= 0) cells[onFirstBoard] |= missingFirst;
                    if (onSecondBoard >= 0) cells[onSecondBoard] |= missingSecond;
                }
            }
            return cells;
        }
    }
}
