# Câu đố cho Caro 5D: thiết kế ngắn

Ngày: 2026-12-25. Trạng thái: đã làm ngày 2026-12-25, trên nhánh `feat/worth-replaying`. Bạn chọn làm phần này trong popup; tôi coi đó là duyệt thiết kế như đã viết. Chỗ làm khác ghi ở mục 6.

Bổ sung cho [thiết kế chính](2026-12-24-caro-5d-design.md). **[Bạn chọn]** là điều bạn đã chốt, còn lại là đề xuất.

## 1. Vì sao

Người chơi mô phỏng chỉ biết caro thường thua cả mức Easy ở 68% số ván, chủ yếu vì không thấy hàng xuyên bàn. Bài học 1 phút chỉ dạy một chiêu. Câu đố dạy từng chiêu một, và đúng chất "dùng não".

**Đạt khi:** người mới giải xong nhóm 1 thì tự tìm được hàng xuyên bàn trong ván thật.

**Không làm:** câu đố vô tận, tính giờ, chấm sao, chia sẻ câu đố. **Phải tránh:** câu đố có lời giải sai, và người chơi bấm mò từng ô.

## 2. Nội dung

12 câu xếp sẵn, dễ tới khó. **[Bạn chọn]** Người chơi luôn cầm X.

| Nhóm | Câu | Yêu cầu | Điều kiện của mỗi câu |
|---|---|---|---|
| Nối hai bàn | 1–3 | thắng trong 1 lượt | chỉ thắng được bằng hàng xuyên bàn |
| Ép thắng | 4–6 | thắng trong 2 lượt | không cần nhảy, không cần thẻ |
| Về quá khứ | 7–9 | thắng trong 2 lượt | không nhảy thì không thắng kịp |
| Dùng thẻ | 10–12 | thắng trong 2 lượt | không có thẻ thì không thắng kịp. Có câu mở rộng, có câu xoay |

- O không được về quá khứ và không có thẻ, nên không phá lời giải bằng cách nhảy trốn. X chỉ có đúng thứ câu đó cần.
- Mỗi câu có tối đa khoảng 16 quân, để nhìn được hết.

## 3. Người chơi thấy gì

Màn bắt đầu có thêm nút "Puzzles" ("Câu đố"), mở ra trang:

```
CÂU ĐỐ                     3/12 đã giải

Nối hai bàn      thắng trong 1 lượt
  [1 ✓] [2 ✓] [3 ✓]
Ép thắng         thắng trong 2 lượt
  [4  ] [5  ] [6  ]
Về quá khứ       phải nhảy mới thắng
  [7  ] [8  ] [9  ]
Dùng thẻ         mở rộng, xoay
  [10 ] [11 ] [12 ]
```

- Câu nào cũng mở được ngay, không khoá. App nhớ câu đã giải.
- Trong câu đố, tờ giấy báo lượt ghi "Win in 2 turns" ("Thắng trong 2 lượt"), rồi đếm xuống.
- Tắt phần tô "Near wins" và dòng "X can win now", vì chúng chỉ thẳng vào đáp án.
- **Gợi ý:** bấm thì đánh dấu ô đầu tiên của lời giải, giống bài học.
- Trong lượt vẫn đi lại được bằng Z. App chỉ chấm khi đã đánh hết các bàn của lượt, để không ai mò từng ô.
- **Đúng:** O đỡ bằng nước cầm cự lâu nhất, người chơi đánh tiếp cho tới khi thắng. Nước nào dẫn tới thắng đúng hạn cũng được tính, không bắt trùng một lời giải có sẵn.
- **Sai:** O đánh đúng nước phá được. App nói vì sao, ví dụ "O chặn hàng này ở timeline +1. Cần hai chỗ dọa thắng cùng lúc.", rồi hiện "Thử lại" và "Gợi ý". **[Bạn chọn]**
- **Giải xong:** hiện nút "Câu tiếp theo". Thắng xuyên bàn thì tự soi đèn như ván thường.

## 4. Cách làm

| Cách | Được | Mất |
|---|---|---|
| **A. Lưu thế cờ, chấm bằng phép dò nước thắng đã có (chọn)** | nhận mọi lời giải đúng, chỉ ra được nước O phá | phải bảo đảm phép dò chạy nhanh |
| B. Lưu sẵn từng nước như bài học | đơn giản | người chơi tìm ra cách khác cũng bị báo sai |
| C. Tạo câu đố lúc chơi | nhiều câu | không ai chọn trước, chất lượng thất thường |

- Câu đố nằm trong `Caro5D.Play` dưới dạng danh sách nước đi, C# thuần. Phần Unity chỉ vẽ.
- Lab có thêm lệnh lọc câu đố từ các ván máy tự đấu. Đã thử: 2.500 ván trong 45 giây cho hàng trăm thế, loại nào cũng có hơn 10 thế.
- Tôi chọn tay 12 câu bằng cách xem hình, ưu tiên câu ít quân và chỉ có một hai cách mở đầu.

## 5. Kiểm tra

- Với từng câu: giải được đúng số lượt, không giải được sớm hơn, và đúng điều kiện của nhóm ở mục 2. Kiểm với mọi cách đỡ mà luật cho phép, không chỉ cách đỡ thường.
- Chuột giả lập giải cả 12 câu trong app, và đánh sai một câu để xem O phá, rồi thử lại.
- Mọi câu chữ có cả hai thứ tiếng.

Hướng dẫn chơi thử thêm một bước: sau bài học, giải câu 1 tới 3 rồi mới vào ván đầu.

## 6. Kết quả và chỗ làm khác thiết kế

Lệnh `puzzles 2500 <nhóm>` của Lab tìm được 210 thế "nối hai bàn", 877 "ép thắng", 210 "về quá khứ", 304 "dùng thẻ". Mười hai câu nằm trong `rules/Caro5D.Play/Puzzles.cs`, mỗi câu có một dòng ghi ý của nó.

- **Hai câu mở rộng, một câu xoay.** Thế nào cần thẻ xoay cũng phải đánh hai quân kèm một phép lật khó hình dung. Một câu, đặt cuối cùng, là đủ.
- **Ba câu "về quá khứ" đều là "bàn này đã thua hoặc đã bị chặn, quay về trước đó và đi trước".** Mọi thế tìm được dưới 12 quân đều thuộc kiểu này. Chiêu của bài học, nối hàng qua timeline mới, không bao giờ là đòn thắng chắc trong hai lượt, vì O được đáp trước trên bàn mới.
- **Câu 6 không thuần là tấn công.** Hàng 4 trên một bàn chưa đủ: quân ở bàn kia phải chặn hai hàng xuyên bàn của O.
- **Khi người chơi đi đúng, O vẫn chặn chỗ chặn được.** Thiết kế ghi "nước cầm cự lâu nhất"; O chọn quân để X còn ít hàng nhất.
- **Gợi ý nói tên thẻ** khi nước gợi ý cần thẻ. Sau khi đi sai, bấm "Hint" thì câu đố bắt đầu lại rồi mới đánh dấu.
- **O thắng trước thì câu đố nói vậy** ("O finishes a row first."), không nói "O thoát được".
- Câu đố mở ra ở các bàn phải đánh, và vài bàn gần nhất nếu X được về quá khứ. Không hiện cả lịch sử, vì bàn sẽ quá nhỏ.
