using System.Globalization;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>What the game says when somebody at another device plays the other side.</summary>
    public static partial class Texts
    {
        /// <summary>The strip over the boards, for a game with anybody.</summary>
        public static string Status(Session session) => session.Ended switch
        {
            OnlineEnd.Resigned => session.IsOwnEnd ? Say("You gave up", "Bạn đã bỏ cuộc") : Say("Your opponent gave up. You win", "Đối thủ bỏ cuộc. Bạn thắng"),
            OnlineEnd.TimedOut => session.IsOwnEnd ? Say("Your time is over. Your opponent wins", "Bạn hết giờ. Đối thủ thắng")
                : Say("Your opponent ran out of time. You win", "Đối thủ hết giờ. Bạn thắng"),
            OnlineEnd.Stopped => session.IsOwnEnd ? Say("The other app sent a move that is not allowed. Nobody wins", "App bên kia gửi một nước không hợp lệ. Không ai thắng")
                : Say("The other app stopped the game. Nobody wins", "App bên kia đã dừng ván. Không ai thắng"),
            _ => Status(session.State, session.Computer, session.Rival),
        };

        /// <summary>Minutes and seconds.</summary>
        public static string Clock(int seconds) => string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", seconds / 60, seconds % 60);

        public static string PlayOnline => Say("Play online", "Chơi qua mạng");
        public static string ContinueOnline(bool isYourTurn) => Say("Continue online game", "Chơi tiếp ván qua mạng") + (isYourTurn ? Say(" · your turn", " · tới lượt bạn") : "");

        public static string FindOpponent => Say("Find an opponent", "Tìm đối thủ");
        public static string AboutStrangers => Say("Full game, 2 minutes for each turn. You can play on while it looks.", "Ván đầy đủ, mỗi lượt 2 phút. Trong lúc tìm bạn cứ chơi tiếp.");
        public static string WithAFriend => Say("With a friend", "Với bạn bè");
        public static string MakeRoom => Say("Make a room", "Tạo phòng");
        public static string TypeTheCode => Say("Or type in the code of your friend", "Hoặc nhập mã phòng của bạn bè");
        public static string JoinRoom => Say("Join", "Vào phòng");

        /// <summary>Under the code of a new room.</summary>
        public static string TellTheCode => Say("Send this code to your friend. The game begins when it is typed in.", "Gửi mã này cho bạn của bạn. Nhập mã xong là vào ván.");
        public static string Copy => Say("Copy the code", "Chép mã");
        public static string Copied => Say("Copied", "Đã chép");
        public static string StopWaiting => Say("Stop waiting", "Thôi chờ");
        public static string Paste => Say("Paste", "Dán");
        public static string Delete => Say("Delete", "Xóa");
        public static string Connecting => Say("Connecting ...", "Đang kết nối ...");
        public static string NoConnection => Say("No connection. Trying again ...", "Mất kết nối. Đang thử lại ...");

        /// <summary>A code in two halves, which is easier to read out.</summary>
        public static string Halves(string code) => code.Length == 6 ? $"{code.Substring(0, 3)} {code.Substring(3)}" : code;

        /// <summary>Why there is no room.</summary>
        public static string Of(OnlineError error) => error switch
        {
            OnlineError.NoRoom => Say("There is no room with this code.", "Không có phòng nào có mã này."),
            OnlineError.Full => Say("Somebody else is in this room already.", "Phòng này đã có người khác."),
            OnlineError.Version => Say("One of you has an older version of the game.", "Một trong hai người đang dùng bản cũ."),
            OnlineError.Busy => Say("Too many tries. Wait a minute.", "Thử quá nhiều lần. Chờ một phút."),
            _ => "",
        };

        /// <summary>For somebody who wanted to go on, and the server has no such room any more.</summary>
        public static string RoomIsGone => Say("The online game is not there any more.", "Ván qua mạng không còn nữa.");

        /// <summary>While the player does something else.</summary>
        public static string Searching(int seconds) => Say($"Looking for an opponent · {Clock(seconds)}", $"Đang tìm đối thủ · {Clock(seconds)}");
        public static string InRoom(string code) => Say($"Room {Halves(code)} · waiting for your friend", $"Phòng {Halves(code)} · đang chờ bạn của bạn");

        /// <summary>The online game opens in so many seconds.</summary>
        public static string Here(Rival rival, int seconds) => (rival == Rival.Friend ? Say("Your friend is here", "Bạn của bạn tới rồi") : Say("Opponent found", "Đã có đối thủ")) + $" · {seconds}";

        /// <summary>With a friend there is no hurry, and it can be days.</summary>
        public static string OtherIsAway(Rival rival, int seconds) => rival == Rival.Friend ? Say("Your friend is away. The game waits", "Bạn của bạn đang đi vắng. Ván vẫn chờ") : Say($"Nothing heard from the other app for {seconds} seconds", $"Không thấy tín hiệu của app bên kia {seconds} giây rồi");

        /// <summary>After a game: whether there will be another one.</summary>
        public static string WaitForAgain => Say("Waiting for your opponent ...", "Đang chờ đối thủ ...");
        public static string OtherWantsAgain => Say("Your opponent wants to play again.", "Đối thủ muốn chơi ván nữa.");
        public static string OtherLeft => Say("Your opponent has left.", "Đối thủ đã rời phòng.");

        /// <summary>Before leaving the table in the middle of an online game.</summary>
        public static string LeaveOnline => Say("Your opponent is still playing", "Đối thủ vẫn đang chơi");
        public static string WaitsForYou(Rival rival) => rival == Rival.Friend ? Say("With a friend the game waits for you.", "Chơi với bạn bè thì ván sẽ chờ bạn.")
            : Say("The time for your turn goes on.", "Đồng hồ của bạn vẫn chạy.");
        public static string ToStartPage => Say("Start page", "Về trang đầu");

        /// <summary>What the player has won and lost against strangers.</summary>
        public static string OfStrangers(Tally tally) => Say(
            $"Online · won {tally.Wins}, lost {tally.Losses} · streak {tally.Streak}",
            $"Qua mạng · thắng {tally.Wins}, thua {tally.Losses} · chuỗi thắng {tally.Streak}");
    }
}
