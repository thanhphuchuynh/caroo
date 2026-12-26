using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>What is different about the game against one opponent. The player is told before the game.</summary>
    public enum Twist { None, NobodyHasCards, YouMoveSecond }

    /// <summary>One of the eight: a level of the computer, what it holds, how often it slips, and at most one twist.</summary>
    public sealed class Opponent
    {
        /// <summary>1 to 8.</summary>
        public int Number { get; }

        public Level Level { get; }

        /// <summary>The chance that a stone is a slip, 0 to 1.</summary>
        public double Slips { get; }

        /// <summary>What the computer holds.</summary>
        public PlayerSetup Hand { get; }

        public Twist Twist { get; }
        public bool IsBoss { get; }

        internal Opponent(int number, Level level, double slips, PlayerSetup hand, Twist twist = Twist.None, bool isBoss = false) =>
            (Number, Level, Slips, Hand, Twist, IsBoss) = (number, level, slips, hand, twist, isBoss);

        /// <summary>
        /// The computer's stone. A win at once is always taken, also by going back, so that a slip never gives a won game
        /// away. Otherwise the stone is a slip with the chance <see cref="Slips"/>, and else what the level plays. The same
        /// state and seed give the same stone.
        /// </summary>
        public Move Choose(GameState state, int seed)
        {
            if (Threats.WinningMove(state, allowJumps: true) is Move winning) return winning;

            // The number of stones is part of the chance: whoever plays a whole game with one seed gets a slip now and then,
            // not with every stone or with none.
            var dice = new Dice(seed, state.History.Count);
            return dice.Chance() < Slips ? Slip(state, dice) : new Bot(seed, Level).Choose(state);
        }

        /// <summary>
        /// What a careless hand does: an ordinary stone on a free cell next to a stone, on a board to play. On empty boards
        /// it is any free cell.
        /// </summary>
        static Move Slip(GameState state, Dice dice)
        {
            var (free, near) = (new List<Move>(), new List<Move>());
            foreach (var timeline in state.Timelines)
            {
                if (!state.PlayableTimelines.Contains(timeline.Id)) continue;
                var board = timeline.Latest;
                for (var cells = timeline.FreeCells(board); cells.Any; cells = cells.WithoutFirst())
                {
                    var move = new Move(timeline.Id, board.Number, cells.FirstCell());
                    if (state.TryApply(move).Error != MoveError.None) continue;
                    free.Add(move);
                    if (IsNextToAStone(board, move.Cell)) near.Add(move);
                }
            }
            var from = near.Count > 0 ? near : free;
            return from[dice.Below(from.Count)];
        }

        static bool IsNextToAStone(Board board, Cell cell)
        {
            for (var y = cell.Y - 1; y <= cell.Y + 1; y++)
                for (var x = cell.X - 1; x <= cell.X + 1; x++)
                    if (board[new Cell(x, y)] != null) return true;
            return false;
        }
    }

    /// <summary>Where a run stands: in a game, in the shop after a win, over after a loss or when it was given up, or cleared.</summary>
    public enum RunPhase { Game, Shop, Over, Cleared }

    /// <summary>
    /// Eight opponents in a row. A win pays coins and opens a shop, one loss ends the run. This is a run at one moment: it
    /// never changes, and every step gives a new one.
    /// </summary>
    public sealed class Run
    {
        public const int MostItems = 5;

        /// <summary>Harder each time. The lab tunes how often each one slips and what it holds.</summary>
        public static IReadOnlyList<Opponent> Ladder { get; } = new[]
        {
            new Opponent(1, Level.Easy, 0.30, new PlayerSetup(PlayerSetup.NoLimit, 0, 0), Twist.NobodyHasCards),
            new Opponent(2, Level.Easy, 0.10, new PlayerSetup(PlayerSetup.NoLimit, 1, 1)),
            new Opponent(3, Level.Normal, 0.25, new PlayerSetup(PlayerSetup.NoLimit, 0, 0)),
            new Opponent(4, Level.Normal, 0.20, new PlayerSetup(PlayerSetup.NoLimit, 1, 1), Twist.YouMoveSecond, isBoss: true),
            new Opponent(5, Level.Normal, 0.15, new PlayerSetup(PlayerSetup.NoLimit, 1, 1)),
            new Opponent(6, Level.Hard, 0.08, new PlayerSetup(PlayerSetup.NoLimit, 0, 0)),
            new Opponent(7, Level.Hard, 0.22, new PlayerSetup(PlayerSetup.NoLimit, 1, 1)),
            new Opponent(8, Level.Hard, 0.12, new PlayerSetup(PlayerSetup.NoLimit, 2, 2), isBoss: true),
        };

        /// <summary>What an item costs in the shop. A game pays about as much as one item costs. The lab tunes these.</summary>
        public static int PriceOf(Item item) => item switch
        {
            Item.Stamp => 300,
            Item.Tape => 200,
            Item.Compass => 200,
            Item.CorrectionPen => 350,
            Item.Highlighter => 200,
            Item.TimeCard => 150,
            Item.RedPen => 200,
            Item.Stopwatch => 150,
            Item.CleanSheet => 150,
            Item.PiggyBank => 250,
            Item.Sticker => 200,
            Item.Eraser => 450,
            Item.Magnifier => 150,
            Item.Hourglass => 400,
            Item.BigSheet => 300,
            Item.SecondNotebook => 350,
            _ => throw new ArgumentOutOfRangeException(nameof(item), item, null),
        };

        /// <summary>"Other three" costs this, and this much more each time in the same shop.</summary>
        const int FirstReroll = 50;

        /// <summary>The Piggy bank pays one coin for this many, and never more than the most.</summary>
        const int CoinsForOne = 10;
        const int MostFromPiggyBank = 30;

        const int Places = 3;
        static readonly Item[] AllItems = (Item[])Enum.GetValues(typeof(Item));
        static readonly Item?[] NoOffers = new Item?[Places];

        readonly int seed;

        /// <summary>What the shops of this run can offer, each once and in the order of <see cref="Item"/>.</summary>
        readonly Item[] unlocked;

        Item[] items = new Item[0];
        Item?[] offers = NoOffers;

        /// <summary>How often "other three" was bought in this shop.</summary>
        int rerolls;

        Run(int seed, IEnumerable<Item> unlocked) => (this.seed, this.unlocked) = (seed, AllItems.Where(unlocked.Contains).ToArray());

        /// <summary>The first game has no shop before it.</summary>
        /// <param name="seed">Decides what the shops show. The same seed meets the same shops.</param>
        /// <param name="unlocked">What the shops of this run can offer. It stays with the run.</param>
        public static Run Start(int seed, IReadOnlyCollection<Item> unlocked) => new Run(seed, unlocked);

        // The setters are for the steps below, which change a copy that nobody has seen yet.
        public RunPhase Phase { get; private set; }

        /// <summary>How many opponents are beaten, 0 to 8.</summary>
        public int Stage { get; private set; }

        public int Coins { get; private set; }

        /// <summary>Every coin that a won game paid in this run. What is spent stays in it.</summary>
        public int Score { get; private set; }

        /// <summary>In the order they were bought, <see cref="MostItems"/> at most.</summary>
        public IReadOnlyList<Item> Items => items;

        /// <summary>The one the run stands at: to play, or in the shop to play next, or the one that ended it. Null when the run is cleared.</summary>
        public Opponent? Opponent => Stage < Ladder.Count ? Ladder[Stage] : null;

        /// <summary>X, or O when the opponent's twist says so.</summary>
        public Side Player => Opponent?.Twist == Twist.YouMoveSecond ? Side.O : Side.X;

        /// <summary>
        /// The game against <see cref="Opponent"/>: one timeline, boards of 7 by 7 with two stones of each side, the usual
        /// hand for the player and the opponent's own for the computer, and what the items change about that. The same run
        /// meets the same stones. A cleared run has no game.
        /// </summary>
        public GameSetup Setup
        {
            get
            {
                var opponent = Opponent ?? throw new InvalidOperationException("A cleared run has no game.");
                // Where nobody has cards, Tape and Compass add none.
                var cards = opponent.Twist != Twist.NobodyHasCards;
                var player = new PlayerSetup(
                    PlayerSetup.NoLimit,
                    !cards ? 0 : Holds(Item.Tape) ? 2 : 1,
                    !cards ? 0 : Holds(Item.Compass) ? 2 : 1,
                    goesAnywhere: Holds(Item.Hourglass));
                var (timelines, radius) = (Holds(Item.SecondNotebook) ? 2 : 1, Holds(Item.BigSheet) ? 4 : 3);
                var (yours, theirs) = (Holds(Item.Stamp) ? 3 : 2, Holds(Item.CorrectionPen) ? 1 : 2);
                var stones = new Dice(seed, Stage).Below(int.MaxValue);
                return Player == Side.X ? Opening.On(new GameSetup(player, opponent.Hand, timelines, radius), stones, yours, theirs)
                    : Opening.On(new GameSetup(opponent.Hand, player, timelines, radius), stones, theirs, yours);
            }
        }

        /// <summary>
        /// The three places of the shop. A place is empty where an item was bought, and when fewer than three items were
        /// left to show. All are empty outside a shop.
        /// </summary>
        public IReadOnlyList<Item?> Offers => offers;

        /// <summary>What the item at this place costs now: with the Sticker the first place costs half.</summary>
        public int Price(int offer)
        {
            if (offer < 0 || offer >= Places || !(offers[offer] is Item item)) throw new InvalidOperationException($"Nothing lies at place {offer}.");
            return offer == 0 && Holds(Item.Sticker) ? PriceOf(item) / 2 : PriceOf(item);
        }

        /// <summary>What "other three" costs now.</summary>
        public int RerollPrice => FirstReroll * (rerolls + 1);

        /// <summary>True when something lies there, the coins are enough, and there is room for it.</summary>
        public bool CanBuy(int offer) => offer >= 0 && offer < Places && offers[offer] != null && items.Length < MostItems && Coins >= Price(offer);

        /// <summary>
        /// True when the coins are enough and there is an item that does not lie in the shop now. Without one the same
        /// three would come back, and the coins would be gone for nothing.
        /// </summary>
        public bool CanReroll => Phase == RunPhase.Shop && Coins >= RerollPrice && unlocked.Except(items).Any(item => !offers.Contains(item));

        /// <summary>
        /// What the game against <see cref="Opponent"/> led to. A win pays its points and opens the shop, or clears the run
        /// after the last opponent. A loss ends the run. A drawn game is played again.
        /// </summary>
        public Run AfterGame(GameResult result, int points)
        {
            Need(RunPhase.Game);
            if (result == GameResult.InProgress) throw new ArgumentException("The game is not over.", nameof(result));
            // A run with coins below nothing could be written, and never read again.
            if (points < 0) throw new ArgumentOutOfRangeException(nameof(points), points, "A game pays nothing, or more.");

            var next = Copy();
            next.Game = "";
            if (result == GameResult.Draw) return next;
            if (result != (Player == Side.X ? GameResult.XWins : GameResult.OWins))
            {
                next.Phase = RunPhase.Over;
                return next;
            }

            next.Coins = checked(Coins + points);
            next.Score = checked(Score + points);
            next.Stage++;
            if (next.Stage == Ladder.Count) next.Phase = RunPhase.Cleared;
            else
            {
                next.Phase = RunPhase.Shop;
                next.offers = next.Draw();
            }
            return next;
        }

        /// <summary>Pays for the item at this place and holds it from now on. The place stays empty.</summary>
        public Run Buy(int offer)
        {
            Need(RunPhase.Shop);
            if (!CanBuy(offer)) throw new InvalidOperationException($"The item at place {offer} cannot be bought.");
            var next = Copy();
            next.Coins -= Price(offer);
            next.items = items.Append(offers[offer]!.Value).ToArray();
            next.offers = offers.Select((item, place) => place == offer ? null : item).ToArray();
            return next;
        }

        /// <summary>
        /// Makes room for another item. Nothing comes back for it: that is what makes five items a choice. The three in the
        /// shop stay as they are, and the dropped item can come back with "other three" or in a later shop.
        /// </summary>
        public Run Drop(Item item)
        {
            Need(RunPhase.Shop);
            if (!Holds(item)) throw new ArgumentException($"{item} is not held.", nameof(item));
            var next = Copy();
            next.items = items.Where(held => held != item).ToArray();
            return next;
        }

        /// <summary>"Other three": pays <see cref="RerollPrice"/> and shows three items that do not lie there now.</summary>
        public Run Reroll()
        {
            Need(RunPhase.Shop);
            if (!CanReroll) throw new InvalidOperationException("Other three cannot be bought.");
            var next = Copy();
            next.Coins -= RerollPrice;
            next.rerolls++;
            next.offers = next.Draw();
            return next;
        }

        /// <summary>On to the next opponent. The Piggy bank pays here, and what it pays is no score.</summary>
        public Run LeaveShop()
        {
            Need(RunPhase.Shop);
            var next = Copy();
            next.Phase = RunPhase.Game;
            next.offers = NoOffers;
            next.rerolls = 0;
            if (Holds(Item.PiggyBank)) next.Coins = checked(Coins + Math.Min(Coins / CoinsForOne, MostFromPiggyBank));
            return next;
        }

        /// <summary>The run ends where it stood, and counts for the records like any other.</summary>
        public Run GiveUp()
        {
            if (Phase != RunPhase.Game && Phase != RunPhase.Shop) throw new InvalidOperationException($"The run has ended: {Phase}.");
            var next = Copy();
            next.Phase = RunPhase.Over;
            next.offers = NoOffers;
            next.rerolls = 0;
            next.Game = "";
            return next;
        }

        /// <summary>
        /// The game against <see cref="Opponent"/> as far as it was played: one line of text that somebody else writes and
        /// reads, so that a game is continued and not started again when the app was closed. Empty before its first stone.
        /// </summary>
        public string Game { get; private set; } = "";

        /// <summary>Remembers that line.</summary>
        public Run Playing(string game)
        {
            Need(RunPhase.Game);
            if (game.IndexOfAny(new[] { '\n', '\r' }) >= 0) throw new ArgumentException("A game is one line of text.", nameof(game));
            var next = Copy();
            next.Game = game;
            return next;
        }

        /// <summary>
        /// The run with this item in the hand, for nothing. No step of a run leads there: the lab asks with it what an item
        /// is worth that is held from the first game on.
        /// </summary>
        internal Run Holding(Item item)
        {
            Need(RunPhase.Game);
            if (Holds(item) || items.Length == MostItems) throw new ArgumentException($"{item} is held already, or there is no room for it.", nameof(item));
            var next = Copy();
            next.items = items.Append(item).ToArray();
            return next;
        }

        const string Header = "caro5d run 2";

        /// <summary>The runs of the time when a game began with an empty board. Their opponents were the same.</summary>
        const string EmptyBoardHeader = "caro5d run 1";

        /// <summary>Everything about the run, as text: one line for each thing, so that a person can read it too.</summary>
        public string Write() => SavedText.Write(Header,
            ("seed", seed.ToString(CultureInfo.InvariantCulture)),
            ("unlocked", string.Join(",", unlocked)),
            ("phase", Phase.ToString()),
            ("stage", Stage.ToString(CultureInfo.InvariantCulture)),
            ("coins", Coins.ToString(CultureInfo.InvariantCulture)),
            ("score", Score.ToString(CultureInfo.InvariantCulture)),
            ("items", string.Join(",", items)),
            ("offers", string.Join(",", offers)),
            ("rerolls", rerolls.ToString(CultureInfo.InvariantCulture)),
            ("game", Game));

        /// <exception cref="FormatException">The text is not a run: a line is missing, or the lines say what no run can be.</exception>
        public static Run Read(string text)
        {
            var isOld = text.StartsWith(EmptyBoardHeader, StringComparison.Ordinal);
            var saved = new SavedText(text, isOld ? EmptyBoardHeader : Header);
            var run = new Run(saved.Number("seed"), SavedText.Items(saved.Next("unlocked")))
            {
                Phase = SavedText.Named<RunPhase>(saved.Next("phase")),
                Stage = saved.Number("stage"),
                Coins = saved.Number("coins"),
                Score = saved.Number("score"),
                items = SavedText.Items(saved.Next("items")),
                offers = saved.Next("offers").Split(',').Select(name => name == "" ? (Item?)null : SavedText.Named<Item>(name)).ToArray(),
                rerolls = saved.Number("rerolls"),
                Game = saved.Next("game"),
            };
            saved.End();

            var shown = run.offers.Where(item => item != null).ToList();
            SavedText.Check(run.Stage >= 0 && run.Stage <= Ladder.Count, $"There is no stage {run.Stage}.");
            SavedText.Check(run.Phase == RunPhase.Cleared == (run.Stage == Ladder.Count), $"The run is in {run.Phase} after {run.Stage} wins.");
            SavedText.Check(run.Coins >= 0 && run.Score >= 0, "Coins and score are never below nothing.");
            SavedText.Check(run.items.Length <= MostItems, $"{run.items.Length} items are more than {MostItems}.");
            SavedText.Check(run.offers.Length == Places, $"A shop has {Places} places.");
            SavedText.Check(shown.Distinct().Count() == shown.Count && !shown.Any(item => run.Holds(item!.Value)), "An item lies in the shop twice, or is held as well.");
            SavedText.Check(run.rerolls >= 0 && run.rerolls < int.MaxValue / FirstReroll, $"Other three cannot have been bought {run.rerolls} times.");
            SavedText.Check(run.Phase == RunPhase.Shop || (shown.Count == 0 && run.rerolls == 0), $"There is no shop in {run.Phase}.");
            SavedText.Check(run.Phase == RunPhase.Game || run.Game == "", $"No game goes on in {run.Phase}.");
            // The stones of that game were played on a board that this one does not have. It starts again, and the run goes on.
            if (isOld) run.Game = "";
            return run;
        }

        void Need(RunPhase phase)
        {
            if (Phase != phase) throw new InvalidOperationException($"This needs the run to be in {phase}, and it is in {Phase}.");
        }

        bool Holds(Item item) => Array.IndexOf(items, item) >= 0;

        /// <summary>
        /// The three of a shop. The seed, the stage and the number of rerolls put all items into an order, so the same run
        /// meets the same shops, and the first three that the player does not hold are shown. The ones that lie there now
        /// come last: after "other three" they are others while there are any.
        /// </summary>
        Item?[] Draw()
        {
            var dice = new Dice(seed, Stage, rerolls);
            var order = AllItems.Select(_ => dice.Next()).ToArray();
            var three = unlocked.Except(items).OrderBy(item => offers.Contains(item)).ThenBy(item => order[Array.IndexOf(AllItems, item)])
                .Take(Places).Select(item => (Item?)item).ToList();
            while (three.Count < Places) three.Add(null);
            return three.ToArray();
        }

        /// <summary>The run again, to change into the next one. Nothing that it points to is ever changed, only replaced.</summary>
        Run Copy() => (Run)MemberwiseClone();
    }

    /// <summary>
    /// Chance that comes from whole numbers. It is the same on every machine and in every version of .NET, and seeds
    /// next to each other give numbers that have nothing to do with each other. System.Random promises neither.
    /// </summary>
    sealed class Dice
    {
        ulong state;

        public Dice(params int[] seeds)
        {
            foreach (var seed in seeds) state = Next() ^ (uint)seed;
        }

        /// <summary>The next number of SplitMix64.</summary>
        public ulong Next()
        {
            var mixed = state += 0x9E3779B97F4A7C15;
            mixed = (mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9;
            mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EB;
            return mixed ^ (mixed >> 31);
        }

        /// <summary>From 0 up to 1, and never 1.</summary>
        public double Chance() => (Next() >> 11) / (double)(1UL << 53);

        /// <summary>From 0 up to the count, and never the count.</summary>
        public int Below(int count) => (int)(Next() % (ulong)count);
    }

    /// <summary>
    /// What a run and the book of runs have in common as texts: a first line that names the text and its version, then
    /// lines of "name=value" in a fixed order, then "end". Without that last line a text that was cut short while it was
    /// saved could be read as something else: fewer coins, or a shorter game.
    /// </summary>
    sealed class SavedText
    {
        const string Footer = "end";

        readonly string[] lines;
        int at;

        public static string Write(string header, params (string Name, string Value)[] lines) =>
            string.Join("\n", lines.Select(line => $"{line.Name}={line.Value}").Prepend(header).Append(Footer)) + "\n";

        public SavedText(string text, string header)
        {
            lines = text.Replace("\r\n", "\n").TrimEnd().Split('\n');
            Check(lines[0] == header, $"Line 1: expected \"{header}\".");
        }

        /// <summary>The value of the next line, which has to have this name.</summary>
        public string Next(string name)
        {
            var start = name + "=";
            Check(++at < lines.Length && lines[at].StartsWith(start, StringComparison.Ordinal), $"Line {at + 1}: expected \"{start}\".");
            return lines[at].Substring(start.Length);
        }

        public int Number(string name) => Move.Number(Next(name));

        public void End() => Check(++at == lines.Length - 1 && lines[at] == Footer, $"Line {at + 1}: expected \"{Footer}\", and nothing after it.");

        /// <summary>Items by their names with commas between them, each one once. An empty text is no item.</summary>
        public static Item[] Items(string text)
        {
            var items = text == "" ? new Item[0] : text.Split(',').Select(Named<Item>).ToArray();
            Check(items.Distinct().Count() == items.Length, $"An item is twice in \"{text}\".");
            return items;
        }

        /// <summary>
        /// The value with exactly this name. Enum.Parse would also take a number, and several names at once, and neither
        /// is ever written.
        /// </summary>
        public static T Named<T>(string name) where T : struct, Enum
        {
            // What they were called in texts that were saved before they did what they do now.
            name = name switch
            {
                "ThirdNotebook" => nameof(Item.SecondNotebook),
                "Battery" => nameof(Item.Stamp),
                "OldPhoto" => nameof(Item.CorrectionPen),
                _ => name,
            };
            var index = Array.IndexOf(Enum.GetNames(typeof(T)), name);
            Check(index >= 0, $"\"{name}\" is not a {typeof(T).Name}.");
            return ((T[])Enum.GetValues(typeof(T)))[index];
        }

        public static void Check(bool isRight, string problem)
        {
            if (!isRight) throw new FormatException(problem);
        }
    }
}
