# Luật nháp "Tiếng vọng"

Ngày: 2026-12-28. Trạng thái: "Giao thoa" đã có trong game làm luật thử, phải tự bật. Luật mặc định không đổi.

## Vì sao

Người chơi thấy timeline chưa rõ khi chơi. Đo máy đấu máy (mức Thường, 40 ván, đủ thẻ, hai timeline): 78% ván thắng là hàng trên một bàn.

## Luật nháp

Về quá khứ là sửa một nước cũ của mình. Các nước sau đó tự diễn lại trên nhánh mới và dừng trước nước cuối của đối thủ, để đối thủ chọn lại. Diễn lại không làm ai thắng.

- **Vọng:** nước diễn lại trùng ô thì biến mất. Quân diễn lại là quân thừa hưởng.
- **Vọng dừng:** như trên, nhưng gặp quân đối thủ trùng ô thì diễn lại dừng ở đó.
- **Giao thoa:** như "Vọng", nhưng quân diễn lại là quân của nhánh mới, nên nối được hàng với nhánh bên cạnh.

## Đo

Mức Thường, 40 ván mỗi ô, không thẻ, nên sai số khoảng 15 điểm phần trăm.

| Hai timeline | Luật nay | Vọng | Vọng dừng | Giao thoa |
|---|---|---|---|---|
| Thắng xuyên timeline | 12% | 18% | 15% | 28% |
| Về xa trung bình (bàn) | 2,2 | 2,9 | 2,9 | 3,7 |
| Số quân, trung vị | 44 | 40 | 40 | 32 |
| X thắng khi chỉ X được nhảy | 68% | 60% | 62% | 75% |
| O thắng khi chỉ O được nhảy | 28% | 50% | 42% | 60% |

Một timeline, cả hai được nhảy: luật nay hoà 78%, Vọng và Giao thoa hoà 0%, nhưng trung vị chỉ còn 14 quân (từ 49). Ở đó ai nhảy trước gần như thắng luôn: quá mạnh, cần giới hạn thêm.

Chưa biết: người chơi có hiểu và thích không; máy chưa được chỉnh cho luật mới.

## Bản thử "Giao thoa" trong game

`GameSetup.Echoes`, chỉ cho ván mở đầu bằng hai timeline trở lên. Bộ luật thật khác bản nháp ở chỗ này:

- Bản nháp để lọt hàng 5 xuyên timeline của đối thủ mà không ai thắng. Giờ quân diễn lại nào của đối thủ làm thành hàng thì biến mất.
- Quân diễn lại của người nhảy nối được hàng 3+2 với timeline kề thì người nhảy thắng. Hàng 5 trên một bàn thì vẫn không tính, quân đó biến mất.
- Nếu cấm cả hai kiểu, thắng xuyên timeline chỉ còn 13% (60 ván, đủ thẻ), nên phải cho kiểu nối timeline thắng.
- Diễn lại dừng ở nước có thẻ xoay, và không có khi chính nước nhảy dùng thẻ xoay.

Đo lại, mức Thường, 140 ván mỗi luật, hai timeline, không thẻ:

| | Luật nay | Giao thoa |
|---|---|---|
| Thắng xuyên timeline | 9% | 25% |
| X thắng / O thắng | 62% / 37% | 54% / 46% |
| Số quân, trung vị | 40 | 30 |

Đủ thẻ (40 ván) chỉ được 12% xuyên timeline, nên nút Giao thoa bắt đầu bằng bộ không thẻ.

Còn thiếu: game chưa cảnh báo trước nước nhảy thắng nhờ diễn lại, và máy cũng không phòng trước nước đó.
