using System;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>What a player reads about a run, as the two fixtures below ask for it: each one in its own language.</summary>
    static class RunTexts
    {
        public static readonly Item[] Items = (Item[])Enum.GetValues(typeof(Item));

        static Run Won(Run run, int points) => run.AfterGame(run.Player == Side.X ? GameResult.XWins : GameResult.OWins, points);

        /// <summary>A run in the shop after this many wins. The first win paid the coins, and nothing was bought.</summary>
        static Run InTheShopAfter(int wins, int coins)
        {
            var run = Won(Run.Start(1, Items), coins);
            for (var won = 1; won < wins; won++) run = Won(run.LeaveShop(), 0);
            return run;
        }

        /// <summary>A run in the game against the opponent with this number.</summary>
        static Run Against(int number, int coins = 0) => number == 1 ? Run.Start(1, Items) : InTheShopAfter(number - 1, coins).LeaveShop();

        static Opponent Opponent(Level level, double slips, int energy, int expand, int rotate, Twist twist = Twist.None) =>
            new Opponent(1, level, slips, new PlayerSetup(energy, expand, rotate), twist);

        public static string[] OnTheStartScreen() => new[]
        {
            Texts.Run, Texts.NewRun, Texts.ContinueRun(Against(3, coins: 240)), Texts.ContinueRun(InTheShopAfter(3, coins: 1180)), Texts.ContinueRun(Against(1)),
            Texts.GiveUp, Texts.GiveUpSure,
        };

        public static string[] OfCoins() => new[] { Texts.Coins(240), Texts.Coins(1), Texts.Coins(0), Texts.Coins(999), Texts.Coins(1000), Texts.Coins(1180), Texts.Coins(1234567) };

        public static string[] InAGame() => new[]
        {
            Texts.OpponentOf(Against(3)), Texts.OpponentOf(Against(4)), Texts.OpponentOf(Against(1)), Texts.OpponentOf(Against(8)), Texts.OpponentOf(InTheShopAfter(3, 0)),
            Texts.ToTheShop, Texts.EndRun,
        };

        /// <summary>The eight of the first ladder, and then all that an opponent could be besides.</summary>
        public static string[] OfOpponents() => new[]
        {
            new Opponent(1, Level.Easy, 0.30, new PlayerSetup(6, 0, 0), Twist.NobodyHasCards, timelines: 1),
            Opponent(Level.Easy, 0.10, 6, 1, 1),
            Opponent(Level.Normal, 0, 3, 0, 0),
            Opponent(Level.Normal, 0, 6, 1, 1, Twist.YouMoveSecond),
            Opponent(Level.Normal, 0, 6, 1, 1),
            Opponent(Level.Hard, 0, 6, 0, 0),
            Opponent(Level.Hard, 0, 6, 1, 1),
            Opponent(Level.Hard, 0, 9, 2, 2),

            Opponent(Level.Easy, 0.3, 6, 1, 1),
            Opponent(Level.Easy, 0.29, 6, 1, 1),
            Opponent(Level.Easy, 0.08, 6, 1, 1),
            Opponent(Level.Easy, 0.07, 6, 1, 1),
            Opponent(Level.Normal, 0.001, 6, 1, 1),
            Opponent(Level.Hard, 0, 6, 2, 1),
            Opponent(Level.Normal, 0, 4, 1, 0),
            Opponent(Level.Hard, 0, 0, 3, 3),
            Opponent(Level.Easy, 0, 4, 0, 0, Twist.NobodyHasCards),
            Opponent(Level.Hard, 1, 9, 2, 2, Twist.YouMoveSecond),
        }.Select(Texts.About).ToArray();

        public static string[] InTheShop() => new[]
        {
            Texts.Shop, Texts.ShopBefore(InTheShopAfter(3, 0)), Texts.ShopBefore(InTheShopAfter(1, 0)), Texts.OtherThree(50), Texts.OtherThree(1000), Texts.NextOpponent,
            Texts.Yours(2, 5), Texts.Yours(0, Run.MostItems), Texts.Drop, Texts.Full,
        };

        public static string[] AfterARun() => new[]
        {
            Texts.RunOver(5), Texts.RunCleared, Texts.RunScore(1180, 1640), Texts.RunScore(2310, 1640), Texts.RunScore(1640, 1640), Texts.RunScore(0, 0), Texts.RunScore(240, 0),
            Texts.Furthest(6), Texts.RunsCleared(1), Texts.RunsCleared(1200), Texts.NewItem(Item.Hourglass), Texts.NewItem(Item.ThirdNotebook), Texts.NewRun,
        };

        /// <summary>However the ladder is tuned, the player is told what every opponent holds and does.</summary>
        public static void EveryOpponentOfTheLadder_IsDescribed()
        {
            foreach (var opponent in Run.Ladder)
            {
                var text = Texts.About(opponent);
                var isUsual = opponent.Slips == 0 && opponent.Twist == Twist.None && (opponent.Hand.Energy, opponent.Hand.ExpandCards, opponent.Hand.RotateCards) == (6, 1, 1);
                Assert.That(text, Does.StartWith(Texts.NameOf(opponent.Level)), $"opponent {opponent.Number}");
                Assert.That(text == Texts.NameOf(opponent.Level), Is.EqualTo(isUsual), $"opponent {opponent.Number}: {text}");
            }
        }

        public static void EveryItem_HasItsOwnNameAndLine()
        {
            Assert.That(Items.Select(Texts.NameOf), Has.None.Empty);
            Assert.That(Items.Select(Texts.About), Has.None.Empty);
            Assert.That(Items.Select(Texts.NameOf), Is.Unique);
            Assert.That(Items.Select(Texts.About), Is.Unique);
        }
    }

    /// <summary>English is what everybody gets who has not chosen a language.</summary>
    public class RunTextTests
    {
        [Test]
        public void EveryItem_HasANameAndALine()
        {
            RunTexts.EveryItem_HasItsOwnNameAndLine();
            Assert.That(RunTexts.Items.Select(Texts.NameOf), Is.EqualTo(new[]
            {
                "Battery", "Tape", "Compass", "Old photo",
                "Highlighter", "Time card", "Red pen", "Stopwatch", "Clean sheet", "Piggy bank", "Sticker",
                "Eraser", "Magnifier",
                "Hourglass", "Big sheet", "Third notebook",
            }));
            Assert.That(RunTexts.Items.Select(Texts.About), Is.EqualTo(new[]
            {
                "+2 energy in every game",
                "One more Expand card",
                "One more Rotate card",
                "The opponent starts with 2 energy less",
                "Rows across two boards pay double",
                "Going back in time pays 40 more",
                "A double threat pays +100",
                "The bonus for a fast win counts three times",
                "+60 for a win without playing a card",
                "Before every game: +1 coin for every 10 you hold, at most +30",
                "The first item of every shop costs half",
                "Once per game: take back your last turn, also after the computer has answered",
                "Once per game: a hint for your turn",
                "Going back costs you 1 energy, however far",
                "Games start on boards of 9 by 9",
                "Games start with three timelines",
            }));
        }

        [Test]
        public void TheStartScreen() => Assert.That(RunTexts.OnTheStartScreen(), Is.EqualTo(new[]
        {
            "Run", "New run", "Continue run · opponent 3 of 8 · 240 coins", "Continue run · opponent 4 of 8 · 1,180 coins", "Continue run · opponent 1 of 8 · 0 coins",
            "Give up", "Really give up? The run ends here.",
        }));

        [Test]
        public void Coins() => Assert.That(RunTexts.OfCoins(), Is.EqualTo(new[] { "240 coins", "1 coin", "0 coins", "999 coins", "1,000 coins", "1,180 coins", "1,234,567 coins" }));

        [Test]
        public void InAGame() => Assert.That(RunTexts.InAGame(), Is.EqualTo(new[]
        {
            "Opponent 3 of 8", "Opponent 4 of 8 · BOSS", "Opponent 1 of 8", "Opponent 8 of 8 · BOSS", "Opponent 4 of 8 · BOSS",
            "To the shop", "End the run",
        }));

        [Test]
        public void Opponents()
        {
            RunTexts.EveryOpponentOfTheLadder_IsDescribed();
            Assert.That(RunTexts.OfOpponents(), Is.EqualTo(new[]
            {
                "Easy · slips a lot · one board · no cards for anybody",
                "Easy · slips now and then",
                "Normal · 3 energy · no cards",
                "Normal · you move second",
                "Normal",
                "Hard · no cards",
                "Hard",
                "Hard · 9 energy · two of each card",

                "Easy · slips a lot",
                "Easy · slips now and then",
                "Easy · slips now and then",
                "Easy · rarely slips",
                "Normal · rarely slips",
                "Hard · 2 Expand, 1 Rotate",
                "Normal · 4 energy · 1 Expand, 0 Rotate",
                "Hard · 0 energy · 3 Expand, 3 Rotate",
                "Easy · 4 energy · no cards for anybody",
                "Hard · slips a lot · 9 energy · two of each card · you move second",
            }));
        }

        [Test]
        public void TheShop() => Assert.That(RunTexts.InTheShop(), Is.EqualTo(new[]
        {
            "Shop", "Shop · before opponent 4", "Shop · before opponent 2", "Other three: 50", "Other three: 1,000", "Next opponent",
            "Yours (2 of 5)", "Yours (0 of 5)", "Drop", "Five items is the most. Drop one to buy.",
        }));

        [Test]
        public void AfterARun() => Assert.That(RunTexts.AfterARun(), Is.EqualTo(new[]
        {
            "Run over at opponent 5", "Run cleared", "Score 1,180 · best 1,640", "Score 2,310 · new best", "Score 1,640 · best 1,640", "Score 0 · best 0", "Score 240 · new best",
            "Furthest: opponent 6", "Runs cleared: 1", "Runs cleared: 1,200", "New item for later runs: Hourglass", "New item for later runs: Third notebook", "New run",
        }));
    }

    /// <summary>The same in Vietnamese. Nothing else runs at the same time, because the language is the same for everybody.</summary>
    [NonParallelizable]
    public class VietnameseRunTextTests
    {
        [OneTimeSetUp]
        public void SpeakVietnamese() => Texts.Language = Language.Vietnamese;

        [OneTimeTearDown]
        public void SpeakEnglishAgain() => Texts.Language = Language.English;

        [Test]
        public void EveryItem_HasANameAndALine()
        {
            RunTexts.EveryItem_HasItsOwnNameAndLine();
            Assert.That(RunTexts.Items.Select(Texts.NameOf), Is.EqualTo(new[]
            {
                "Pin", "Băng dính", "Com-pa", "Ảnh cũ",
                "Bút dạ quang", "Thẻ thời gian", "Bút đỏ", "Đồng hồ bấm giờ", "Tờ giấy trắng", "Heo đất", "Nhãn dán",
                "Cục tẩy", "Kính lúp",
                "Đồng hồ cát", "Tờ giấy lớn", "Quyển vở thứ ba",
            }));
            Assert.That(RunTexts.Items.Select(Texts.About), Is.EqualTo(new[]
            {
                "+2 năng lượng mỗi ván",
                "Thêm một thẻ Mở rộng",
                "Thêm một thẻ Xoay",
                "Đối thủ bắt đầu với ít hơn 2 năng lượng",
                "Hàng nối hai bàn được điểm gấp đôi",
                "Nhảy về quá khứ được thêm 40",
                "Dọa đôi được +100",
                "Thưởng thắng nhanh được nhân ba",
                "+60 khi thắng mà không dùng thẻ",
                "Trước mỗi ván: cứ 10 xu đang có được +1 xu, tối đa +30",
                "Món đầu tiên của mỗi cửa hàng giảm nửa giá",
                "Mỗi ván một lần: xóa lượt vừa đi, kể cả khi máy đã đáp lại",
                "Mỗi ván một lần: gợi ý cho lượt của bạn",
                "Nhảy về quá khứ chỉ tốn 1 năng lượng, xa mấy cũng vậy",
                "Ván bắt đầu với bàn 9x9",
                "Ván bắt đầu với ba timeline",
            }));
        }

        [Test]
        public void TheStartScreen() => Assert.That(RunTexts.OnTheStartScreen(), Is.EqualTo(new[]
        {
            "Vượt ải", "Vượt ải mới", "Chơi tiếp · đối thủ 3/8 · 240 xu", "Chơi tiếp · đối thủ 4/8 · 1.180 xu", "Chơi tiếp · đối thủ 1/8 · 0 xu",
            "Bỏ cuộc", "Bỏ thật à? Lượt vượt ải dừng ở đây.",
        }));

        [Test]
        public void Coins() => Assert.That(RunTexts.OfCoins(), Is.EqualTo(new[] { "240 xu", "1 xu", "0 xu", "999 xu", "1.000 xu", "1.180 xu", "1.234.567 xu" }));

        [Test]
        public void InAGame() => Assert.That(RunTexts.InAGame(), Is.EqualTo(new[]
        {
            "Đối thủ 3/8", "Đối thủ 4/8 · TRÙM", "Đối thủ 1/8", "Đối thủ 8/8 · TRÙM", "Đối thủ 4/8 · TRÙM",
            "Vào cửa hàng", "Kết thúc lượt",
        }));

        [Test]
        public void Opponents()
        {
            RunTexts.EveryOpponentOfTheLadder_IsDescribed();
            Assert.That(RunTexts.OfOpponents(), Is.EqualTo(new[]
            {
                "Dễ · hay đi hớ · một bàn · không ai có thẻ",
                "Dễ · thỉnh thoảng đi hớ",
                "Thường · 3 năng lượng · không có thẻ",
                "Thường · bạn đi sau",
                "Thường",
                "Khó · không có thẻ",
                "Khó",
                "Khó · 9 năng lượng · mỗi thẻ hai lá",

                "Dễ · hay đi hớ",
                "Dễ · thỉnh thoảng đi hớ",
                "Dễ · thỉnh thoảng đi hớ",
                "Dễ · hiếm khi đi hớ",
                "Thường · hiếm khi đi hớ",
                "Khó · 2 Mở rộng, 1 Xoay",
                "Thường · 4 năng lượng · 1 Mở rộng, 0 Xoay",
                "Khó · 0 năng lượng · 3 Mở rộng, 3 Xoay",
                "Dễ · 4 năng lượng · không ai có thẻ",
                "Khó · hay đi hớ · 9 năng lượng · mỗi thẻ hai lá · bạn đi sau",
            }));
        }

        [Test]
        public void TheShop() => Assert.That(RunTexts.InTheShop(), Is.EqualTo(new[]
        {
            "Cửa hàng", "Cửa hàng · trước đối thủ 4", "Cửa hàng · trước đối thủ 2", "Đổi ba món khác: 50", "Đổi ba món khác: 1.000", "Đối thủ tiếp theo",
            "Của bạn (2/5)", "Của bạn (0/5)", "Bỏ", "Tối đa năm món. Bỏ một món để mua.",
        }));

        [Test]
        public void AfterARun() => Assert.That(RunTexts.AfterARun(), Is.EqualTo(new[]
        {
            "Dừng ở đối thủ 5", "Vượt ải thành công", "Điểm 1.180 · cao nhất 1.640", "Điểm 2.310 · kỷ lục mới", "Điểm 1.640 · cao nhất 1.640", "Điểm 0 · cao nhất 0", "Điểm 240 · kỷ lục mới",
            "Xa nhất: đối thủ 6", "Số lần vượt ải: 1", "Số lần vượt ải: 1.200", "Món mới cho các lượt sau: Đồng hồ cát", "Món mới cho các lượt sau: Quyển vở thứ ba", "Vượt ải mới",
        }));
    }
}
