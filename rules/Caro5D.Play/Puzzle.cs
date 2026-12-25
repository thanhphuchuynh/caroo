using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>What a puzzle teaches: a row over two boards, a forced win, going back in time, a card.</summary>
    public enum PuzzleGroup { Join, Force, Past, Cards }

    public enum PuzzleState { Solving, Solved, Refuted }

    /// <summary>A position in which X wins within some turns, whatever O does.</summary>
    public sealed class Puzzle
    {
        public int Number { get; }
        public PuzzleGroup Group { get; }

        /// <summary>X has to win within this many of its turns.</summary>
        public int Turns { get; }

        /// <summary>X is to move.</summary>
        public GameState Start { get; }

        /// <param name="moves">How the position came about, comma-separated.</param>
        public Puzzle(int number, PuzzleGroup group, int turns, GameSetup setup, string moves)
        {
            (Number, Group, Turns) = (number, group, turns);
            var state = GameState.Start(setup);
            foreach (var move in moves.Split(',').Where(m => m.Trim() != ""))
            {
                var result = state.TryApply(Move.Parse(move));
                if (result.Error != MoveError.None) throw new ArgumentException($"Puzzle {number}: \"{move}\" is not allowed, {result.Error}.");
                state = result.State;
            }
            if (state.ToMove != Side.X) throw new ArgumentException($"Puzzle {number}: X is not to move.");
            Start = state;
        }
    }

    /// <summary>
    /// Somebody solving a puzzle. X plays, the computer answers for O. The judge is the search for a forced win and not a
    /// stored answer, so every turn that still wins in time is right. It looks only when a turn of X is over: otherwise the
    /// cells could be tried one by one.
    /// </summary>
    public sealed class PuzzleRun
    {
        /// <summary>How many moves one look of the judge may try. Slow enough to be asked for off the drawing.</summary>
        public const long Budget = 2_000_000;

        readonly int played;

        // What the judge said about the last game it looked at.
        GameState? judged;
        PuzzleState state;
        int turnsLeft;
        Move? reply;

        /// <summary>From this many moves on the puzzle is lost, whatever comes.</summary>
        int refutedFrom = int.MaxValue;

        public Puzzle Puzzle { get; }

        /// <summary>The computer plays O.</summary>
        public Session Session { get; private set; }

        public PuzzleRun(Puzzle puzzle)
        {
            Puzzle = puzzle;
            played = puzzle.Start.History.Count;
            Session = new Session(puzzle.Start, Side.O);
        }

        public PuzzleState State => Judged().state;

        /// <summary>How many turns X still has, the one that goes on included.</summary>
        public int TurnsLeft => Judged().turnsLeft;

        /// <summary>The next stone of O, while O is to move and the puzzle is not solved. Null when there is nothing left to show.</summary>
        public Move? Reply => Judged().reply;

        public void PlayReply()
        {
            if (Reply is Move move) Session.PlayForComputer(move);
        }

        /// <summary>Back to the start of the puzzle.</summary>
        public void Retry()
        {
            Session = new Session(Puzzle.Start, Side.O);
            (judged, refutedFrom) = (null, int.MaxValue);
        }

        /// <summary>A stone of the turn that goes on can be taken back. A turn that was judged stays.</summary>
        public bool CanUndo => Session.CanUndo && Session.State.ToMove == Side.X && Session.State.History.Count > played
            && GameState.MoverOf(Session.State.History[Session.State.History.Count - 1].Board) == Side.X;

        public void Undo()
        {
            if (CanUndo) Session.Undo();
        }

        /// <summary>The first stone of a win from here, with its card if it needs one. Nothing when it is not X's turn, or no win is left.</summary>
        public Move? HintMove
        {
            get
            {
                var (now, left) = (Session.State, TurnsLeft);
                if (State != PuzzleState.Solving || now.ToMove != Side.X) return null;
                var search = new StrikeSearch(Budget, Defence.Full);
                return search.Attack(now, left) == Verdict.Win ? search.FirstMove : null;
            }
        }

        /// <summary>
        /// Takes back the stones of the turn that goes on after which no win is left, so that there is a stone to point at
        /// again. True when something came back.
        /// </summary>
        public bool BackToAWin()
        {
            var came = false;
            while (State == PuzzleState.Solving && CanUndo && HintMove == null)
            {
                Undo();
                came = true;
            }
            return came;
        }

        /// <summary>Where the stone of the hint goes.</summary>
        public IReadOnlyList<Spot> Hint() => HintMove is Move move ? new[] { new Spot(move.Timeline, move.Board, move.Cell) } : new Spot[0];

        /// <summary>What the strip says.</summary>
        public string Text => State == PuzzleState.Solved ? Texts.Solved
            : State == PuzzleState.Solving ? Texts.Puzzle(Puzzle.Number, TurnsLeft)
            : Session.State.WinningLine?.Side == Side.O ? Texts.OWinsFirst
            : TurnsLeft == 0 ? Texts.NoTurnLeft : Texts.Refuted;

        (PuzzleState state, int turnsLeft, Move? reply) Judged()
        {
            var now = Session.State;
            if (!ReferenceEquals(now, judged))
            {
                judged = now;
                if (now.History.Count < refutedFrom) refutedFrom = int.MaxValue;
                turnsLeft = Puzzle.Turns - TurnsDone(now);
                (state, reply) = Judge(now);
                if (state == PuzzleState.Refuted && refutedFrom == int.MaxValue) refutedFrom = now.History.Count;
            }
            return (state, turnsLeft, reply);
        }

        /// <summary>How many turns of X are over: runs of its stones since the start that the turn has passed on from.</summary>
        int TurnsDone(GameState now)
        {
            var done = 0;
            for (var i = played; i < now.History.Count; i++)
            {
                var isLast = i + 1 == now.History.Count;
                var isX = GameState.MoverOf(now.History[i].Board) == Side.X;
                var passesOn = isLast ? now.ToMove != Side.X : GameState.MoverOf(now.History[i + 1].Board) != Side.X;
                if (isX && passesOn) done++;
            }
            return done;
        }

        (PuzzleState, Move?) Judge(GameState now)
        {
            if (now.WinningLine?.Side == Side.X) return (PuzzleState.Solved, null);
            if (now.Result != GameResult.InProgress) return (PuzzleState.Refuted, null);
            var wasRefuted = now.History.Count >= refutedFrom;
            if (now.ToMove == Side.X) return (wasRefuted ? PuzzleState.Refuted : PuzzleState.Solving, null);
            if (turnsLeft == 0) return (PuzzleState.Refuted, null);

            // O is to move. X's turn was right when every answer still loses in the turns that are left.
            if (!wasRefuted && new StrikeSearch(Budget, Defence.Full).Hold(now, Side.X, turnsLeft) == Verdict.Win)
                return (PuzzleState.Solving, LastStand(now));
            return (PuzzleState.Refuted, Refutation(now));
        }

        /// <summary>
        /// O is lost whatever it plays. It still stops what it can: the stone that leaves X the fewest lines to finish. A stone
        /// somewhere else would look like giving up, and nobody would see why the turn before was right.
        /// </summary>
        Move LastStand(GameState now)
        {
            var (best, fewest) = (new Bot(now.History.Count, Level.Easy).Choose(now), int.MaxValue);
            Bits threatened = default;
            foreach (var threat in Threats.Of(now, Side.X)) threatened |= threat.Cells;
            foreach (var timeline in now.Timelines)
            {
                if (!now.PlayableTimelines.Contains(timeline.Id)) continue;
                for (var cells = timeline.FreeCells(timeline.Latest) & threatened; cells.Any; cells = cells.WithoutFirst())
                {
                    var move = new Move(timeline.Id, timeline.Latest.Number, cells.FirstCell());
                    var next = now.TryApply(move);
                    if (next.Error != MoveError.None) continue;
                    var left = Threats.Of(next.State, Side.X).Count;
                    if (left < fewest) (best, fewest) = (move, left);
                }
            }
            return best;
        }

        /// <summary>
        /// A stone of O after which X has no forced win in time. The stone of the easy level comes first when it does that,
        /// because it is the one a person would play, then the cells on X's threats, then all the others.
        /// </summary>
        Move Refutation(GameState now)
        {
            var natural = new Bot(now.History.Count, Level.Easy).Choose(now);
            Bits threatened = default;
            foreach (var threat in Threats.Of(now, Side.X)) threatened |= threat.Cells;

            var moves = new List<Move> { natural };
            foreach (var onThreat in new[] { true, false })
                foreach (var timeline in now.Timelines)
                {
                    if (!now.PlayableTimelines.Contains(timeline.Id)) continue;
                    var free = timeline.FreeCells(timeline.Latest);
                    for (var cells = onThreat ? free & threatened : free.Without(threatened); cells.Any; cells = cells.WithoutFirst())
                        moves.Add(new Move(timeline.Id, timeline.Latest.Number, cells.FirstCell()));
                }

            var search = new StrikeSearch(Budget, Defence.Full);
            foreach (var move in moves)
            {
                var next = now.TryApply(move);
                if (next.Error != MoveError.None) continue;
                var verdict = next.State.ToMove == Side.X ? search.Attack(next.State, turnsLeft)
                    : next.State.ToMove == Side.O ? search.Hold(next.State, Side.X, turnsLeft) : Verdict.No;
                if (verdict == Verdict.OutOfBudget) break;
                if (verdict == Verdict.No) return move;
            }
            return natural;
        }
    }
}
