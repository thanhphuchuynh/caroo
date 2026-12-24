# Caro 5D bước 1c: Bản chơi thử. Kế hoạch thực hiện

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Một app macOS cho 2 người chung máy chơi trọn ván Caro 5D, có đủ phần bắt buộc ở mục 4 của thiết kế, để đưa người khác chơi thử.

**Architecture:** Ba lớp. `Caro5D.Rules` giữ nguyên luật. `Caro5D.Play` mới, C# thuần, giữ mọi thứ cần đúng mà không cần nhìn: hàng sắp thành, lý do chưa tính, chọn nước và xem trước, vị trí từng ô, câu chữ. Project Unity ở `game/` chỉ vẽ và nhận chuột, dựng mọi thứ bằng code, không cần bấm gì trong Editor. Unity dùng thẳng mã nguồn hai thư viện dưới dạng package, nên chỉ có một bản luật.

**Tech Stack:** Unity 6000.6.3f1 (Built-in Render Pipeline, UI Toolkit, Input Manager), C# 9, netstandard2.1 cho hai thư viện, NUnit trên net8.0.

**Spec:** `docs/superpowers/specs/2026-12-24-caro-5d-design.md`. Mục 4 là danh sách bắt buộc, mục 6 (1c) là phạm vi, mục 3.11 là chuẩn cho luật.

**Điều kiện bắt đầu:** bước 1b đã đạt và nằm trong `main`. Làm trên nhánh `feat/playtest`. **[Bạn duyệt, 2026-12-24]**

**Không thuộc bước này:** âm thanh, hiệu ứng, đồ họa riêng, tiếng Anh, bản Windows, Steam, mở lại ván cũ trong app, đi lại nước trước.

## Hình nháp

Ảnh chụp từ bản nháp chạy thật, chưa phải hình cuối:

| | |
|---|---|
| Hàng xuyên bàn thiếu 1 quân ở mỗi bàn | ![](1c-mock/hang-xuyen-ban.png) |
| Xem trước một nước nhảy kèm xoay | ![](1c-mock/xem-truoc.png) |
| Góc nghiêng, ba bàn phải đánh | ![](1c-mock/goc-nghieng.png) |

## Người chơi thao tác thế nào **[Bạn duyệt, 2026-12-24]**

- Bấm vào bàn có viền màu: đánh ngay, không hỏi lại.
- Bấm vào bàn cũ: mở khung xem trước, phải xác nhận.
- Muốn dùng thẻ: bấm "Dùng thẻ", rồi bấm ô. Khung xem trước hiện đủ các lá, lá nào không dùng được thì khoá và ghi lý do.
- Kéo để di chuyển, cuộn để zoom, T để nghiêng.
- Mỗi ván tự lưu vào máy để xem lại sau buổi chơi thử. Không gửi gì qua mạng.

## Đã thử trên bản nháp

| Việc | Kết quả |
|---|---|
| Unity chạy từ dòng lệnh với licence trên máy | được |
| Tạo project / build lần đầu / build lại | 25 / 57 / khoảng 20 giây |
| Dùng bộ luật làm package, có `csc.rsp` bật nullable | không cảnh báo |
| Một app cho cả chip Intel và Apple | được, 106 MB, chữ ký ad-hoc |
| Chữ Việt có dấu trong UI Toolkit | đủ dấu. Ký hiệu ⤡ ⤢ thì không có, nên dùng chữ |
| Chụp màn hình bằng `-batchmode`, không mở cửa sổ | 3 ảnh trong 4 giây, chạy song song được |
| Gửi sự kiện chuột từ trong app ở chế độ `-batchmode` | tới đúng ô |
| Chuột, cuộn và phím thật từ macOS | tới app, khi có một phần tử nền riêng để bắt chuột |
| Hàng sắp thành so với bộ tìm của 1b | 4.938 thế, 0 sai |

Bốn điều rút ra, phải theo:
- `rootVisualElement` không bắt chuột. Cần một phần tử con phủ kín màn hình.
- Tính vị trí nhãn bằng `Camera.WorldToViewportPoint` nhân cỡ panel. `RuntimePanelUtils` dùng cỡ màn hình nên sai ở `-batchmode`.
- Ở `-batchmode` phải tự gọi `Camera.Render()`. Camera vẽ vào một `RenderTexture`, ảnh đó làm nền cho phần tử bắt chuột, panel vẽ vào `RenderTexture` thứ hai. Shader phải có `Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha`, nếu không ảnh chụp tối hơn cửa sổ thật.
- `runInBackground` phải bật, nếu không cửa sổ khuất thì app dừng vẽ.

## Global Constraints

