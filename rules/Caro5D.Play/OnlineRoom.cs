using System;
using System.Globalization;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>How a game over the internet ended.</summary>
    public enum OnlineEnd
    {
        /// <summary>Not yet.</summary>
        None,

        /// <summary>By the rules: somebody won, or nobody can.</summary>
        Played,
        Resigned,
        TimedOut,

        /// <summary>An app read a turn that the rules do not allow. Nobody won.</summary>
        Stopped,
    }

    /// <summary>
    /// What the lines of a room say, seen from one of its two seats. The server does not know the rules, so every line is
    /// checked here, like a file that somebody else wrote.
    /// </summary>
    public sealed class OnlineRoom
    {
        /// <summary>Only apps with the same number meet: with another one the same lines could give another game.</summary>
        public const int RulesVersion = 1;

        readonly int seat;
        int turns;

        /// <param name="seat">0 for whoever made the room, 1 for whoever joined.</param>
        public OnlineRoom(int seat) => this.seat = seat;

        /// <summary>The number of the game that is on, or that was the last one. 0 before the first.</summary>
        public int Number { get; private set; }

        /// <summary>The side that this seat plays.</summary>
        public Side Mine { get; private set; }

        /// <summary>The game after every turn that both sides know.</summary>
        public GameState State { get; private set; } = GameState.Start(GameSetup.Default);

        public OnlineEnd End { get; private set; }

        /// <summary>Null while the game goes on, after a draw and after a game that was stopped.</summary>
        public Side? Winner { get; private set; }

        /// <summary>True when this seat gave up, ran out of time or stopped the game.</summary>
        public bool IsOwnEnd { get; private set; }

        public bool WantsAgain { get; private set; }
        public bool OtherWantsAgain { get; private set; }
        public bool OtherLeft { get; private set; }

        /// <summary>How many lines were read.</summary>
        public int Lines { get; private set; }

        /// <summary>True after a line that made no sense. Nothing that comes later can be trusted.</summary>
        public bool IsBroken { get; private set; }

        /// <summary>Ends the game because of a line that <see cref="Read"/> refused.</summary>
        public void Break() => (IsBroken, IsOwnEnd, End, Winner) = (true, true, OnlineEnd.Stopped, null);

        public bool IsGoingOn => Number > 0 && End == OnlineEnd.None;

        /// <exception cref="FormatException">The line does not fit to what came before, or to the rules. Nothing has changed.</exception>
        public void Read(string line)
        {
            var space = line.IndexOf(' ');
            var (word, rest) = space < 0 ? (line, "") : (line.Substring(0, space), line.Substring(space + 1));
            Exception Bad(string why) => new FormatException($"\"{line}\": {why}");
            switch (word)
            {
                case "game" when !IsGoingOn:
                    Begin(rest);
                    break;
                case "turn" when IsGoingOn:
                case "last" when IsGoingOn:
                    var after = Played(rest);
                    if ((word == "last") == (after.Result == GameResult.InProgress)) throw Bad($"after it the game is {after.Result}");
                    (State, turns) = (after, turns + 1);
                    if (word == "last") (End, Winner) = (OnlineEnd.Played, after.WinningLine?.Side);
                    break;
                case "resign" when IsGoingOn:
                case "timeout" when IsGoingOn:
                    IsOwnEnd = IsMine(rest);
                    Winner = IsOwnEnd ? Mine.Opponent() : Mine;
                    End = word == "resign" ? OnlineEnd.Resigned : OnlineEnd.TimedOut;
                    break;
                case "stop" when IsGoingOn:
                    IsOwnEnd = IsMine(rest);
                    End = OnlineEnd.Stopped;
                    break;
                case "again" when End != OnlineEnd.None:
                    if (IsMine(rest)) WantsAgain = true;
                    else OtherWantsAgain = true;
                    break;
                case "left" when End != OnlineEnd.None:
                    OtherLeft |= !IsMine(rest);
                    break;
                default:
                    throw Bad("does not fit here");
            }
            Lines++;
        }

        void Begin(string text)
        {
            var parts = text.Split(' ');
            if (parts.Length != 4 || Whole(parts[0]) != Number + 1 || (parts[1] != "first" && parts[1] != "full"))
                throw new FormatException($"\"game {text}\" is not the next game.");
            var setup = Opening.On(parts[1] == "first" ? GameSetup.First : GameSetup.Default, Whole(parts[2]));
            Mine = IsMine(parts[3]) ? Side.X : Side.O;
            (State, Number, turns) = (GameState.Start(setup), Number + 1, 0);
            (End, Winner, IsOwnEnd, WantsAgain, OtherWantsAgain) = (OnlineEnd.None, null, false, false, false);
        }

        /// <summary>The game after one whole turn, written as its number and its moves.</summary>
        GameState Played(string text)
        {
            var space = text.IndexOf(' ');
            if (space < 0 || Whole(text.Substring(0, space)) != turns + 1) throw new FormatException($"Expected turn {turns + 1} but got \"{text}\".");
            var side = SideOf(turns + 1);
            var state = State;
            foreach (var move in text.Substring(space + 1).Split(',').Select(Move.Parse))
            {
                var result = state.TryApply(move);
                if (state.ToMove != side || result.Error != MoveError.None) throw new FormatException($"\"{move}\" in turn {text} is not allowed: {result.Error}.");
                state = result.State;
            }
            return state.ToMove != side ? state : throw new FormatException($"Turn {text} is not complete.");
        }

        /// <summary>The line for a turn that this seat has played, or null while it is not complete.</summary>
        /// <param name="played">A game that goes on from <see cref="State"/>.</param>
        public string? Turn(GameState played)
        {
            var moves = played.History.Skip(State.History.Count).ToList();
            if (moves.Count == 0 || played.ToMove == State.ToMove) return null;
            return $"{(played.Result == GameResult.InProgress ? "turn" : "last")} {turns + 1} {string.Join(", ", moves)}";
        }

        static Side SideOf(int turn) => turn % 2 == 1 ? Side.X : Side.O;

        bool IsMine(string text) => text == "0" || text == "1" ? text == seat.ToString(CultureInfo.InvariantCulture) : throw new FormatException($"\"{text}\" is no seat.");

        static int Whole(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number
            : throw new FormatException($"\"{text}\" is not a number.");
    }
}
