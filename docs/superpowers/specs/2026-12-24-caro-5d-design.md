# Caro 5D: tài liệu thiết kế

Ngày: 2026-12-24. Trạng thái: đã duyệt ngày 2026-12-24.

Ký hiệu nguồn quyết định: **[Bạn chọn]** là điều bạn đã chốt. **[Đề xuất]** là phần được điền thêm, bạn có thể sửa.

## 1. Ý tưởng và lý do

Game caro có du hành thời gian và nhiều timeline, lấy cảm hứng từ 5D Chess With Multiverse Time Travel. Người chơi đánh caro như thường, nhưng có thể quay về một bàn cũ, đánh khác đi, và tạo ra một timeline mới chạy song song.

- Mục tiêu cuối: phát hành trên Steam cho máy tính. **[Bạn chọn]**
- Cảm giác cần đạt: càng tốn não càng tốt. **[Bạn chọn]**
- Trọng tâm hiện tại: phần caro. Lớp chơi kiểu Balatro (qua ải, thẻ đổi luật) làm sau. **[Bạn chọn]**

## 2. Phạm vi

**Mục tiêu**
- Một bộ luật chặt chẽ: không ai thắng xuyên bàn ngay khi vừa nhảy, và không có đòn thắng chắc quá sớm.
- Người chơi nhìn vào là biết: đang phải đánh bàn nào, hàng nào sắp thắng.
- Bản chơi thử cho 2 người chung máy, để biết luật có vui không trước khi đầu tư đồ họa. Một mình thì đấu với máy. **[Bạn yêu cầu]**

**Chưa làm**
- Chế độ qua ải, cửa hàng, bộ thẻ kiểu Balatro. Phần này có tài liệu thiết kế riêng.
- Chơi online qua server riêng: đã làm sau đó, ngày 2026-12-26, thiết kế ở `2026-12-26-online-design.md` (viết bằng tiếng Anh).
- Bản điện thoại, bản web.

**Phải tránh**
- Người sắp thua kéo dài ván mãi bằng cách nhảy liên tục.
- Người chơi thua mà không hiểu vì sao, nhất là khi thua bằng hàng xuyên bàn.
- Dùng lại tên, hình ảnh hoặc âm thanh của 5D Chess hay Balatro.

## 3. Luật chơi

### 3.1. Khái niệm

- **Bàn**: trạng thái caro tại một thời điểm. **Số của bàn** là số quân đang có trên bàn đó.
- **Timeline**: một chuỗi bàn nối tiếp nhau. Timeline gốc là số 0.
- **Bàn mới nhất**: bàn cuối của mỗi timeline. Quân chỉ được đánh thêm vào bàn mới nhất, trừ khi nhảy.
- X đi khi số của bàn là chẵn, O đi khi số của bàn là lẻ. X đi trước.
- **Quân đánh trực tiếp**: quân được đánh trên chính timeline đó, kể cả quân đầu tiên tạo ra timeline. Quân có sẵn từ timeline mẹ là **quân thừa kế**.
- Toạ độ tính từ tâm bàn. Ô (0,0) luôn ở giữa, nên bàn 7x7 và bàn 9x9 vẫn khớp ô với nhau.

### 3.2. Bắt đầu ván

- Một bàn 7x7 trống. Bàn thứ hai chỉ có khi có người nhảy về quá khứ. **[Bạn chọn, tối 2026-12-25]** Lý do: chính bạn hỏi "tại sao lại có luật đánh 2 bàn cùng lúc". Áp dụng cho mọi ván: đấu với máy, hai người, ván đầu, vượt ải.
- Trước đó, từ 2026-12-24, ván mở bằng hai timeline (số liệu ở mục 3.10). Nút "Start with two timelines" ở màn bắt đầu vẫn còn, và tắt sẵn. Món "Third notebook" của lượt vượt ải vẫn mở ván bằng ba timeline.
- Đo bằng máy với một bàn, đủ thẻ: Normal đấu Normal 120 ván, không ván nào hoà, mỗi bên nhảy khoảng 1,5 lần một ván, 28% số ván thắng có nước nhảy trong hai lượt cuối, ván dài 21 lượt ở giữa bảng xếp (hai timeline: 13). Easy đấu Easy hoà 16%, vì mức Dễ không bao giờ nhảy.
- **Cỗ máy thời gian (từ 27/12/2026). [Bạn chọn]** Về quá khứ bao nhiêu lần cũng được, nhưng chỉ về được bàn có sau lần nhảy trước của mình. Mỗi bên chỉ giữ một timeline của riêng mình: mở cái mới thì cái trước trôi đi. Một lượt vẫn không bao giờ quá 3 bàn. Lý do, lý thuyết và số đo ở `2026-12-27-co-may-thoi-gian-design.md`. Luật này thay cho luật ngay dưới.
- **Trước đó, mỗi người chỉ được về quá khứ một lần mỗi ván**, nên một lượt không bao giờ quá 3 bàn. **[Bạn giao tôi chọn, ngày 2026-12-26]** Lý do: bạn chơi thử và thấy có n timeline thì phải đánh n lần là không hay. Đo bằng máy Normal và Hard, bốn cách:

  | Cách | Bàn trong một lượt, nhiều nhất | Vì sao chọn hoặc bỏ |
  |---|---|---|
  | Không giới hạn (luật cũ) | 13 | 90% số ván Hard có lượt từ 4 bàn trở lên |
  | Tối đa 3 timeline, dùng chung | 3 | tới 64% số ván Hard một người dùng hết cả hai lần nhảy |
  | **Mỗi người một lần** | **3** | công bằng, một câu là hiểu, 25% ván Hard thắng bằng hàng xuyên bàn |
  | Đóng một timeline khi có cái thứ tư | 5 | hàng xuyên bàn gần như biến mất (1–5% ở Hard), ván dài tới 95 lượt |

- **Không còn năng lượng (từ 26/12/2026).** Lúc đầu mỗi người có 6 năng lượng, lùi 1 lượt tốn 1. Từ khi mỗi người chỉ được về một lần, 90% số lần nhảy tốn đúng 1 và cuối ván còn thừa khoảng 5 trên 6. Bỏ hẳn thì ván đấu y như cũ: 20 lượt, 1,55 lần nhảy (trước 1,56), 16% thắng xuyên bàn (trước 15%). Nên luật còn một câu: mỗi người về quá khứ một lần, xa bao nhiêu cũng được.
- **Ván mở đầu với 4 quân có sẵn (từ 26/12/2026)**, mỗi bên 2, mỗi ván một khác. O nằm sát tâm, X ở vòng ngoài, vì X đi trước. Trên bàn trống, đòn dọa đầu tiên tới lượt 11 trên 20 mới có. Với 4 quân thì có ở lượt 7 trên 16. X thắng 56% (900 ván Normal, sai số 2 điểm). Đặt đối xứng qua tâm thì Hard cầm X thắng 67% (60 ván), nên không chọn.
- Mỗi người có 1 thẻ mở rộng. **[Bạn chọn]**
- Mỗi người có 1 thẻ xoay. **[Bạn chọn có thẻ, số lượng là đề xuất]**

### 3.3. Bàn nào được đánh **[Đề xuất]**

