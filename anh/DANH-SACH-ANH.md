# Đối chiếu ảnh thực tế

Đã xem từng ảnh trước khi đặt tên; giữ nguyên nội dung ảnh, không chỉnh sửa.

| Tên | Nội dung | Đánh giá |
|---|---|---|
| B1.png | Lệnh Docker và hostname rmq-dtc245200682 | Dùng được |
| B2.png | order.* nhận 3, user.* nhận 2, # nhận 5, có order.shipped | Dùng được, bản cuối |
| B3.png | demo.events bind #, order.*, user.* | Dùng được |
| B4.png | Bài 68201, client nhận SignalR score 8 | Dùng được |
| B5.png | Hai kết nối worker/noti, hostname đúng MSSV | Dùng được |
| B6.png | Ca GET notifications, 200 Graded, bài 68202, score 8 | Dùng được |
| B7.png | Analytics nhận received/graded cho bài 68215 | Dùng được |
| PT1.png | order.# nhận key ba cấp, order.* không nhận | Dùng được |
| PT2a.png | Noti dừng, worker chấm 68212/68213, Ready 2 | Cần bổ sung ảnh hiện Consumers=0 |
| PT2b.png | Noti nhận lại 68212/68213, Ready 0 | Dùng được |
| PT3.png | Key sai submission.grade, bài 68214 timeout | Có kết quả; thiếu vùng code theo bố cục PDF |
| PT4a.png | EVT-0682-712ad7 nhận một, bỏ qua trùng | Dùng được; có thông báo nổi không che kết quả |
| PT4b.png | EVT-0682-66a01f nhận hai lần khi tắt chống trùng | Dùng được |
| B2-cu.png | Bản trước dùng order.cancelled | Giữ lịch sử, không dùng làm B2 cuối |
| P3-tao-exchange.png | Exchange topic durable được tạo | Minh chứng bổ sung |

PT3/PT4 dùng cấu hình runtime để đổi hành vi, không sửa/comment source như thao tác
trong PDF. README đã ghi rõ khác biệt; ảnh không chứng minh đã sửa source.
