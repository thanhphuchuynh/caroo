using System;
using System.Collections.Generic;
using System.Globalization;

namespace Caro5D.Play
{
    /// <summary>What the player reads about a run: the items, the opponents, the shop, and what stays after it.</summary>
    public static partial class Texts
    {
        public static string NameOf(Item item) => item switch
        {
            Item.Battery => Say("Battery", "Pin"),
            Item.Tape => Say("Tape", "Băng dính"),
            Item.Compass => Say("Compass", "Com-pa"),
            Item.OldPhoto => Say("Old photo", "Ảnh cũ"),
            Item.Highlighter => Say("Highlighter", "Bút dạ quang"),
            Item.TimeCard => Say("Time card", "Thẻ thời gian"),
            Item.RedPen => Say("Red pen", "Bút đỏ"),
            Item.Stopwatch => Say("Stopwatch", "Đồng hồ bấm giờ"),
            Item.CleanSheet => Say("Clean sheet", "Tờ giấy trắng"),
            Item.PiggyBank => Say("Piggy bank", "Heo đất"),
            Item.Sticker => Say("Sticker", "Nhãn dán"),
            Item.Eraser => Say("Eraser", "Cục tẩy"),
            Item.Magnifier => Say("Magnifier", "Kính lúp"),
            Item.Hourglass => Say("Hourglass", "Đồng hồ cát"),
            Item.BigSheet => Say("Big sheet", "Tờ giấy lớn"),
            Item.ThirdNotebook => Say("Third notebook", "Quyển vở thứ ba"),
            _ => throw new ArgumentOutOfRangeException(nameof(item), item, null),
        };

        /// <summary>What an item does, in one line of the shop.</summary>
        public static string About(Item item) => item switch
        {
            Item.Battery => Say("+2 energy in every game", "+2 năng lượng mỗi ván"),
            Item.Tape => Say("One more Expand card", "Thêm một thẻ Mở rộng"),
            Item.Compass => Say("One more Rotate card", "Thêm một thẻ Xoay"),
            Item.OldPhoto => Say("The opponent starts with 2 energy less", "Đối thủ bắt đầu với ít hơn 2 năng lượng"),
            Item.Highlighter => Say("Rows across two boards pay double", "Hàng nối hai bàn được điểm gấp đôi"),
            Item.TimeCard => Say("Going back in time pays 40 more", "Nhảy về quá khứ được thêm 40"),
            Item.RedPen => Say("A double threat pays +100", "Dọa đôi được +100"),
            Item.Stopwatch => Say("The bonus for a fast win counts three times", "Thưởng thắng nhanh được nhân ba"),
            Item.CleanSheet => Say("+60 for a win without playing a card", "+60 khi thắng mà không dùng thẻ"),
            Item.PiggyBank => Say("Before every game: +1 coin for every 10 you hold, at most +30", "Trước mỗi ván: cứ 10 xu đang có được +1 xu, tối đa +30"),
            Item.Sticker => Say("The first item of every shop costs half", "Món đầu tiên của mỗi cửa hàng giảm nửa giá"),
            Item.Eraser => Say("Once per game: take back your last turn, also after the computer has answered", "Mỗi ván một lần: xóa lượt vừa đi, kể cả khi máy đã đáp lại"),
            Item.Magnifier => Say("Once per game: a hint for your turn", "Mỗi ván một lần: gợi ý cho lượt của bạn"),
            Item.Hourglass => Say("Going back costs you 1 energy, however far", "Nhảy về quá khứ chỉ tốn 1 năng lượng, xa mấy cũng vậy"),
            Item.BigSheet => Say("Games start on boards of 9 by 9", "Ván bắt đầu với bàn 9x9"),
            Item.ThirdNotebook => Say("Games start with three timelines", "Ván bắt đầu với ba timeline"),
            _ => throw new ArgumentOutOfRangeException(nameof(item), item, null),
        };

        public static string Run => Say("Run", "Vượt ải");
        public static string NewRun => Say("New run", "Vượt ải mới");
        public static string Coins(int coins) => Say(coins == 1 ? "1 coin" : $"{Amount(coins)} coins", $"{Amount(coins)} xu");

        /// <summary>The button of the start screen for a run that goes on.</summary>
        public static string ContinueRun(Run run) =>
            Say($"Continue run · opponent {StandsAt(run)} of {Opponents}", $"Chơi tiếp · đối thủ {StandsAt(run)}/{Opponents}") + $" · {Coins(run.Coins)}";

        public static string GiveUp => Say("Give up", "Bỏ cuộc");
        public static string GiveUpSure => Say("Really give up? The run ends here.", "Bỏ thật à? Lượt vượt ải dừng ở đây.");

