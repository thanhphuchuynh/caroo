# Caro 5D: hay hơn và muốn chơi lại. Thiết kế ngắn

Ngày: 2026-12-25. Trạng thái: bạn đã chọn làm cả bốn phần A, B, C, D ngày 2026-12-25. Chi tiết bên dưới là đề xuất, bạn sửa được.

Bổ sung cho [thiết kế chính](2026-12-24-caro-5d-design.md). Phần D đã có [thiết kế câu đố](2026-12-25-cau-do-design.md) riêng, tài liệu này không lặp lại.

## 1. Vì sao

Đo bằng máy đấu máy, gần 3.000 ván, ngày 2026-12-25, bộ luật ở commit `bdb52db`. Chưa có người thật nào chơi hết một ván.

| Điều đo được | Số |
|---|---|
| Ván máy Thường đấu nhau kết thúc vì bên thua bỏ chặn dù còn nước chặn | 35% (105/300) |
| Máy Thường thắng máy Dễ | 64% |
| Số lần nhảy của mỗi bên trong một ván, năng lượng còn thừa | 0,8 lần, thừa 4,7 trên 6 |
| Ván thắng có nước nhảy của bên thắng trong hai lượt cuối | 9% |
| Ván đầu của người mới (một timeline, không thẻ, máy Dễ): số lượt có đường phải chặn, số ván hoà | 8–14%, 15% |
| Cùng ván đó nhưng hai timeline | 33–73%, 0% |
| Hết ván | chỉ có nút "Ván mới" về màn bắt đầu, app không nhớ thắng thua |
| Âm thanh | không có |

Điều đang tốt, phải giữ: ván ngắn (giữa bảng xếp là 13 lượt), không hoà, thế chủ động đổi bên 3 lần mỗi ván, và ở 91% số ván bên thua cũng chỉ còn một lượt nữa là thắng.

**Đạt khi:** người chơi thử trả lời "có" cho câu "Bạn có muốn chơi lại ngay không?" trong hướng dẫn chơi thử, và các ngưỡng ở từng phần dưới đây đều đạt.

**Không làm:** lớp Balatro, chơi online, thành tích Steam, bảng xếp hạng, nhạc nền, thanh chỉnh âm lượng.

## 2. Phần A: đối thủ đáng đánh

**A1. Máy tính cả lượt.** Lỗi hiện tại: máy chọn từng quân riêng lẻ. Khi một lượt có hai bàn, quân đầu không biết rằng cả lượt phải chặn hết các đường thắng của đối thủ.

- Mức Thường và Khó: quân chưa phải quân cuối của lượt chỉ được đánh khi các bàn còn lại vẫn đủ để chặn hết.
- Mức Dễ giữ nguyên, có chủ ý. Dọa thắng ở hai bàn cùng lúc là đòn đầu tiên người mới tự tìm ra, và mức Dễ phải thua được đòn đó.
- Ngưỡng: ván máy Thường đấu nhau kết thúc vì bỏ chặn giảm từ 35% xuống dưới 5%, đo trên 300 ván.

**A2. Máy nhảy có chủ đích.** Hiện máy nhảy ngẫu nhiên ở 8% số nước, nên người chơi không hiểu vì sao nó nhảy.

- Bỏ kiểu nhảy ngẫu nhiên. Máy chỉ nhảy khi nước nhảy tạo ngay một đường dọa thắng trên timeline mới, và thế cờ sau nước nhảy tốt hơn nước thường tốt nhất. Đòn ép thắng có nước nhảy vẫn như cũ.
- App nói lý do khi máy nhảy: "Máy về lại bàn 4 của timeline 0, tốn 1 năng lượng, để dọa thắng ở timeline +2."
- Đã thử ngoài repo, 200 ván mỗi kiểu, sai số khoảng 7 điểm phần trăm:

| Kiểu nhảy | Thắng máy nhảy ngẫu nhiên | Số lần nhảy mỗi ván | Ván thắng có nước nhảy ở hai lượt cuối | Độ dài ván, giữa bảng xếp |
|---|---|---|---|---|
| Ngẫu nhiên (đang dùng) | 50% | 0,9 | 11% | 14 lượt |
| Không nhảy, trừ đòn ép thắng | 55% | 0,1 | 14% | 13 lượt |
| **Nhảy để dọa thắng (chọn cho mức Thường)** | 55% | 1,9 | 29% | 15 lượt |
| Nhảy để dọa thắng, kể cả khi thế cờ kém đi | 46% | 2,4 | 34% | 17 lượt |
| Nhảy để dọa thắng, và trốn về quá khứ khi sắp thua | 56% | 2,4 | 28% | 18 lượt |

- Mức Thường không trốn về quá khứ khi sắp thua: ván dài thêm 3 lượt mà máy không thắng nhiều hơn rõ rệt, và thiết kế chính đã ghi "phải tránh người sắp thua kéo dài ván bằng cách nhảy liên tục".
- Ngưỡng: mỗi ván máy Thường nhảy từ 1,5 lần trở lên, và không thua máy hiện tại (từ 50% trở lên trên 400 ván).

**A3. Mức Khó.** Mức thứ ba trên màn bắt đầu: "Hard" ("Khó").

- Gồm mọi thứ của mức Thường, cộng thêm: đánh ít ngẫu nhiên hơn, và trốn về quá khứ khi mọi nước thường đều thua ngay. Trốn như vậy là một đòn có thật trong luật, và người chơi học được nó từ máy.
- Đã thử: "chọn các quân của một lượt cùng lúc" làm máy yếu đi (36–46% trong 200 ván), nên không dùng.
- Ngưỡng: mức Khó thắng mức Thường mới từ 60% trở lên trên 400 ván. **Không đạt thì không thêm mức Khó trong đợt này**, và ghi lại số đo.

**A4. Ván đầu mở bằng hai timeline.** "First game (no cards)" ("Ván đầu (không thẻ)") đổi từ một timeline sang hai. Vẫn không có thẻ. Bài học 1 phút giữ nguyên một timeline. Nút "Start with two timelines" vẫn còn, ai muốn một timeline thì tắt.

## 3. Phần B: vòng "ván nữa"

**B1. Chơi lại bằng một bấm.** Tờ giấy báo kết quả có:

```
        Máy thắng
3 quân ở timeline 0 + 2 quân ở timeline +1
Thường · thắng 12, thua 7 · chuỗi thắng 0

[ Chơi lại ]  [ Xem lại lượt 9 ]  [ Ván mới ]
```

- "Play again" ("Chơi lại") là nút chính: bắt đầu ngay ván mới với đúng thiết lập, đối thủ và mức vừa chơi. Phím Enter làm việc tương tự.
- "New game" ("Ván mới") về màn bắt đầu như hiện nay.
- Xong bài học: nút chính là "Play the first game" ("Chơi ván đầu"), vào thẳng ván đầu với máy Dễ.

**B2. Chỉ ra lượt để tuột ván.** Chỉ khi đấu với máy và người chơi thua.

- App tìm lượt cuối cùng mà người chơi còn giữ được ván: sau lượt đó máy ép thắng được, theo phép dò nước thắng đã có, nhìn trước tối đa 2 lượt.
- Nút "Back to turn 9" ("Xem lại lượt 9") đưa ván về đầu lượt đó, kèm dòng: "Lượt 9: sau lượt này máy ép thắng được. Thử nước khác."
- Nút "Hint" ("Gợi ý") đánh dấu một nước giữ được ván, nếu phép dò tìm ra trong giới hạn của nó. Không tìm ra thì không có nút này.
- Phép dò chạy song song với phần vẽ, nên nút hiện ra sau kết quả một chút và không làm giật hình.

