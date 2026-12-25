using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>What a player is paid points for.</summary>
    public enum PointKind { Block, Threat, DoubleThreat, BackInTime, Card, Win, WinAcross, FastWin, CleanSheet }

    /// <summary>Points for one thing that the player did.</summary>
    public readonly struct Payment
    {
        public PointKind Kind { get; }
        public int Points { get; }

        /// <summary>Which turn of the player paid it, counted from 1.</summary>
        public int Turn { get; }

        public Payment(PointKind kind, int points, int turn) => (Kind, Points, Turn) = (kind, points, turn);
    }

    /// <summary>
    /// The points of a game against the computer. They are worked out from the game alone, its setup and its moves, so the
    /// score is always what the game on the table is worth, also after a stone was taken back.
    /// </summary>
    public static class Scoring
    {
        // Every number is here. They are a starting point: the lab tunes them.

        /// <summary>For a row of the opponent that the player stopped, and how many of them one turn and one game pay.</summary>
        public const int Block = 5, BlocksPerTurn = 3, MostBlocks = 6;

        /// <summary>For a row that the player can finish next turn, and how many of them one turn and one game pay.</summary>
        public const int Threat = 10, ThreatsPerTurn = 2, MostThreats = 6;

        public const int DoubleThreat = 50;

        /// <summary>
        /// For going back in time, and how often one game pays it. Without the limit a player who goes back to no end earns
        /// half as much again, in a game twice as long.
        /// </summary>
        public const int BackInTime = 30, MostJumps = 3;

        public const int Card = 20;
        public const int Win = 100;
        public const int WinAcross = 250;

        /// <summary>A win in fewer turns than FastTurns pays this for every turn under it.</summary>
        public const int FastWin = 10, FastTurns = 12;

        /// <summary>How many moves the search for a double threat may try. Counted, not timed, so that a game always pays the same.</summary>
        public const long DoubleThreatBudget = 30_000;

        // What an item changes.

        /// <summary>With the Highlighter, a row across two boards pays this many times as much, as a threat and as a win.</summary>
        public const int HighlighterTimes = 2;

        /// <summary>With the Time card, going back pays this much more.</summary>
        public const int TimeCardMore = 40;

        /// <summary>With the Red pen, a double threat pays this.</summary>
        public const int RedPenDoubleThreat = 100;

        /// <summary>With the Stopwatch, a fast win pays this many times as much.</summary>
        public const int StopwatchTimes = 3;

        /// <summary>With the Clean sheet, for a win without a card of the player.</summary>
        public const int CleanSheet = 60;

        /// <summary>Everything the player earned in this game as it stands, in the order it was earned.</summary>
        public static IReadOnlyList<Payment> Of(GameState game, Side player, IReadOnlyCollection<Item>? items = null) =>
            new Scorer(player, items).Look(game);

        public static int Total(IReadOnlyList<Payment> payments) => payments.Sum(p => p.Points);
    }

    /// <summary>
    /// Works out the points of one player. A turn is every move that the player makes before the other side moves, and it is
    /// paid when it has ended. The scorer keeps what it worked out, so that a game that only grew by a turn is not scored
    /// again from its first move. What it says depends on the game it is shown and on nothing it saw before.
    /// </summary>
    public sealed class Scorer
    {
        readonly Side player;
        readonly HashSet<Item> items;

        /// <summary>
        /// The turns of the player that have ended, in the game that was shown last: the game at the end of each, what it paid,
        /// the rows that it paid as threats, and whether the player had passed up a win by then.
        /// </summary>
        readonly List<(GameState End, List<Payment> Payments, List<string> Rows, bool Stalled)> turns =
            new List<(GameState, List<Payment>, List<string>, bool)>();

        GameSetup? setup;

        /// <summary>How many turns were worked out so far. A test asks, to see that none is worked out twice.</summary>
        internal int Worked { get; private set; }

        public Scorer(Side player, IReadOnlyCollection<Item>? items = null) =>
            (this.player, this.items) = (player, new HashSet<Item>(items ?? new Item[0]));

        /// <summary>Everything the player earned in this game as it stands, in the order it was earned.</summary>
        public IReadOnlyList<Payment> Look(GameState game)
        {
            if (game.Result != GameResult.InProgress && game.WinningLine?.Side != player) return new Payment[0];

            KeepTheTurnsOf(game);
            Follow(game);
            return turns.SelectMany(t => t.Payments).ToList();
        }

        /// <summary>Forgets the turns that this game does not have: the ones after a stone that was taken back, or all of another game.</summary>
        void KeepTheTurnsOf(GameState game)
        {
            if (!ReferenceEquals(setup, game.Setup)) turns.Clear();
            setup = game.Setup;
            if (turns.Count == 0) return;

            var known = turns[turns.Count - 1].End.History;
            var same = 0;
            while (same < known.Count && same < game.History.Count && Same(known[same], game.History[same])) same++;
            turns.RemoveAll(t => t.End.History.Count > same);
        }

        static bool Same(Move a, Move b) => a.Timeline == b.Timeline && a.Board == b.Board && a.Cell.Equals(b.Cell) && a.Card == b.Card;

        /// <summary>Plays the moves after the last turn that is known, and works out every turn of the player that ends on the way.</summary>
        void Follow(GameState game)
        {
            var state = turns.Count > 0 ? turns[turns.Count - 1].End : GameState.Start(game.Setup);
            GameState? start = null;
            var stones = new List<Spot>();
            for (var i = state.History.Count; i < game.History.Count; i++)
            {
                var before = state;
                state = state.TryApply(game.History[i]).State;
                if (GameState.MoverOf(game.History[i].Board) != player) continue;

                start ??= before;
                stones.Add(new Step(before, state).Stone);
                if (state.ToMove == player) continue;

                turns.Add(Pay(start, state, stones));
                start = null;
                stones.Clear();
            }
        }

        /// <param name="start">The game when the turn began.</param>
        /// <param name="end">The game when it ended: the other side is to move, or the game is over.</param>
        /// <param name="stones">Where the stones of the turn lie at its end.</param>
        (GameState, List<Payment>, List<string>, bool) Pay(GameState start, GameState end, List<Spot> stones)
        {
            Worked++;
            var number = turns.Count + 1;
            var payments = new List<Payment>();
            var rows = new List<string>();
            void Add(PointKind kind, int points) => payments.Add(new Payment(kind, points, number));
            int Left(PointKind kind, int most) => most - turns.Sum(t => t.Payments.Count(p => p.Kind == kind));

            // Nobody may earn more by not finishing. A turn passes up a win when a stone would have won at its start, an
            // ordinary one or one that goes back, and the game goes on after it. From that turn on the game pays nothing
            // but the win.
            var stalled = (turns.Count > 0 && turns[turns.Count - 1].Stalled)
                || (end.WinningLine == null && Threats.WinningMove(start, allowJumps: true) != null);
            if (!stalled)
            {
                var stopped = NearWins.Of(start, player.Opponent()).Count(row => stones.Any(stone => Stops(stone, row)));
                var blocks = Math.Min(stopped, Math.Min(Scoring.BlocksPerTurn, Left(PointKind.Block, Scoring.MostBlocks)));
                for (var i = 0; i < blocks; i++) Add(PointKind.Block, Scoring.Block);

                // Only the player moved, so every new timeline is one that it made, and every card that is gone is one that it played.
                var jumps = Math.Min(end.Timelines.Count - start.Timelines.Count, Left(PointKind.BackInTime, Scoring.MostJumps));
                for (var i = 0; i < jumps; i++)
                    Add(PointKind.BackInTime, Scoring.BackInTime + (Has(Item.TimeCard) ? Scoring.TimeCardMore : 0));
                for (var i = Cards(end); i < Cards(start); i++) Add(PointKind.Card, Scoring.Card);

                // Nothing is near when the game is over.
                var threats = Math.Min(Scoring.ThreatsPerTurn, Left(PointKind.Threat, Scoring.MostThreats));
                foreach (var row in NearWins.Of(end, player))
                {
                    if (rows.Count == threats) break;
                    var name = Name(row);
                    if (rows.Contains(name) || turns.Any(t => t.Rows.Contains(name))) continue;
                    rows.Add(name);
                    Add(PointKind.Threat, Scoring.Threat * (IsAcross(row) && Has(Item.Highlighter) ? Scoring.HighlighterTimes : 1));
                }

                if (end.ToMove != null && new StrikeSearch(Scoring.DoubleThreatBudget).Hold(end, player, 1) == Verdict.Win)
                    Add(PointKind.DoubleThreat, Has(Item.RedPen) ? Scoring.RedPenDoubleThreat : Scoring.DoubleThreat);
            }

            // A turn of the player cannot end with a row of the other side.
            if (end.WinningLine is Line won)
            {
                if (won.IsCross) Add(PointKind.WinAcross, Scoring.WinAcross * (Has(Item.Highlighter) ? Scoring.HighlighterTimes : 1));
                else Add(PointKind.Win, Scoring.Win);
                if (number < Scoring.FastTurns)
                    Add(PointKind.FastWin, (Scoring.FastTurns - number) * Scoring.FastWin * (Has(Item.Stopwatch) ? Scoring.StopwatchTimes : 1));
                if (Has(Item.CleanSheet) && Cards(end) == Cards(GameState.Start(end.Setup))) Add(PointKind.CleanSheet, Scoring.CleanSheet);
            }
            return (end, payments, rows, stalled);
        }

        bool Has(Item item) => items.Contains(item);

        int Cards(GameState state) => state.ExpandCards(player) + state.RotateCards(player);

        /// <summary>
        /// True when the stone lies on one of the five cells of the row, on the board that came after one of its boards. An
        /// enemy stone on any of the five cells stops a row over two boards, whichever of the two boards it is on. A row on
        /// an old board, which only going back can finish, is stopped by no stone.
        /// </summary>
        static bool Stops(Spot stone, NearWin row) =>
            row.Cells.Any(c => c.Cell.Equals(stone.Cell)) && row.Cells.Any(c => c.Timeline == stone.Timeline && c.Board + 1 == stone.Board);

        static bool IsAcross(NearWin row) => row.Cells.Any(c => c.Timeline != row.Cells[0].Timeline);

        /// <summary>
        /// The five cells with their timelines. The numbers of the boards are left out: they grow with every stone, and the
        /// row stays the same row.
        /// </summary>
        static string Name(NearWin row) => string.Join(" ", row.Cells.Select(c => $"{c.Timeline}{c.Cell}"));
    }
}