- `Caro5D.Rules` và `Caro5D.Play`: C# 9, netstandard2.1, không UnityEngine, không package, không `record`, không `init`. `Caro5D.Play` chỉ dùng API công khai của `Caro5D.Rules`.
- Không chép điều kiện hợp lệ của luật vào giao diện. Muốn biết một nước có được không thì gọi `GameState.TryApply`.
- Code Unity không giữ trạng thái ván. Nó vẽ `Session.Shown` và gọi `Session`.
- Mọi câu chữ người chơi thấy nằm trong `Texts.cs`. Lúc đầu chỉ có tiếng Việt. Từ 2026-12-24 có thêm tiếng Anh, và tiếng Anh là mặc định.
- X và O phân biệt bằng hình, không chỉ bằng màu. Quân trực tiếp và quân thừa kế phân biệt bằng nét dày và nét mảnh.
- Không giả định chỉ có 13 timeline.
- Lệnh kiểm thử, trừ khi ghi khác: `rules/dotnet.sh test -c Release rules/Caro5D.Rules.Tests`.
- Mọi lần kiểm bằng hình chạy `-batchmode`, không bật cửa sổ lên màn hình người dùng. Chuột thật chỉ thử ở Task 7.
- File `.meta` do Unity sinh ra phải commit, kể cả trong `rules/`.
- Commit chỉ ở máy, không push. Cuối mỗi commit có dòng `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.

## Review Focus

1. Kéo bàn cờ mà bắt đầu từ một ô: chỉ di chuyển, không được đánh quân (Task 6).
2. Bấm đúp vào ô, hoặc bấm Enter hai lần: chỉ một nước được đi (Task 3).
3. Đổi cỡ cửa sổ, màn hình Retina: bấm vẫn đúng ô (Task 6).
4. Không ghi được file lưu: báo một lần, ván vẫn chơi tiếp (Task 6).
5. Ván dài trên 200 bàn: rê chuột vẫn mượt (Task 5).

## Cấu trúc file

```
rules/Caro5D.Rules/          thêm package.json, Caro5D.Rules.asmdef, csc.rsp, .meta; GameState.JumpCost
rules/Caro5D.Play/           mới, cũng là package
  Spot.cs                    một ô trên một bàn của một timeline
  Windows.cs                 mọi 5 ô liền nhau trên bàn cỡ r (internal)
  NearWins.cs                hàng một bên hoàn thành được trong lượt tới
  NotALine.cs                vì sao 5 quân nhìn như hàng mà chưa tính
  Session.cs                 chọn nước, xem trước, xác nhận
  Table.cs                   vị trí bàn, ô, mũi tên; từ toạ độ ra ô
  Texts.cs                   câu chữ
