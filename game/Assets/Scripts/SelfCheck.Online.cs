using System;
using System.Collections;
using System.IO;
using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    /// <summary>Playing over the internet, against a server on this machine: the app on one side, and this class on the other.</summary>
    public sealed partial class SelfCheck
    {
        /// <summary>-server: where the apps meet. Without it nobody answers, so no check can reach the real one by accident.</summary>
        public Uri Server => new Uri(Argument("-server") ?? "http://127.0.0.1:9/");

        /// <summary>The other player: a seat in the room without an app around it.</summary>
        sealed class Other
        {
            public readonly OnlinePlay Seat;
            public Func<GameState, Move>? Plays;
            GameState? state;
            int number;

            public Other(Uri server) => Seat = new OnlinePlay(server);

            public OnlineRoom Room => Seat.Room!;

            /// <summary>Hands over what came, and plays one stone when it is its turn.</summary>
            public void Follow()
            {
                Seat.Tick();
                if (Seat.Room == null || !Room.IsGoingOn) return;
                if (state == null || number != Room.Number || Room.State.History.Count > state.History.Count) (state, number) = (Room.State, Room.Number);
                if (Plays == null || state.ToMove != Room.Mine) return;
                state = state.TryApply(Plays(state)).State;
                Seat.Play(state);
            }
        }

        Other? other;

        void LateUpdate() => other?.Follow();

        Other NewOther()
        {
            other?.Seat.Leave();
            return other = new Other(Server);
        }

        static string Words(App app, string name) => app.Rig.Surface.panel.visualTree.Q(name) is VisualElement element && IsShown(element) ? (element as Label ?? element.Q<Label>()).text : "";

        static void Expect(string what, object? got, object? wanted)
        {
            if (!Equals(got, wanted)) Debug.LogError($"{what}: \"{got}\" instead of \"{wanted}\"");
        }

        /// <summary>A finger on a phone, else the mouse.</summary>
        IEnumerator Press(App app, string button)
        {
            if (!IsTouch)
            {
                yield return Click(app, button);
                yield break;
            }
            yield return null;
            yield return null;
            var root = app.Rig.Surface.panel.visualTree;
            var target = root.Q(button);
            if (target == null) Debug.LogError($"there is no {button}");
            else if (!IsInReach(root, target)) Debug.LogError($"{button} is covered or outside the window");
            else
            {
                Finger(app, 0, UnityEngine.TouchPhase.Began, target.worldBound.center);
                Finger(app, 0, UnityEngine.TouchPhase.Ended, target.worldBound.center);
                yield return null;
            }
        }

        /// <summary>-pictures folder: what the app looks like at this moment.</summary>
        IEnumerator Picture(string name)
        {
            if (!(Argument("-pictures") is string folder)) yield break;
            // In a check a board stops at the beginning of its way, until the next stone.
            GetComponent<App>().View.Finish();
            yield return Shoot(Path.Combine(folder, name + ".png"));
        }

        /// <summary>Everything lies inside the window, and no words are cut.</summary>
        static void Fits(App app, string page)
        {
            var root = app.Rig.Surface.panel.visualTree;
            foreach (var element in root.Q(page).Query<VisualElement>().Where(e => e is Button || e is Label).ToList().Where(IsShown))
                if (element.worldBound.xMin < root.worldBound.xMin || element.worldBound.xMax > root.worldBound.xMax || element.worldBound.yMin < root.worldBound.yMin || element.worldBound.yMax > root.worldBound.yMax)
                    Debug.LogError($"{page}: {element.name} \"{(element as Label)?.text}\" is at {element.worldBound}, outside the window");
        }

        IEnumerator MyTurn(App app, string when)
        {
            yield return WaitUntil(() => !app.IsBusy && !app.Session.IsComputersTurn, $"the turn of the player {when}", 8);
        }

        /// <summary>One stone. On a phone the first tap only shows where it would go.</summary>
        IEnumerator Stone(App app, Move move)
        {
            var before = app.Session.State.History.Count;
            yield return Play(app, move);
            if (IsTouch && app.Session.State.History.Count == before && app.Session.Pending == null) yield return Play(app, move);
        }

        /// <summary>The mouse plays a whole turn of ordinary stones. The computer may have answered at once afterwards.</summary>
        IEnumerator PlayTurn(App app, Func<GameState, Move> choose)
        {
            var side = app.Session.State.ToMove;
            for (var isMine = true; isMine && !app.Session.IsOver;)
            {
                var before = app.Session.State;
                var move = choose(before);
                yield return Stone(app, move);
                if (app.Session.State.History.Count <= before.History.Count)
                {
                    Debug.LogError($"{move} was not played. {app.Hud.Message}");
                    yield break;
                }
                isMine = before.TryApply(move).State.ToMove == side;
                while (app.Rig.IsGliding) yield return null;
            }
        }

        /// <summary>
        /// A room for a friend, a whole game in it, another one with the sides swapped, the app closed in the middle of a turn,
        /// giving up, and a room of the friend that is joined with its code.
        /// </summary>
        IEnumerator WithAFriend(App app)
        {
            var root = app.Rig.Surface.panel.visualTree;
            for (var i = 0; i < 3; i++) yield return null;
            Fits(app, "start");
            yield return Picture("start");
            yield return Press(app, "online");
            yield return Press(app, "room-full");
            yield return null;
            Fits(app, "online-page");
            yield return Picture("page");
            yield return Press(app, "make-room");
            yield return WaitUntil(() => app.Online?.Code.Length == 6, "the code of the room");
            yield return null;
            var code = app.Online!.Code;
            Expect("the page shows the code", Words(app, "wait-title"), Texts.Halves(code));
            Expect("and says what to do", Words(app, "wait-note"), Texts.TellTheCode);
            for (var i = 0; i < 3; i++) yield return null;
            Fits(app, "online-page");
            yield return Picture("code");
            yield return Press(app, "copy");
            Expect("the button for copying", Words(app, "copy"), Texts.Copied);

            // The friend comes, and the table is there at once.
            var friend = NewOther();
            friend.Seat.Join(code.ToLowerInvariant());
            yield return WaitUntil(() => app.Session.IsRemote && !app.Hud.IsCovering && friend.Seat.Room?.Number == 1, "the game");
            Expect("the sides", friend.Room.Mine, app.Session.Computer);
            Expect("the first stones", GameRecord.Write(friend.Room.State), GameRecord.Write(app.Session.State));
            Expect("cards of a full game", app.Session.State.Setup.X.ExpandCards, 1);
            Expect("a clock between friends", Words(app, "clock"), "");

            // A whole game. The mouse plays like the normal computer, and the friend like the easy one.
            friend.Plays = state => new Bot(state.History.Count, Level.Easy).Choose(state);
            for (var turn = 0; turn < 100 && !app.Session.IsOver; turn++)
            {
                // Late in a long game a turn has several stones, and each may go back in time, which takes seconds to see.
                yield return WaitUntil(() => app.Session.IsOver || (!app.IsBusy && !app.Session.IsComputersTurn), "a turn of the friend", 25);
                if (app.Session.IsOver) break;
                var (move, played) = (new Bot(turn, Level.Normal).Choose(app.Session.State), app.Session.State.History.Count);
                yield return Stone(app, move);
                if (app.Session.State.History.Count == played)
                {
                    Debug.LogError($"{move} was not played after {played} stones. {app.Hud.Message} pending {app.Session.Pending} glide {app.Rig.IsGliding} at {app.Rig.ToPanel(app.View.InSpace(new Spot(move.Timeline, move.Board, move.Cell)))} of {app.Rig.PanelSize}\n{GameRecord.Write(app.Session.State)}");
                    break;
                }
                if (turn == 3) yield return Picture("game");
            }
            yield return WaitUntil(() => app.IsResultShown && friend.Room.End != OnlineEnd.None, "the end of the game");
            Expect("the end", (friend.Room.End, friend.Room.Winner), (OnlineEnd.Played, app.Session.Winner));
            Expect("both have the same game", GameRecord.Write(friend.Room.State), GameRecord.Write(app.Session.State));
            for (var i = 0; i < 3; i++) yield return null;
            var isWon = app.Session.Winner != app.Session.Computer;
            Expect("the strip", root.Q("turn").Q<Label>().text, Texts.Status(app.Session.State, app.Session.Computer, Rival.Friend));
            Expect("points", app.IsScored || Words(app, "score") != "", false);
            Expect("a tally", Words(app, "tally"), "");
            yield return Picture("end");

            // Another game: it begins when both want it, and the sides are swapped.
            var side = friend.Room.Mine;
            friend.Plays = null;
            yield return Press(app, "play-again");
            yield return WaitUntil(() => Words(app, "online-note") == Texts.WaitForAgain && !IsShown(root.Q("play-again")), "the note that the friend is asked");
            if (app.Session.State.History.Count == 0) Debug.LogError("the next game began without the friend");
            friend.Seat.Again();
            yield return WaitUntil(() => app.Session.State.History.Count == 0 && friend.Room.Number == 2, "the second game");
            Expect("the sides are swapped", ((Side?)friend.Room.Mine, app.Session.Computer), ((Side?)side.Opponent(), (Side?)side.Opponent()));

            // Go back in time, so that a turn has two stones. One of them can be taken back, and is gone when the app closes.
            friend.Plays = FarAway;
            for (var turn = 0; turn < 2; turn++)
            {
                yield return MyTurn(app, "before the jump");
                yield return PlayTurn(app, FarAway);
            }
            yield return MyTurn(app, "for the jump");
            var jump = app.Session.State.LegalMoves().First(m => m.Card == Card.None && app.Session.State.IsOld(m.Timeline, m.Board));
            yield return Play(app, jump);
            for (var turn = 0; turn < 4; turn++)
            {
                yield return MyTurn(app, "after the jump");
                if (app.Session.State.PlayableTimelines.Count > 1) break;
                yield return PlayTurn(app, FarAway);
            }
            var whole = app.Session.State.History.Count;
            Expect("boards to play", app.Session.State.PlayableTimelines.Count, 2);
            yield return Stone(app, FarAway(app.Session.State));
            Expect("one of two stones", (app.Session.State.History.Count, app.Session.CanUndo, app.Session.IsComputersTurn), (whole + 1, true, false));
            yield return Press(app, "undo");
            Expect("taken back", app.Session.State.History.Count, whole);
            yield return Stone(app, FarAway(app.Session.State));

            app.Reopen();
            yield return WaitUntil(() => app.HasOnlineGame && Words(app, "online") == Texts.ContinueOnline(true), "the game on the start page");
            Expect("the start page is there", (app.Session.IsRemote, app.Hud.IsCovering), (false, true));
            for (var i = 0; i < 3; i++) yield return null;
            Fits(app, "start");
            yield return Picture("continue");
            yield return Press(app, "online");
            Expect("back at the table", (app.Session.IsRemote, app.Hud.IsCovering, app.Session.State.History.Count), (true, false, whole));
            yield return PlayTurn(app, FarAway);
            Expect("the last stone of a turn", app.Session.CanUndo, false);
            yield return MyTurn(app, "after coming back");
            Expect("the friend goes on", friend.Room.State.History.Count >= whole + 3, true);

            // To the start page, a game against the computer there, and back.
            yield return Press(app, "new-game");
            Expect("the question", IsShown(root.Q("leave-online")), true);
            for (var i = 0; i < 3; i++) yield return null;
            Fits(app, "leave-online");
            yield return Picture("leave");
            yield return Press(app, "to-start");
            app.Think = (seed, level, state) => FarAway(state);
            yield return Press(app, "play");
            yield return WaitUntil(() => !app.Session.IsRemote && Words(app, "online-note") == Texts.ContinueOnline(true), "the note that the friend waits");
            yield return Picture("note");
            yield return Press(app, "online-note");
            Expect("the online game is back", (app.Session.IsRemote, app.Session.IsOver), (true, false));

            yield return Press(app, "new-game");
            yield return Press(app, "stay-online");
            Expect("still there", (app.Session.IsOver, app.Hud.IsCovering), (false, false));
            yield return Press(app, "new-game");
            yield return Press(app, "give-up-online");
            Expect("given up", (app.Session.Ended, app.Session.Winner, root.Q("turn").Q<Label>().text), (OnlineEnd.Resigned, app.Session.Computer, Texts.Status(app.Session)));
            yield return WaitUntil(() => friend.Room.End == OnlineEnd.Resigned && friend.Room.Winner == friend.Room.Mine, "the friend to hear it");
            for (var i = 0; i < 3; i++) yield return null;
            yield return Picture("given-up");
            var stones = app.Session.State.History.Count;
            app.Act(() => app.Session.Click(new Spot(app.Session.State.Timelines[0].Id, app.Session.State.Timelines[0].Latest.Number, new Cell(2, 2))));
            Expect("stones after the end", app.Session.State.History.Count, stones);
            friend.Seat.Again();
            yield return WaitUntil(() => Words(app, "online-note") == Texts.OtherWantsAgain, "the wish of the friend");
            yield return Press(app, "again");
            yield return WaitUntil(() => friend.Room.OtherLeft, "the friend to hear that nobody is there");
            Expect("the room is left", (app.Online == null, Words(app, "online"), app.Hud.IsCovering), (true, Texts.PlayOnline, true));
            app.Reopen();
            Expect("after opening the app again", app.Online == null, true);

            // Into the room of a friend, with a wrong code first.
            friend = NewOther();
            friend.Seat.Make(false);
            yield return WaitUntil(() => friend.Seat.Code != "", "the room of the friend");
            yield return Press(app, "online");
            if (IsTouch) foreach (var letter in "ABCDEFG") yield return Press(app, $"letter-{letter}");
            else foreach (var letter in "abc-1defg") app.Hud.Type(letter);
            Expect("what was typed", Words(app, "typed-code"), "ABC DEF");
            yield return Press(app, "join");
            yield return WaitUntil(() => Words(app, "online-problem") == Texts.Of(OnlineError.NoRoom), "that there is no such room");
            for (var i = 0; i < 3; i++) yield return null;
            Fits(app, "online-page");
            yield return Picture("no-room");
            if (IsTouch)
            {
                for (var i = 0; i < 6; i++) yield return Press(app, "letter-back");
                Expect("everything is deleted", root.Q("join").enabledSelf, false);
                foreach (var letter in friend.Seat.Code) yield return Press(app, $"letter-{letter}");
            }
            else app.Hud.PasteCode($"Room {Texts.Halves(friend.Seat.Code)}. Come!");
            Expect("the code of the friend", Words(app, "typed-code"), Texts.Halves(friend.Seat.Code));
            yield return Press(app, "join");
            yield return WaitUntil(() => app.Session.IsRemote && !app.Hud.IsCovering, "the game in the room of the friend");
            Expect("cards of a first game", app.Session.State.Setup.X.ExpandCards, 0);

            // The friend gives up.
            friend.Seat.Resign();
            yield return WaitUntil(() => app.Session.Ended == OnlineEnd.Resigned, "the friend to give up");
            Expect("won", app.Session.Winner, app.Session.Computer!.Value.Opponent());
            friend.Seat.Leave();
            other = null;
            yield return WaitUntil(() => Words(app, "online-note") == Texts.OtherLeft && !IsShown(root.Q("play-again")), "that the friend has left");
            yield return Press(app, "again");
            Expect("friends do not count", app.Strangers.Wins + app.Strangers.Losses, 0);
        }

        /// <summary>
        /// Looks for a stranger while playing the computer and while in a run, lets the time run out on both sides, and sees
        /// every game once in the tally. The server gives five seconds for a turn.
        /// </summary>
        IEnumerator WithStrangers(App app)
        {
            var root = app.Rig.Surface.panel.visualTree;
            app.Think = (seed, level, state) => FarAway(state);
            yield return Press(app, "online");
            yield return Press(app, "find");
            yield return WaitUntil(() => app.Online?.Room != null && Words(app, "wait-title").StartsWith(Texts.Searching(0).Split('0')[0]), "the search");
            for (var i = 0; i < 3; i++) yield return null;
            Fits(app, "online-page");
            yield return Picture("search");
            yield return Press(app, "close-online");
            Expect("the button on the start page", Words(app, "online"), app.OnlineNote);
            yield return Press(app, "play");
            yield return PlayTurn(app, FarAway);
            yield return MyTurn(app, "against the computer");
            Expect("against the computer", (app.Session.IsRemote, app.Session.State.History.Count >= 2, Words(app, "online-note")), (false, true, app.OnlineNote));
            yield return Picture("search-while-playing");
            // The page over the game, and back to the game.
            yield return Press(app, "online-note");
            Expect("the page over the game", app.Hud.IsCovering, true);
            yield return Press(app, "close-online");
            Expect("the game is still there", (app.Hud.IsCovering, app.Session.IsRemote), (false, false));

            var stranger = NewOther();
            stranger.Seat.Find();
            yield return WaitUntil(() => Words(app, "online-note").StartsWith(Texts.Here(Rival.Stranger, 0).Split('·')[0]), "the note that somebody is there");
            Expect("not at once", app.Session.IsRemote, false);
            yield return Picture("found");
            yield return WaitUntil(() => app.Session.IsRemote, "the game", 12);
            Expect("the rival", (app.Session.Rival, stranger.Seat.IsStranger, stranger.Room.Mine), (Rival.Stranger, true, app.Session.Computer!.Value));
            yield return WaitUntil(() => Words(app, "clock").StartsWith("0:"), "the clock");
            yield return Picture("clock");

            // Both play, then the player does nothing.
            stranger.Plays = FarAway;
            yield return MyTurn(app, "against the stranger");
            yield return PlayTurn(app, FarAway);
            yield return MyTurn(app, "after the stranger");
            if (app.Session.State.History.Count < 2) yield return PlayTurn(app, FarAway);
            yield return WaitUntil(() => app.Session.Ended == OnlineEnd.TimedOut, "the end of the time", 12);
            Expect("lost by time", (app.Session.Winner, app.Session.IsOwnEnd, app.Strangers.Wins, app.Strangers.Losses), (app.Session.Computer, true, 0, 1));
            for (var i = 0; i < 3; i++) yield return null;
            Expect("the tally on the strip", Words(app, "tally"), Texts.OfStrangers(app.Strangers));
            Expect("the clock is gone", Words(app, "clock"), "");
            yield return Picture("time-over");

            // The app is closed and opened after the end: it counts only once.
            app.Reopen();
            yield return WaitUntil(() => app.HasOnlineGame, "the game that is over");
            yield return Press(app, "online");
            yield return WaitUntil(() => app.Session.Ended == OnlineEnd.TimedOut, "its end");
            Expect("counted twice", (app.Strangers.Wins, app.Strangers.Losses), (0, 1));

            // Again, with the key that the button names, and now the stranger does nothing after its first turn.
            app.Hud.Press(KeyCode.Return);
            stranger.Seat.Again();
            yield return WaitUntil(() => app.Session.IsRemote && !app.Session.IsOver && stranger.Room.Number == 2, "the second game");
            yield return MyTurn(app, "in the second game");
            yield return PlayTurn(app, FarAway);
            if (app.Session.State.History.Count < 2)
            {
                yield return MyTurn(app, "once more");
                yield return PlayTurn(app, FarAway);
            }
            stranger.Plays = null;
            if (!app.Session.IsComputersTurn) yield return PlayTurn(app, FarAway);
            yield return WaitUntil(() => app.Session.IsOver || !app.Session.IsComputersTurn, "the time of the stranger", 12);
            if (!app.Session.IsOver)
            {
                // It had played already when it was told to stop.
                yield return MyTurn(app, "the last time");
                yield return PlayTurn(app, FarAway);
                yield return WaitUntil(() => app.Session.IsOver, "the time of the stranger", 12);
            }
            Expect("won by time", (app.Session.Ended, app.Session.IsOwnEnd, app.Strangers.Wins, app.Strangers.Losses), (OnlineEnd.TimedOut, false, 1, 1));

            // Once more. The app is closed when the stranger has four in a row, and the fifth stone counts all the same.
            stranger.Plays = InARow;
            yield return Press(app, "play-again");
            stranger.Seat.Again();
            yield return WaitUntil(() => app.Session.IsRemote && !app.Session.IsOver && stranger.Room.Number == 3, "the third game");
            int Stones() => app.Session.State.History.Count(m => GameState.MoverOf(m.Board) == app.Session.Computer);
            for (var turn = 0; turn < 5; turn++)
            {
                yield return MyTurn(app, "in the third game");
                var isLast = Stones() == 4;
                yield return PlayTurn(app, FarAway);
                if (isLast) break;
            }
            Expect("stones of the stranger", Stones(), 4);
            app.Reopen();
            yield return WaitUntil(() => app.HasOnlineGame && !app.Online!.Room!.IsGoingOn, "the lost game");
            yield return Press(app, "online");
            Expect("lost while the app was closed", (app.Session.Winner == app.Session.Computer, app.Session.State.WinningLine != null, app.Strangers.Wins, app.Strangers.Losses), (true, true, 1, 2));
            app.Reopen();
            yield return WaitUntil(() => app.HasOnlineGame, "the lost game once more");
            yield return Press(app, "online");
            Expect("counted only once", (app.Strangers.Wins, app.Strangers.Losses), (1, 2));
            yield return Press(app, "again");
            Expect("the room is left", app.Online == null, true);

            // In a run. The run waits as it was.
            yield return Press(app, "run");
            yield return MyTurn(app, "in the run");
            yield return PlayTurn(app, state => Ordinary(state).First());
            yield return MyTurn(app, "in the run");
            var (run, inRun) = (app.Run, app.Session.State.History.Count);
            app.FindOpponent();
            yield return WaitUntil(() => app.Online?.Room != null, "the second search");
            stranger = NewOther();
            stranger.Seat.Find();
            yield return WaitUntil(() => app.Session.IsRemote, "the game instead of the run", 12);
            Expect("the run", (app.IsRunGame, app.HasRun, app.Run == run), (false, true, true));
            yield return Press(app, "new-game");
            Expect("what is said about the time", Words(app, "waits-for-you"), Texts.WaitsForYou(Rival.Stranger));
            yield return Press(app, "give-up-online");
            Expect("nobody had played, so it does not count", (app.Strangers.Wins, app.Strangers.Losses), (1, 2));
            yield return Press(app, "again");
            yield return Press(app, "run");
            Expect("back in the run", (app.IsRunGame, app.Session.State.History.Count), (true, inRun));

            // A search that is given up leaves nobody behind.
            stranger.Seat.Leave();
            other = null;
            app.FindOpponent();
            yield return WaitUntil(() => app.Online?.Room != null, "the third search");
            app.LeaveOnline();
            yield return new WaitForSecondsRealtime(.5f);
            stranger = NewOther();
            stranger.Seat.Find();
            yield return WaitUntil(() => stranger.Seat.Room != null, "the seat of the stranger");
            yield return new WaitForSecondsRealtime(.5f);
            Expect("somebody was met who had stopped looking", stranger.Room.Number, 0);
            stranger.Seat.Leave();
            other = null;
        }

        /// <summary>Nobody answers: the page says so, and everything else goes on.</summary>
        IEnumerator WithoutAServer(App app)
        {
            yield return Press(app, "online");
            yield return Press(app, "make-room");
            Expect("at first", Words(app, "wait-title"), Texts.Connecting);
            yield return WaitUntil(() => Words(app, "wait-title") == Texts.NoConnection, "that there is no connection", 8);
            yield return Picture("no-connection");
            yield return Press(app, "cancel-online");
            yield return null;
            Expect("the choice is back", IsShown(app.Rig.Surface.panel.visualTree.Q("online-choose")), true);
            yield return Press(app, "find");
            yield return Press(app, "close-online");
            yield return Press(app, "play");
            yield return MyTurn(app, "without a server");
            yield return PlayTurn(app, FarAway);
            Expect("the game goes on", app.Session.State.History.Count > 0, true);
            app.Reopen();
            Expect("nothing is kept of a search", app.Online == null, true);
        }
    }
}