- Chỉ được đánh ở bàn mới nhất có số nhỏ nhất trong các timeline còn mở.
- Nếu nhiều bàn cùng số nhỏ nhất, người tới lượt chọn thứ tự, và phải đánh hết các bàn đó.
- Các timeline đi trước đứng chờ tới khi timeline chậm đuổi kịp.

Từ hai điều trên, game luôn tự biết ai đang tới lượt, không cần nút "kết thúc lượt".

### 3.4. Đánh quân

Đặt một quân vào ô trống của bàn được đánh. Timeline đó có thêm một bàn mới, số tăng 1.

### 3.5. Nhảy về quá khứ

Khi tới lượt, thay vì đánh quân, người chơi chọn một bàn cũ:

- Bàn đó phải là lúc mình tới lượt, ở bất kỳ timeline nào.
- Phải đánh vào ô chưa từng được đánh từ bàn đó. Nếu không, timeline mới sẽ trùng timeline đã có.
- Lần đầu lùi xa bao nhiêu cũng được. Từ lần sau, chỉ về được bàn có sau lần nhảy trước của chính mình.
- Quân vừa đánh tạo timeline mới. Timeline cũ giữ nguyên. Nếu bên đó đã có một timeline của riêng mình thì timeline ấy trôi đi: không ai đánh ở đó nữa, và quân trên đó không tính vào đâu nữa.
- Timeline của X xếp lên trên cùng, timeline của O xếp xuống dưới cùng. **[Đề xuất]** Vị trí này quyết định timeline nào kề nhau.
  - Timeline mới luôn nằm ở mép ngoài, không chen vào giữa. Hai timeline đã kề nhau thì kề nhau tới hết ván.
  - Vì mỗi bên chỉ có một timeline của riêng mình, timeline mới nhất của mỗi bên luôn kề timeline gốc.
- Sau khi nhảy, áp dụng lại mục 3.3. Thường là đối thủ đi tiếp ở timeline mới. Nếu bàn được nhảy về vẫn đi trước bàn đang phải đánh, người vừa nhảy còn phải đánh tiếp bàn đang chờ.

Ví dụ X đang ở bàn 10, nhảy về bàn 4:

```
Timeline +1             ┌─ 5 ─ 6 ─ 7 ...    đánh ở đây trước
Timeline  0   0 ─ ... ─ 4 ─ 5 ─ ... ─ 10    đứng chờ
```

### 3.6. Thẻ

Mỗi nước đi dùng tối đa một thẻ. **[Đề xuất]**

#### Thẻ mở rộng

- Dùng ngay trước khi đánh quân, kèm trong cùng nước đi, kể cả nước nhảy. Không mất lượt. **[Đề xuất]**
- Bàn mới sinh ra to thêm một vòng ô: 7x7 thành 9x9, rồi 11x11. Các bàn sau trong timeline đó giữ cỡ mới. **[Bạn chọn]**
- Quân đi kèm thẻ phải đánh vào ô cũ. Đối thủ được đánh vào vòng ô mới trước. **[Bạn chọn]**
- Đối thủ không được ưu tiên lượt. Bàn vừa to ra vẫn chờ tới lượt theo mục 3.3. Quân tiếp theo trên timeline đó luôn là của đối thủ, nên họ luôn có cơ hội trước.
- Dùng kèm nước nhảy thì chỉ timeline mới to ra, timeline cũ giữ cỡ cũ.

#### Thẻ xoay

Hàng trên chính bàn được xoay không đổi. Cái đổi là cách bàn đó khớp ô với timeline kề, nên thẻ này dùng để tạo hoặc phá hàng xuyên bàn. **[Bạn chọn]**

Chi tiết dưới đây là **[Đề xuất]**:

- Dùng ngay sau khi đánh quân, trong cùng nước đi, kể cả nước nhảy. Không mất lượt.
- Chọn một trong 7 cách: xoay 90, 180, 270 độ, lật ngang, lật dọc, lật theo một trong hai đường chéo. Tâm xoay là ô (0,0).
- Thứ tự: đánh quân, kiểm tra thắng, rồi mới xoay bàn vừa sinh ra.
- Mọi quân trên bàn đều xoay theo, của cả hai bên. Quân đánh trực tiếp vẫn là đánh trực tiếp, quân thừa kế vẫn là thừa kế.
- Các bàn sau trong timeline đó giữ hướng mới. Bàn cũ và các timeline khác không đổi. Dùng kèm nước nhảy thì chỉ timeline mới bị xoay.
- **Không được xoay** trong hai trường hợp:
  - Xoay xong có ngay hàng thắng, của bất kỳ bên nào.
  - Đi xong nước đó vẫn còn tới lượt mình, vì còn bàn khác phải đánh.
- Nhảy về bàn trước lúc xoay thì bàn đó vẫn theo hướng cũ. Ô "đã từng được đánh" tính theo vị trí lúc đánh, trước khi xoay.

Ví dụ, phần giữa của hai bàn:

```
Timeline +1        xoay 90 độ
. . X . .          . . . . .
. . X . .          . . . . .
. . . . .    =>    . . . X X
. . . . .          . . . . .
. . . . .          . . . . .

Timeline 0, hàng giữa: X X X . .
```

Hai bàn này ghép thành hàng 5 ngay, nên **không được xoay**. Nếu timeline 0 mới có hai quân X thì được xoay, và đối thủ còn một lượt để chặn.

### 3.7. Thắng

Kiểm tra sau mỗi quân được đánh, theo hàng ngang, dọc và hai đường chéo. Có một trong hai điều sau là thắng cả ván ngay:

1. **Hàng một bàn**: từ 5 quân liên tiếp trở lên trên bàn mới nhất của một timeline. Quân thừa kế vẫn tính. Bị chặn hai đầu vẫn thắng. **[Đề xuất]**
2. **Hàng xuyên bàn 3+2**: 5 ô liên tiếp, gồm 3 quân ở một timeline và 2 quân ở timeline kề. **[Bạn chọn]**
   - 3 ô đầu thuộc một timeline, 2 ô cuối thuộc timeline kia, hoặc ngược lại. Không được xen kẽ.
   - Cả 5 đều là quân đánh trực tiếp trên timeline của nó.
   - Xét trên bàn mới nhất của hai timeline, dù số của hai bàn khác nhau.
   - Cách chia 4+1 không tính.
   - **Quân địch chặn xuyên bàn**: nếu quân địch nằm ở bất kỳ ô nào trong 5 ô đó, trên một trong hai bàn, thì hàng này không tính. Quân địch thừa kế vẫn chặn được. **[Bạn chọn]**
   - Ô nằm ngoài mép của bàn nhỏ hơn thì coi là trống trên bàn đó.

```
              A B C D E                         A B C D E
Timeline +1   . . . X X           Timeline +1   . . . X X
Timeline  0   X X X . .           Timeline  0   X X X . O
              X thắng                           O ở E đã chặn, X chưa thắng
```

### 3.8. Hoà **[Đề xuất]**

Bàn mới nhất đã kín ô thì timeline đó đóng, không tính vào mục 3.3 nữa. Vẫn được nhảy về bàn cũ của timeline đã đóng, và quân trên đó vẫn tính cho hàng xuyên bàn. Mọi timeline đều đóng thì hoà.

