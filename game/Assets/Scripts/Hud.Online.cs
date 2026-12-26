using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    /// <summary>The page for playing over the internet, the note about it over the table, and the question before leaving.</summary>
    public sealed partial class Hud
    {
        const string CodeLetters = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        const int CodeLength = 6;

        // Made by BuildOnline, which the constructor calls.
        VisualElement onlinePage = null!, onlineChoose = null!, onlineWait = null!, leaveOnline = null!;
        Label strangers = null!, typed = null!, onlineProblem = null!, waitTitle = null!, waitNote = null!, waitsForYou = null!, clock = null!;
        Button online = null!, note = null!, join = null!, copy = null!, roomFirst = null!, roomFull = null!;
        string code = "";
        bool isRoomFull;

        /// <summary>True while nothing is on the table that would be interrupted.</summary>
        public bool IsAtStart => IsShown(start) || IsShown(onlinePage);

        /// <summary>True while letters that are typed belong to a code.</summary>
        public bool IsTyping => IsShown(onlinePage) && IsShown(onlineChoose) && !IsShown(rules);

        void BuildOnline(VisualElement root)
        {
            onlinePage = Overlay(root, "online-page", true);
            var card = onlinePage.Q("card");
            Text(card, Texts.PlayOnline, "big");

            // Nobody was asked for yet.
            onlineChoose = Box(card, "online-choose", "column");
            Button(onlineChoose, "find", Texts.FindOpponent, app.FindOpponent, "main");
            Text(onlineChoose, Texts.AboutStrangers, "small");
            strangers = Named(Text(onlineChoose, "", "small"), "strangers");
            Text(onlineChoose, Texts.WithAFriend, "group-name");
            var rooms = Box(onlineChoose, "rooms", "row");
            roomFirst = Button(rooms, "room-first", Texts.FirstGame, () => ChooseRoom(false));
            roomFull = Button(rooms, "room-full", Texts.FullGame, () => ChooseRoom(true));
            Button(rooms, "make-room", Texts.MakeRoom, () => app.MakeRoom(isRoomFull), "main");
            Text(onlineChoose, Texts.TypeTheCode, "small");
            var row = Box(onlineChoose, "code-row", "row");
            typed = Named(Text(row, "", "code"), "typed-code");
            Button(row, "paste", Texts.Paste, () => PasteCode(GUIUtility.systemCopyBuffer));
            join = Button(row, "join", Texts.JoinRoom, () => app.JoinRoom(code), "main");
            if (App.IsTouch)
            {
                // A pad of its own, because the keyboard of the phone would cover the page.
                var pad = Box(onlineChoose, "pad", "row");
                foreach (var letter in CodeLetters) Button(pad, $"letter-{letter}", letter.ToString(), () => Type(letter), "letter");
                Button(pad, "letter-back", Texts.Delete, () => Type('\b'), "letter");
            }
            onlineProblem = Named(Text(onlineChoose, "", "problem"), "online-problem");

            // Waiting for the other player.
            onlineWait = Box(card, "online-wait", "column");
            waitTitle = Named(Text(onlineWait, "", "code"), "wait-title");
            waitNote = Named(Text(onlineWait, "", "small"), "wait-note");
            var answers = Box(onlineWait, "wait-answers", "row");
            copy = Button(answers, "copy", Texts.Copy, () =>
            {
                if (!Application.isBatchMode) GUIUtility.systemCopyBuffer = app.Online?.Code ?? "";
                copy.Q<Label>().text = Texts.Copied;
            }, "main");
            Button(answers, "cancel-online", Texts.StopWaiting, app.LeaveOnline);
            Key(Button(card, "close-online", Texts.Close, () => Show(onlinePage, false)), "Esc");
            Show(onlinePage, false);
            ChooseRoom(!App.IsNew);
            Type(' ');

            leaveOnline = Overlay(root, "leave-online", true);
            Text(leaveOnline.Q("card"), Texts.LeaveOnline, "big");
            waitsForYou = Named(Text(leaveOnline.Q("card"), "", "small"), "waits-for-you");
            var ways = Box(leaveOnline.Q("card"), "answers", "row");
            Key(Button(ways, "stay-online", Texts.KeepPlaying, () => Show(leaveOnline, false), "main"), "Esc");
            Button(ways, "to-start", Texts.ToStartPage, () =>
            {
                Show(leaveOnline, false);
                ShowStart(true);
            });
            Button(ways, "give-up-online", Texts.GiveUp, () =>
            {
                Show(leaveOnline, false);
                app.GiveUpOnline();
            });
            Show(leaveOnline, false);
        }

        void ChooseRoom(bool full)
        {
            isRoomFull = full;
            roomFirst.EnableInClassList("on", !full);
            roomFull.EnableInClassList("on", full);
        }

        /// <summary>A key or a letter of the pad. What cannot be in a code is left out.</summary>
        public void Type(char letter)
        {
            letter = char.ToUpperInvariant(letter);
            if (letter == '\b') code = code.Length > 0 ? code.Substring(0, code.Length - 1) : "";
            else if (code.Length < CodeLength && CodeLetters.IndexOf(letter) >= 0) code += letter;
            typed.text = Texts.Halves(code.PadRight(CodeLength, '·'));
            join.SetEnabled(code.Length == CodeLength);
        }

        /// <summary>A code from somewhere else, also with a space in it or with words around it.</summary>
        public void PasteCode(string text)
        {
            var words = text.ToUpperInvariant().Split(' ', '\n', '\t', '\r', ':', '.', ',');
            bool IsCode(string word) => word.Length == CodeLength && word.All(letter => CodeLetters.IndexOf(letter) >= 0);
            var found = words.Concat(words.Zip(words.Skip(1), (a, b) => a.Length == 3 ? a + b : "")).LastOrDefault(IsCode);
            if (found == null) return;
            code = found;
            Type(' ');
        }

        /// <summary>Over whatever is there, so that a game against the computer is still there afterwards.</summary>
        public void ShowOnline()
        {
            Show(onlinePage, true);
            copy.Q<Label>().text = Texts.Copy;
            RefreshOnline();
        }

        /// <summary>From the start screen.</summary>
        void PressOnline()
        {
            if (app.HasOnlineGame) app.OpenOnline();
            else ShowOnline();
        }

        /// <summary>The online game comes onto the table.</summary>
        public void CloseEverything()
        {
            foreach (var page in new[] { start, rules, leave, puzzleList, shop, runEnd, onlinePage, leaveOnline }) Show(page, false);
            Show(game, true);
        }

        /// <summary>The table is left. A game that is over leaves its room too.</summary>
        void LeaveTheTable()
        {
            if (app.Session.IsRemote && app.Session.IsOver) app.LeaveOnline();
            ShowStart(true);
        }

        /// <summary>What changes by itself: how long it has been looking, the time for the turn, whether the other one is there.</summary>
        public void RefreshOnline()
        {
            var text = app.OnlineNote;
            Set(online, app.HasOnlineGame ? Texts.ContinueOnline(app.IsMyOnlineTurn) : app.Online != null ? text : Texts.PlayOnline);
            online.EnableInClassList("on", app.Online != null);
            Set(note, text);
            Show(note, text != "");
            clock.text = app.SecondsLeft is int left ? Texts.Clock(left) : "";
            Show(clock, clock.text != "");
            clock.EnableInClassList("hurry", app.SecondsLeft < 20 && !app.Session.IsComputersTurn);
            if (app.Session.IsRemote && app.Session.IsOver) Show(playAgain, app.CanAskAgain);
            if (!IsShown(onlinePage)) return;

            Show(onlineChoose, app.Online == null);
            Show(onlineWait, app.Online != null);
            onlineProblem.text = app.OnlineProblem;
            Show(onlineProblem, onlineProblem.text != "");
            strangers.text = app.Strangers.Wins + app.Strangers.Losses > 0 ? Texts.OfStrangers(app.Strangers) : "";
            Show(strangers, strangers.text != "");
            var hasCode = app.Online != null && !app.Online.IsStranger && app.Online.Code != "";
            waitTitle.text = hasCode ? Texts.Halves(app.Online!.Code) : text;
            waitNote.text = hasCode ? (text == Texts.NoConnection ? text : Texts.TellTheCode) : "";
            Show(waitNote, waitNote.text != "");
            Show(copy, hasCode);

            static void Set(Button button, string caption) => button.Q<Label>().text = caption;
        }
    }
}
