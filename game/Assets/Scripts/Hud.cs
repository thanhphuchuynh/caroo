using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    /// <summary>Everything around the table: the two players, the turn, the preview, the buttons, the rules and the start screen.</summary>
    public sealed class Hud
    {
        /// <summary>What one player starts with, on the start screen.</summary>
        sealed class HandChoice
        {
            readonly SliderInt energy = new SliderInt(Texts.Energy, 0, 12) { showInputField = false, focusable = false };
            readonly Toggle expand = new Toggle(Texts.ExpandCard) { focusable = false };
            readonly Toggle rotate = new Toggle(Texts.RotateCard) { focusable = false };

            public VisualElement Element { get; } = new VisualElement();

            public HandChoice(Side side)
            {
                Element.AddToClassList("choice");
                Text(Element, $"{side}", "big").AddToClassList(ClassOf(side));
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

        /// <summary>What one player has left: a dot for each energy, and the two cards, which are buttons.</summary>
        sealed class Hand
        {
            readonly Side side;
            readonly VisualElement box, dots;
            readonly Label energy;
            readonly Button expand, rotate;

            public Hand(VisualElement parent, Side side, App app)
            {
                this.side = side;
                box = Box(parent, $"hand-{side}", "box");
                box.AddToClassList("hand");
                var top = Box(box, "top", "row");
                Text(top, $"{side}", "glyph").AddToClassList(ClassOf(side));
                var right = Box(top, "energy", "energy");
                energy = Text(right, "", "small");
                dots = Box(right, "dots", "row");
                var cards = Box(box, "cards", "row");
                expand = Button(cards, $"expand-{side}", Texts.Expand, () => app.Act(() => app.Session.Want(Card.Expand)), "card");
                rotate = Button(cards, $"rotate-{side}", Texts.Rotate, () => app.Act(() => app.Session.Want(Card.Rotate90)), "card");
            }

            public void Refresh(Session session)
            {
                var state = session.State;
                var setup = side == Side.X ? state.Setup.X : state.Setup.O;
                var isMoving = state.ToMove == side;
                box.EnableInClassList("moving", isMoving);

                energy.text = $"{Texts.Energy} {state.Energy(side)}/{setup.Energy}";
                var left = state.Energy(side);
                var after = session.Pending != null && isMoving ? session.Shown.Energy(side) : left;
                dots.Clear();
                for (var i = 0; i < setup.Energy; i++)
                    Box(dots, "", "dot").AddToClassList(i < after ? ClassOf(side) + "-dot" : i < left ? "spent" : "none");

                var card = isMoving ? session.Pending?.Move.Card ?? session.Wants : Card.None;
                Refresh(expand, setup.ExpandCards, isMoving, state.ExpandCards(side), card == Card.Expand);
                Refresh(rotate, setup.RotateCards, isMoving, state.RotateCards(side), card.IsRotation());
            }

            static void Refresh(Button button, int atStart, bool isMoving, int left, bool isTaken)
            {
                Show(button, atStart > 0);
                button.SetEnabled(isMoving && left > 0);
                button.EnableInClassList("used", left == 0);
                button.EnableInClassList("on", isTaken);
            }
        }

        readonly App app;
        readonly HandChoice x = new HandChoice(Side.X), o = new HandChoice(Side.O);
        readonly Hand[] hands;
        readonly VisualElement game, turn, preview, start, rules, leave;
        readonly Label status, todo, message;
        readonly Button nearWins, look, light, again;
        readonly Dictionary<KeyCode, Action> keys;

        public Hud(VisualElement root, App app)
        {
            this.app = app;

            game = Box(root, "game", "cover");
            game.pickingMode = PickingMode.Ignore;
            hands = new[] { new Hand(game, Side.X, app), new Hand(game, Side.O, app) };

            var middle = Box(game, "middle", "column");
            middle.pickingMode = PickingMode.Ignore;
            turn = Box(middle, "turn", "column");
            status = Text(turn, "", "big");
            todo = Text(turn, "", "small");
            again = Button(turn, "again", Texts.NewGame, () => ShowStart(true));
            message = Text(middle, "", "message");

            var tools = Box(game, "tools", "row");
            tools.pickingMode = PickingMode.Ignore;
            Button(tools, "due", Texts.BoardsToPlay, app.LookAtDueBoards);
            Button(tools, "everything", Texts.Everything, app.LookAtEverything);
            look = Button(tools, "look", Texts.NextLook, app.NextLook);
            light = Button(tools, "light", Texts.LightTable, app.NextLight);
            nearWins = Button(tools, "near-wins", Texts.MarkNearWins, app.ToggleNearWins);
            Button(tools, "show-rules", Texts.ShowRules, ShowRules);
            Button(tools, "new-game", Texts.NewGame, AskNewGame);

            preview = Box(game, "preview", "box");

            start = Overlay(root, "start");
            var card = start.Q("card");
            Text(card, Texts.Title, "title");
            var choices = Box(card, "choices", "row");
            choices.Add(x.Element);
            choices.Add(o.Element);
            var sets = Box(card, "sets", "row");
            Button(sets, "first-game", Texts.FirstGame, () =>
            {
                x.TakeCards();
                o.TakeCards();
            });
            Button(sets, "full-game", Texts.FullGame, () => Choose(GameSetup.Default));
            var go = Box(card, "go", "row");
            Button(go, "play", Texts.Play, Play, "main");
            Button(go, "start-rules", Texts.ShowRules, ShowRules);
            Choose(GameSetup.Default);

            leave = Overlay(root, "leave");
            Text(leave.Q("card"), Texts.LeaveGame, "big");
            var answers = Box(leave.Q("card"), "answers", "row");
            Button(answers, "leave-game", Texts.NewGame, () =>
            {
                Show(leave!, false);
                ShowStart(true);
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
                [KeyCode.Alpha1] = () => TakeCard(Card.Expand),
                [KeyCode.Keypad1] = () => TakeCard(Card.Expand),
                [KeyCode.Alpha2] = () => TakeCard(Card.Rotate90),
                [KeyCode.Keypad2] = () => TakeCard(Card.Rotate90),
                [KeyCode.Space] = app.LookAtDueBoards,
                [KeyCode.F] = app.LookAtEverything,
                [KeyCode.S] = app.NextLight,
                [KeyCode.T] = app.NextLook,
                [KeyCode.H] = app.ToggleNearWins,
                [KeyCode.L] = ShowRules,
                [KeyCode.Return] = () => app.Act(app.Session.Confirm),
                [KeyCode.KeypadEnter] = () => app.Act(app.Session.Confirm),
                [KeyCode.Escape] = () =>
                {
                    if (app.View.IsLit) app.LightOff();
                    else app.Act(app.Session.Cancel);
                },
            };
        }

        static string ClassOf(Side side) => side == Side.X ? "x" : "o";

        static VisualElement Box(VisualElement parent, string name, string style)
        {
            var box = new VisualElement { name = name };
            box.AddToClassList(style);
            parent.Add(box);
            return box;
        }

        static Label Text(VisualElement parent, string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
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
            var overlay = Box(root, name, "cover");
            overlay.AddToClassList("overlay");
            Box(overlay, "card", "box");
            return overlay;
        }

        static void Show(VisualElement element, bool visible) => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        static bool IsShown(VisualElement element) => element.style.display != DisplayStyle.None;

        public void ShowStart(bool visible)
        {
            Show(start, visible);
            Show(game, !visible);
        }

        public void ShowRules() => Show(rules, true);

        /// <summary>Sets the start screen.</summary>
        public void Choose(GameSetup setup)
        {
            x.Value = setup.X;
            o.Value = setup.O;
        }

        void Play()
        {
            ShowStart(false);
            app.StartGame(new GameSetup(x.Value, o.Value));
        }

        void AskNewGame()
        {
            var state = app.Session.State;
            if (state.Result == GameResult.InProgress && state.History.Count > 0) Show(leave, true);
            else ShowStart(true);
        }

        /// <summary>The same as the button of the side to move, which cannot be pressed without a card.</summary>
        void TakeCard(Card card)
        {
            var state = app.Session.State;
            if (state.ToMove is Side side && (card == Card.Expand ? state.ExpandCards(side) : state.RotateCards(side)) > 0)
                app.Act(() => app.Session.Want(card));
        }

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
            foreach (var hand in hands) hand.Refresh(session);

            var side = state.ToMove ?? state.WinningLine?.Side;
            status.text = Texts.Status(state);
            todo.text = Texts.Todo(state);
            Show(todo, todo.text != "");
            Show(again, state.Result != GameResult.InProgress);
            turn.EnableInClassList("x", side == Side.X);
            turn.EnableInClassList("o", side == Side.O);

            var help = session.Wants != Card.None && session.Pending == null && session.Message == "" ? Texts.ClickACell : "";
            message.text = string.Join(" ", new[] { session.Message, notice, help }.Where(t => t != ""));
            Show(message, message.text != "");
            nearWins.EnableInClassList("on", app.ShowNearWins);
            light.EnableInClassList("on", app.View.IsLit);
            look.EnableInClassList("on", !app.Rig.IsStraight);

            Show(preview, session.Pending != null);
            preview.Clear();
            if (session.Pending is Pending pending) ShowPreview(state, pending);
        }

        void ShowPreview(GameState state, Pending pending)
        {
            Text(preview, Texts.PreviewTitle, "big");
            foreach (var line in Texts.Preview(state, pending)) Text(preview, line, "line");

            var cards = Box(preview, "choices", "row");
            foreach (var (card, error) in pending.Choices)
            {
                var button = Button(cards, $"card-{card}", Texts.Of(card), () => app.Act(() => app.Session.ChooseCard(card)),
                    card >= Card.Rotate90 && card <= Card.Rotate270 ? "third" : "option");
                button.SetEnabled(error == MoveError.None);
                button.EnableInClassList("on", card == pending.Move.Card);
            }
            foreach (var line in Texts.Locked(state, pending)) Text(preview, line, "small");

            var answers = Box(preview, "answers", "row");
            Button(answers, "confirm", Texts.Confirm, () => app.Act(app.Session.Confirm), "main");
            Button(answers, "cancel", Texts.Cancel, () => app.Act(app.Session.Cancel));
        }
    }
}
