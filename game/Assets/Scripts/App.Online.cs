using System;
using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;
using UnityEngine;

namespace Caro5D.Game
{
    /// <summary>
    /// A game against somebody at another device. The room and the requests are the work of <see cref="OnlinePlay"/>. Here its
    /// game comes onto the table, where the other player takes the place of the computer.
    /// </summary>
    public sealed partial class App
    {
        /// <summary>Where the apps meet. For now a machine that only the devices of one Tailscale network can reach.</summary>
        const string ServerAddress = "http://100.88.147.101:8791/";

        const string OnlineKey = "online", CountedKey = "online-counted", StrangersKey = "online-tally";

        /// <summary>From this many seconds on the strip says that nothing is heard from the other app.</summary>
        const int AwayFrom = 40;

        /// <summary>A connection that breaks for a moment is nobody's business.</summary>
        const float CutFrom = 2;

        /// <summary>Time to finish a thought, in seconds, when the online game begins while something else is on the table.</summary>
        float OpensAfter => IsStill ? 2 : 10;

        Uri server = new Uri(ServerAddress);

        /// <summary>The seat in a room, from the moment it is asked for until the player leaves. Null otherwise.</summary>
        public OnlinePlay? Online { get; private set; }

        /// <summary>Why there is no room, after somebody asked for one.</summary>
        public string OnlineProblem { get; private set; } = "";

        /// <summary>What the player won and lost against strangers.</summary>
        public Tally Strangers { get; private set; }

        /// <summary>The number of the last game that was opened, or that waits behind "Continue".</summary>
        int opened;

        /// <summary>The room whose game is on the table, or null when something else is.</summary>
        OnlineRoom? table;

        /// <summary>True after the app was closed in a room: its game does not open by itself.</summary>
        bool resumes;

        /// <summary>When the game that has just begun comes onto the table.</summary>
        float? opensAt;

        float searchedFrom;
        float? cutFrom;
        bool asksAgain;
        string keptOnline = "", problemLogged = "";

        /// <summary>True when a game in the room has begun, whether it is over or not.</summary>
        public bool HasOnlineGame => Online?.Room != null && Online.Room.Number > 0;

        public bool IsMyOnlineTurn => HasOnlineGame && Online!.Room!.IsGoingOn && Online.Room.State.ToMove == Online.Room.Mine;

        /// <summary>True while the other player is looked for or waited for.</summary>
        public bool IsWaitingOnline => Online != null && !HasOnlineGame;

        Rival OnlineRival => Online!.IsStranger ? Rival.Stranger : Rival.Friend;

        /// <summary>The time for the turn, against a stranger.</summary>
        public int? SecondsLeft => table != null && !Session.IsOver ? Online?.SecondsLeft : null;

        /// <summary>True when another game in this room can be asked for.</summary>
        public bool CanAskAgain => table != null && Online != null && Session.Ended != OnlineEnd.Stopped && !table.IsBroken && !asksAgain && !table.WantsAgain && !table.OtherLeft;

        public void MakeRoom(bool full) => Enter(online => online.Make(full));
        public void JoinRoom(string code) => Enter(online => online.Join(code));
        public void FindOpponent() => Enter(online => online.Find());

        void Enter(Action<OnlinePlay> ask)
        {
            LeaveOnline();
            Online = new OnlinePlay(server);
            (opened, resumes, searchedFrom) = (0, false, Time.unscaledTime);
            ask(Online);
            FollowOnline();
        }

        /// <summary>Leaves the room for good. A game that goes on is lost.</summary>
        public void LeaveOnline()
        {
            Online?.Leave();
            ForgetRoom("");
        }

        void ForgetRoom(string problem)
        {
            (Online, table, opensAt, cutFrom, asksAgain, OnlineProblem) = (null, null, null, null, false, problem);
            if (keptOnline != "") Keep(OnlineKey, keptOnline = "");
            Hud.RefreshOnline();
        }

        /// <summary>When the app opens: back into the room where it was closed.</summary>
        void ReadOnline()
        {
            var tally = Kept(StrangersKey).Split(' ').Select(part => int.TryParse(part, out var number) ? number : 0).ToArray();
            Strangers = tally.Length == 4 ? new Tally(tally[0], tally[1], tally[2], tally[3]) : default;
            keptOnline = Kept(OnlineKey);
            if (keptOnline == "") return;
            var online = new OnlinePlay(server);
            try
            {
                online.GoOn(keptOnline);
                (Online, resumes) = (online, true);
            }
            catch (FormatException error)
            {
                Debug.LogWarning($"What was kept as \"{OnlineKey}\" cannot be read: {error.Message}");
                online.Dispose();
                Keep(OnlineKey, keptOnline = "");
            }
        }

        /// <summary>Once per frame: what has come from the server.</summary>
        void FollowOnline()
        {
            if (Online == null) return;
            var hadNote = OnlineNote != "";
            Online.Tick();
            cutFrom = Online.IsCut ? cutFrom ?? Time.unscaledTime : (float?)null;
            if (Online.Problem != problemLogged) Debug.LogWarning(problemLogged = Online.Problem);
            if (Online.Error != OnlineError.None)
            {
                LoseTheRoom();
                return;
            }

            // Somebody who looks for a stranger and closes the app is not looking any more.
            if (Online.Room != null && (HasOnlineGame || !Online.IsStranger) && Online.Write() is var now && now != keptOnline) Keep(OnlineKey, keptOnline = now);
            if (HasOnlineGame) FollowTheRoom(Online.Room!);
            if (hadNote != (OnlineNote != "")) MeasureNotes();
            Hud.RefreshOnline();
        }

