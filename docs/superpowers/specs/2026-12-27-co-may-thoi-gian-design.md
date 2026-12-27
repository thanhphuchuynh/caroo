# Caro 5D: luật "cỗ máy thời gian" và máy biết tính trước

Ngày: 2026-12-27. Trạng thái: đã làm, luật do bạn chọn. Chưa có người chơi thử.

## 1. Vì sao

Hai lời của bạn trong cùng một buổi:
- "Game dễ thắng quá", ở mọi mức kể cả Khó, và thường thắng bằng cách về quá khứ.
- "2 người chơi thông minh có thể tạo ra hàng trăm dòng thời gian, mình có phải thiếu cơ chế gì không", rồi "nên research xem cái nào có chiều sâu, và hợp lý trong lý thuyết đa vũ trụ".

Trước đó mỗi người chỉ được nhảy một lần, vì để tự do thì có lượt phải đánh n bàn.

## 2. Lý thuyết

| Ý | Nguồn | Thành luật |
|---|---|---|
| Về quá khứ là sang một nhánh khác, nhánh cũ không đổi | [Everett 2004](https://arxiv.org/pdf/gr-qc/0410035) | nhảy sinh timeline mới (đã có) |
| Cỗ máy thời gian không đưa ai về trước lúc nó hoạt động | [Stanford: Time Machines](https://plato.stanford.edu/entries/time-machine/) | chỉ về được bàn có sau lần nhảy trước của mình |
| Các nhánh gần như thôi ảnh hưởng nhau | [Stanford: Decoherence](https://plato.stanford.edu/archives/win2023/entries/qm-decoherence/) | timeline cũ của một bên trôi đi, không tính vào đâu nữa |
| Caro 5 quân trên bàn 7x7 là hoà | [Gomoku analysis](https://arxiv.org/pdf/2111.01016) | chiều sâu phải đến từ du hành thời gian |

Đây là cảm hứng, không phải vật lý. Cách hiểu "sang nhánh khác" [vẫn bị phản bác](https://arxiv.org/pdf/2101.08592). Con số ba timeline là để dễ chơi. 5D Chess cũng có timeline không hoạt động, nhưng [tính theo số timeline đối thủ đã tạo](https://en.wikipedia.org/wiki/5D_Chess_with_Multiverse_Time_Travel).

## 3. Luật

- Về quá khứ bao nhiêu lần cũng được. Lần đầu về bàn nào cũng được. Từ lần sau, chỉ về được bàn có sau lần nhảy trước của chính mình.
- Mỗi bên giữ một timeline của riêng mình, luôn kề timeline gốc. Mở cái mới thì cái trước trôi đi: không ai đánh ở đó, quân ở đó không tính.
- Một lượt vì vậy không bao giờ quá ba bàn (bốn nếu mở đầu bằng hai timeline).
- Trong Run, Đồng hồ cát nay cho về mọi bàn, kể cả trước lần nhảy trước. Điểm "về quá khứ" trả nhiều nhất hai lần mỗi ván.
- Câu đố và ván cũ có giới hạn số lần nhảy riêng thì giữ nguyên. Ván cũ có nhiều lần nhảy về bàn rất cũ thì không đọc lại được nữa.

Đã đo năm luật trong bản nháp, 40 đến 120 ván mỗi luật, máy đấu máy. Khi người sắp thua cứ nhảy trốn: đúng luật 5D Chess thì có lượt 15 quân và 44 timeline, có ngủ mà không giới hạn thì ván dài gấp ba. Luật này: nhiều nhất 4 quân mỗi lượt.

## 4. Máy

**Vì sao yếu.** Lab có thêm một đối thủ chuyên tính đòn thắng chắc bằng cả nước nhảy (`attack <games> <level>`). Trước khi sửa, Thường thua nó 57%, Khó thua 38%.
- Phép tìm đòn thắng chắc cho đối thủ chặn hàng và không làm gì khác. Đối thủ nhảy thoát được, nên máy lao vào đòn giả. Cho nó tìm đòn mạnh hơn thì nó thua nhiều hơn.
- Mức Khó chọn nước bằng các ván đánh thử ngẫu nhiên. Đánh thử nhiều gấp 20 lần, hay dựng cây từ chúng, đều không mạnh hơn.

**Đã sửa.**
- Đòn thắng chắc được kiểm lại: đối thủ còn đường thoát thì không đánh.
- Thường tính trước 2 lượt, Khó 4 lượt, có cả nước nhảy của hai bên (`Lookahead.cs`, `Glance.cs`). Bỏ các ván đánh thử.
- Khi các nước tốt nhất đều thua, tìm cả một lượt khác giữ được.
- Thắng một ván là được mời lên mức cao hơn (trước là ba ván liền).

**Đo.**

| | Trước | Sau |
|---|---|---|
| Khó cũ gặp Khó mới (bản nháp) | | Khó mới thắng 75% (59 ván) |
| Khó thua người tấn công cũ (bản nháp) | 29% (152 ván) | 19% (162 ván) |
| Khó thua người tấn công mới (bản cuối) | chưa đo | 30% (100 ván) |
| Thường thắng Dễ | 84% (300 ván) | 89% (120 ván) |
| Khó thắng Thường | 68% (120 ván) | 65% (60 ván), vì Thường cũng mạnh lên |

Con số 38% ở trên là 40 ván, khi người tấn công được tính nhiều hơn; so cùng mức tính thì là 29%. Người tấn công mới đánh theo mức Thường mới nên mạnh hơn người cũ: 30% và 19% không so với nhau được.

Tính 5 hay 6 lượt không thấy mạnh hơn mà chậm hơn nhiều. Ván dài hơn: Khó gặp Thường trung vị 23 lượt (trước 14). Không phải do nhảy trốn: cấm nhảy trốn thì vẫn 24.

## 5. Nhìn thấy luật (2026-12-27)

Xem lại giao diện theo luật này, bảy chỗ đã sửa:

1. **Bàn nào về được:** bàn về được sáng và có viền màu rộng, mọi bàn cũ khác tối (`GameState.IsOpen`, `Past` trong `TableView.cs`). Đấu với máy thì luôn chỉ đường về của người chơi, nên không nhấp nháy khi máy nghĩ.
2. **Timeline trôi đi:** xem trước thì timeline sắp mất bị đẩy ra ngoài, mờ một nửa, dán nhãn "trôi đi". Đánh thật thì nó trôi tiếp rồi mất (`Table.Leaving`, `DrawLeaving`). Cửa sổ nhỏ và điện thoại không đủ chỗ cho cả ba hàng: ở đó chỉ còn dòng chữ đỏ trong trang xem trước, và một phần chuyển động.
3. **Tên timeline** dán ở cuối dải băng, cạnh bàn đang đánh, thay cho đầu dải.
4. **Bài học** nhảy hai lần. Trang luật chia sáu phần, tên phần bên trái.
5. **Điểm** bật lên tại quân vừa đánh, số trên nhãn nảy theo.
6. **Trang đầu** còn 8 nút thay vì 17. Một dòng nói "Chơi" mở ván gì, các lựa chọn nằm sau nút "Đổi".
7. **Dễ đọc hơn:** nhãn đối thủ có tương phản khoảng 5:1 (trước 2:1). Chữ "Hiện tại" không nằm nửa kín nửa hở sau tờ khác nữa: nó xuống dưới cột, hoặc ẩn. "Toàn cảnh" của ván dài hiện các bàn gần đây, bấm lần nữa mới ra cả ván.

## 6. Chưa biết

- Người chơi có thấy khó hơn và sâu hơn không. Mọi con số là máy đấu máy.
- Mức Khó nghĩ bao lâu trên điện thoại. Trên máy Mac này, chạy riêng, lâu nhất khoảng 0,6 giây.
- Món Đồng hồ cát mới đáng giá bao nhiêu.
