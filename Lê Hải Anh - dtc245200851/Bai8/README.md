# Bài 8 – Vận hành với Docker Compose
Lê Hải Anh – dtc245200851

## Dự đoán trước khi chạy
- PT1: mất phản hồi sau khi lưu sẽ tạo hai task nếu thử lại không có khóa, một task nếu dùng khóa.
- PT2: khi không có worker, ba bài sẽ chờ trong RabbitMQ. Client hết hạn chờ, worker bật lại chấm theo thứ tự.
- PT3: API còn sống nhưng không gửi được job khi mất broker. Khi broker chạy lại, bài mới sẽ được chấm.
- PT4: localhost trỏ vào worker nên worker không kết nối được và thoát sau khi thử lại.