        /// <summary>Which opponent the run stands at, and whether it is a boss.</summary>
        public static string OpponentOf(Run run) =>
            Say($"Opponent {StandsAt(run)} of {Opponents}", $"Đối thủ {StandsAt(run)}/{Opponents}") + (run.Opponent?.IsBoss == true ? Say(" · BOSS", " · TRÙM") : "");

        /// <summary>
        /// Everything about an opponent that is not the usual game, before the game: its level, how it slips, what it holds
        /// when that is not 6 energy and one card of each kind, and its twist. The computer never holds what the player
        /// cannot read here.
        /// </summary>
        public static string About(Opponent opponent)
        {
            var parts = new List<string> { NameOf(opponent.Level) };
            if (opponent.Slips >= 0.3) parts.Add(Say("slips a lot", "hay đi hớ"));
            else if (opponent.Slips >= 0.08) parts.Add(Say("slips now and then", "thỉnh thoảng đi hớ"));
            else if (opponent.Slips > 0) parts.Add(Say("rarely slips", "hiếm khi đi hớ"));

            if (opponent.Timelines == 1) parts.Add(Say("one board", "một bàn"));
            var (energy, cards) = (opponent.Hand.Energy, (Expand: opponent.Hand.ExpandCards, Rotate: opponent.Hand.RotateCards));
            if (energy != 6) parts.Add(Say($"{energy} energy", $"{energy} năng lượng"));
            // That twist says all there is to say about cards.
            if (opponent.Twist == Twist.NobodyHasCards) parts.Add(Say("no cards for anybody", "không ai có thẻ"));
            else if (cards == (0, 0)) parts.Add(Say("no cards", "không có thẻ"));
            else if (cards == (2, 2)) parts.Add(Say("two of each card", "mỗi thẻ hai lá"));
            else if (cards != (1, 1)) parts.Add($"{cards.Expand} {Expand}, {cards.Rotate} {Rotate}");
            if (opponent.Twist == Twist.YouMoveSecond) parts.Add(Say("you move second", "bạn đi sau"));
            return string.Join(" · ", parts);
        }

        public static string Shop => Say("Shop", "Cửa hàng");
        public static string ShopBefore(Run run) => Say($"Shop · before opponent {StandsAt(run)}", $"Cửa hàng · trước đối thủ {StandsAt(run)}");
        public static string OtherThree(int price) => Say($"Other three: {Amount(price)}", $"Đổi ba món khác: {Amount(price)}");
        public static string NextOpponent => Say("Next opponent", "Đối thủ tiếp theo");
        public static string Yours(int held, int most) => Say($"Yours ({held} of {most})", $"Của bạn ({held}/{most})");
        public static string Drop => Say("Drop", "Bỏ");
        public static string Full => Say("Five items is the most. Drop one to buy.", "Tối đa năm món. Bỏ một món để mua.");
        public static string ToTheShop => Say("To the shop", "Vào cửa hàng");

        public static string EndRun => Say("End the run", "Kết thúc lượt");
        public static string RunOver(int opponent) => Say($"Run over at opponent {opponent}", $"Dừng ở đối thủ {opponent}");
        public static string RunCleared => Say("Run cleared", "Vượt ải thành công");

        /// <param name="bestBefore">The best score before this run.</param>
        public static string RunScore(int score, int bestBefore) => score > bestBefore
            ? Say($"Score {Amount(score)} · new best", $"Điểm {Amount(score)} · kỷ lục mới")
            : Say($"Score {Amount(score)} · best {Amount(bestBefore)}", $"Điểm {Amount(score)} · cao nhất {Amount(bestBefore)}");

        public static string Furthest(int opponent) => Say($"Furthest: opponent {opponent}", $"Xa nhất: đối thủ {opponent}");
        public static string RunsCleared(int runs) => Say($"Runs cleared: {Amount(runs)}", $"Số lần vượt ải: {Amount(runs)}");
        public static string NewItem(Item item) => Say($"New item for later runs: {NameOf(item)}", $"Món mới cho các lượt sau: {NameOf(item)}");

        // "Run" alone is the text above in here, so the class is called by its full name.
        static int Opponents => Caro5D.Play.Run.Ladder.Count;

        /// <summary>The number of the opponent that the run stands at. A cleared run stands at the last one.</summary>
        static int StandsAt(Run run) => Math.Min(run.Stage + 1, Opponents);

        /// <summary>A number that can be large, with the thousands apart: 1,180 in English, 1.180 in Vietnamese.</summary>
        static string Amount(int amount)
        {
            var english = amount.ToString("#,0", CultureInfo.InvariantCulture);
            return Say(english, english.Replace(',', '.'));
        }
    }
}