rules/Caro5D.Lab/Program.cs  thêm lệnh record
rules/Caro5D.Rules.Tests/    NearWinTests, NotALineTests, SessionTests, TableTests, TextTests
game/
  Assets/Main.unity          cảnh trống
  Assets/Editor/Build.cs     thiết lập và build
  Assets/Resources/          Flat.shader, Theme.tss, Style.uss
  Assets/Scripts/
    App.cs                   khởi động, đọc tham số, nối các phần
    Sketch.cs                hình phẳng gộp vào một mesh: chữ nhật, đường, vòng tròn, tam giác
    TableView.cs             vẽ bàn, quân, mũi tên, hàng tô sáng, nhãn
    CameraRig.cs             kéo, zoom, nghiêng, đưa tới một vùng
    Hud.cs                   thanh trạng thái, nút, khung xem trước, trang luật, màn bắt đầu
    SavedGames.cs            tự lưu ván
    SelfCheck.cs             chỉ chạy ở -batchmode: chụp ảnh, tự chơi lại ván bằng sự kiện chuột
  Checks/*.txt               ván mẫu do máy đánh
  build.sh, check.sh, shots.sh
docs/playtest/huong-dan.md   cách tổ chức và câu hỏi cho người chơi thử
```

---

### Task 1: Hàng sắp thành

**Files:**
- Create: `rules/Caro5D.Play/{Caro5D.Play.csproj,Spot.cs,Windows.cs,NearWins.cs}`
- Modify: `rules/Caro5D.Rules/GameState.cs`, `rules/Caro5D.Rules.Tests/Caro5D.Rules.Tests.csproj`
- Test: `rules/Caro5D.Rules.Tests/NearWinTests.cs`

**Interfaces:**
- Produces:

```csharp
// Caro5D.Rules, GameState
/// <summary>What playing on this board costs: 0 on a latest board, null when there is no such board.</summary>
public int? JumpCost(int timeline, int board)      // TryApply uses it too

// Caro5D.Play
public readonly struct Spot : IEquatable<Spot> { int Timeline; int Board; Cell Cell; Spot(int timeline, int board, Cell cell) }
public sealed class NearWin { Side Side; IReadOnlyList<Spot> Cells /* 5, in order */; IReadOnlyList<Spot> Missing /* 1 or 2 */ }
public static class NearWins { static IReadOnlyList<NearWin> Of(GameState state, Side side) }   // empty when the game is over
```

- [ ] **Step 1: Viết kiểm thử chưa qua**

`m` là số bàn đang đánh. Lượt tới của bên đang đi gồm các bàn mới nhất có số bằng `m`. Lượt tới của đối thủ gồm các bàn có số `m` và `m + 1`. Bàn cũ tính khi đó là lượt của bên ấy và đủ năng lượng để nhảy.

| Thế (hằng số có sẵn trong `TestGame`) | Bên | Kết quả |
|---|---|---|
| `OpenThree` | X, O | không có |
| `FourToBlock` | X (đối thủ của bên đang đi) | 1 hàng, thiếu `0:7 (3,0)` |
| `Trick` | X | 2 hàng xuyên bàn, mỗi hàng thiếu 1 ô ở `1:3` và 1 ô ở `0:4` |
| `Missed`, mặc định | X | 1 hàng trên bàn cũ `0:8`, thiếu `(3,0)` |
| `Missed`, X có 0 năng lượng | X | không có |
| `Missed`, rồi `0 8 3 0` (X thắng) | X, O | không có |

```csharp
[Test] public void NearWins_MatchTheLab()
// 60 seeded games of the bot and of RandomPlayTests.Pick, every position, both sides: the lines on latest boards are
// exactly Threats.Of filtered by IsReady(present, present) for the mover and (present, present + 1) for the other side.
// Same cells, same missing cells. Guard: at least 200 lines across boards and 100 that miss two stones
[Test] public void NearWins_FinishTheGame()
// same games, side to move, one missing stone: playing it wins at once
[Test] public void JumpCost_IsWhatAJumpCosts()   // Ten: 5 for board 0, 4 for board 2, 1 for board 8, 0 for board 10, null for 11 and for timeline 1
```

- [ ] **Step 2: Chạy để thấy chưa qua.** Expected: lỗi biên dịch, `NearWins` chưa có.
- [ ] **Step 3: Viết code.** Duyệt từng ô, theo mục 3.11, không dùng `Bits`: đây là bản viết độc lập nên so với Lab mới có ý nghĩa. Một bàn: 4 quân mình, 1 ô trống, không quân địch. Xuyên bàn: mỗi bàn thiếu tối đa 1, ô thiếu phải nằm trong bàn và trống, bàn thiếu phải kịp lượt tới.
- [ ] **Step 4: Chạy cả bộ.** Expected: qua hết.
- [ ] **Step 5: Commit** `feat: list the lines a side can finish next turn`

---

### Task 2: Vì sao hàng này chưa tính

**Files:**
- Create: `rules/Caro5D.Play/NotALine.cs`
- Test: `rules/Caro5D.Rules.Tests/NotALineTests.cs`

**Interfaces:**
- Consumes: `Spot`, `Windows`.
- Produces:

```csharp
public enum Obstacle { Blocked, Inherited, Split }      // also the order in which they are reported
public sealed class NotALine {
    Side Side; IReadOnlyList<Spot> Cells; Obstacle Obstacle;
    int Timeline;                                       // where the blocking or inherited stone is
    static NotALine? At(GameState state, Spot stone);   // a line through this stone that looks finished but is not
}
```

- [ ] **Step 1: Viết kiểm thử chưa qua**

"Nhìn như một hàng" là 5 ô liền nhau trên hai timeline kề, k ô đầu có quân mình ở bàn này, 5−k ô sau có quân mình ở bàn kia. Chỉ xét bàn mới nhất. Hỏi tại quân vừa đánh. Các ván đều bắt đầu bằng `Trick`, trừ khi ghi khác, và đã chạy đúng trên bản nháp:

| Đi tiếp | Kết quả |
|---|---|
| `1 3 2 0, 1 4 -1 0, 0 4 2 0` | `Blocked`, timeline 1 |
| `1 3 3 3, 0 4 2 0, 1 4 3 -3, 0 5 -1 0, 1 5 3 2, 1 6 -1 0` | `Blocked`, timeline 0 |
| ván riêng `0 0 -2 0, 0 1 3 3, 0 2 0 0, 0 3 3 2, 0 2 -1 0, 1 3 3 -3, 0 4 1 0, 1 4 3 1, 0 5 3 -3, 1 5 3 -2, 0 6 2 0` | `Inherited`, timeline 1 |
| `1 3 3 3, 0 4 2 0, 1 4 3 -3, 0 5 3 3, 1 5 3 2, 0 6 -1 0` | `Split` (4+1, cả 5 là quân trực tiếp) |
| `1 3 3 3` | null |
| `1 3 3 3, 1 4 -1 0, 0 4 2 0` (X thắng) | null |

Thêm: hỏi ở ô trống, ở bàn cũ, ở timeline không có đều ra null.

- [ ] **Step 2: Chạy để thấy chưa qua.** Expected: lỗi biên dịch.
- [ ] **Step 3: Viết `NotALine.At`.** k bằng 2 và 3 cho `Blocked` và `Inherited`. k bằng 1 và 4 cho `Split`, chỉ khi cả 5 là quân trực tiếp và không bị chặn. Có nhiều lý do thì lấy lý do đứng trước trong `Obstacle`.
- [ ] **Step 4: Chạy cả bộ.** Expected: qua hết.
- [ ] **Step 5: Commit** `feat: explain why a row over two boards does not count`

---

### Task 3: Chọn nước, xem trước, câu chữ

**Files:**
- Create: `rules/Caro5D.Play/{Session.cs,Texts.cs}`
- Test: `rules/Caro5D.Rules.Tests/{SessionTests.cs,TextTests.cs}`

**Interfaces:**
- Consumes: `NearWins`, `NotALine`, `GameState.JumpCost`.
- Produces:

```csharp
public sealed class Pending { Move Move; GameState After; IReadOnlyList<(Card Card, MoveError Error)> Choices /* all 9 cards, enum order */ }
public sealed class Session {
    Session(GameState start);
    GameState State { get; }
    Pending? Pending { get; }
    GameState Shown { get; }          // Pending?.After ?? State. The view draws this
    bool WantsCard { get; set; }      // the next click opens a preview instead of playing
    string Message { get; }           // why the last action did nothing, or the NotALine text of the last stone, or ""
    void Click(Spot spot);  void ChooseCard(Card card);  void Confirm();  void Cancel();
}
public static class Texts {
    static string Of(MoveError error, GameState state, Move move);
    static string Of(NotALine line);  static string Of(Card card);  static string Timeline(int id);   // "+1", "0", "-2"
    static IReadOnlyList<string> Preview(GameState before, Pending pending);
    static string? Price(GameState state, int timeline, int board);    // null when it is not an old board of the side to move
    static string Status(GameState state);                             // "X tới lượt", "O thắng", "Hoà"
    const string Rules;
}
```

- [ ] **Step 1: Viết kiểm thử chưa qua cho `Session`**

| Việc | Kết quả |
|---|---|
| Bấm ô trống trên bàn được đánh | `State` có thêm 1 nước, `Pending` null |
| Bấm lại đúng `Spot` đó (bấm đúp) | `State` không đổi, có `Message` |
| `WantsCard`, bấm ô trên bàn được đánh | `State` không đổi, `Pending.Move.Card` là `None` |
| Bấm bàn cũ của lượt mình | `Pending` có, `Shown` có thêm timeline, `State` không đổi |
| Đang xem trước, bấm một ô khác trên bàn được đánh | vẫn chỉ là xem trước, `Pending` đổi sang ô mới, lá thẻ về `None` |
| Đang xem trước, bấm ô không hợp lệ | `Pending` giữ nguyên, có `Message` |
| `ChooseCard` một lá có `Error` khác `None` | `Pending` giữ nguyên, có `Message` |
| `Confirm` | `State` là `Pending.After`, `Pending` null, `WantsCard` false |
| `Confirm` lần hai, `Confirm` hoặc `Cancel` hoặc `ChooseCard` khi không xem trước | không đổi gì |
| `Cancel` | `Pending` null, `State` không đổi, `WantsCard` false |
| Nước cuối của ván `Blocked` ở Task 2 | `Message` là câu giải thích |
| Bấm khi ván đã xong | `State` không đổi, `Message` là "Ván đã kết thúc." |

```csharp
[Test] public void Choices_AreWhatTheRulesSay()
// seeded random games: for every Pending, each choice's error equals TryApply(move with that card).Error
```

- [ ] **Step 2: Viết kiểm thử chưa qua cho `Texts`**, câu chữ đúng như sau

| `MoveError` | Câu |
|---|---|
| `GameOver` | Ván đã kết thúc. |
| `NoSuchTimeline`, `NoSuchBoard` | Không có bàn này. |
| `OpponentsBoard` | Bàn này là lượt của O. |
| `BoardWaiting` | Bàn này đang chờ. Đánh ở bàn có viền màu trước. |
| `CellOutside` | Ô nằm ngoài bàn. |
| `CellOccupied` | Ô này đã có quân. |
| `CellAlreadyPlayed` | Từ bàn này đã đánh ô này rồi. Chọn ô khác. |
| `NotEnoughEnergy` | Cần 3 năng lượng, còn 2. |
| `NoCardLeft` | Hết thẻ này. |
| `RotationMakesLine` | Xoay xong có ngay hàng 5. |
| `RotationKeepsTurn` | Còn bàn khác phải đánh. |

- `NotALine`: "Hàng này chưa tính: O chặn ở timeline 0." / "Hàng này chưa tính: có quân thừa kế ở timeline +1." / "Hàng này chưa tính: phải là 3 quân nối 2 quân."
- Thẻ: Không thẻ, Mở rộng, Xoay 90°, Xoay 180°, Xoay 270°, Lật ngang, Lật dọc, Lật chéo \, Lật chéo /.
- `Price`: "3 năng lượng". Không đủ: "cần 3, còn 2".
- `Preview` của ván trong `1c-mock/xem-truoc.png` (`Trick, 1 3 -1 0, 0 4 -1 1, 1 4 1 1, 0 5 2 2, 1 5 2 0`, xem trước `0 4 0 2 rot90`):

```
Bàn mới: timeline +2, bàn 5, kề timeline +1
Năng lượng X: 5 còn 4
Đi tiếp: O
Hàng sắp thành: X 0, O 0
```

- `Preview` của nước thường trên timeline 0 bỏ phần "kề timeline". Nước thắng chỉ có "X thắng ngay.", chọn thẻ xoay thì thêm "Thẻ xoay không bị dùng."
- Mọi `MoveError` khác `None` và mọi `Card` đều có câu, không câu nào trống (duyệt hết enum).

- [ ] **Step 3: Chạy để thấy chưa qua.** Expected: lỗi biên dịch.
- [ ] **Step 4: Viết code.** `Texts.Rules` đúng nguyên văn:

```
Thắng khi có 5 quân liền một hàng trên một bàn. Hoặc 3 quân ở một timeline nối 2 quân ở timeline kề: cả 5 phải là quân đậm, và không có quân địch nào nằm ở 5 ô đó trên cả hai bàn.

