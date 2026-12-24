using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>
    /// The first minute: a short game against an opponent whose moves are fixed. It shows why anybody would go back in time,
    /// namely to start a row on a new timeline that ends on the old one.
    /// </summary>
    public sealed class Lesson
    {
        /// <summary>The learner is X. The last two stones can be played in any order.</summary>
        static readonly Move[] script = new[] { "0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 1 1", "0 2 -2 0", "1 3 3 3", "0 4 2 0", "1 4 -1 0" }.Select(Move.Parse).ToArray();

        public static GameSetup Setup { get; } = new GameSetup(new PlayerSetup(6, 0, 0), new PlayerSetup(6, 0, 0));

        public Session Session { get; } = new Session(GameState.Start(Setup));

        int Played => Session.State.History.Count;
        bool IsOver => Played == script.Length;

        /// <summary>Where the learner can put a stone now. Nothing while the opponent moves.</summary>
        public IReadOnlyList<Spot> Targets
        {
            get
            {
                if (IsOver || Reply != null) return new Spot[0];
                var last = Played < script.Length - 2 ? Played : script.Length - 1;
                var done = Session.State.History.Select(m => m.ToString()).ToList();
                return script.Take(last + 1).Skip(Played < script.Length - 2 ? Played : script.Length - 2)
                    .Where(m => !done.Contains(m.ToString())).Select(m => new Spot(m.Timeline, m.Board, m.Cell)).ToList();
            }
        }

        /// <summary>The move of the opponent when it is the opponent's turn, else null.</summary>
        public Move? Reply => !IsOver && GameState.MoverOf(script[Played].Board) == Side.O ? script[Played] : null;

        public bool Allows(Spot spot) => Targets.Contains(spot);

        public void PlayReply()
        {
            if (Reply is Move move) Session.Click(new Spot(move.Timeline, move.Board, move.Cell));
        }

        /// <summary>What to do now, and why.</summary>
        public string Text => Texts.OfLesson(Reply != null ? Played - 1 : Played, Session.Pending != null);
    }
}
