# Bài 8 · Vận hành Docker Compose
Lưu Quang Lực · dtc245200349 · CNTT K23E

## Dự đoán trước khi chạy
| Ca | Dự đoán |
|---|---|
| PT1a | Phản hồi bị mất sau khi tạo task. Thử lại không khóa sẽ tạo hai task cho một job. |
| PT1b | Cùng khóa sẽ trả lại task đã tạo, chỉ có một task cho job này. |
| PT2 | Worker dừng, client hết thời gian chờ. Ba bài sẽ chờ trong queue rồi được chấm khi worker trở lại. |
| PT3 | Không gửi được bài mới khi broker dừng dù API còn sống. Sau khi broker trở lại, bài mới có thể được chấm. |
| PT4 | Worker trỏ tới chính nó nên kết nối thất bại. Dùng lại tên rabbitmq sẽ khôi phục kết nối. |