Tới lượt, đánh vào mọi bàn có viền màu của bạn. Bàn mờ đang chờ.

Nhảy về quá khứ: bấm vào một bàn cũ của lượt mình. Lùi 1 lượt tốn 1 năng lượng. Quân đó mở ra một timeline mới, timeline cũ giữ nguyên. Năng lượng không hồi.

Thẻ mở rộng: bàn mới rộng thêm một vòng ô. Đối thủ được đánh vào vòng mới trước.

Thẻ xoay: đánh xong thì xoay hoặc lật bàn mới. Hàng trên bàn đó không đổi, hàng nối sang timeline khác thì đổi.

Quân đậm được đánh ngay trên timeline đó. Quân mảnh là quân có sẵn từ timeline cũ: tính cho hàng trên một bàn, không tính cho hàng nối hai timeline.
```

- [ ] **Step 5: Chạy cả bộ.** Expected: qua hết.
- [ ] **Step 6: Commit** `feat: choose, preview and confirm moves`

---

### Task 4: Vị trí trên mặt bàn

**Files:**
- Create: `rules/Caro5D.Play/Table.cs`
- Test: `rules/Caro5D.Rules.Tests/TableTests.cs`

**Interfaces:**
- Produces (`Vector2` là `System.Numerics.Vector2`, x sang phải, y lên trên, một ô rộng 1):

```csharp
public sealed class Arrow {
    int FromTimeline, FromBoard, ToTimeline;       // it ends at board FromBoard + 1
    Side? Jumper;                                  // null for an ordinary move
    Card Turn;                                     // the rotation that was applied, or None
    IReadOnlyList<Vector2> Points;
}
public sealed class Table {
    Table(GameState state);
    float BoardSize { get; }                       // the widest board of the game, in cells
    Vector2 Centre(int timeline, int board);
    Vector2 At(Spot spot);
    Spot? Hit(Vector2 point);                      // null between boards
    (int Timeline, int Board)? BoardAt(Vector2 point);
    IReadOnlyList<Arrow> Arrows { get; }
    (Vector2 Min, Vector2 Max) Bounds { get; }
}
```

- [ ] **Step 1: Viết kiểm thử chưa qua**

```csharp
[Test] public void EveryCell_IsHitWhereItIsDrawn()
// seeded random games with cards: Hit(At(s)) == s for every cell of every board; also 0.49 away from its centre in x and y
[Test] public void Boards_DoNotOverlap()           // same games: no two boards closer than 2 cells, also after expanding to 11x11
[Test] public void BetweenBoards_IsNothing()
[Test] public void HigherTimelines_AreDrawnAbove() // Trick: Centre(1, 3).Y > Centre(0, 3).Y, equal X; cell y grows downwards
[Test] public void Arrows_FollowTheHistory()       // Trick: 5 arrows; the last one is (0, 2) -> 1, Jumper X, Turn None
[Test] public void Arrow_CarriesTheRotationThatHappened()
// a rotated jump has Turn Rotate90; "Missed, 0 8 3 0 rot90" wins, so the card is not used and Turn is None
[Test] public void Arrows_DoNotCrossBoards()       // same random games: no segment of an arrow passes through any board
```

- [ ] **Step 2: Chạy để thấy chưa qua.** Expected: lỗi biên dịch.
- [ ] **Step 3: Viết code.** Khoảng cách cột là `BoardSize + 4`, hàng là `BoardSize + 3`. Mũi tên lấy bằng cách đi lại `History` qua `TryApply`. Mũi tên nhảy đi ngang, dọc, ngang trong khe giữa hai cột. Mỗi timeline đích có vị trí dọc riêng trong khe để hai mũi tên không đè nhau.
- [ ] **Step 4: Chạy cả bộ.** Expected: qua hết.
- [ ] **Step 5: Commit** `feat: place boards, cells and arrows on a table`

---

### Task 5: Project Unity vẽ được một ván

**Files:**
- Create: `game/` gồm `Packages/manifest.json`, `ProjectSettings/`, `Assets/Main.unity`, `Assets/Editor/Build.cs`, `Assets/Resources/*`, `App.cs`, `Sketch.cs`, `TableView.cs`, `CameraRig.cs`, `SelfCheck.cs`, `build.sh`, `shots.sh`, `Checks/*.txt`
- Create: `package.json`, `*.asmdef`, `csc.rsp` trong `rules/Caro5D.Rules` và `rules/Caro5D.Play`
- Modify: `rules/Caro5D.Lab/Program.cs`, `.gitignore`
- Test: `rules/Caro5D.Rules.Tests/LabTests.cs`, ảnh từ `game/shots.sh`

**Interfaces:**
- Consumes: `Table`, `NearWins`, `Texts`, `Session.Shown`.
- Produces:

```csharp
class TableView : MonoBehaviour { void Show(GameState shown, GameState before /* same as shown when not previewing */, bool nearWins); void Hover(Spot? spot); Table Table { get; } }
class CameraRig : MonoBehaviour { Vector2 ToTable(Vector2 panelPoint); Vector2 ToPanel(Vector2 tablePoint); void Pan(Vector2 fromPanel, Vector2 toPanel); void Zoom(Vector2 panelPoint, float factor); bool Tilted { get; set; } void Frame(Vector2 min, Vector2 max, float rightInset); }
// Lab: record <seed> <X hand> <O hand>   prints one bot game as a GameRecord
// app arguments, only with -batchmode: -open <record> -size <w>x<h> [-tilt] [-preview "<move>"] [-hover "<timeline> <board> <x> <y>"] -shot <png>
```

- [ ] **Step 1: Lệnh `record`.** Kiểm thử trước: `record 3 6,1,1 6,1,1` mã thoát 0, `GameRecord.Read` đọc lại được, ván đã xong. Tham số sai thì mã thoát 2.
- [ ] **Step 2: Chọn ván mẫu vào `game/Checks/`**: `cards.txt` (có nhảy, mở rộng, xoay, từ 3 timeline), `cross.txt` (thắng xuyên bàn), `long.txt` (trên 150 bàn, tay bài `6,0,0`).
- [ ] **Step 3: Tạo project và package.** Hai `asmdef` có `"noEngineReferences": true`. `csc.rsp`: `-nullable:enable -langversion:9`. Manifest chỉ có hai package trên và các module `imgui`, `physics`, `screencapture`, `uielements`, `jsonserialize`, `imageconversion`. Bỏ `Library`, `Temp`, `Logs`, `UserSettings`, `out`, `*.csproj`, `*.sln*` của `game/` khỏi git.
- [ ] **Step 4: `Build.cs` và `build.sh`.** `Build.cs` đặt: tên "Caro 5D", hãng "Caro5D", bundle id `com.caro5d.playtest`, `runInBackground`, cửa sổ 1280x800 đổi cỡ được, `OSArchitecture.x64ARM64`. `build.sh` ra `game/out/Caro 5D.app`, lỗi thì in các dòng `error` trong log và mã thoát 1.

Run: `game/build.sh && lipo -info "game/out/Caro 5D.app/Contents/MacOS/Caro 5D"`
Expected: mã thoát 0, `x86_64 arm64`, log không có `warning CS`.

- [ ] **Step 5: Vẽ.** Một mesh cho bàn, quân, mũi tên, chỉ dựng lại khi ván đổi. Một mesh nhỏ cho phần theo chuột.

| Thứ | Vẽ |
|---|---|
| Bàn phải đánh | viền dày màu của bên tới lượt, nền sáng |
| Bàn đang chờ, bàn cũ | mờ |
| Bàn mới trong xem trước | thêm viền vàng |
| X / O | hai nét chéo / vòng tròn |
| Quân trực tiếp / thừa kế | nét dày / nét mảnh, nhạt hơn |
| Quân làm ra bàn đó | nền ô đậm hơn |
| Hàng sắp thành | dải màu của bên đó, vòng tròn ở ô còn thiếu, hàng xuyên bàn có đường nối hai phần |
| Hàng thắng | dải vàng qua đủ 5 ô, có đường nối nếu xuyên bàn |
| Mũi tên | xám. Mũi tên nhảy màu của bên nhảy, có chữ `Texts.Of(card)` khi đã xoay, chữ không đè lên bàn |
| Nhãn | tên timeline ở góc trên trái bàn đầu, số bàn bên dưới. Ẩn số bàn khi bàn hẹp hơn 60 điểm ảnh |

- [ ] **Step 6: Camera.** Nghiêng 42 độ. Zoom từ một bàn đầy màn hình tới toàn cảnh, giữ điểm dưới con trỏ đứng yên. `Frame` chừa phần bên phải cho khung xem trước.
- [ ] **Step 7: Chụp và xem.** `game/shots.sh` chạy song song, ra `game/out/shots/`: `Trick`; `cards.txt` thẳng và nghiêng; `cross.txt` lúc thắng; xem trước nhảy kèm xoay; bàn 9x9 cạnh 7x7; `long.txt` toàn cảnh. App mã thoát 1 khi có bất kỳ exception hay `LogError` nào. Mở từng ảnh, đối chiếu từng dòng của bảng ở Step 5 và ghi kết quả vào ledger.
- [ ] **Step 8: Đo ván dài.** `SelfCheck` in thời gian dựng lại lần thứ hai (bỏ lần đầu vì biên dịch JIT) và thời gian một lần `Hover` trên `long.txt`. Expected: dưới 100 ms và dưới 4 ms. Chậm hơn thì đo xem chậm ở đâu rồi mới sửa.
- [ ] **Step 9: Commit** `feat: draw a game in Unity`

---

### Task 6: Chơi được trọn ván

**Files:**
- Create: `game/Assets/Scripts/{Hud.cs,SavedGames.cs}`, `game/Assets/Resources/Style.uss`, `game/check.sh`
- Modify: `App.cs`, `CameraRig.cs`, `SelfCheck.cs`, `shots.sh`

**Interfaces:**
- Consumes: mọi thứ ở trên.
- Produces: `-replay <record>` ở `-batchmode`: app tự chơi lại ván bằng sự kiện chuột gửi vào panel, rồi so ván của mình với file.

- [ ] **Step 1: Viết `-replay` và `check.sh` trước, chạy để thấy chưa qua.** Với từng nước trong file: đưa camera tới bàn, gửi nhấn và nhả chuột tại `ToPanel(At(spot))`, có thẻ thì bấm nút "Dùng thẻ" trước, rồi bấm lá thẻ và nút xác nhận qua chính vị trí của các nút đó. Cuối cùng `GameRecord.Write` phải giống hệt file, cả ván trong bộ nhớ lẫn file tự lưu. Khác thì in nước đầu tiên bị lệch và mã thoát 1. `check.sh` chạy song song:

| Kiểm | Chờ đợi |
|---|---|
| `cards.txt`, `cross.txt`, `long.txt` ở 1280x800 | giống file |
| `cards.txt` ở 900x1200, và ở 2560x1600 với `scale` 2 (Retina) | giống file |
| `cards.txt`, nghiêng | giống file |
| `-drag`: nhấn vào một ô trống, kéo 40 điểm ảnh, nhả | ván không đổi, camera đã đi |
| `cards.txt`, thư mục lưu không ghi được | giống file trong bộ nhớ, thông báo hiện đúng một lần, mã thoát 0 |

- [ ] **Step 2: Màn bắt đầu.** Mỗi bên: thanh trượt năng lượng 0 đến 12, công tắc thẻ mở rộng, công tắc thẻ xoay. Mặc định 6, có, có. Nút "Ván đầu (không thẻ)" tắt cả bốn công tắc, nút "Đầy đủ" trả về mặc định. Nút "Chơi", nút "Luật".
- [ ] **Step 3: Trong ván.** Góc trái trên: `Texts.Status`, năng lượng và số thẻ của hai bên. Dưới: `Message` và các nút "Dùng thẻ (C)", "Tô hàng sắp thành (H)", "Nghiêng (T)", "Bàn cần đánh (Space)", "Luật (L)", "Ván mới". Bấm "Ván mới" khi ván chưa xong thì hỏi lại. Các nút để `focusable = false`, nếu không Enter vừa xác nhận vừa bấm nút.
- [ ] **Step 4: Khung xem trước** bên phải khi `Pending` khác null: các dòng `Texts.Preview`, đủ 9 lá thẻ (lá khoá ghi lý do bằng `Texts.Of(error)`), "Xác nhận (Enter)", "Huỷ (Esc)". Cả màn hình vẽ `Session.Shown`, nên bàn mới, mũi tên và hàng sắp thành của hai bên hiện sẵn.
- [ ] **Step 5: Chuột.** Dưới 6 điểm ảnh giữa nhấn và nhả là bấm, từ 6 trở lên là kéo. Rê vào ô đánh được: hiện quân mờ. Rê vào bàn cũ của lượt mình: hiện `Texts.Price`. Rê vào một quân có `NotALine`: hiện dải xám và câu giải thích.
- [ ] **Step 6: Camera theo ván.** Sau mỗi nước, nếu không có bàn phải đánh nào nằm trọn trong màn hình thì đưa camera tới các bàn đó. Mở xem trước mà bàn mới bị khuất thì đưa tới bàn mới và bàn kề. Thắng thì đưa tới đủ 5 ô, hiện "X thắng" và nút "Ván mới", vẫn kéo và zoom được.
- [ ] **Step 7: Tự lưu.** Sau mỗi nước ghi `GameRecord.Write` vào `Application.persistentDataPath/games/<yyyy-MM-dd_HH-mm-ss>.txt`. Lỗi ghi file thì hiện "Không lưu được ván này." một lần.
- [ ] **Step 8: Chạy `game/build.sh && game/check.sh`.** Expected: mọi dòng `ok`, mã thoát 0. Đổi thử dấu của y trong `CameraRig.ToTable`, build lại, `check.sh` phải báo lệch, rồi trả lại như cũ.
- [ ] **Step 9: Thêm vào `shots.sh`**: màn bắt đầu, trang luật, giá năng lượng khi rê vào bàn cũ, câu "chưa tính", lá xoay bị khoá, tắt tô hàng, màn thắng. Mở từng ảnh và đối chiếu danh sách bắt buộc ở mục 4 của thiết kế, từng gạch đầu dòng, ghi vào ledger.
- [ ] **Step 10: Commit** `feat: play a whole game`

---

### Task 7: Thử bằng chuột thật và gói cho người chơi thử

**Files:**
- Create: `docs/playtest/huong-dan.md`
- Modify: `docs/superpowers/specs/2026-12-24-caro-5d-design.md` (mục 6, ghi 1c đã làm tới đâu)

- [ ] **Step 1: Chuột thật.** Báo người dùng trước vì cửa sổ sẽ hiện lên. Mở app, dùng `orca computer` bấm, kéo, cuộn, gõ phím ở nền: một nước thường, một nước nhảy có xác nhận, một thẻ xoay, đổi cỡ cửa sổ rồi bấm tiếp. File tự lưu phải có đúng các nước đó. Thao tác nào không làm được ở nền thì ghi lại và nhờ người dùng thử, không tự kéo cửa sổ lên trước.
- [ ] **Step 2: Gói.** `ditto -c -k --keepParent` ra `game/out/Caro5D-playtest.zip`. Giải nén vào thư mục trống rồi chạy `check.sh` trên bản giải nén.
- [ ] **Step 3: Viết `docs/playtest/huong-dan.md`**, một trang:
  - Mở app chưa ký trên máy khác: bấm mở, rồi vào Cài đặt hệ thống, Quyền riêng tư & Bảo mật, Vẫn mở.
  - Cách làm: ván đầu bấm "Ván đầu (không thẻ)", ván sau bấm "Đầy đủ". Chỉ đưa trang luật trong app, không giải thích thêm. Ghi lại mỗi lần người chơi phải hỏi luật.
  - Bốn câu hỏi ở mục 6: ván dài bao lâu, có hiểu vì sao thắng hoặc thua không, có học được đòn mới không, có muốn chơi lại ngay không.
  - Đạt khi người mới chơi trọn một ván mà không hỏi luật giữa chừng, và phần lớn muốn chơi lại.
  - File ván nằm ở đâu, và rằng app không gửi gì đi.
- [ ] **Step 4: Chạy lại từ đầu.** Xoá `game/Library` và `game/out`, chạy bộ kiểm thử, `build.sh`, `check.sh`. Expected: qua hết.
- [ ] **Step 5: Commit** `docs: add the playtest guide`

Chơi thử với người thật là việc của người dùng, sau bước này. Chưa đạt thì sửa luật, chưa sang giai đoạn 2.

---

### Task 8: Làm lại phần nhìn và chuyển động (thêm sau lần chơi thử đầu tiên)

Người dùng chơi thử 8 nước rồi báo: khó điều khiển, khó nhìn, nên tham khảo giao diện và chuyển động của 5D Chess, và phải có hai góc nhìn xiên như trong ảnh của game đó. Phần "Không thuộc bước này" bỏ mục "hiệu ứng".

- [x] Ba góc nhìn: thẳng, theo timeline, theo lịch sử. Bàn dựng đứng bằng shader, không phải dựng lại mesh.
- [x] Dải thời gian, cột "Hiện tại", bóng đổ, viền bàn theo màu bên đi.
- [x] Chuyển động của quân, bàn mới, nhảy, mở rộng, xoay và lật. Bấm tiếp thì dừng ngay.
- [x] Hai ô người chơi thay cho thanh trạng thái. Bấm thẻ trước, bấm ô sau (`Session.Want`). Chuột phải để huỷ, phím F xem toàn cảnh.
- [x] Lỗi do agent review tìm thấy: bấm đúp đánh thêm quân, huỷ xem trước thì mất bàn, và các lỗi nhỏ.
- [x] `check.sh`: thêm ván chơi ở hai góc xiên, ván có chuyển động, bấm đúp, huỷ xem trước, và mọi ô bấm trúng chỗ nó được vẽ ở cả ba góc.

### Task 9: Vở ô ly và Soi đèn

Người dùng thấy bản này giống 5D Chess, xem 11 mockup rồi chọn giữ bố cục, đổi chất liệu và thêm Soi đèn. Chi tiết ở mục 4 của thiết kế.

- [x] `Caro5D.Play/Overlay.cs`: thứ tự các cặp timeline để soi, và câu chữ cho từng cặp. Có kiểm thử.
- [x] Giấy vở, nét bút, dạ quang, mặt gỗ, giấy nhớ.
- [x] Soi đèn: nút và phím S, giấy trượt vào nhau, camera về chỗ cũ khi tắt.
- [x] `check.sh`: soi đèn không đánh quân nào, bấm chuột chỉ tắt đèn.

---

### Task 11: Đấu với máy

Người dùng hỏi và duyệt sau đợt sửa đầu tiên. Chi tiết ở mục 4 của thiết kế.

- [x] Chuyển `Bot`, `Threats`, `StrikeSearch` từ `Caro5D.Lab` sang `Caro5D.Play`. 24 ván mẫu giống hệt trước khi chuyển.
- [x] `Session` biết bên nào là máy: chặn bấm khi tới lượt máy, `PlayForComputer`, đi lại cả quân của máy.
- [x] Màn bắt đầu chọn đối thủ. Máy nghĩ ở luồng riêng.
- [x] `check.sh`: chuột giả lập đánh trọn ván với máy ở cả hai bên, và một ván có chuyển động.

### Task 12: Phần 5D đến sớm hơn

Người dùng duyệt đợt 2. Thử sáu cách mở đầu bằng máy trước, số liệu ở mục 3.10 của thiết kế.

- [x] `GameSetup.Timelines` là 1 hoặc 2. File ván có thêm dòng `timelines 2`, file cũ vẫn đọc được.
- [x] Nút "Start with two timelines" ở màn bắt đầu.
- [x] Hai timeline có sẵn cùng màu vàng, vì không bên nào tạo ra chúng.
- [x] Chừa chỗ cho nhãn NOW dưới tờ giấy báo lượt khi chỉ có một hoặc hai bàn phải đánh.
- [x] Người dùng chọn hai timeline làm mặc định cho ván đầy đủ. Bài học và ván đầu giữ một timeline.

### Task 13: Máy dễ theo hơn

Tự đánh giá bằng 2 ván đánh tay và người chơi mô phỏng, rồi người dùng duyệt cả ba việc.

- [x] Khi thắng chắc, máy chọn cách ít nhảy nhất và quân thường tốt nhất (`Bot.Strike`, `StrikeSearch` có `mostTimelines`).
- [x] Mức Easy và Normal (`Level`), Easy chọn sẵn, app nhớ mức của ván gần nhất.
- [x] Tờ giấy báo lượt nói rõ chỗ sắp thắng và bấm vào thì tới (`NearWins.Closest`, `App.LookAtNearWin`).
- [x] `check.sh`: `near-wins`, `near-wins-small`, và mọi ván đấu máy so từng nước với mức đã chọn.

---

## Đối chiếu với thiết kế

| Yêu cầu (mục 4 và 6) | Task |
|---|---|
| Thời gian ngang, timeline dọc, mũi tên, rẽ nhánh | 4, 5 |
| Kéo, zoom, góc nghiêng | 5, 6 |
| Bàn phải đánh nổi, bàn chờ mờ | 5 |
| Giá năng lượng khi rê vào bàn cũ | 3, 6 |
| Quân trực tiếp và thừa kế khác nhau | 5 |
| Tô hàng sắp thành, gồm hàng thiếu 1 quân mỗi bàn, tắt được | 1, 5, 6 |
| Xem trước nhảy và thẻ, lá khoá có lý do | 3, 6 |
| Vì sao hàng chưa tính | 2, 6 |
| Ký hiệu xoay trên mũi tên | 4, 5 |
| Thắng: đưa camera tới, tô đủ 5 ô | 5, 6 |
| Xác nhận khi nhảy và dùng thẻ, không đi lại | 3, 6 |
| Hai người chung máy, macOS, trang luật ngắn | 3, 5, 6 |
| Chỉnh năng lượng và số thẻ từng bên | 6 |
| Lưu ván thành thiết lập và danh sách nước đi | 6 |
| Hỏi người chơi thử | 7 |
