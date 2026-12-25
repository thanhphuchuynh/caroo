namespace Caro5D.Play
{
    /// <summary>What the screens of a run and of the points say, where no other part of the texts has it.</summary>
    public static partial class Texts
    {
        /// <summary>On the label of the player, while a game against the computer goes on.</summary>
        public static string ScoreOf(int points) => Say($"Score {points}", $"Điểm {points}");

        /// <summary>On the label of the player in a run: what is held, and what the game on the table has paid so far.</summary>
        public static string CoinsAnd(int coins, int points) => points > 0 ? $"{Coins(coins)} +{points}" : Coins(coins);

        /// <summary>On the strip of a game of the run that was won.</summary>
        public static string Earned(int points) => $"+{Coins(points)}";

        /// <summary>After a game of the run that was lost, for somebody who has the Eraser.</summary>
        public static string UseEraser => Say("Take the last turn back", "Xóa lượt vừa đi");

        /// <summary>At the start of the first game of a run with two boards, for somebody who has not been further.</summary>
        public static string SecondBoard => Say(
            "Two boards from now on, play both every turn. A row can cross them: 3 stones on one, the next 2 on the other.",
            "Từ đây có hai bàn, mỗi lượt đánh cả hai. Một hàng có thể nối hai bàn: 3 quân bên này, 2 quân tiếp bên kia.");

        /// <summary>While the Magnifier is at work.</summary>
        public static string Looking => Say("Looking at the boards ...", "Đang xem các bàn ...");

        /// <summary>What a run has to do for the next two items: on the start screen and at the end of a run.</summary>
        /// <param name="stage">How many opponents have to be beaten.</param>
        public static string NextItems(int stage)
        {
            var ladder = global::Caro5D.Play.Run.Ladder;
            return stage >= ladder.Count ? Say("Clear a run for the last two items", "Vượt hết tám đối thủ để mở hai món cuối")
                : ladder[stage - 1].IsBoss ? Say($"Beat the boss at opponent {stage} for two new items", $"Thắng trùm ở đối thủ {stage} để mở hai món mới")
                : Say($"Reach opponent {stage + 1} for two new items", $"Tới đối thủ {stage + 1} để mở hai món mới");
        }

        /// <summary>The second press of Drop, which gives nothing back.</summary>
        public static string DropSure => Say("Drop for good?", "Bỏ luôn?");

        /// <summary>On the start screen, once a run has ended.</summary>
        public static string BestRun(int score) => Say($"Best run: {Coins(score)}", $"Lượt hay nhất: {Coins(score)}");
    }
}
