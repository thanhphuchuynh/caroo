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
            const int MostEnergy = 12;

            readonly Side side;
            readonly Label number;
            readonly Drawing dots;
            readonly Button less, more, expand, rotate;
            int energy, jumps = 1;
            bool hasExpand, hasRotate;

            public VisualElement Element { get; } = new VisualElement();
            public Action? Changed { get; set; }

            public HandChoice(Side side)
            {
                this.side = side;
                Element.AddToClassList("choice");
                Drawings.NameLabel(Element, side);
                Element.Add(Drawings.Glyph(side, "large-glyph"));
                Text(Element, Texts.Energy, "small");
                var row = Box(Element, "energy", "row");
                less = Button(row, $"less-{side}", "−", () => Set(energy - 1, hasExpand, hasRotate), "round");
                number = Text(row, "", "number-of-energy");
                more = Button(row, $"more-{side}", "+", () => Set(energy + 1, hasExpand, hasRotate), "round");
                dots = new Drawing("all-energy", (p, r) => Drawings.Energy(p, r, side, energy, energy, energy));
                Element.Add(dots);
                var cards = Box(Element, "cards", "row");
                expand = CardButton(cards, $"start-expand-{side}", Card.Expand, Texts.Expand, "", () => Set(energy, !hasExpand, hasRotate));
                rotate = CardButton(cards, $"start-rotate-{side}", Card.Rotate90, Texts.Rotate, "", () => Set(energy, hasExpand, !hasRotate));
            }

            void Set(int energy, bool hasExpand, bool hasRotate)
            {
                (this.energy, this.hasExpand, this.hasRotate) = (Mathf.Clamp(energy, 0, MostEnergy), hasExpand, hasRotate);
                number.text = $"{this.energy}";
                less.SetEnabled(this.energy > 0);
                more.SetEnabled(this.energy < MostEnergy);
                dots.MarkDirtyRepaint();
                expand.EnableInClassList("on", hasExpand);
                rotate.EnableInClassList("on", hasRotate);
                Changed?.Invoke();
            }

            public PlayerSetup Value
            {
                get => new PlayerSetup(energy, hasExpand ? 1 : 0, hasRotate ? 1 : 0, jumps: jumps);
                set
                {
                    // Not on the page, but a game that is played again keeps it.
                    jumps = value.Jumps;
                    Set(value.Energy, value.ExpandCards > 0, value.RotateCards > 0);
                }
            }
        }

        /// <summary>What one player has left: a circle for each energy, and the two cards, which are buttons.</summary>
        sealed class Hand
        {
            readonly Side side;
            readonly App app;
            readonly VisualElement box;
            readonly Drawing dots;
            readonly Label energy, jumps, score, opponent;
            readonly VisualElement items;
            readonly Button expand, rotate;
            int atStart, left, after;
            Run? shown;

            /// <summary>Where the label ends, on the panel.</summary>
            public float Bottom => box.layout.yMax;

            public Hand(VisualElement parent, Side side, App app)
            {
                this.side = side;
                this.app = app;
                box = Box(parent, $"hand-{side}", "hand");
                Drawings.NameLabel(box, side);
                var top = Box(box, "top", "row");
                top.Add(Drawings.Glyph(side, "glyph"));
                var right = Box(top, "energy", "energy");
                energy = Text(right, "", "small");
                dots = new Drawing("dots", (p, r) => Drawings.Energy(p, r, side, atStart, left, after));
                right.Add(dots);
                jumps = Text(right, "", "small");
                jumps.name = $"jumps-{side}";
                var cards = Box(box, "cards", "row");
                expand = CardButton(cards, $"expand-{side}", Card.Expand, Texts.Expand, "E", () => app.Act(() => app.Session.Want(Card.Expand)));
                rotate = CardButton(cards, $"rotate-{side}", Card.Rotate90, Texts.Rotate, "R", () => app.Act(() => app.Session.Want(Card.Rotate90)));
                score = Text(box, "", "score");
                score.name = $"score-{side}";
                items = Box(box, $"items-{side}", "row");
                opponent = Text(box, "", "small");
                opponent.name = $"opponent-{side}";
            }

            public void Refresh(Session session)
            {
                // What the game has paid so far stands on the label of the one who is paid.
                var isPaid = app.IsScored && session.Computer == side.Opponent();
                var (faced, run) = (app.Faced, app.Run);
                Show(score, isPaid);
                // In a run the points of a game are coins, and belong to the run once the game is won.
                if (isPaid) score.text = faced == null || run == null ? Texts.ScoreOf(app.Points)
                    : Texts.CoinsAnd(run.Coins, run.Phase == RunPhase.Game ? app.Points : 0);

                // The player has the things that were bought, and the computer says which of the eight it is.
                Show(items, isPaid && faced != null && faced.Items.Count > 0);
                Show(opponent, faced != null && session.Computer == side);
                if (faced != null && session.Computer == side) opponent.text = $"{Texts.OpponentOf(faced)}\n{Texts.About(faced.Opponent!)}";
                if (shown != faced)
                {
                    shown = faced;
                    items.Clear();
                    foreach (var item in isPaid && faced != null ? faced.Items : new Item[0])
                    {
                        var chip = Button(items, $"item-{item}", "", () => app.Use(item), "chip");
                        chip.Add(Drawings.Of(item, "chip-picture"));
                    }
                }
                // A thing that can be used right now is marked.
                foreach (var item in faced != null ? faced.Items : new Item[0]) items.Q($"item-{item}")?.EnableInClassList("on", app.CanUse(item));

                var state = session.State;
                var setup = side == Side.X ? state.Setup.X : state.Setup.O;
                var isMoving = state.ToMove == side;
                box.EnableInClassList("moving", isMoving);

                var who = Texts.Who(side, session.Computer);
                energy.text = $"{(who != "" ? who + " · " : "")}{Texts.Energy} {state.Energy(side)}/{setup.Energy}";
                (atStart, left) = (setup.Energy, state.Energy(side));
                after = session.Pending != null && isMoving ? session.Shown.Energy(side) : left;
                // The lesson and the puzzles have no limit, and say nothing of one.
                Show(jumps, setup.Jumps != PlayerSetup.AnyNumber);
                jumps.text = Texts.JumpsLeft(state.JumpsLeft(side));
                dots.EnableInClassList("two-rows", atStart > 6);
                dots.MarkDirtyRepaint();

                var card = isMoving ? session.Pending?.Move.Card ?? session.Wants : Card.None;
                var mayTake = isMoving && !session.IsComputersTurn;
                Refresh(expand, Texts.Expand, setup.ExpandCards, mayTake, state.ExpandCards(side), card == Card.Expand);
                Refresh(rotate, Texts.Rotate, setup.RotateCards, mayTake, state.RotateCards(side), card.IsRotation());
            }

            static void Refresh(Button button, string name, int atStart, bool mayTake, int left, bool isTaken)
            {
                // A hand that began with more than one card of a kind says how many are left.
                button.Q<Label>(className: "caption").text = atStart > 1 ? $"{name} ×{left}" : name;
                // The button has no room for the number and the key.
                Show(button.Q<Label>(className: "key"), atStart <= 1 && !App.IsTouch);
                Show(button, atStart > 0);
                button.SetEnabled(mayTake && left > 0);
                button.EnableInClassList("used", left == 0);
                button.EnableInClassList("on", isTaken);
            }
        }

        readonly App app;
        readonly HandChoice x = new HandChoice(Side.X), o = new HandChoice(Side.O);
        readonly Hand[] hands;
        readonly VisualElement game, turn, preview, start, rules, leave;
        readonly Label status, todo, message, tally, score, levelTally;
        readonly VisualElement pops;
        int popped;
        readonly VisualElement results;
        readonly Button playAgain, tryNext, backToSlip, hint, retry, nextPuzzle, toShop, endRun, eraser;
        readonly Button run, giveUp, reroll;
        readonly Label runGoal, endGoal;
        readonly Label runRecords, shopTitle, shopOpponent, shopCoins, yours, shopFull, endTitle, endScore, endFurthest, endCleared;
        readonly VisualElement shop, offers, held, runEnd, newItems;
        readonly VisualElement puzzleList;
        readonly Label solvedCount;
        readonly Button chance, danger;
        readonly VisualElement signs;
        readonly VisualElement legend;
        readonly Label lowerSheet, upperSheet;
        readonly Button nearWins, look, light, undo, again, firstGame, fullGame, twoTimelines, sound;

        /// <summary>Any button was pressed, before it does what it is for.</summary>
        public static event Action? Pressed;
        bool hasTwoTimelines;

        /// <summary>The buttons for who plays, with the side of the computer that each one stands for.</summary>
        readonly List<(Button Button, Side? Computer)> opponents = new List<(Button, Side?)>();
        readonly VisualElement levels;
        readonly Dictionary<KeyCode, Action> keys;
        bool isLesson;

        public Hud(VisualElement root, App app)
        {
            this.app = app;

            game = Box(root, "game", "cover");
            game.pickingMode = PickingMode.Ignore;

            FitInto(root.layout.size);
            hands = new[] { new Hand(game, Side.X, app), new Hand(game, Side.O, app) };

            var middle = Box(game, "middle", "column");
            middle.pickingMode = PickingMode.Ignore;
            turn = Box(middle, "turn", "column");
            Drawings.TapedStrip(turn);
            status = Text(turn, "", "big");
            todo = Text(turn, "", "small");
            chance = NearWin("chance", side => side);
            danger = NearWin("danger", side => side.Opponent());
            Button NearWin(string name, Func<Side, Side> whose)
            {
                var button = Button(turn, name, " ", () => app.LookAtNearWin(whose(app.Session.State.ToMove!.Value)), name);
                button.AddToClassList("near-win");
                button.Add(Drawings.Pointer(Vector2.right, "icon"));
                return button;
            }
            // After the game: what it did to the tally, and the next game one click away.
            tally = Text(turn, "", "small");
            tally.name = "tally";
            score = Text(turn, "", "small");
            score.name = "score";
            results = Box(turn, "results", "row");
            playAgain = Key(Button(results, "play-again", Texts.PlayAgain, app.PlayAgain, "main"), "Enter");
            backToSlip = Button(results, "back-to-slip", Texts.BackTo(0), app.BackToSlip);
            tryNext = Button(results, "try-next", Texts.Try(Level.Normal), app.TryNextLevel);
            retry = Button(results, "retry", Texts.Retry, app.RetryPuzzle, "main");
            nextPuzzle = Button(results, "next-puzzle", Texts.NextPuzzle, app.NextPuzzle, "main");
            toShop = Key(Button(results, "to-shop", Texts.ToTheShop, app.GoOnWithRun, "main"), "Enter");
            eraser = Button(results, "eraser", Texts.UseEraser, app.Erase);
            eraser.Insert(0, Drawings.Of(Item.Eraser, "chip-picture"));
            endRun = Button(results, "end-run", Texts.EndRun, app.EndRun, "main");
            again = Button(results, "again", Texts.NewGame, () => ShowStart(true));
            message = Text(middle, "", "message");
            var helps = Box(middle, "helps", "row");
            helps.pickingMode = PickingMode.Ignore;
            hint = Button(helps, "hint", Texts.Hint, app.ShowHint);
            legend = Box(middle, "legend", "row");
            legend.pickingMode = PickingMode.Ignore;
            lowerSheet = Text(legend, "", "sheet");
            upperSheet = Text(legend, "", "sheet");
            lowerSheet.style.backgroundColor = (Color)Palette.LowerSheet;
            upperSheet.style.backgroundColor = (Color)Palette.UpperSheet;

            var tools = Box(game, "tools", "row");
            tools.pickingMode = PickingMode.Ignore;
            var ruler = Box(tools, "ruler", "row");
            Drawings.Ruler(ruler);
            Tool(ruler, "due", Icon.Pencil, Texts.BoardsToPlay, "Space", app.LookAtDueBoards);
            undo = Tool(ruler, "undo", Icon.Undo, Texts.Undo, "Z", app.Undo);
            Tool(ruler, "everything", Icon.Everything, Texts.Everything, "F", app.LookAtEverything);
            look = Tool(ruler, "look", Icon.Look, Texts.NextLook, "T", app.NextLook);
            light = Tool(ruler, "light", Icon.Lamp, Texts.LightTable, "S", app.NextLight);
            nearWins = Tool(ruler, "near-wins", Icon.Row, Texts.MarkNearWins, "H", app.ToggleNearWins);
            Tool(ruler, "show-rules", Icon.Book, Texts.ShowRules, "L", ShowRules);
            sound = Tool(ruler, "sound", Icon.Sound, Texts.Sound, "M", app.ToggleSound);
            Tool(ruler, "new-game", Icon.Sheet, Texts.NewGame, "", AskNewGame);

            signs = Box(game, "signs", "row");
            signs.pickingMode = PickingMode.Ignore;

            pops = Box(game, "pops", "column");
            pops.pickingMode = PickingMode.Ignore;

            preview = Box(game, "preview", "page");
            Drawings.Page(preview, false);

            start = Overlay(root, "start", true);
            var card = start.Q("card");
            Text(card, Texts.Title, "title");
            Text(card, Texts.Subtitle, "subtitle");
            // The run comes first: it is what the game is played for. Somebody new learns the game before.
            var runs = Box(card, "runs", "row");
            run = Button(runs, "run", Texts.Run, app.StartRun, App.IsNew ? null : "main");
            giveUp = Button(runs, "give-up", Texts.GiveUp, AskGiveUp, "quiet");
            runRecords = Text(card, "", "small");
            runRecords.name = "run-records";
            runGoal = Named(Text(card, "", "small"), "run-goal");
            var who = Box(card, "who", "row");
            Opponent("two-players", Texts.TwoPlayers, null);
            Opponent("play-X", Texts.AgainstComputer(Side.X), Side.O);
            Opponent("play-O", Texts.AgainstComputer(Side.O), Side.X);
            void Opponent(string name, string text, Side? computer) => opponents.Add((Button(who, name, text, () => ChooseOpponent(computer)), computer));

            levels = Box(who, "levels", "row");
            foreach (Level level in Enum.GetValues(typeof(Level))) Button(levels, $"level-{level}", Texts.NameOf(level), () => ChooseLevel(level));
            levelTally = Text(card, "", "small");
            levelTally.name = "level-tally";

            // Somebody who opens the game is mostly alone.
            ChooseOpponent(Side.O);
            ChooseLevel(App.RememberedLevel());
            var choices = Box(card, "choices", "row");
            choices.Add(x.Element);
            choices.Add(o.Element);
            var sets = Box(card, "sets", "row");
            firstGame = Button(sets, "first-game", Texts.FirstGame, () => Choose(GameSetup.First));
            fullGame = Button(sets, "full-game", Texts.FullGame, () => Choose(GameSetup.Default));
            twoTimelines = Button(sets, "two-timelines", Texts.TwoTimelines, () => StartWith(hasTwoTimelines ? 1 : 2));
            x.Changed = o.Changed = MarkChosen;
            var go = Box(card, "go", "row");
            Button(go, "play", Texts.Play, Play);
            Button(go, "learn", Texts.Learn, Learn, App.IsNew ? "main" : null);
            Button(go, "start-rules", Texts.ShowRules, ShowRules);
            Button(go, "puzzles", Texts.Puzzles, ShowPuzzles);
            Choose(App.IsNew ? GameSetup.First : GameSetup.Default);
            var languages = Box(card, "languages", "row");
            foreach (Language language in Enum.GetValues(typeof(Language)))
                Button(languages, $"language-{language}", Texts.NameOf(language), () => app.Speak(language), "language")
                    .EnableInClassList("on", language == Texts.Language);

            leave = Overlay(root, "leave", true);
            Text(leave.Q("card"), Texts.LeaveGame, "big");
            var answers = Box(leave.Q("card"), "answers", "row");
            Button(answers, "leave-game", Texts.NewGame, () =>
            {
                Show(leave!, false);
                ShowStart(true);
            }, "main");
            Key(Button(answers, "keep-playing", Texts.KeepPlaying, () => Show(leave!, false)), "Esc");

            // The twelve puzzles, by what they teach. Every one can be opened at once.
            puzzleList = Overlay(root, "puzzle-list", true);
            var list = puzzleList.Q("card");
            Text(list, Texts.Puzzles, "big");
            solvedCount = Text(list, "", "small");
            solvedCount.name = "solved-count";
            foreach (var group in Puzzles.All.GroupBy(p => p.Group))
            {
                var row = Box(list, $"group-{group.Key}", "row");
                row.AddToClassList("group");
                var name = Box(row, "name", "column");
                Text(name, Texts.NameOf(group.Key), "group-name");
                Text(name, Texts.About(group.Key), "small");
                foreach (var puzzle in group)
                    Button(row, $"puzzle-{puzzle.Number}", puzzle.Number.ToString(), () =>
                    {
                        Show(puzzleList!, false);
                        ShowStart(false);
                        app.StartPuzzle(puzzle.Number);
                    }, "puzzle");
            }
            Key(Button(list, "close-puzzles", Texts.Close, () => Show(puzzleList!, false), "main"), "Esc");
            Show(puzzleList, false);

            // The shop between two games of a run: three things on slips of paper, and what the player has.
            shop = Overlay(root, "shop", true);
            var counter = shop.Q("card");
            shopTitle = Named(Text(counter, "", "big"), "shop-title");
            shopOpponent = Named(Text(counter, "", "small"), "shop-opponent");
            shopCoins = Named(Text(counter, "", "coins"), "shop-coins");
            offers = Box(counter, "offers", "row");
            yours = Named(Text(counter, "", "small"), "yours");
            held = Box(counter, "held", "row");
            shopFull = Named(Text(counter, Texts.Full, "small"), "shop-full");
            var leaving = Box(counter, "leaving", "row");
            reroll = Button(leaving, "reroll", " ", app.Reroll);
            // No key does this. Enter opens the shop, and pressed twice it would leave it before anything was seen.
            Button(leaving, "next-opponent", Texts.NextOpponent, app.NextOpponent, "main");
            Show(shop, false);

            // The end of a run: how far it got, the records, and what it unlocked.
            runEnd = Overlay(root, "run-end", true);
            var last = runEnd.Q("card");
            endTitle = Named(Text(last, "", "title"), "run-end-title");
            endScore = Named(Text(last, "", "coins"), "run-end-score");
            endFurthest = Named(Text(last, "", "small"), "run-end-furthest");
            endCleared = Named(Text(last, "", "small"), "run-end-cleared");
            endGoal = Named(Text(last, "", "small"), "run-end-goal");
            newItems = Box(last, "new-items", "column");
            var after = Box(last, "after-run", "row");
            Key(Button(after, "new-run", Texts.NewRun, () =>
            {
                Show(runEnd!, false);
                app.StartRun();
            }, "main"), "Enter");
            Key(Button(after, "close-run-end", Texts.Close, CloseRunEnd), "Esc");
            Show(runEnd, false);

            rules = Overlay(root, "rules", false);
            Text(rules.Q("card"), Texts.RulesTitle, "big");
            var scroll = new ScrollView { focusable = false };
            rules.Q("card").Add(scroll);
            Text(scroll, Texts.Rules, "rules-text");
            Key(Button(rules.Q("card"), "close-rules", Texts.Close, () => Show(rules!, false), "main"), "Esc");

            Show(rules, false);
            Show(leave, false);

            keys = new Dictionary<KeyCode, Action>
            {
                [KeyCode.E] = () => TakeCard(Card.Expand),
                [KeyCode.R] = () => TakeCard(Card.Rotate90),
                [KeyCode.Z] = app.Undo,
                [KeyCode.Space] = app.LookAtDueBoards,
                [KeyCode.F] = app.LookAtEverything,
                [KeyCode.S] = app.NextLight,
                [KeyCode.T] = app.NextLook,
                [KeyCode.H] = app.ToggleNearWins,
                [KeyCode.L] = ShowRules,
                [KeyCode.M] = app.ToggleSound,
                [KeyCode.Return] = Enter,
                [KeyCode.KeypadEnter] = Enter,
                [KeyCode.Escape] = () =>
                {
                    if (app.View.IsLit) app.LightOff();
                    else app.Act(app.Session.Cancel);
                },
            };
        }

        static Label Named(Label label, string name)
        {
            label.name = name;
            return label;
        }

        /// <summary>Giving up ends a run for good, so the button asks once more.</summary>
        void AskGiveUp()
        {
            var caption = giveUp.Q<Label>();
            if (caption.text == Texts.GiveUp) caption.text = Texts.GiveUpSure;
            else app.GiveUp();
        }

        void CloseRunEnd()
        {
            Show(runEnd, false);
            ShowStart(true);
        }

        /// <summary>The shop of the run as it is now. Called again after everything that changes it.</summary>
        public void ShowShop()
        {
            var bought = app.Run!;
            shopTitle.text = Texts.ShopBefore(bought);
            shopOpponent.text = $"{Texts.OpponentOf(bought)} · {Texts.About(bought.Opponent!)}";
            shopCoins.text = Texts.Coins(bought.Coins);

            offers.Clear();
            for (var i = 0; i < 3; i++)
            {
                var place = i;
                var slip = Button(offers, $"offer-{i}", "", () => app.Buy(place), "offer");
                if (i < bought.Offers.Count && bought.Offers[i] is Item item)
                {
                    slip.Add(Drawings.Of(item, "item-picture"));
                    Text(slip, Texts.NameOf(item), "item-name");
                    Text(slip, Texts.About(item), "small");
                    Text(slip, Texts.Coins(bought.Price(i)), "price");
                }
                else slip.AddToClassList("sold");
                slip.SetEnabled(bought.CanBuy(i));
            }

            yours.text = Texts.Yours(bought.Items.Count, Run.MostItems);
            held.Clear();
            foreach (var item in bought.Items)
            {
                var chip = Box(held, $"held-{item}", "held");
                chip.Add(Drawings.Of(item, "chip-picture"));
                Text(chip, Texts.NameOf(item), "item-name");
                // Dropping gives nothing back, so the button asks once more.
                Button? drop = null;
                drop = Button(chip, $"drop-{item}", Texts.Drop, () =>
                {
                    var caption = drop!.Q<Label>();
                    if (caption.text == Texts.Drop) caption.text = Texts.DropSure;
                    else app.Drop(item);
                }, "quiet");
            }
            Show(shopFull, bought.Items.Count >= Run.MostItems);
            reroll.Q<Label>().text = Texts.OtherThree(bought.RerollPrice);
            reroll.SetEnabled(bought.CanReroll);
            Show(shop, true);
        }

        public void HideShop() => Show(shop, false);

        /// <summary>The page of a run that has ended.</summary>
        public void ShowRunEnd()
        {
            var (ended, book) = (app.Run!, app.Book);
            endTitle.text = ended.Phase == RunPhase.Cleared ? Texts.RunCleared : Texts.RunOver(ended.Stage + 1);
            endScore.text = Texts.RunScore(ended.Score, app.BestBefore);
            endFurthest.text = Texts.Furthest(book.Furthest);
            endCleared.text = Texts.RunsCleared(book.Cleared);
            Show(endCleared, book.Cleared > 0);
            // What the next run can still unlock, so that the end of one is the reason for another.
            endGoal.text = book.NextMilestone is int next ? Texts.NextItems(next) : "";
            Show(endGoal, endGoal.text != "");
            newItems.Clear();
            foreach (var item in app.NewItems)
            {
                var row = Box(newItems, $"new-item-{item}", "held");
                row.Add(Drawings.Of(item, "chip-picture"));
                var words = Box(row, "words", "words");
                Text(words, Texts.NewItem(item), "item-name");
                Text(words, Texts.About(item), "small");
            }
            Show(shop, false);
            Show(runEnd, true);
        }

        /// <summary>Confirms a preview. After the game there is none, and Enter starts the next one.</summary>
        void Enter()
        {
            if (app.IsRunGame && app.Session.State.Result != GameResult.InProgress)
            {
                // A run does not end by a key that was meant for something else.
                if (app.Session.State.Result == GameResult.Draw) app.PlayAgain();
                else app.GoOnWithRun();
                return;
            }
            if (app.Verdict == PuzzleState.Solved) app.NextPuzzle();
            else if (app.Verdict == PuzzleState.Refuted) app.RetryPuzzle();
            else if (app.Puzzle == null && app.Session.State.Result != GameResult.InProgress) app.PlayAgain();
            else app.Act(app.Session.Confirm);
        }

        /// <summary>True in a window where the strip with the turn is narrow, and long things on it take two rows.</summary>
        public bool IsNarrow { get; private set; }

        /// <summary>In a small window the ruler stays one row, and the preview ends above it.</summary>
        public void FitInto(Vector2 size)
        {
            IsNarrow = size.x < 1200;
            game.EnableInClassList("narrow", IsNarrow);
            game.EnableInClassList("low", size.y < 720);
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
            var button = new Button(() =>
            {
                Pressed?.Invoke();
                action();
            }) { name = name, focusable = false };
            if (style != null) button.AddToClassList(style);
            if (text != "") Text(button, text, "caption");
            parent.Add(button);
            return button;
        }

        /// <summary>Shows the key that does the same as the button.</summary>
        static Button Key(Button button, string key)
        {
            if (key != "") Text(button, key, "key");
            return button;
        }

        static Button Tool(VisualElement parent, string name, Icon icon, string text, string key, Action action)
        {
            var button = Button(parent, name, "", action, "tool");
            button.Add(Drawings.Of(icon, "icon"));
            Text(button, text, "caption");
            return Key(button, key);
        }

        static Button CardButton(VisualElement parent, string name, Card card, string text, string key, Action action)
        {
            var button = Button(parent, name, "", action, "card");
            button.Add(Drawings.Card(card, "picture"));
            Text(button, text, "caption");
            return Key(button, key);
        }

        /// <summary>A card in the middle. The rest of the window is covered, so nothing behind it can be clicked.</summary>
        static VisualElement Overlay(VisualElement root, string name, bool hasLines)
        {
            var overlay = Box(root, name, "cover");
            overlay.AddToClassList("overlay");
            Drawings.Page(Box(overlay, "card", "page"), hasLines);
            return overlay;
        }

        static void Show(VisualElement element, bool visible) => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        static bool IsShown(VisualElement element) => element.style.display != DisplayStyle.None;

        public void ShowStart(bool visible)
        {
            Show(start, visible);
            Show(game, !visible);
            ShowLevelTally();

            // A run that goes on waits here, and one that has ended leaves its records.
            run.Q<Label>().text = app.HasRun ? Texts.ContinueRun(app.Run!) : Texts.Run;
            giveUp.Q<Label>().text = Texts.GiveUp;
            Show(giveUp, app.HasRun);
            var book = app.Book;
            runRecords.text = book.Furthest == 0 ? "" : string.Join(" · ", new[] { Texts.BestRun(book.Best), Texts.Furthest(book.Furthest), book.Cleared > 0 ? Texts.RunsCleared(book.Cleared) : "" }.Where(t => t != ""));
            Show(runRecords, runRecords.text != "");
            runGoal.text = book.NextMilestone is int next ? Texts.NextItems(next) : "";
            Show(runGoal, runGoal.text != "");
        }

        /// <summary>Under the levels: what the player has won and lost against the chosen one, once there is something to say.</summary>
        void ShowLevelTally()
        {
            var counted = app.TallyOf(Level);
            levelTally.text = Computer != null && counted.Wins + counted.Losses > 0 ? Texts.Of(Level, counted) : "";
            levelTally.style.visibility = levelTally.text != "" ? Visibility.Visible : Visibility.Hidden;
        }

        public void ShowRules() => Show(rules, true);

        /// <summary>The list of puzzles, over the start screen, with what was solved.</summary>
        public void ShowPuzzles()
        {
            ShowStart(true);
            foreach (var puzzle in Puzzles.All) puzzleList.Q($"puzzle-{puzzle.Number}").EnableInClassList("solved", app.IsSolved(puzzle.Number));
            solvedCount.text = Texts.SolvedCount(Puzzles.All.Count(p => app.IsSolved(p.Number)), Puzzles.All.Count);
            Show(puzzleList, true);
        }

        /// <summary>Sets the start screen.</summary>
        public void Choose(GameSetup setup)
        {
            x.Value = setup.X;
            o.Value = setup.O;
            StartWith(setup.Timelines);
        }

        void StartWith(int timelines)
        {
            hasTwoTimelines = timelines == 2;
            twoTimelines.EnableInClassList("on", hasTwoTimelines);
            MarkChosen();
        }

        /// <summary>Shows which of the two usual games is chosen, if it is one of them.</summary>
        void MarkChosen()
        {
            bool Is(PlayerSetup player, int cards) => player.Energy == 6 && player.ExpandCards == cards && player.RotateCards == cards;
            firstGame.EnableInClassList("on", Is(x.Value, 0) && Is(o.Value, 0) && !hasTwoTimelines);
            fullGame.EnableInClassList("on", Is(x.Value, 1) && Is(o.Value, 1) && !hasTwoTimelines);
        }

        /// <summary>The side that the computer is going to play, or null for two people.</summary>
        public Side? Computer { get; private set; }

        public void ChooseOpponent(Side? computer)
        {
            Computer = computer;
            foreach (var opponent in opponents) opponent.Button.EnableInClassList("on", opponent.Computer == computer);
            levels.style.visibility = computer != null ? Visibility.Visible : Visibility.Hidden;
            ShowLevelTally();
        }

        /// <summary>How well the computer is going to play.</summary>
        public Level Level { get; private set; }

        public void ChooseLevel(Level level)
        {
            Level = level;
            foreach (Level other in Enum.GetValues(typeof(Level))) levels.Q($"level-{other}").EnableInClassList("on", other == level);
            ShowLevelTally();
        }

        void Learn()
        {
            ShowStart(false);
            app.StartLesson();
        }

        public GameSetup Chosen => new GameSetup(x.Value, o.Value, hasTwoTimelines ? 2 : 1);

        void Play()
        {
            ShowStart(false);
            app.StartGame(Chosen, Computer, Level);
        }

        void AskNewGame()
        {
            var state = app.Session.State;
            // A game of a run is not left for good: the run waits on the start screen, with the game as it is.
            if (state.Result == GameResult.InProgress && state.History.Count > 0 && !isLesson && app.Puzzle == null && !app.IsRunGame) Show(leave, true);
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
            else if (IsShown(puzzleList))
            {
                if (closes) Show(puzzleList, false);
            }
            else if (IsShown(leave))
            {
                if (closes) Show(leave, false);
            }
            else if (IsShown(runEnd))
            {
                if (closes) CloseRunEnd();
                else if (key == KeyCode.Return || key == KeyCode.KeypadEnter)
                {
                    Show(runEnd, false);
                    app.StartRun();
                }
            }
            else if (IsShown(shop))
            {
                // The shop is left with its button only.
            }
            else if (!IsShown(start) || key == KeyCode.L) keys[key]();
        }

        /// <summary>True while a page covers the table.</summary>
        public bool IsCovering => IsShown(start) || IsShown(leave) || IsShown(rules) || IsShown(puzzleList) || IsShown(shop) || IsShown(runEnd);

        public IEnumerable<KeyCode> Keys => keys.Keys;
        public string Message => message.text;

        /// <summary>
        /// Signs that lead to boards which are not seen. They stand in a column at the right edge, in the order of the timelines,
        /// where they do not cover the boards to play.
        /// </summary>
        /// <param name="boards">The timeline, and where the middle of the board would be on the panel.</param>
        public void ShowHidden(IReadOnlyList<(int Timeline, Vector2 At)> boards, Vector2 size)
        {
            // While the camera moves this happens in every frame. A sign that is still needed stays the same button, or a click on
            // it would be lost, because it was pressed on one button and let go on another. Only its arrow is new.
            var needed = boards.OrderByDescending(b => b.Timeline).Select(b => (Name: $"hidden-{b.Timeline}", b.Timeline, b.At)).ToList();
            foreach (var old in signs.Children().Where(s => needed.All(n => n.Name != s.name)).ToList()) old.RemoveFromHierarchy();
            for (var i = 0; i < needed.Count; i++)
            {
                var (name, timeline, at) = needed[i];
                var sign = signs.Q<Button>(name);
                if (sign == null)
                {
                    sign = Button(signs, name, Texts.Timeline(timeline), () => app.LookAtDueBoard(timeline), "sign");
                    signs.Insert(i, sign);
                }
                sign.Q<Drawing>()?.RemoveFromHierarchy();
                sign.Insert(0, Drawings.Pointer((at - size / 2).normalized, "icon"));
            }
        }

        /// <summary>
        /// What was just paid: a little note for each payment under the label of the player, one after the other. They go
        /// again by themselves, and at once when there is nothing to show.
        /// </summary>
        /// <param name="delay">Seconds until the first one comes.</param>
        public void Pop(IReadOnlyList<Payment> payments, float delay)
        {
            pops.Clear();
            var version = ++popped;
            for (var i = 0; i < payments.Count; i++)
            {
                var note = Text(pops, Texts.Pop(payments[i]), "pop");
                if (App.IsStill) continue;
                note.AddToClassList("new");
                note.schedule.Execute(() => note.RemoveFromClassList("new")).StartingIn((long)(1000 * (delay + App.PopGap * i)) + 20);
            }
            if (App.IsStill || payments.Count == 0) return;
            pops.schedule.Execute(() =>
            {
                if (version != popped) return;
                foreach (var note in pops.Children()) note.AddToClassList("gone");
            }).StartingIn((long)(1000 * (delay + App.PopGap * payments.Count + 2.4f)));
        }

        /// <param name="notice">Something the player should know that is not about the last move, or nothing.</param>
        /// <param name="lesson">The lesson that is going on, or null. What it says is always there.</param>
        public void Refresh(string notice, Lesson? lesson)
        {
            isLesson = lesson != null;
            var session = app.Session;
            var state = session.State;
            foreach (var hand in hands) hand.Refresh(session);
            if (session.Computer is Side machine)
            {
                pops.EnableInClassList("right", machine == Side.X);
                pops.style.top = hands[(int)machine.Opponent()].Bottom + 10;
            }

            // The row that won is drawn first. Until then the strip keeps what it said, without the hints for a turn.
            if (!app.IsResultShown)
            {
                foreach (var hidden in new VisualElement[] { todo, chance, danger, results, tally, score }) Show(hidden, false);
                RefreshRest(notice, lesson, session, state);
                return;
            }

            // A puzzle says how it stands, once the search has looked at the turn. Until then the strip keeps what it said.
            var (run, verdict) = (app.Puzzle, app.Verdict);
            var side = state.ToMove ?? state.WinningLine?.Side;
            if (run == null) status.text = Texts.Status(state, session.Computer);
            else if (verdict != null) status.text = run.Text;
            todo.text = state.WinningLine != null ? Texts.How(state) : Texts.Todo(state);
            Show(todo, todo.text != "");

            // The preview has its own numbers, for the game after the move.
            var isHelping = app.IsHelping;
            Say(chance, isHelping && state.ToMove is Side mover ? Texts.Chance(state, app.NearWinShown(mover)) : "");
            Say(danger, isHelping && state.ToMove is Side waiter ? Texts.Danger(state, app.NearWinShown(waiter.Opponent())) : "");
            static void Say(Button button, string text)
            {
                button.Q<Label>().text = text;
                Show(button, text != "");
            }
            turn.EnableInClassList("won", state.WinningLine != null);
            var isOver = state.Result != GameResult.InProgress;
            Show(results, run == null ? isOver : verdict == PuzzleState.Solved || verdict == PuzzleState.Refuted);
            tally.text = !isOver || lesson != null || run != null || session.Computer == null ? "" : session.IsPractice ? Texts.Practice
                : session.Counts ? Texts.Of(app.Level, app.TallyOf(app.Level)) : "";
            Show(tally, tally.text != "");
            // A game that counts can set a best. A practice game and one with uneven hands only say what they were worth.
            // In a run the strip leads on: to the shop after a win, to the end of the run after a loss. Nothing of free play is there.
            var inRun = app.IsRunGame;
            var isWon = inRun && isOver && state.WinningLine is Line row && row.Side != session.Computer;
            if (inRun) tally.text = "";
            Show(tally, tally.text != "");
            score.text = !isOver || !app.HasScore ? "" : inRun ? Texts.Earned(app.Points) : session.Counts ? Texts.Score(app.Points, app.BestOf(app.Level)) : Texts.ScoreOf(app.Points);
            Show(score, score.text != "");
            toShop.Q<Label>().text = app.Run?.Phase == RunPhase.Cleared ? Texts.RunCleared : Texts.ToTheShop;
            Show(toShop, isWon);
            Show(endRun, inRun && isOver && state.WinningLine != null && !isWon);
            // A lost game is not the end yet for somebody who has the Eraser.
            Show(eraser, inRun && isOver && session.CanErase);
            Show(again, !inRun);
            playAgain.Q<Label>().text = lesson != null ? Texts.PlayFirstGame : Texts.PlayAgain;
            Show(playAgain, run == null && (!inRun || state.Result == GameResult.Draw));
            Show(retry, verdict == PuzzleState.Refuted);
            Show(nextPuzzle, verdict == PuzzleState.Solved);
            Show(backToSlip, app.Slip != null);
            if (app.Slip is Slip slip) backToSlip.Q<Label>().text = Texts.BackTo(slip.Board);
            Show(hint, app.CanHint);
            Show(tryNext, app.NextLevel != null);
            if (app.NextLevel is Level harder) tryNext.Q<Label>().text = Texts.Try(harder);
            turn.EnableInClassList("x", side == Side.X);
            turn.EnableInClassList("o", side == Side.O);

            RefreshRest(notice, lesson, session, state);
        }

        /// <summary>Everything that does not depend on who won: the note, the tools, the preview.</summary>
        void RefreshRest(string notice, Lesson? lesson, Session session, GameState state)
        {
            var help = session.Wants != Card.None && session.Pending == null && session.Message == "" ? Texts.ClickACell : "";
            message.text = string.Join(" ", new[] { lesson?.Text ?? "", session.Message, notice, help }.Where(t => t != ""));
            Show(message, message.text != "");
            nearWins.EnableInClassList("on", app.ShowNearWins);
            sound.EnableInClassList("on", app.Speaker.IsOn);
            light.EnableInClassList("on", app.View.IsLit);
            undo.SetEnabled(lesson == null && (app.Puzzle != null ? app.Puzzle.CanUndo : session.CanUndo));
            nearWins.SetEnabled(app.Puzzle == null);
            var lit = app.View.Lit;
            Show(legend, lit != null);
            if (lit != null) (lowerSheet.text, upperSheet.text) = (Texts.Sheet(lit.Lower), Texts.Sheet(lit.Upper));
            look.EnableInClassList("on", !app.Rig.IsStraight);

            Show(preview, session.Pending != null);
            preview.Clear();
            if (session.Pending is Pending pending) ShowPreview(state, pending);
        }

        void ShowPreview(GameState state, Pending pending)
        {
            Text(preview, Texts.PreviewTitle, "big");
            foreach (var line in Texts.Preview(state, pending)) Text(preview, line, "line");

            var plain = Box(preview, "plain", "row");
            var turns = Box(preview, "turns", "row");
            var flip = Text(preview, Texts.Flip, "small");
            var flips = Box(preview, "flips", "row");
            var hand = state.ToMove == Side.X ? state.Setup.X : state.Setup.O;
            bool WasDealt(Card card) => card == Card.Expand ? hand.ExpandCards > 0 : card == Card.None ? hand.ExpandCards + hand.RotateCards > 0 : hand.RotateCards > 0;
            foreach (var (card, error) in pending.Choices.Where(c => WasDealt(c.Card)))
            {
                var row = !card.IsRotation() ? plain : card <= Card.Rotate270 ? turns : flips;
                var button = CardButton(row, $"card-{card}", card, row == flips ? Texts.Short(card) : Texts.Of(card), "", () => app.Act(() => app.Session.ChooseCard(card)));
                button.SetEnabled(error == MoveError.None);
                button.EnableInClassList("on", card == pending.Move.Card);
            }
            Show(flip, hand.RotateCards > 0);
            if (hand.ExpandCards + hand.RotateCards > 0)
                foreach (var line in Texts.Locked(state, pending)) Text(preview, line, "small");

            var answers = Box(preview, "answers", "row");
            Key(Button(answers, "confirm", Texts.Confirm, () => app.Act(app.Session.Confirm), "main"), "Enter");
            Key(Button(answers, "cancel", Texts.Cancel, () => app.Act(app.Session.Cancel)), "Esc");
        }
    }
}