### 3.9. Vì sao luật có các điều kiện này

- **Không có hàng 5 xuyên thời gian.** Quân caro đứng yên, nên một quân nằm qua 5 bàn sẽ tự thành hàng 5.
- **Chỉ tính quân đánh trực tiếp, và cần ít nhất 2 quân mỗi bên.** Nếu không, bị chặn hàng 4 thì chỉ cần nhảy về, đánh ô thứ 5 là thắng. Timeline mới chỉ có 1 quân đánh trực tiếp, nên đối thủ luôn còn một lượt để đáp trả.
- **Quân địch chặn xuyên bàn.** Khi timeline mới đuổi kịp timeline cũ, một người được đánh hai bàn liên tiếp. Nếu chỉ chặn được trên đúng bàn còn thiếu quân, phép dò ở mục 3.10 thấy X thắng chắc muộn nhất từ bàn 6.
- **Mỗi người chỉ về quá khứ một lần.** Nên cả ván có tối đa 3 timeline, và một lượt không bao giờ quá 3 bàn.
- **Ô mới cho đối thủ trước.** Nếu không, có hàng 4 sát mép thì mở thẻ là thắng ngay.
- **Xoay xong phải tới lượt đối thủ.** Nếu không, người chơi xoay bàn này rồi đánh nốt bàn kia là thắng, đối thủ không kịp thấy. Khi máy tự đánh, bỏ điều kiện này thì 79% ván thắng là hàng xuyên bàn.

### 3.10. Đã kiểm tra bằng mô phỏng

Script nháp cho hai bên tự đánh. Máy đánh đơn giản, nên số liệu chỉ để tìm lỗ hổng luật, không thay cho người chơi thử.

| Kiểm tra | Luật chặn cũ (chỉ chặn đúng bàn) | Luật đang dùng (chặn xuyên bàn) |
|---|---|---|
| X nhảy rồi thắng chắc, tính tới bàn 6, qua 9 nước đáp đầu của O | 9/9 | 0/9 |
| 2000 ván máy tự đánh: X thắng / O thắng / hoà | 1299 / 688 / 13 | 1163 / 800 / 37 |
| Tỷ lệ thắng bằng hàng xuyên bàn | 79% | 8% |
| Độ dài ván ở giữa bảng xếp (số nước đi) | 12 | 17 |

Thẻ xoay được thử riêng bằng máy đánh khác, có biết dùng thẻ. Vì khác máy, chỉ so các cột trong bảng này với nhau:

| Kiểm tra | Không có thẻ xoay | Xoay tự do, được thắng ngay | Cấm thắng ngay, không cần tới lượt đối thủ | **Luật đang dùng** |
|---|---|---|---|---|
| Số ván máy tự đánh | 1109 | 884 | 748 | 855 |
| X thắng / O thắng / hoà | 57 / 41 / 2% | 48 / 51 / 1% | 49 / 50 / 1% | 48 / 42 / 10% |
| Tỷ lệ thắng bằng hàng xuyên bàn | 11% | 80% | 79% | 19% |
| Độ dài ván ở giữa bảng xếp (số nước đi) | 17 | 16 | 16 | 31 |
| X thắng chắc, tính tới bàn 6, qua 9 nước đáp đầu của O | 0/9 | 0/9 | 0/9 | 0/9 |

Giới hạn của kiểm tra này:
- Phép dò "thắng chắc" chỉ xét X mở ở tâm, O không nhảy, và đòn kết thúc ngay sau một nước đáp. 0/9 nghĩa là không tìm thấy, chưa phải chứng minh.
- Cả hai bảng chưa gồm thẻ mở rộng.
- Ván đủ luật, có cả hai loại thẻ, mới được thử bằng cách đánh ngẫu nhiên: 8.687 ván, trong đó 7.484 ván dùng hết cả 4 thẻ. Ván nào cũng kết thúc, không lúc nào hết nước đi, không ván nào thắng xuyên bàn ngay khi nhảy. Cách này kiểm tra luật có chạy đúng không, chưa cho biết có cân bằng không.
- Các số liệu trên không chứng minh game cân bằng. Phải có máy đánh tốt hơn và người chơi thử.
- Không nhảy và không thẻ, 299 trên 300 ván máy tự đánh là hoà.

