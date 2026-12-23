# Bài 7 · Event-driven và Pub/Sub với RabbitMQ

Lưu Quang Lực · dtc245200349 · CNTT K23E

## Dự đoán trước khi thử

| Ca | Dự đoán |
|---|---|
| PT1 | order.created.v2 chỉ đến order.# vì phần sau order có hai từ. |
| PT2 | Hai bài vẫn được chấm. Hàng đợi thông báo có Ready = 2 khi dừng dịch vụ, sau đó về 0. |
| PT3 | Worker phát được nhưng không khớp binding. Client hết 15 giây mà không nhận kết quả. |
| PT4 | Có kiểm tra EventId thì xử lý một lần, bỏ kiểm tra thì xử lý hai lần. |
