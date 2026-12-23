
## PT1 - Kiem thu routing key 3 cap

### Du doan

Routing key order.created.v2 co 3 cap.
Subscriber order.* se khong nhan.
Subscriber order.# se nhan.

### Ket qua thuc te

Subscriber order.* khong nhan su kien.
Subscriber order.# nhan duoc order.created.v2.

### Giai thich

Ky tu * khop dung mot cap trong routing key.
Ky tu # khop khong hoac nhieu cap.
Vi order.created.v2 co 3 cap nen chi order.# nhan duoc.

## PT2 - Kiem tra hang doi ben

### Du doan

Khi Notification.Api dung, Worker van phat su kien.
Hang doi ben se giu su kien cho den khi Notification.Api chay lai.

### Ket qua thuc te

Khi Notification.Api dung, Worker van cham hai bai 28701 va 28702.
RabbitMQ giu hai su kien trong hang doi.
Khi bat lai Notification.Api, ca hai su kien duoc nhan thanh cong.

### Giai thich

Hang doi notification da duoc khai bao durable va bind voi exchange.
Khi Notification.Api dung, RabbitMQ van giu su kien trong hang doi.
Khi dich vu chay lai, cac su kien cho duoc xu ly.

## PT3 - Sai routing key

### Du doan

Worker phat su kien voi routing key submission.grade.
Notification.Api dang ky submission.graded nen khong nhan duoc.
May khach SignalR se het thoi gian cho 15 giay.

### Ket qua thuc te

Worker van cham submission 28701 va ghi log phat su kien.
May khach SignalR het thoi gian cho 15 giay.
Notification.Api khong nhan duoc ket qua cua bai nay.

### Giai thich

Worker phat voi routing key submission.grade.
Notification.Api dang ky submission.graded.
Hai routing key khong khop nen su kien khong vao hang doi notification.
