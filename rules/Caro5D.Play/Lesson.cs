using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>
    /// The first two minutes: a short game against an opponent whose moves are fixed. It shows why anybody would go back in
    /// time, namely to start a row on a new timeline that ends on the old one, and what the time machine does the second time:
    /// some boards are too old, and the learner's timeline of before drifts away.
    /// </summary>
    public sealed class Lesson
    {
        /// <summary>The learner is X. Stones of one turn can be played in any order.</summary>
        static readonly Move[] script = new[]
        {
            "0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 1 1",
            "0 2 -2 0", "1 3 -1 0", "0 4 1 -1", "1 4 -2 -2", "0 5 2 0", "1 5 -2 -1",
            "1 4 -1 1", "2 5 3 3", "0 6 2 -2", "2 6 -2 2",
        }.Select(Move.Parse).ToArray();

        public static GameSetup Setup { get; } = GameSetup.First;

        public Session Session { get; } = new Session(GameState.Start(Setup));

        int Played => Session.State.History.Count;
        bool IsOver => Played == script.Length;

        /// <summary>Where the learner can put a stone now. Nothing while the opponent moves.</summary>
        public IReadOnlyList<Spot> Targets
        {
            get
            {
                if (IsOver || Reply != null) return new Spot[0];
                // The whole turn, without what is played of it.
                var (from, to) = (Played, Played);
                while (from > 0 && IsLearners(from - 1)) from--;
                while (to < script.Length && IsLearners(to)) to++;
                var done = Session.State.History.Skip(from).Select(m => m.ToString()).ToList();
                return script.Skip(from).Take(to - from).Where(m => !done.Contains(m.ToString())).Select(m => new Spot(m.Timeline, m.Board, m.Cell)).ToList();
            }
        }

        /// <summary>The move of the opponent when it is the opponent's turn, else null.</summary>
        public Move? Reply => !IsOver && !IsLearners(Played) ? script[Played] : null;

        static bool IsLearners(int move) => GameState.MoverOf(script[move].Board) == Side.X;

        public bool Allows(Spot spot) => Targets.Contains(spot);

        public void PlayReply()
        {
            if (Reply is Move move) Session.Click(new Spot(move.Timeline, move.Board, move.Cell));
        }

        /// <summary>What to do now, and why.</summary>
        public string Text => Texts.OfLesson(Reply != null ? Played - 1 : Played, Session.Pending != null);
    }
}