        void FollowTheRoom(OnlineRoom room)
        {
            if (resumes) (resumes, opened) = (false, room.Number);
            // The server knows less than before, for example after its machine lost power. What it has counts.
            if (table != null && table != room) OpenOnline();
            if (room.Number != opened)
            {
                if (opensAt == null)
                {
                    opensAt = table != null || Hud.IsAtStart ? Time.unscaledTime : Time.unscaledTime + OpensAfter;
                    Speaker.Play(Sound.Alert);
                }
                if (Time.unscaledTime >= opensAt) OpenOnline();
            }
            if (table == null || Session.IsOver || room.End == OnlineEnd.None || room.End == OnlineEnd.Played) return;
            // What was played before the end is shown first.
            if (Session.State.History.Count >= room.State.History.Count) EndOnline(room.End, room.IsOwnEnd);
        }

        /// <summary>Brings the game of the room onto the table, or back in front.</summary>
        public void OpenOnline()
        {
            if (!HasOnlineGame) return;
            var room = Online!.Room!;
            Hud.CloseEverything();
            if (table != room || room.Number != opened)
            {
                Remember(PlayedKey, 1);
                Begin(new Session(room.State, room.Mine.Opponent(), null, OnlineRival), null, Level, null);
                (table, opened, opensAt, asksAgain) = (room, room.Number, null, false);
                PlanNext();
                // It may have been lost while the app was closed.
                CountResult();
            }
            else MayBePlanned();
            Refresh();

            // Behind a page nothing goes on, so the time to look begins now.
            void MayBePlanned() => plannedAt = Mathf.Max(plannedAt, Time.unscaledTime + .3f);
        }

        /// <summary>The game is over, and not by its rules.</summary>
        void EndOnline(OnlineEnd end, bool isOwn)
        {
            LightOff();
            View.Finish();
            (planned, thinking, aimed) = (null, null, null);
            View.Hover(null);
            Session.End(end, isOwn);
            Speaker.Play(Session.Winner == null ? Sound.Press : Session.Winner == Session.Computer ? Sound.Lose : Sound.Win);
            CountResult();
            MeasureNotes();
            Refresh();
        }

        public void GiveUpOnline()
        {
            if (table == null || Online == null || Session.IsOver) return;
            Online.Resign();
            EndOnline(OnlineEnd.Resigned, true);
        }

        void AskAgain()
        {
            if (!CanAskAgain) return;
            asksAgain = true;
            Online!.Again();
            Hud.Refresh(notice, lesson);
        }

        /// <summary>There is no such room, or not any more.</summary>
        void LoseTheRoom()
        {
            var (error, wasThere, isPlaying) = (Online!.Error, Online.Room != null, table != null && !Session.IsOver);
            Online.Dispose();
            ForgetRoom(wasThere ? Texts.RoomIsGone : Texts.Of(error));
            if (isPlaying)
            {
                EndOnline(OnlineEnd.Stopped, false);
                Say(Texts.RoomIsGone);
            }
        }

        /// <summary>
        /// The end of a game with a stranger goes into the tally, once, also when the app was closed and opened after it. Not
        /// when it ended before both had played: somebody may only have stopped looking at that moment.
        /// </summary>
        void CountStranger()
        {
            if (Session.Rival != Rival.Stranger || Online == null || Session.State.History.Count < 2 || !(Session.Winner is Side winner)) return;
            var game = $"{Online.Code} {opened}";
            if (Kept(CountedKey) == game) return;
            Strangers = Strangers.After(winner != Session.Computer);
            Keep(CountedKey, game);
            Keep(StrangersKey, $"{Strangers.Wins} {Strangers.Losses} {Strangers.Streak} {Strangers.Best}");
        }

        /// <summary>What the player should know about the room now, or nothing.</summary>
        public string OnlineNote
        {
            get
            {
                if (Online == null) return "";
                if (Time.unscaledTime - cutFrom > CutFrom) return Texts.NoConnection;
                var room = Online.Room;
                if (room == null) return Texts.Connecting;
                if (room.Number == 0) return Online.IsStranger ? Texts.Searching((int)(Time.unscaledTime - searchedFrom)) : Texts.InRoom(Online.Code);
                if (opensAt is float at) return Texts.Here(OnlineRival, Mathf.Max(0, Mathf.CeilToInt(at - Time.unscaledTime)));
                if (table == null) return Texts.ContinueOnline(IsMyOnlineTurn);
                if (!Session.IsOver) return Online.SecondsAway >= AwayFrom ? Texts.OtherIsAway(OnlineRival, Online.SecondsAway) : "";
                return room.OtherLeft ? Texts.OtherLeft : asksAgain || room.WantsAgain ? Texts.WaitForAgain : room.OtherWantsAgain ? Texts.OtherWantsAgain : "";
            }
        }

        /// <summary>The note was pressed.</summary>
        public void PressOnlineNote()
        {
            if (IsWaitingOnline) Hud.ShowOnline();
            else if (table == null) OpenOnline();
        }

        /// <summary>A phone that slept may wait for an answer that never comes.</summary>
        void OnApplicationPause(bool isPaused)
        {
            if (!isPaused) Online?.Hurry();
        }

        void OnDestroy() => Online?.Dispose();
    }
}