Rút ra:
- Các số liệu ở trên và ở phần kiểm tra lại bên dưới là của ván mở đầu bằng **một** timeline.
- Bàn 7x7 thường là hoà, khớp với kết quả đã chứng minh: caro 5 quân trên bàn 7x7 và 8x8 hoà nếu hai bên đánh đúng ([m,n,k-game](https://en.wikipedia.org/wiki/M,n,k-game)). Nhảy và thẻ là thứ làm ván có thắng thua.
- **Rủi ro 1**: X đi trước có lợi thế. Với đủ thẻ thì nhỏ, 52% so với 48%. Bỏ thẻ xoay hoặc bỏ hết thẻ thì lệch trên 10 điểm. Bản chơi thử vẫn cần cho chỉnh năng lượng và số thẻ từng bên.
- **Rủi ro 2**: hàng xuyên bàn vẫn có thể hiếm, 18% ván thắng khi đủ thẻ. Cần để ý khi chơi thử.
- **Rủi ro 3**: ván không thẻ có thể lê thê: 13% hoà, ván dài nhất 203 nước. Lo ngại cũ là thẻ xoay làm ván dài hơn không còn thấy khi có cả thẻ mở rộng: 24 nước có thẻ xoay, 23 nước không có.
- Nhảy vẫn có thể thắng ngay bằng hàng một bàn, nếu trước đó người chơi bỏ lỡ nước thắng. Đây là chủ ý: quay lại sửa sai.

#### Kiểm tra lại bằng bộ luật thật (bước 1b, ngày 2026-12-24)

Chạy bằng `rules/Caro5D.Lab` ở commit `38ea701`, đủ luật, cả hai loại thẻ.

**Đòn thắng chắc từ khai cuộc: không thấy, ở cả ba mức.** Mỗi mức gồm X mở ở tâm với đủ 9 nước đáp của O, chín ô mở khác của X, và O tấn công sau khi X mở ở tâm.

| Lệnh | Nước thường trước đòn | Đòn dài nhất | Thẻ | Kết quả |
|---|---|---|---|---|
| `openings 3 2 6,1,1 6,1,1` | 3 | 2 lượt | đủ hai loại | 19/19 `No` |
| `openings 2 3 6,0,0 6,0,0` | 2 | 3 lượt | không | 19/19 `No` |
| `openings 1 3 6,1,1 6,1,1` | 1 | 3 lượt | đủ hai loại | 19/19 `No` |

Bên thủ không được nhảy hay dùng thẻ. Như vậy chỉ có lợi cho bên tấn công, nên kết quả `No` vẫn đúng khi bên thủ được dùng đủ.

**Máy tự đánh**, 600 ván mỗi dòng, sai số khoảng ±2 điểm phần trăm cho mỗi tỷ lệ thắng, khoảng ±4 cho độ lệch giữa hai bên. Thiết lập ghi theo thứ tự năng lượng, thẻ mở rộng, thẻ xoay:

| X | O | X thắng / O thắng / hoà | Xuyên bàn, trên số ván thắng | Số nước, ở giữa bảng xếp / dài nhất |
|---|---|---|---|---|
| 6,1,1 | 6,1,1 | 52 / 48 / 0% | 18% | 24 / 76 |
| 6,1,0 | 6,1,0 | 56 / 44 / 0% | 47% | 23 / 89 |
| 6,0,0 | 6,0,0 | 49 / 38 / 13% | 23% | 31 / 203 |
| 6,1,1 | 7,1,1 | 52 / 48 / 0% | 18% | 24 / 61 |

- Luật mặc định nằm trong mọi ngưỡng cần báo.
- Hai thiết lập vượt ngưỡng lệch 10 điểm, đều nghiêng về X: không thẻ xoay lệch 12, không thẻ nào lệch 11.
- Cho O thêm một năng lượng không thay đổi gì với máy đánh này. Chưa thể kết luận cách bù này vô ích với người chơi.
- Thẻ xoay làm hàng xuyên bàn ít đi, từ 47% còn 18% số ván thắng.

Giới hạn:
- Chỉ dò đòn mà lượt nào cũng doạ thắng ngay. Trước đòn, bên tấn công chỉ đánh nước thường, không nhảy, không dùng thẻ.
- Đòn dài hơn hoặc bắt đầu muộn hơn các mức trên thì chưa biết.
- Máy đánh còn đơn giản. Số liệu dùng để so các thiết lập với nhau, chưa cho biết người chơi giỏi sẽ ra sao.

#### Mở đầu bằng hai timeline (ngày 2026-12-24)

Lý do thử: với luật một timeline, khoảng 14 lượt đầu chỉ là caro thường. Máy tự đánh, chạy bằng `play <số ván> <X> <O> [timelines]`. Lượt là một lần một bên đánh hết các bàn của mình.

| | Một timeline | Hai timeline |
|---|---|---|
| Hàng xuyên bàn đầu tiên còn thiếu tối đa hai quân, ở giữa bảng xếp | lượt 16 | lượt 4 |
| Số lượt có một hàng như vậy trên bàn | 19% | 45% |
| Độ dài ván, ở giữa bảng xếp | 21 lượt, 25 nước | 13 lượt, 29 nước |
| X thắng / O thắng, đủ thẻ | 51 / 49%, 300 ván | 52 / 48%, 800 ván |
| X thắng / O thắng / hoà, không thẻ | 42 / 48 / 9%, 200 ván | 60 / 40 / 0%, 600 ván |
| Thắng bằng hàng xuyên bàn, đủ thẻ | 21% | 27% |
| Tỷ lệ thắng sau khi nhảy, so với nước thường tốt nhất, 100 thế cờ | kém 7 điểm, sai số 7 | kém 1 điểm, sai số 7 |

- Phần 5D đến sớm hơn hẳn, và ván không dài thêm.
- Đủ thẻ thì cân bằng với máy lúc đó. **Đo lại cùng ngày, sau khi máy biết chọn cách thắng gọn hơn: X thắng 57%, 800 ván, sai số 3,5 điểm.** Mở đầu một timeline vẫn là 50%, 400 ván, sai số 5 điểm. Vậy hai timeline có thể lợi cho X một chút, cần để ý khi hai người chơi với nhau. Các số khác trong bảng là của máy cũ.
- **Không thẻ thì X lợi 20 điểm.** Đã thử bù cho O: timeline thứ hai có sẵn một quân X ở góc, và X mở đầu bằng một quân. X còn thắng 53% trong 400 ván. Chưa đưa vào luật.
- Nhảy vẫn là một lựa chọn thật: tốt hơn nước thường ở 39% số thế cờ với hai timeline, 34% với một timeline.
- Đã thử thêm ba timeline: X thắng 60%, và lượt nào cũng ba bàn. Hai bàn 5x5: dài hơn, 17 lượt và 36 nước. Cả hai chỉ chạy 60 ván.
- Đòn thắng chắc: cả 490 kiểu lượt đầu của X đều có nước đáp chặn được đòn dài 2 lượt. Dò đòn 3 lượt không xong trong thời gian cho phép, nên **chưa biết**. Trong 800 ván, ván ngắn nhất kết thúc ở lượt 8.

#### Đo lại sau khi sửa máy (ngày 2026-12-25)

Chạy bằng lệnh mới của Lab, `duel <số ván mỗi màu> <mức A> <mức B> 2`, đủ thẻ, hai timeline. "Trước" là commit `bdb52db`.

| | Trước | Sau |
|---|---|---|
| Ván máy Thường đấu nhau kết thúc vì bên thua bỏ chặn dù còn nước chặn, trên 300 ván | 105 | 0 |
| Máy Thường thắng máy Dễ | 63% (300 ván) | 71% (400 ván) |
| Máy Khó thắng máy Thường | chưa có mức Khó | 66% (400 ván) |
| Số lần nhảy của mỗi bên trong một ván, Thường đấu Thường | 0,8 | 1,3 |
| Ván thắng có nước nhảy của bên thắng trong hai lượt cuối | 6% | 38% |
| Độ dài ván, Thường đấu Thường, giữa bảng xếp / một phần mười dài nhất | 13 / 21 lượt | 13 / 19 lượt |
| X thắng, Thường đấu Thường | 53% | 57% |

- Máy cũ chọn từng quân riêng lẻ. Lượt có hai bàn thì quân đầu không biết cả lượt phải chặn hết. Giờ quân chưa phải quân cuối chỉ được đánh khi các bàn còn lại vẫn đủ để chặn.
- Máy cũ nhảy ngẫu nhiên ở 8% số nước. Giờ nó chỉ nhảy khi nước nhảy tạo ra một hàng trên timeline mới còn thiếu đúng một quân, và thế cờ tốt hơn nước thường tốt nhất.
- Đã thử luật lỏng hơn, "tạo ra bất kỳ đường dọa nào": mỗi bên nhảy 1,9 lần, nhưng ván dài 16 lượt, 44 quân, cuối ván có 5,7 timeline. Luật chặt giữ ván ở 13 lượt, 28 quân, 4,1 timeline, và máy mạnh hơn một chút.
- X vẫn thắng 57% ở mức máy này. Chưa bù cho O.
- Chi tiết và các số đo khác: [thiết kế "hay hơn và muốn chơi lại"](2026-12-25-hay-va-muon-choi-lai-design.md).

### 3.11. Định nghĩa chính xác

Phần này là chuẩn để viết code. Nếu câu chữ ở trên gây hiểu khác, theo phần này.

**Ô và bàn**
- Ô là cặp số nguyên `(x, y)`, x tăng sang phải, y tăng xuống dưới, `|x| ≤ r` và `|y| ≤ r`. Bán kính `r` là 3, 4 hoặc 5, ứng với bàn 7x7, 9x9, 11x11. Ván mở đầu bằng bàn 7x7, hoặc 9x9 (một món của lượt vượt ải). Bàn 11x11 không to thêm được: dùng thẻ mở rộng ở đó là nước đi không hợp lệ.
- Bàn gồm `r` và danh sách quân. Mỗi quân ghi ô, bên (X hoặc O), và số của timeline nơi nó được đánh. Quân là đánh trực tiếp khi số đó bằng số của timeline chứa bàn.
- **Hai ô tương ứng** trên hai bàn là hai ô có cùng `(x, y)`, dù bàn nào đã bị xoay hay to ra.

**Xoay**
- 7 phép biến đổi `(x, y)`: xoay 90 độ theo chiều kim đồng hồ `(-y, x)`, 180 độ `(-x, -y)`, 270 độ `(y, -x)`, lật ngang `(-x, y)`, lật dọc `(x, -y)`, lật theo hai đường chéo `(y, x)` và `(-y, -x)`.
- Phép xoay đổi thẳng toạ độ các quân khi sinh ra bàn mới, một lần duy nhất. Bàn không mang góc xoay hay ma trận nào. Vì vậy bước kiểm tra thắng không cần biết bàn từng bị xoay.

**Timeline**
- Mỗi timeline có một số nguyên cố định. Gốc là 0, hoặc 0 và 1 khi ván mở đầu bằng hai timeline, hoặc 0, 1 và 2 khi mở đầu bằng ba (một món của lượt vượt ải). X tạo timeline mới thì lấy số lớn nhất cộng 1, O tạo thì lấy số nhỏ nhất trừ 1.
- Hai timeline kề nhau khi số của chúng hơn kém nhau đúng 1.

**Lượt đi**
- `m` là số bàn mới nhất nhỏ nhất trong các timeline còn mở. `m` chẵn thì X đi, lẻ thì O đi. Bàn được đánh là các bàn mới nhất có số bằng `m`.

**Hàng xuyên bàn**
- Bên P có hàng xuyên bàn khi có hai timeline kề nhau A và B (theo thứ tự bất kỳ), ô đầu `p0`, hướng `d` trong `(1,0)`, `(0,1)`, `(1,1)`, `(1,-1)`, và `k` bằng 2 hoặc 3, sao cho với `pi = p0 + i·d`, i từ 0 đến 4:
  - `p0` đến `p(k-1)` là quân đánh trực tiếp của P trên A.
  - `pk` đến `p4` là quân đánh trực tiếp của P trên B.
  - Không ô nào từ `p0` đến `p4` có quân địch, trên cả A lẫn B.

**Thứ tự xử lý một nước đi**
1. Kiểm tra nước đi hợp lệ, trừ lượt nhảy nếu về quá khứ.
2. Đặt quân, sinh bàn mới, mở rộng nếu có dùng thẻ.
3. Kiểm tra thắng. Có hàng thắng thì ván kết thúc.
4. Xoay nếu có dùng thẻ. Nếu xoay không hợp lệ thì cả nước đi không hợp lệ và không có gì thay đổi.
5. Tính lại `m`. Không còn timeline mở thì hoà, dù ai còn lượt nhảy.

**Tính chất luôn đúng**
- Không bao giờ kẹt: còn timeline mở thì bàn có số `m` còn ít nhất một ô trống, nên luôn có nước đi.
- Ván luôn kết thúc: số timeline tối đa là số timeline lúc đầu cộng số lần được nhảy của hai bên (3 trong ván thường), mỗi timeline tối đa 121 quân.

**Tay bài (từ ngày 2026-12-25)**
- Mỗi bên có tối đa 3 thẻ mỗi loại (trước là 1). Ván thường vẫn phát 1 thẻ mỗi loại.
- Tay bài là: số lần được về quá khứ, số thẻ mở rộng, số thẻ xoay, và các quân có sẵn. File ván ghi `X 1 1 1 stones 2 0 -1 2`, thêm dòng `radius 4`, `timelines 2` khi có.
- File cũ vẫn đọc được: số đầu tiên từng là năng lượng, và mỗi lần nhảy tốn ít nhất 1, nên đọc nó thành số lần được nhảy thì mọi ván cũ vẫn hợp lệ và kết thúc như cũ.
- Hai timeline đã kề nhau thì không bao giờ hết kề nhau.

## 4. Giao diện

- Chiều ngang là thời gian, chiều dọc là timeline. Mũi tên nối các bàn, chỗ tách thì rẽ nhánh. **[Bạn chọn, theo ảnh]**
- Kéo để di chuyển, cuộn để zoom từ một bàn ra toàn cảnh. **[Bạn chọn, theo ảnh]**
- **Xoay tự do kiểu 3D** **[Bạn yêu cầu]**: giữ chuột phải rồi kéo, đủ 360 độ quanh bàn. Hạ camera xuống thì bàn dựng dần lên. Đi vòng sang cạnh khác thì bàn tự quay mặt về phía người chơi, nên không bao giờ thấy chữ bị ngược.
- Ba góc có sẵn, đổi bằng phím T, có chuyển cảnh **[Bạn chọn, theo ảnh]**:
  - **Thẳng:** nhìn từ trên xuống, bàn nằm trên mặt bàn.
  - **Theo timeline:** bàn dựng đứng dọc theo thời gian, các timeline xếp lớp theo chiều sâu. Dễ thấy hàng xuyên bàn nhất.
  - **Theo lịch sử:** bàn dựng đứng ngang dòng thời gian, xếp nối nhau như thẻ trong hộp.
- Học từ 5D Chess **[Bạn yêu cầu]**: dải thời gian to nằm sau các bàn, cột "Hiện tại" mang màu của bên phải đánh, bàn mới trượt ra từ bàn cũ, camera trượt theo để cột "Hiện tại" đứng yên trên màn hình, ít nút.
- Chuyển động ngắn: nước thường 0,43 giây, nhảy 0,63 giây, xoay hoặc lật thêm 0,45 giây. Bấm tiếp thì chuyển động dừng ngay, không phải chờ. Người chơi 5D Chess chê chuyển động khi nhảy quá chậm.
- **Chất liệu: bảng giảng đường, ngày 2026-12-29** **[Bạn chọn]**, trong chín mockup. Thay cho vở ô ly ở dưới; bố cục và cách chơi giữ nguyên.
  - Nền là bảng xanh có vết lau, mọi nét là phấn có hạt (shader `Table`). Hồng là X, xanh là O, vàng là thời gian, trắng là chữ và khung.
  - Bàn về được có khung trắng dày. Bàn không ai dùng được thì gần như chìm vào nền. Bàn phải đánh có khung màu của người tới lượt. Bàn đã xoay có vạch vàng ở cạnh vốn là cạnh trên.
  - Timeline là đường phấn có mũi tên, hồng hoặc xanh nếu do X hoặc O tạo ra.
  - Cửa sổ là bảng con viền gỗ, thanh công cụ là khay phấn chạy hết chiều ngang.
  - Công thức vật lý, nón ánh sáng và lỗ sâu (`Lecture.cs`) **[Bạn yêu cầu giữ]** nằm dưới mọi thứ, mờ, và ẩn khi có hàng sắp thành được đánh dấu.
  - Nhảy về quá khứ đi qua đường hầm phấn có số bàn đếm lùi (`Tunnel.cs`). Quân bay 1,7 giây thay vì 0,75. Bấm chuột thì bỏ qua ngay.
  - Font Patrick Hand, giấy phép SIL Open Font License 1.1, trong `game/Assets/Resources/PatrickHand-OFL.txt`.
- **Chất liệu cũ: vở ô ly** **[Bạn chọn]**, bỏ từ ngày 2026-12-29. Bố cục giữ như trên, còn hình khối thì khác hẳn 5D Chess:
  - Mỗi bàn là một tờ giấy vở, có dải lỗ gáy và vạch lề đỏ ở cạnh trên của tờ giấy lúc đầu. Tờ giấy xoay thì dải lỗ xoay theo.
  - Quân là nét bút tay, hơi lệch nhau, không quân nào giống hệt quân nào.
  - Dải thời gian là nét bút dạ quang, không có đầu mũi tên. Chiều thời gian là dấu `>` viết tay giữa hai bàn.
  - Mặt bàn gỗ thay cho nền ô vuông. Cột "Hiện tại" là hai đường gạch đứt và một tờ giấy nhớ.
- **Ngôn ngữ** **[Bạn chọn]**: tiếng Anh là mặc định. Màn bắt đầu có nút chọn tiếng Việt, và app nhớ lựa chọn cho lần sau. Mọi câu chữ có hai thứ tiếng đặt cạnh nhau trong `rules/Caro5D.Play/Texts.cs`.
- **Phần xung quanh bàn cờ** **[Bạn yêu cầu]** cùng một bộ với vở ô ly:
  - Hai người chơi là hai nhãn vở, khung màu của mỗi bên. Tới lượt ai thì nhãn đó sáng và thẳng lại, nhãn kia hơi nhạt và nằm nghiêng, nhưng vẫn đọc được. Nhãn ghi về quá khứ được tới đâu.
  - Thanh công cụ là cây thước kẻ. Mỗi nút có hình vẽ tay và phím tắt. Cửa sổ hẹp thì bỏ phím tắt để thước luôn nằm một hàng.
  - Xem trước, luật và màn bắt đầu là trang vở. Mỗi lá xoay có hình lá cờ đã xoay đúng kiểu đó, nên nhìn hình là biết kết quả.
  - Chữ viết tay: font Mali, giấy phép SIL Open Font License 1.1, giấy phép đi kèm trong `game/Assets/Resources/Mali-OFL.txt`.
- **Sửa sau lần review cảm nhận, ngày 2026-12-24** **[Bạn duyệt đợt 1]**:
  - **Trợ giúp phải nói đủ.** Hàng 4 trên bàn đang chờ được khoanh nét đứt, khung xem trước có dòng "On waiting boards", bàn đèn và tờ giấy báo lượt cũng nói. Trước đó sau 43% số lần nhảy (269 lần, 150 ván máy tự đánh) có hàng 4 đang chờ mà trợ giúp không nhắc.
  - **Ô cờ không bao giờ nhỏ hơn 18 điểm** khi người chơi chưa tự thu nhỏ. Trước đó ô còn 9 điểm. Đã thử 24 điểm, nhưng với ba timeline thì có bàn phải đánh nằm khuất. Bàn nào vẫn khuất thì mép màn hình có biển chỉ, bấm vào là tới. Lần mở đầu tiên cửa sổ chiếm 85% màn hình.
  - **Mọi trợ giúp nói cùng một điều.** Tờ giấy báo lượt nói cả "thắng được ngay" lẫn "đối thủ có thể thắng", kể cả khi cần mỗi bàn một quân. Có kiểm thử so tờ giấy này với các dấu trên bàn ở mọi vị trí của 60 ván.
  - **Tờ giấy nói rõ chỗ** **[Bạn duyệt]**, ví dụ "X can win next turn on timeline +4 (2/2)". Bấm vào dòng đó thì camera tới đúng bàn, bấm nữa thì tới chỗ tiếp theo. Trước đó với nhiều timeline, bàn nguy hiểm có thể nằm ngoài màn hình mà không ai chỉ.
  - Ô còn thiếu quân được đánh dấu bằng bốn góc vuông, vì vòng tròn trông như quân O.
  - **Bài học 2 phút** (`Caro5D.Play/Lesson.cs`): bấm theo ô được đánh dấu, về quá khứ hai lần, thắng xuyên hai timeline. Lần nhảy thứ hai dạy luật cỗ máy thời gian. Người chưa chơi lần nào thấy nút này nổi nhất, và ván mặc định là ván không thẻ.
  - Trục x, y, z chỉ vẽ ở bàn đã xoay. Phím tắt của hai thẻ là E và R, vì số 1 và 2 trông như số thẻ còn lại.
- **Đấu với máy, ngày 2026-12-24** **[Bạn yêu cầu]**: màn bắt đầu chọn hai người, hoặc đấu máy và cầm X hay O. Mặc định là đấu máy và cầm X, vì người mở game thường ngồi một mình.
  - Máy là `Caro5D.Play/Bot.cs`, chính là máy đã dùng để dò lỗ hổng luật ở bước 1b. Mức **Normal** biết thắng, chặn và ép thắng trong 2 lượt. Lúc đó nó còn nhảy về quá khứ ngẫu nhiên, đã sửa ngày 2026-12-25.
  - Mức **Easy** **[Bạn duyệt]** cũng thắng, chặn và xếp hàng, nhưng không tính trước, không nhảy và không dùng thẻ. Đây là mức chọn sẵn, tới khi người chơi chọn mức khác. App nhớ mức của ván đấu máy gần nhất.
  - Đo bằng người chơi mô phỏng không nhảy và không dùng thẻ, 200 ván mỗi ô. Người chỉ biết caro thường thắng Easy 32%, Normal 11%. Người đọc được gợi ý "sắp thắng" thắng Easy 56%, Normal 40%. Người thật có thể khác.
  - Khi thắng chắc, máy chọn cách ít nhảy nhất, và trong đó chọn quân thường tốt nhất mà vẫn giữ được thắng. Trước đó nó lấy cách đầu tiên tìm thấy: 14% số ván có lượt nhảy từ hai lần trở lên, có lần từ 2 lên 5 timeline trong một lượt. Giờ còn dưới 1%, và máy vẫn thắng ngang như cũ.
  - Máy nghĩ song song với phần vẽ. Nó chờ quân của người chơi hiện xong rồi mới đánh, và không đánh khi người chơi đang mở luật, soi đèn hoặc kéo camera.
  - Người chơi không được xem trước nước của máy. Vì vậy máy nhảy hoặc dùng thẻ thì có dòng chữ nói nó vừa làm gì, và camera cho thấy cả bàn nó nhảy từ đó.
  - Phím Z lấy lại quân của mình cùng các quân máy đánh sau đó, bao nhiêu nước cũng được, kể cả khi ván đã xong.
- **Hay hơn và muốn chơi lại, ngày 2026-12-25** **[Bạn chọn làm cả bốn phần]**. Thiết kế riêng: [đối thủ, vòng "ván nữa", âm thanh](2026-12-25-hay-va-muon-choi-lai-design.md) và [câu đố](2026-12-25-cau-do-design.md).
  - **Ba mức máy:** Easy, Normal, Hard. Normal không còn bỏ chặn và chỉ nhảy để dọa thắng. Hard đánh ít ngẫu nhiên hơn và trốn về quá khứ khi mọi nước thường đều thua. Máy nhảy thì app nói lý do, ví dụ "to threaten on timeline +2".
  - **Ván đầu** mở bằng một bàn, không thẻ (từ tối 2026-12-25; trước đó là hai).
  - **Hết ván:** tờ kết quả ghi thắng thua và chuỗi thắng theo từng mức, có nút "Play again" (cũng là phím Enter). Thắng 3 ván liền thì có nút lên mức. Thua máy thì có nút "Back to board N", đưa ván về bàn mà từ đó máy ép thắng được, kèm nút "Hint". Ván có đi lại quân mà máy đã đáp là ván tập, không tính.
  - **Âm thanh** là bản thu thật, giấy phép CC0, từ 2026-12-29 **[Bạn yêu cầu]**: phấn trên bảng (mỗi quân 3 bản thu, phát xoay vòng), giẻ lau, gõ bảng, bài giấy, đàn vibraphone và chuông. Trước đó tạo bằng code. Nhảy về quá khứ có tiếng riêng dài đúng 1,7 giây của đường hầm, quân chạm bảng khi tới nơi. Nguồn ở `game/Sounds/SOURCES.md`, cách cắt ở `game/Sounds/make.py`. Phím M bật tắt. Hàng thắng được vẽ từng ô, mỗi ô một nốt cao dần, rồi tờ kết quả mới hiện.
  - **Nhạc nền** từ 2026-12-29 **[Bạn chọn]**: Contemplation của Joth, CC0, gần như không giai điệu. Phát suốt từ màn bắt đầu, lặp không vết nối, nhỏ hơn tiếng phấn, lùi xuống lúc bay về quá khứ và lúc thắng thua, im khi cửa sổ khác ở trước. Nút "Music" trên thước (phím N) và ở màn bắt đầu bật tắt riêng với âm thanh, app nhớ lựa chọn. Trailer không dùng bài này.
  - **Câu đố:** nút "Puzzles" ở màn bắt đầu, 12 câu theo bốn nhóm. Phép dò chấm sau mỗi lượt, nên cách thắng nào đúng hạn cũng được tính.
- **Đường nối** **[Bạn yêu cầu]**: hàng xuyên bàn nối bằng nét cong mềm, rời bàn này và vào bàn kia theo đúng hướng của hàng. Mỗi lần nhảy có thêm một vòng cung nét đứt, đi từ bàn mới nhất của timeline đó lúc nhảy về bàn quá khứ, ghi số năng lượng đã tốn. Bàn dựng đứng thì vòng cung vồng cao lên. Đây chỉ là nét vẽ: hàng thắng không bao giờ nối qua thời gian.
- **Soi đèn** **[Bạn chọn]**: phím S. Hai tờ giấy mới nhất của hai timeline kề nhau áp lên đèn, quân của cả hai cùng hiện, nên hàng xuyên bàn thành một hàng thẳng.
  - Quân đánh trực tiếp hiện rõ, quân thừa kế hiện mờ, vì chỉ quân trực tiếp mới tính cho hàng xuyên bàn.
  - Ô có quân trực tiếp tô màu theo tờ giấy: vàng là timeline dưới, xanh lá là timeline trên. Nhìn thấy ngay 3 ô màu này nối 2 ô màu kia hay chưa.
  - Có 5 quân thẳng hàng mà không thắng thì nói lý do.
  - Thắng xuyên bàn thì đèn tự bật sau khoảng một giây.
  - Bấm S tiếp thì sang cặp khác. Cặp đang có hàng thắng hoặc sắp thành được soi trước. Hết cặp thì tắt đèn, camera về chỗ cũ.
  - Lúc soi không đánh được: bấm chuột hay Esc chỉ tắt đèn. Đang xem trước một nước vẫn soi được.
- Đã thử 11 cách trình bày khác bằng mockup chơi được (vở, lớp kính, quỹ đạo, tàu điện, đèn kéo quân, tháp kính 3D, cây, tivi, bàn DJ, đường hầm, truyện tranh). Bạn chọn giữ bố cục hiện tại.

```
 X tới lượt   X: về quá khứ 0, mở rộng 1, xoay 0   O: về quá khứ 1, mở rộng 0, xoay 1

 +1                    ┌──▶ [5] ──▶ [6]◀ đánh ở đây
  0   [0] ──▶ ... ──▶ [4] ──▶ [5] ──▶ ... ──▶ [10] chờ
```

Bắt buộc có, kể cả ở bản chơi thử **[Đề xuất]**:
- Bàn phải đánh được làm nổi rõ. Bàn đang chờ bị mờ.
- Rê chuột vào bàn cũ thì hiện có về đó được không.
- Quân đánh trực tiếp và quân thừa kế trông khác nhau.
- Tự tô sáng mọi hàng mà một bên có thể hoàn thành ngay trong lượt tới, gồm cả hàng xuyên bàn. Khi hai bàn bằng số, một hàng thiếu 1 quân ở mỗi bàn cũng phải được tô. Tắt được.
- **Xem trước** mọi nước nhảy và nước dùng thẻ, trước khi xác nhận: bàn mới trông ra sao, timeline mới nằm ở đâu và kề timeline nào, còn về quá khứ được mấy lần, ai đi tiếp, và các hàng sắp thành của cả hai bên. Cách xoay không hợp lệ thì khoá và ghi lý do.
- **Vì sao hàng này chưa tính**: khi 5 quân nhìn như một hàng xuyên bàn mà không thắng, hiện lý do ngắn, ví dụ "có quân thừa kế" hoặc "O chặn ở timeline 0".
- Bàn vừa bị xoay có ký hiệu cách xoay trên mũi tên, để đối thủ hiểu vì sao quân đổi chỗ.
- **Trục x, y, z ở mỗi bàn** **[Bạn yêu cầu]**: gốc trục nằm ở góc vốn là góc trái trên của bàn đầu tiên, và xoay theo bàn. Xoay thì x và y đổi hướng. Lật thì z quay ra sau bàn, ký hiệu từ dấu chấm thành dấu chéo. Chỉ bàn đã xoay mới có trục.
- Khi thắng, camera đưa tới hàng thắng và tô sáng đủ 5 ô, kể cả khi nằm trên hai bàn.
- Nhảy và dùng thẻ cần bấm xác nhận, vì không hồi lại được. Đi lại được quân của mình tới khi đối thủ đánh quân đầu tiên **[Bạn chọn]**, vì một lượt thường chỉ có một quân và bấm nhầm rất dễ. Ván đã thắng thì không đi lại. Đấu với máy thì được, xem mục 4.

## 5. Các hướng công nghệ đã xem xét

| Hướng | Được | Mất |
|---|---|---|
| Web + Electron | Gửi link chơi thử nhanh | App nặng, Steam Overlay cần làm thêm |
| **Unity [Bạn chọn]** | Mạnh về 3D, hiệu ứng, bàn nghiêng như ảnh | Làm bản thử chậm hơn, nhiều thao tác trong Editor |
| Godot | Nhẹ, miễn phí | Chưa cài, engine mới |

Lý do chọn Unity: hợp nhất với hiệu ứng 3D và góc nhìn nghiêng.

**Ràng buộc**
- Dùng Unity 6000.6.3f1, đã cài trên máy. **[Đề xuất]**
- Bản Unity này mới có module build cho macOS và Android, chưa có Windows. Cần thêm module Windows trong Unity Hub trước khi làm bản Steam.
- Phần luật là C# thuần, không phụ thuộc UnityEngine. Nhờ vậy luật kiểm thử được riêng, và lớp Balatro sau này dùng lại được. **[Đề xuất]**
- Bộ luật và kiểm thử chạy được ngoài Unity, bằng bộ .NET SDK đi kèm Unity 6000.6.3f1. Không cần cài thêm. **[Đề xuất]**
- Mỗi ván lưu thành thiết lập ban đầu và danh sách nước đi. Chạy lại danh sách đó phải ra đúng ván cũ. Bàn đã sinh ra thì không bao giờ bị sửa. **[Đề xuất]**

## 6. Các giai đoạn

Mỗi giai đoạn có kế hoạch riêng. Chỉ sang giai đoạn sau khi giai đoạn trước đạt.

1. **Bản chơi thử**, gồm ba bước theo thứ tự:
   - **1a. Bộ luật.** Đủ luật ở mục 3, lưu và chạy lại ván. Chưa có giao diện. Đạt khi qua hết kiểm thử ở mục 7.
   - **1b. Dò lỗ hổng.** Máy đánh ngẫu nhiên để bắt lỗi luật. Máy đánh có chiến thuật: biết chặn, tìm hàng 4, tìm hàng xuyên bàn, dùng năng lượng và cả hai loại thẻ. Máy dò nước thắng chắc, tính cả nước nhảy của O. Đạt khi không còn thấy đòn thắng chắc quá sớm. Nếu thấy thì sửa luật trước khi làm giao diện.
   - **1c. Giao diện chơi thử.** Phần bắt buộc ở mục 4, hình khối đơn giản, 2 người chung máy, chạy trên macOS. Có chuyển động cho nước đi và góc nhìn, thêm sau lần chơi thử đầu tiên vì khó nhìn và khó điều khiển. Có một trang luật ngắn. Trước ván chỉnh được năng lượng và số thẻ của từng bên, để người mới chơi ván đầu không có thẻ, và để so ván có thẻ xoay với ván không có.
     - Đã làm, ngày 2026-12-24: app ở `game/`, phần quy tắc hiển thị ở `rules/Caro5D.Play`. `game/check.sh` đánh lại ba ván mẫu bằng chuột giả lập, ở nhiều cỡ cửa sổ, và so với file ván. Cách tổ chức chơi thử nằm ở `docs/playtest/huong-dan.md`.
     - Đã làm thêm, ngày 2026-12-25: ba mức máy, tờ kết quả có thành tích và "Play again", xem lại ván thua, âm thanh, 12 câu đố.
     - Chưa làm: chơi thử với người thật. Người làm chưa nghe được âm thanh, chỉ đo bằng số.
   - Cho người khác chơi thử và hỏi: ván dài bao lâu, có hiểu vì sao mình thắng hoặc thua không, có học được đòn mới không, có muốn chơi lại ngay không. Đạt khi người mới chơi trọn một ván mà không cần hỏi luật giữa chừng, và phần lớn muốn chơi lại. Chưa đạt thì sửa luật, chưa sang giai đoạn 2.
2. **Bản caro hoàn chỉnh cho Steam.** Hướng dẫn chơi, đồ họa riêng, âm thanh, cài đặt, tiếng Việt và tiếng Anh, bản Windows và macOS. Chơi từ xa qua server riêng đã có từ 2026-12-26 (`2026-12-26-online-design.md`), nên không cần Steam Remote Play Together. Xem lại ván theo cây timeline, chỉ ra nước bước ngoặt và cơ hội bị bỏ lỡ. **[Đề xuất]**
3. **Lớp Balatro.** Thiết kế riêng sau khi luật caro đã ổn.
   - Đã làm trước, ngày 2026-12-25, vì người đặt hàng thấy game thiếu chất gây nghiện: điểm trong mỗi ván đấu với máy, lượt "vượt ải" tám đối thủ, cửa hàng 16 món giữa các ván, kỷ lục và món mở khoá sau mỗi lượt. Thiết kế và số đo ở `2026-12-25-run-with-items-design.md` (viết bằng tiếng Anh). Luật thắng không đổi.
   - Chưa làm: chơi thử với người thật. Mọi con số cân bằng đều đo bằng máy đấu máy.

## 7. Kiểm thử luật

Bộ luật cần kiểm thử tự động cho ít nhất các trường hợp sau:
- Thắng một bàn: đủ 5, hơn 5, bị chặn hai đầu, có quân thừa kế.
- Thắng xuyên bàn: 3+2 và 2+3 ở cả bốn hướng. Không thắng khi chia 4+1, khi xen kẽ, khi có quân thừa kế, khi hai timeline không kề nhau.
- Quân địch chặn hàng xuyên bàn: nằm ở timeline này, ở timeline kia, và là quân thừa kế.
- Bị chặn hàng 4 rồi nhảy về đánh ô thứ 5: không thắng.
- Đòn hai bàn liên tiếp. Timeline 0: X ở (0,0) và (1,0), O ở (0,1) và (1,1). X nhảy về bàn 2, đánh (-2,0). O đáp ở (-1,0) trên timeline +1. X đánh hai bàn liền vẫn không thắng.
- Một lần nhảy tới được mọi bàn cũ của lượt mình. Không cho nhảy khi hết lượt nhảy hoặc đánh trùng ô cũ.
- Nhiều bàn cùng số nhỏ nhất: người tới lượt phải đánh hết.
- Thẻ mở rộng: không cho đánh ngay vào ô mới. Dùng kèm nước nhảy không đổi cỡ timeline cũ.
- Hàng xuyên bàn giữa hai bàn khác cỡ vẫn khớp ô.
- Thẻ xoay: cả 7 cách đều giữ nguyên các hàng trên một bàn, giữ loại quân trực tiếp và thừa kế, đúng trên bàn 7x7, 9x9 và 11x11.
- Không cho xoay khi tạo ngay hàng thắng cho mình, cho đối thủ, hoặc khi vẫn còn tới lượt mình.
- Nhảy về bàn trước lúc xoay: bàn giữ hướng cũ, ô đã đánh tính đúng vị trí trước khi xoay.
- Xoay kèm nước nhảy không đổi timeline cũ. Không cho dùng hai thẻ trong một nước.
- Timeline kín ô thì đóng. Mọi timeline đóng thì hoà, kể cả khi còn lượt nhảy.
- Bàn vừa to ra vẫn chờ tới lượt theo số bàn. Quân tiếp theo trên timeline đó là của đối thủ.
- Nước đi không hợp lệ thì trạng thái ván không đổi.
- Chạy lại danh sách nước đi ra đúng trạng thái cũ.
- Đánh ngẫu nhiên nhiều ván: luôn có nước đi khi ván chưa xong, ván luôn kết thúc, hai timeline kề nhau không bao giờ hết kề nhau, không thắng xuyên bàn ngay khi nhảy.

## 8. Để người làm tự quyết

- Cấu trúc scene, cách vẽ bàn và mũi tên, hiệu ứng chuyển cảnh.
- Cách lưu trạng thái ván bên trong bộ luật.
- Thư viện kết nối Steam.
- Phím tắt và bố cục chi tiết của màn hình.
