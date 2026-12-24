using System;
using System.Collections.Generic;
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

        public static string Hand(GameState state, Side side)
        {
            var energy = (side == Side.X ? state.Setup.X : state.Setup.O).Energy;
            return $"{side}: năng lượng {state.Energy(side)}/{energy}, mở rộng {state.ExpandCards(side)}, xoay {state.RotateCards(side)}";
        }

        /// <summary>A card in the preview, with the reason when it cannot be played there.</summary>
        public static string Choice(Card card, MoveError error, GameState state, Move move) =>
            error == MoveError.None ? Of(card) : $"{Of(card)}: {Of(error, state, move)}";

        public static string Status(GameState state) => state.Result switch
        {
            GameResult.XWins => "X thắng",
            GameResult.OWins => "O thắng",
            GameResult.Draw => "Hoà",
            _ => $"{state.ToMove} tới lượt",
        };

        public const string Title = "Caro 5D";
        public const string Energy = "Năng lượng";
        public const string ExpandCard = "Thẻ mở rộng";
        public const string RotateCard = "Thẻ xoay";
        public const string FirstGame = "Ván đầu (không thẻ)";
        public const string FullGame = "Đầy đủ";
        public const string Play = "Chơi";

        public const string UseCard = "Dùng thẻ (C)";
        public const string MarkNearWins = "Tô hàng sắp thành (H)";
        public const string Tilt = "Nghiêng (T)";
        public const string BoardsToPlay = "Bàn cần đánh (Space)";
        public const string ShowRules = "Luật (L)";
        public const string NewGame = "Ván mới";

        public const string PreviewTitle = "Xem trước";
        public const string Confirm = "Xác nhận (Enter)";
        public const string Cancel = "Huỷ (Esc)";

        public const string RulesTitle = "Luật";
        public const string Close = "Đóng (Esc)";
        public const string LeaveGame = "Bỏ ván đang chơi?";
        public const string KeepPlaying = "Chơi tiếp (Esc)";
        public const string NotSaved = "Không lưu được ván này.";

        public const string Rules =
            "Thắng khi có 5 quân liền một hàng trên một bàn. Hoặc 3 quân ở một timeline nối 2 quân ở timeline kề: " +
            "cả 5 phải là quân đậm, và không có quân địch nào nằm ở 5 ô đó trên cả hai bàn.\n\n" +
            "Tới lượt, đánh vào mọi bàn có viền màu của bạn. Bàn mờ đang chờ.\n\n" +
            "Nhảy về quá khứ: bấm vào một bàn cũ của lượt mình. Lùi 1 lượt tốn 1 năng lượng. " +
            "Quân đó mở ra một timeline mới, timeline cũ giữ nguyên. Năng lượng không hồi.\n\n" +
            "Thẻ mở rộng: bàn mới rộng thêm một vòng ô. Đối thủ được đánh vào vòng mới trước.\n\n" +
            "Thẻ xoay: đánh xong thì xoay hoặc lật bàn mới. Hàng trên bàn đó không đổi, hàng nối sang timeline khác thì đổi.\n\n" +
            "Quân đậm được đánh ngay trên timeline đó. Quân mảnh là quân có sẵn từ timeline cũ: " +
            "tính cho hàng trên một bàn, không tính cho hàng nối hai timeline.";
    }
}
