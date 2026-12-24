# Hướng dẫn chơi thử Caro 5D

Dành cho người tổ chức buổi chơi thử. Người chơi chỉ cần đọc trang "Luật" trong app.

## Chuẩn bị

1. Gửi file `game/out/Caro5D-playtest.zip`. Chưa có thì chạy `game/build.sh`, rồi trong thư mục `game/out` chạy `ditto -c -k --keepParent "Caro 5D.app" Caro5D-playtest.zip`.
2. Máy cần chạy macOS. Hai người ngồi chung một máy, dùng chung chuột.
3. App chưa có chữ ký của Apple, nên lần đầu macOS không cho mở:
   - Bấm đúp vào app, rồi đóng thông báo.
   - Vào **Cài đặt hệ thống**, **Quyền riêng tư & Bảo mật**, kéo xuống dưới và bấm **Vẫn mở**.

## Cách làm

1. **Ván đầu:** bấm "Ván đầu (không thẻ)", rồi "Chơi".
2. **Ván sau:** bấm "Đầy đủ", rồi "Chơi".
3. Chỉ đưa trang "Luật" trong app. Không giải thích thêm.
4. Người chơi hỏi luật thì ghi lại câu hỏi và lúc hỏi, rồi mới trả lời.

Cách điều khiển: bấm để đánh, kéo để di chuyển, cuộn để phóng to thu nhỏ, bấm chuột phải để huỷ. Giữ chuột phải rồi kéo để xoay góc nhìn, phím T đổi giữa ba góc có sẵn. Chuột chỉ có một nút thì giữ Option hoặc Shift rồi kéo. Phím S soi đèn: áp hai bàn mới nhất của hai timeline kề nhau để thấy hàng xuyên bàn. Các phím khác ghi sẵn trên nút.

## Hỏi sau mỗi ván

| Câu hỏi | Trả lời |
|---|---|
| Ván kéo dài bao lâu? | |
| Bạn có hiểu vì sao mình thắng hoặc thua không? | |
| Bạn có học được đòn mới nào không? | |
| Bạn có muốn chơi lại ngay không? | |

Ghi thêm: số lần hỏi luật giữa ván, có thẻ hay không có thẻ, ai thắng.

## Thế nào là đạt

- Người mới chơi trọn một ván mà không hỏi luật giữa chừng.
- Phần lớn người chơi muốn chơi lại.

Chưa đạt thì sửa luật rồi thử lại, chưa làm sang giai đoạn 2.

## Các ván đã chơi

App tự ghi mỗi ván vào một file chữ, sau từng nước đi:

`~/Library/Application Support/Caro5D/Caro 5D/games/`

Mở thư mục này bằng Finder: menu **Đi**, **Đi tới thư mục**, dán đường dẫn trên. Muốn xem lại ván thì xin người chơi gửi file. App chỉ ghi vào máy, không gửi gì đi. Bản này chưa mở lại được ván cũ, nên thoát app là bỏ ván đang chơi.
