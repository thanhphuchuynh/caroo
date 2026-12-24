using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    public enum Language { English, Vietnamese }

    /// <summary>Everything the player reads, in both languages side by side.</summary>
    public static class Texts
    {
        /// <summary>English, until the player chooses something else.</summary>
        public static Language Language { get; set; } = Language.English;

        static string Say(string english, string vietnamese) => Language == Language.English ? english : vietnamese;

        public static string NameOf(Language language) => language == Language.English ? "English" : "Tiếng Việt";

        public static string Of(MoveError error, GameState state, Move move) => error switch
        {
            MoveError.None => "",
            MoveError.GameOver => Say("The game is over.", "Ván đã kết thúc."),
            MoveError.NoSuchTimeline => Say("There is no board here.", "Không có bàn này."),
            MoveError.NoSuchBoard => Say("There is no board here.", "Không có bàn này."),
            MoveError.OpponentsBoard => Say($"This board is {GameState.MoverOf(move.Board)}'s turn.", $"Bàn này là lượt của {GameState.MoverOf(move.Board)}."),
            MoveError.BoardWaiting => Say("This board is waiting. Play the boards with a colored frame first.", "Bàn này đang chờ. Đánh ở bàn có viền màu trước."),
            MoveError.CellOutside => Say("This cell is outside the board.", "Ô nằm ngoài bàn."),
            MoveError.CellOccupied => Say("This cell is taken.", "Ô này đã có quân."),
            MoveError.CellAlreadyPlayed => Say("This cell was already played from this board. Choose another one.", "Từ bàn này đã đánh ô này rồi. Chọn ô khác."),
            MoveError.NotEnoughEnergy => NotEnough(state.JumpCost(move.Timeline, move.Board), state.Energy(GameState.MoverOf(move.Board))),
            MoveError.NoCardLeft => Say("No card left.", "Hết thẻ này."),
            MoveError.RotationMakesLine => Say("It would make 5 in a row.", "Xoay xong có ngay hàng 5."),
            MoveError.RotationKeepsTurn => Say("Play the other boards first.", "Còn bàn khác phải đánh."),
            _ => throw new ArgumentOutOfRangeException(nameof(error), error, null),
        };

        static string NotEnough(int? cost, int energy) => Say($"Costs {cost} energy, you have {energy}.", $"Cần {cost} năng lượng, còn {energy}.");

        public static string Of(NotALine line)
        {
            var (enemy, timeline) = (line.Side.Opponent(), Timeline(line.Timeline));
            return Say("This row does not count yet: ", "Hàng này chưa tính: ") + line.Obstacle switch
            {
                Obstacle.Blocked => Say($"{enemy} blocks it on timeline {timeline}.", $"{enemy} chặn ở timeline {timeline}."),
                Obstacle.Inherited => Say($"there is an inherited stone on timeline {timeline}.", $"có quân thừa kế ở timeline {timeline}."),
                _ => Say("it must be 3 stones joined to 2.", "phải là 3 quân nối 2 quân."),
            };
        }

        public static string Of(Card card) => card switch
        {
            Card.None => Say("No card", "Không thẻ"),
            Card.Expand => Expand,
            Card.Rotate90 => $"{Rotate} 90°",
            Card.Rotate180 => $"{Rotate} 180°",
            Card.Rotate270 => $"{Rotate} 270°",
            _ => $"{Flip} {Short(card)}",
        };

        /// <summary>The name of a flip where it is clear that it is a flip.</summary>
        public static string Short(Card card) => card switch
        {
            Card.FlipHorizontal => Say("left-right", "ngang"),
            Card.FlipVertical => Say("up-down", "dọc"),
            Card.FlipMainDiagonal => Say("over \\", "chéo \\"),
            Card.FlipAntiDiagonal => Say("over /", "chéo /"),
            _ => throw new ArgumentOutOfRangeException(nameof(card), card, "This card does not flip the board."),
        };

        public static string Timeline(int id) => id > 0 ? $"+{id}" : $"{id}";

        /// <summary>What the pending move leads to, line by line.</summary>
        public static IReadOnlyList<string> Preview(GameState before, Pending pending)
        {
            var after = pending.After;
            if (after.WinningLine is Line win)
            {
                var wins = Say($"{win.Side} wins at once.", $"{win.Side} thắng ngay.");
                return pending.Move.Card.IsRotation() ? new[] { wins, Say("The rotation card is not used up.", "Thẻ xoay không bị dùng.") } : new[] { wins };
            }

            var step = new Step(before, after);
            var (timeline, neighbour) = (Timeline(step.Stone.Timeline), Timeline(step.Stone.Timeline + (step.Side == Side.X ? -1 : 1)));
            var board = Say($"New board: timeline {timeline}, board {step.Stone.Board}", $"Bàn mới: timeline {timeline}, bàn {step.Stone.Board}");
            if (step.IsJump) board += Say($", next to timeline {neighbour}", $", kề timeline {neighbour}");
            var energy = Say($"Energy of {step.Side}: {before.Energy(step.Side)}, then {after.Energy(step.Side)}",
                $"Năng lượng {step.Side}: {before.Energy(step.Side)} còn {after.Energy(step.Side)}");
            if (after.Result == GameResult.Draw) return new[] { board, energy, Status(after) };
            return new[]
            {
                board,
                energy,
                Say($"Next to move: {after.ToMove}", $"Đi tiếp: {after.ToMove}"),
                Say("Near wins", "Hàng sắp thành") + $": X {NearWins.Of(after, Side.X).Count}, O {NearWins.Of(after, Side.O).Count}",
            };
        }

        /// <summary>What a jump to this board costs, or null when it is not an old board of the side to move.</summary>
        public static string? Price(GameState state, int timeline, int board)
        {
            if (!(state.ToMove is Side side) || GameState.MoverOf(board) != side) return null;
            if (!(state.JumpCost(timeline, board) is int cost) || cost == 0) return null;
            var energy = state.Energy(side);
            return cost <= energy ? Say($"{cost} energy", $"{cost} năng lượng") : Say($"costs {cost}, you have {energy}", $"cần {cost}, còn {energy}");
        }

        /// <summary>The cards that cannot be played in this preview, one line for each reason.</summary>
        public static IEnumerable<string> Locked(GameState state, Pending pending)
        {
            var rotations = pending.Choices.Count(c => c.Card.IsRotation());
            foreach (var group in pending.Choices.Where(c => c.Error != MoveError.None).GroupBy(c => c.Error))
            {
                // All seven rotations together are "rotate, flip".
                var names = string.Join(", ", group.Count(c => c.Card.IsRotation()) < rotations ? group.Select(c => Of(c.Card))
                    : group.Where(c => !c.Card.IsRotation()).Select(c => Of(c.Card)).Append(Rotate).Append(Flip)
                        .Select((name, i) => i == 0 ? name : name.ToLowerInvariant()));
                yield return $"{names}: {Of(group.Key, state, pending.Move)}";
            }
        }

        public static string Spent(int energy) => Say($"back, {energy} energy", $"về lại, tốn {energy}");

        /// <summary>How many boards the side to move still has to play, when it is more than one.</summary>
        public static string Todo(GameState state)
        {
            var count = state.PlayableTimelines.Count;
            return count > 1 ? Say($"{count} boards to play", $"Còn {count} bàn phải đánh") : "";
        }

        public static string Status(GameState state) => state.Result switch
        {
            GameResult.XWins => Say("X wins", "X thắng"),
            GameResult.OWins => Say("O wins", "O thắng"),
            GameResult.Draw => Say("Draw", "Hoà"),
            _ => Say($"{state.ToMove} to move", $"{state.ToMove} tới lượt"),
        };

        /// <summary>What there is to see when two boards lie over each other.</summary>
        public static string Of(Overlay overlay)
        {
            var found = overlay.Win is Line win ? new[] { Say($"{win.Side} wins, 3 stones joined to 2", $"{win.Side} thắng, 3 quân nối 2 quân") }
                : overlay.Rows.GroupBy(r => r.Side).OrderBy(g => g.Key).Select(g => g.Min(r => r.Missing.Count) == 1
                        ? Say($"{g.Key} needs 1 more stone", $"{g.Key} thiếu 1 quân")
                        : Say($"{g.Key} needs 2 more stones, one on each", $"{g.Key} thiếu 2 quân, mỗi bên một quân"))
                    .DefaultIfEmpty(Say("no near win", "chưa có hàng nào sắp thành"));
            var (lower, upper) = (Timeline(overlay.Lower), Timeline(overlay.Upper));
            return $"{Say($"Timelines {lower} and {upper}", $"Soi timeline {lower} và {upper}")}: {string.Join("; ", found)}.";
        }

        public static string Title => "Caro 5D";
        public static string Energy => Say("Energy", "Năng lượng");
        public static string FirstGame => Say("First game (no cards)", "Ván đầu (không thẻ)");
        public static string FullGame => Say("Full game", "Đầy đủ");
        public static string Play => Say("Play", "Chơi");

        public static string Expand => Say("Expand", "Mở rộng");
        public static string Rotate => Say("Rotate", "Xoay");
        public static string Flip => Say("Flip", "Lật");
        public static string ClickACell => Say("Click a cell to preview the move with this card.", "Bấm một ô để xem trước nước đi với thẻ này.");
        public static string TurnByHand => Say("Hold the right button and drag to turn the view.", "Giữ chuột phải rồi kéo để xoay tự do.");
        public static string OnlyPreviewed => Say("This board is only a preview. Confirm, cancel, or choose another cell on an old board.",
            "Bàn này chỉ là xem trước. Xác nhận, huỷ, hoặc chọn ô khác trên bàn cũ.");
        public static string Present => Say("NOW", "HIỆN TẠI");
        public static string BoardsToPlay => Say("To play", "Cần đánh");
        public static string Everything => Say("Overview", "Toàn cảnh");
        public static string NextLook => Say("View", "Góc nhìn");
        public static string LightTable => Say("Light table", "Soi đèn");
        public static string NothingToLayOver => Say("The light table needs two timelines.", "Cần ít nhất hai timeline để soi.");
        public static string MarkNearWins => Say("Near wins", "Sắp thành");
        public static string ShowRules => Say("Rules", "Luật");
        public static string NewGame => Say("New game", "Ván mới");

        public static string PreviewTitle => Say("Preview", "Xem trước");
        public static string Confirm => Say("Confirm", "Xác nhận");
        public static string Cancel => Say("Cancel", "Huỷ");

        public static string RulesTitle => Say("Rules", "Luật");
        public static string Close => Say("Close", "Đóng");
        public static string LeaveGame => Say("Leave this game?", "Bỏ ván đang chơi?");
        public static string KeepPlaying => Say("Keep playing", "Chơi tiếp");
        public static string NotSaved => Say("This game could not be saved.", "Không lưu được ván này.");

        public static string Rules => Say(
            "You win with 5 stones in a row on one board. Or with 3 stones on one timeline joined to 2 on the timeline next to it: " +
            "all 5 must be bold, and no enemy stone may be on those 5 cells of either board.\n\n" +
            "Every move makes a new board on the right. The boards along one line are a timeline.\n\n" +
            "On your turn, play every board with a frame in your color, in the NOW column. Gray boards are waiting.\n\n" +
            "Back in time: click an old board of your own turn. Each turn back costs 1 energy. " +
            "The stone starts a new timeline, and the old one stays as it is. Energy does not come back.\n\n" +
            "Cards: take a card, click a cell, look at the preview, then confirm. At most one card per move.\n\n" +
            "Expand: the new board gets one more ring of cells. Your opponent can play on the new ring first.\n\n" +
            "Rotate: after your stone, the new board is rotated or flipped. Rows on that board stay the same, rows to other timelines change. " +
            "The axes x, y and z at the corner turn with the board. A flip turns z to the back: its dot becomes a cross.\n\n" +
            "Bold stones were played on their timeline. Thin ones were inherited from an older timeline: " +
            "they count for a row on one board, but not for a row over two timelines.\n\n" +
            "S opens the light table: the latest boards of two timelines over each other, to see the rows between them. " +
            "Drag to move, scroll to zoom, right-click to cancel. " +
            "Hold the right button and drag to turn the view. T goes back to the fixed views.",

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
            "Giữ chuột phải rồi kéo để xoay góc nhìn, phím T về góc có sẵn.");
    }
}
