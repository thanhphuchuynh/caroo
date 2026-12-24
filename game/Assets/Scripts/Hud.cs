using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    /// <summary>Everything around the table: whose turn it is, the buttons, the preview, the rules and the start screen.</summary>
    public sealed class Hud
    {
        /// <summary>What one player starts with, on the start screen.</summary>
        sealed class HandChoice
        {
            readonly SliderInt energy = new SliderInt(Texts.Energy, 0, 12) { showInputField = false, focusable = false };
            readonly Toggle expand = new Toggle(Texts.ExpandCard) { focusable = false };
            readonly Toggle rotate = new Toggle(Texts.RotateCard) { focusable = false };

            public VisualElement Element { get; }

            public HandChoice(Side side)
            {
                Element = new VisualElement();
                Element.AddToClassList("hand");
                var name = new Label($"{side}");
                name.AddToClassList("big");
                name.AddToClassList(side == Side.X ? "x" : "o");
                Element.Add(name);
                energy.RegisterValueChangedCallback(_ => energy.label = $"{Texts.Energy}: {energy.value}");
                Element.Add(energy);
                Element.Add(expand);
                Element.Add(rotate);
            }

            public PlayerSetup Value
            {
                get => new PlayerSetup(energy.value, expand.value ? 1 : 0, rotate.value ? 1 : 0);
                set
                {
                    energy.value = value.Energy;
                    expand.value = value.ExpandCards > 0;
                    rotate.value = value.RotateCards > 0;
                }
            }

            public void TakeCards() => expand.value = rotate.value = false;
        }

        readonly App app;
        readonly HandChoice x = new HandChoice(Side.X), o = new HandChoice(Side.O);
        readonly VisualElement start, rules, leave, preview, banner;
        readonly Label status, handX, handO, message, winner;
        readonly Button useCard, nearWins, tilt;
        readonly Dictionary<KeyCode, Action> keys;

        public Hud(VisualElement root, App app)
        {
            this.app = app;

            var box = Box(root, "status", "box");
            status = Text(box, "", "big");
            handX = Text(box, "", "x");
            handO = Text(box, "", "o");

            var bar = Box(root, "bar", "box");
            message = Text(bar, "", "message");
            message.name = "message";
            var buttons = Box(bar, "buttons", "row");
            useCard = Button(buttons, "use-card", Texts.UseCard, ToggleCard);
            nearWins = Button(buttons, "near-wins", Texts.MarkNearWins, app.ToggleNearWins);
            tilt = Button(buttons, "tilt", Texts.Tilt, app.ToggleTilt);
            Button(buttons, "due", Texts.BoardsToPlay, app.LookAtDueBoards);
            Button(buttons, "show-rules", Texts.ShowRules, () => Show(rules!, true));
            Button(buttons, "new-game", Texts.NewGame, AskNewGame);

            preview = Box(root, "preview", "box");
            banner = Box(root, "banner", "box");
            winner = Text(banner, "", "big");
            Button(banner, "again", Texts.NewGame, () => Show(start!, true), "main");

            start = Overlay(root, "start");
            var card = start.Q("card");
            Text(card, Texts.Title, "big");
            var hands = Box(card, "hands", "row");
            hands.Add(x.Element);
            hands.Add(o.Element);
            var sets = Box(card, "sets", "row");
            Button(sets, "first-game", Texts.FirstGame, () =>
            {
                x.TakeCards();
                o.TakeCards();
            });
            Button(sets, "full-game", Texts.FullGame, () => Choose(GameSetup.Default));
            var go = Box(card, "go", "row");
            Button(go, "play", Texts.Play, Play, "main");
            Button(go, "start-rules", Texts.ShowRules, () => Show(rules!, true));
            Choose(GameSetup.Default);

            leave = Overlay(root, "leave");
            Text(leave.Q("card"), Texts.LeaveGame, "big");
            var answers = Box(leave.Q("card"), "answers", "row");
            Button(answers, "leave-game", Texts.NewGame, () =>
            {
                Show(leave!, false);
                Show(start, true);
            }, "main");
            Button(answers, "keep-playing", Texts.KeepPlaying, () => Show(leave!, false));

            rules = Overlay(root, "rules");
            Text(rules.Q("card"), Texts.RulesTitle, "big");
            var scroll = new ScrollView { focusable = false };
            rules.Q("card").Add(scroll);
            Text(scroll, Texts.Rules, "rules-text");
            Button(rules.Q("card"), "close-rules", Texts.Close, () => Show(rules!, false), "main");

            Show(rules, false);
            Show(leave, false);

            keys = new Dictionary<KeyCode, Action>
            {
                [KeyCode.C] = ToggleCard,
                [KeyCode.H] = app.ToggleNearWins,
                [KeyCode.T] = app.ToggleTilt,
                [KeyCode.Space] = app.LookAtDueBoards,
                [KeyCode.L] = () => Show(rules, true),
                [KeyCode.Return] = () => app.Act(app.Session.Confirm),
                [KeyCode.KeypadEnter] = () => app.Act(app.Session.Confirm),
                [KeyCode.Escape] = () => app.Act(app.Session.Cancel),
            };
        }

        static VisualElement Box(VisualElement parent, string name, string style)
        {
            var box = new VisualElement { name = name };
            box.AddToClassList(style);
            parent.Add(box);
            return box;
        }

        static Label Text(VisualElement parent, string text, string style)
        {
            var label = new Label(text);
            label.AddToClassList(style);
            parent.Add(label);
            return label;
        }

        /// <summary>Buttons never get the focus. Otherwise Enter would confirm a move and press a button too.</summary>
        static Button Button(VisualElement parent, string name, string text, Action action, string? style = null)
        {
            var button = new Button(action) { name = name, text = text, focusable = false };
            if (style != null) button.AddToClassList(style);
            parent.Add(button);
            return button;
        }

        /// <summary>A card in the middle. The rest of the window is covered, so nothing behind it can be clicked.</summary>
        static VisualElement Overlay(VisualElement root, string name)
        {
            var overlay = Box(root, name, "overlay");
            Box(overlay, "card", "box");
            return overlay;
        }

        static void Show(VisualElement element, bool visible) => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        static bool IsShown(VisualElement element) => element.style.display != DisplayStyle.None;

        public void ShowStart(bool visible) => Show(start, visible);
        public void ShowRules() => Show(rules, true);

        /// <summary>Sets the start screen.</summary>
        public void Choose(GameSetup setup)
        {
            x.Value = setup.X;
            o.Value = setup.O;
        }

        void Play()
        {
            Show(start, false);
            app.StartGame(new GameSetup(x.Value, o.Value));
        }

        void AskNewGame()
        {
            var state = app.Session.State;
            Show(state.Result == GameResult.InProgress && state.History.Count > 0 ? leave : start, true);
        }

        void ToggleCard() => app.Act(() => app.Session.WantsCard = !app.Session.WantsCard);

        public void Press(KeyCode key)
        {
            var closes = key == KeyCode.Escape || (key == KeyCode.L && IsShown(rules));
            if (IsShown(rules))
            {
                if (closes) Show(rules, false);
            }
            else if (IsShown(leave))
            {
                if (closes) Show(leave, false);
            }
            else if (!IsShown(start) || key == KeyCode.L) keys[key]();
        }

        public IEnumerable<KeyCode> Keys => keys.Keys;
        public string Message => message.text;

        /// <param name="notice">Something the player should know that is not about the last move, or nothing.</param>
        public void Refresh(string notice)
        {
            var session = app.Session;
            var state = session.State;
            status.text = Texts.Status(state);
            status.EnableInClassList("x", (state.ToMove ?? state.WinningLine?.Side) == Side.X);
            status.EnableInClassList("o", (state.ToMove ?? state.WinningLine?.Side) == Side.O);
            handX.text = Texts.Hand(state, Side.X);
            handO.text = Texts.Hand(state, Side.O);

            message.text = string.Join(" ", new[] { session.Message, notice }.Where(t => t != ""));
            Show(message, message.text != "");
            useCard.EnableInClassList("on", session.WantsCard);
            useCard.SetEnabled(state.ToMove is Side side && state.ExpandCards(side) + state.RotateCards(side) > 0);
            nearWins.EnableInClassList("on", app.ShowNearWins);
            tilt.EnableInClassList("on", app.Rig.Tilted);

            Show(banner, state.Result != GameResult.InProgress);
            winner.text = Texts.Status(state);
            winner.EnableInClassList("x", state.WinningLine?.Side == Side.X);
            winner.EnableInClassList("o", state.WinningLine?.Side == Side.O);

            Show(preview, session.Pending != null);
            preview.Clear();
            if (session.Pending is Pending pending) ShowPreview(state, pending);
        }

        void ShowPreview(GameState state, Pending pending)
        {
            Text(preview, Texts.PreviewTitle, "big");
            foreach (var line in Texts.Preview(state, pending)) Text(preview, line, "line");

            var cards = new ScrollView { focusable = false };
            preview.Add(cards);
            foreach (var (card, error) in pending.Choices)
            {
                var button = Button(cards, $"card-{card}", Texts.Choice(card, error, state, pending.Move), () => app.Act(() => app.Session.ChooseCard(card)), "choice");
                button.SetEnabled(error == MoveError.None);
                button.EnableInClassList("on", card == pending.Move.Card);
            }

            var answers = Box(preview, "answers", "row");
            Button(answers, "confirm", Texts.Confirm, () => app.Act(app.Session.Confirm), "main");
            Button(answers, "cancel", Texts.Cancel, () => app.Act(app.Session.Cancel));
        }
    }
}
