using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>Everything the player reads.</summary>
    public static class Texts
    {
        public static string Of(MoveError error, GameState state, Move move) => error switch
        {
            MoveError.None => "",
            MoveError.GameOver => "Ván đã kết thúc.",
            MoveError.NoSuchTimeline => "Không có bàn này.",
            MoveError.NoSuchBoard => "Không có bàn này.",
            MoveError.OpponentsBoard => $"Bàn này là lượt của {GameState.MoverOf(move.Board)}.",
            MoveError.BoardWaiting => "Bàn này đang chờ. Đánh ở bàn có viền màu trước.",
            MoveError.CellOutside => "Ô nằm ngoài bàn.",
            MoveError.CellOccupied => "Ô này đã có quân.",
            MoveError.CellAlreadyPlayed => "Từ bàn này đã đánh ô này rồi. Chọn ô khác.",
            MoveError.NotEnoughEnergy => $"Cần {state.JumpCost(move.Timeline, move.Board)} năng lượng, " +
                $"còn {state.Energy(GameState.MoverOf(move.Board))}.",
            MoveError.NoCardLeft => "Hết thẻ này.",
            MoveError.RotationMakesLine => "Xoay xong có ngay hàng 5.",
            MoveError.RotationKeepsTurn => "Còn bàn khác phải đánh.",
            _ => throw new ArgumentOutOfRangeException(nameof(error), error, null),
        };

        public static string Of(NotALine line) => "Hàng này chưa tính: " + line.Obstacle switch
        {
            Obstacle.Blocked => $"{line.Side.Opponent()} chặn ở timeline {Timeline(line.Timeline)}.",
            Obstacle.Inherited => $"có quân thừa kế ở timeline {Timeline(line.Timeline)}.",
            _ => "phải là 3 quân nối 2 quân.",
        };

        public static string Of(Card card) => card switch
        {
            Card.None => "Không thẻ",
            Card.Expand => "Mở rộng",
            Card.Rotate90 => "Xoay 90°",
            Card.Rotate180 => "Xoay 180°",
            Card.Rotate270 => "Xoay 270°",
            Card.FlipHorizontal => "Lật ngang",
            Card.FlipVertical => "Lật dọc",
            Card.FlipMainDiagonal => "Lật chéo \\",
            Card.FlipAntiDiagonal => "Lật chéo /",
            _ => throw new ArgumentOutOfRangeException(nameof(card), card, null),
        };

        public static string Timeline(int id) => id > 0 ? $"+{id}" : $"{id}";

        /// <summary>The name of a flip where the word "Lật" is above it already.</summary>
        public static string Short(Card card) => card switch
        {
            Card.FlipHorizontal => "ngang",
            Card.FlipVertical => "dọc",
            Card.FlipMainDiagonal => "chéo \\",
            Card.FlipAntiDiagonal => "chéo /",
            _ => Of(card).Replace("Xoay ", ""),
        };

        public const string Flip = "Lật";

        /// <summary>What the pending move leads to, line by line.</summary>
        public static IReadOnlyList<string> Preview(GameState before, Pending pending)
        {
            var after = pending.After;
            if (after.WinningLine is Line win)
                return pending.Move.Card.IsRotation()
                    ? new[] { $"{win.Side} thắng ngay.", "Thẻ xoay không bị dùng." }
                    : new[] { $"{win.Side} thắng ngay." };

            var step = new Step(before, after);
            var board = $"Bàn mới: timeline {Timeline(step.Stone.Timeline)}, bàn {step.Stone.Board}";
            if (step.IsJump) board += $", kề timeline {Timeline(step.Stone.Timeline + (step.Side == Side.X ? -1 : 1))}";
            var energy = $"Năng lượng {step.Side}: {before.Energy(step.Side)} còn {after.Energy(step.Side)}";
            if (after.Result == GameResult.Draw) return new[] { board, energy, Status(after) };
            return new[]
            {
                board,
                energy,
                $"Đi tiếp: {after.ToMove}",
                $"Hàng sắp thành: X {NearWins.Of(after, Side.X).Count}, O {NearWins.Of(after, Side.O).Count}",
            };
        }

        /// <summary>What a jump to this board costs, or null when it is not an old board of the side to move.</summary>
        public static string? Price(GameState state, int timeline, int board)
        {
            if (!(state.ToMove is Side side) || GameState.MoverOf(board) != side) return null;
            if (!(state.JumpCost(timeline, board) is int cost) || cost == 0) return null;
            var energy = state.Energy(side);
            return cost <= energy ? $"{cost} năng lượng" : $"cần {cost}, còn {energy}";
        }

        /// <summary>The cards that cannot be played in this preview, one line for each reason.</summary>
        public static IEnumerable<string> Locked(GameState state, Pending pending)
        {
            var rotations = pending.Choices.Count(c => c.Card.IsRotation());
            foreach (var group in pending.Choices.Where(c => c.Error != MoveError.None).GroupBy(c => c.Error))
            {
                var names = group.Count(c => c.Card.IsRotation()) < rotations ? group.Select(c => Of(c.Card))
                    : group.Where(c => !c.Card.IsRotation()).Select(c => Of(c.Card)).Append("Xoay").Append("Lật");
                yield return $"{Sentence(string.Join(", ", names))}: {Of(group.Key, state, pending.Move)}";
            }

            static string Sentence(string names) => names.Contains('°') || names.Contains("Lật ") ? names : names[..1] + names[1..].ToLowerInvariant();
        }

        public static string Spent(int energy) => $"về lại, tốn {energy}";

        /// <summary>How many boards the side to move still has to play, when it is more than one.</summary>
        public static string Todo(GameState state) =>
            state.PlayableTimelines.Count > 1 ? $"Còn {state.PlayableTimelines.Count} bàn phải đánh" : "";

        public static string Status(GameState state) => state.Result switch
        {
            GameResult.XWins => "X thắng",
            GameResult.OWins => "O thắng",
            GameResult.Draw => "Hoà",
            _ => $"{state.ToMove} tới lượt",
        };

        /// <summary>What there is to see when two boards lie over each other.</summary>
        public static string Of(Overlay overlay)
        {
            var found = overlay.Win != null ? new[] { $"{overlay.Win.Side} thắng, 3 quân nối 2 quân" }
                : overlay.Rows.GroupBy(r => r.Side).OrderBy(g => g.Key).Select(g => g.Min(r => r.Missing.Count) == 1
                    ? $"{g.Key} thiếu 1 quân" : $"{g.Key} thiếu 2 quân, mỗi bên một quân").DefaultIfEmpty("chưa có hàng nào sắp thành");
            return $"Soi timeline {Timeline(overlay.Lower)} và {Timeline(overlay.Upper)}: {string.Join("; ", found)}.";
        }

        public const string LightTable = "Soi đèn";
        public const string NothingToLayOver = "Cần ít nhất hai timeline để soi.";
        public const string Title = "Caro 5D";
        public const string Energy = "Năng lượng";
        public const string FirstGame = "Ván đầu (không thẻ)";
        public const string FullGame = "Đầy đủ";
        public const string Play = "Chơi";

        public const string Expand = "Mở rộng";
        public const string Rotate = "Xoay";
        public const string ClickACell = "Bấm một ô để xem trước nước đi với thẻ này.";
        public const string TurnByHand = "Giữ chuột phải rồi kéo để xoay tự do.";
        public const string OnlyPreviewed = "Bàn này chỉ là xem trước. Xác nhận, huỷ, hoặc chọn ô khác trên bàn cũ.";
        public const string Present = "HIỆN TẠI";
        public const string BoardsToPlay = "Cần đánh";
        public const string Everything = "Toàn cảnh";
        public const string NextLook = "Góc nhìn";
        public const string MarkNearWins = "Sắp thành";
        public const string ShowRules = "Luật";
        public const string NewGame = "Ván mới";

        public const string PreviewTitle = "Xem trước";
        public const string Confirm = "Xác nhận";
        public const string Cancel = "Huỷ";

        public const string RulesTitle = "Luật";
        public const string Close = "Đóng";
        public const string LeaveGame = "Bỏ ván đang chơi?";
        public const string KeepPlaying = "Chơi tiếp";
        public const string NotSaved = "Không lưu được ván này.";

        public const string Rules =
            "Thắng khi có 5 quân liền một hàng trên một bàn. Hoặc 3 quân ở một timeline nối 2 quân ở timeline kề: " +
            "cả 5 phải là quân đậm, và không có quân địch nào nằm ở 5 ô đó trên cả hai bàn.\n\n" +
            "Mỗi nước đi tạo ra một bàn mới ở bên phải. Các bàn trên cùng một dải là một timeline.\n\n" +
            "Tới lượt, đánh vào mọi bàn có viền màu của bạn, ở cột Hiện tại. Bàn xám đang chờ.\n\n" +
            "Nhảy về quá khứ: bấm vào một bàn cũ của lượt mình. Lùi 1 lượt tốn 1 năng lượng. " +
            "Quân đó mở ra một timeline mới, timeline cũ giữ nguyên. Năng lượng không hồi.\n\n" +
            "Dùng thẻ: bấm thẻ, bấm ô, xem trước rồi xác nhận. Mỗi nước tối đa một thẻ.\n\n" +
            "Thẻ mở rộng: bàn mới rộng thêm một vòng ô. Đối thủ được đánh vào vòng mới trước.\n\n" +
            "Thẻ xoay: đánh xong thì xoay hoặc lật bàn mới. Hàng trên bàn đó không đổi, hàng nối sang timeline khác thì đổi. " +
            "Trục x, y, z ở góc bàn xoay theo bàn. Lật bàn thì z quay ra sau: dấu chấm thành dấu chéo.\n\n" +
            "Quân đậm được đánh ngay trên timeline đó. Quân mảnh là quân có sẵn từ timeline cũ: " +
            "tính cho hàng trên một bàn, không tính cho hàng nối hai timeline.\n\n" +
            "Phím S soi đèn: áp bàn mới nhất của hai timeline kề nhau để thấy hàng nối. " +
            "Kéo để di chuyển, cuộn để phóng to thu nhỏ, bấm chuột phải để huỷ. " +
            "Giữ chuột phải rồi kéo để xoay góc nhìn, phím T về góc có sẵn.";
    }
}