**B3. Ghi thành tích.** Theo từng mức, chỉ cho ván đấu với máy mà hai bên có năng lượng và thẻ như nhau.

- Ghi: số ván thắng, số ván thua, chuỗi thắng hiện tại, chuỗi thắng dài nhất. Hoà không đổi gì.
- **Ván tập không tính.** Ván thành ván tập khi người chơi đi lại một quân sau khi máy đã đáp, hoặc bấm "Xem lại lượt". Tờ kết quả ghi rõ: "Practice game, not counted" ("Ván tập, không tính"). Đi lại trong lượt của mình thì không sao.
- Kết quả được ghi một lần, lúc ván kết thúc lần đầu.
- Thắng 3 ván liền ở một mức và còn mức cao hơn: thêm nút "Try Normal" ("Thử mức Thường").
- Màn bắt đầu ghi thành tích của mức đang chọn, ngay dưới các nút mức.

## 4. Phần C: âm thanh và lúc thắng

**C1. Âm thanh.** Tạo bằng code, không dùng file thu sẵn, nên không vướng bản quyền khi lên Steam.

| Lúc | Tiếng |
|---|---|
| Đánh quân X, quân O | bút chì: hai nét gạch, một nét vòng |
| Timeline mới | xé băng keo |
| Dùng thẻ | giấy lật, một tiếng gõ |
| Đi lại | tẩy |
| Có đường dọa thắng mới của đối thủ | hai tiếng gõ trầm |
| Hàng thắng được vẽ | năm nốt lên dần |
| Thắng, thua | hợp âm sáng, hai nốt xuống |
| Bấm nút | tiếng gõ nhẹ |

- Nút "Sound" ("Âm thanh") trên thước, phím M, bật tắt. App nhớ lựa chọn.
- **Tôi không nghe được.** Tôi kiểm bằng số (độ dài, độ lớn, không vỡ tiếng) và xuất file WAV vào `game/out/sounds` để bạn nghe. Tiếng nào không ưng thì thay bằng file thu thật sau.

**C2. Lúc thắng.** Hiện hàng thắng hiện ra cả năm ô cùng lúc.

- Năm ô của hàng thắng sáng lên lần lượt, mỗi ô một nốt cao dần. Hàng xuyên bàn: ba ô, đường cong nối sang bàn kia, rồi hai ô.
- Tờ giấy kết quả và các nút hiện ra sau khi hàng được vẽ xong, khoảng 1 giây.
- Hàng xuyên bàn vẫn tự soi đèn sau đó, như hiện nay.

## 5. Cách làm

- Mọi quyết định của máy, phép tìm "lượt để tuột", thành tích và cách tạo âm thanh nằm trong `Caro5D.Play`, C# thuần, kiểm bằng NUnit. Phần Unity chỉ vẽ, phát tiếng và lưu số.
- Thành tích và lựa chọn bật tắt âm thanh lưu bằng `PlayerPrefs`, như ngôn ngữ và mức đang lưu.
- Mọi câu chữ mới vào `Texts.cs`, đủ hai thứ tiếng.
- Số đo của A1 tới A3 chạy bằng một lệnh mới của Lab, `duel`, để lần sau đo lại được.

## 6. Kiểm tra

- A: thế cờ có hai đường dọa ở hai bàn, máy Thường phải chặn cả hai. Máy không nhảy khi nước nhảy không dọa gì. Các ngưỡng ở mục 2 đo bằng lệnh `duel`.
- B: chuột giả lập thua một ván trong app, bấm "Xem lại lượt", thấy ván về đúng lượt đó, bấm "Gợi ý", rồi "Chơi lại". Thành tích tăng đúng, và ván tập không được tính.
- C: mỗi loại nước đi gọi đúng tiếng của nó. Tắt âm thì không tiếng nào được gọi. Hàng thắng sáng dần rồi tờ kết quả mới hiện.
- Sau cùng, đo lại bảng ở mục 1 và ghi vào thiết kế chính, mục 3.10.
