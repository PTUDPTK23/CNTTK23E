# Phần sinh viên cần tự làm

## 1. Ảnh kết quả BookGraphql

Đã nhận và xem **3 ảnh trong cuộc trò chuyện**: ảnh 1 danh sách id/title và HTTP 200 (240 byte), ảnh 2 dữ liệu đủ 5 trường HTTP 200 (533 byte), ảnh 3 lỗi price HTTP 400 (105 byte), client trở về dấu nhắc bình thường. Đây là ảnh đúng bài, không cần chụp lại.

**Còn cần lưu tệp vào workspace** để chèn README và đưa vào Git. Ảnh hiển thị trong chat chưa tự trở thành file ở D:\ptudpt\bai4. Lưu hoặc kéo thả 3 ảnh gốc vào:

```text
D:\ptudpt\bai4\BookGraphql\anh\book-rut-gon.png
D:\ptudpt\bai4\BookGraphql\anh\book-day-du.png
D:\ptudpt\bai4\BookGraphql\anh\book-loi-price.png
```

Cách làm: mở File Explorer, dán đường dẫn `D:\ptudpt\bai4\BookGraphql\anh` vào thanh địa chỉ; tải/lưu từng ảnh từ cuộc trò chuyện vào thư mục đó và đổi tên như trên. Nếu ảnh gốc ở thư mục Screenshots, sao chép từ đó. Giữ ảnh gốc, không chỉ đổi đuôi JPG thành PNG; ảnh JPG vẫn dùng được nếu báo đúng tên tệp.

Nếu cần chạy lại, mở hai terminal VS Code:

```powershell
# Terminal 1
cd D:\ptudpt\bai4
dotnet run --project BookGraphql/src/BookGraphql.Api --no-launch-profile --urls http://localhost:5200
# Terminal 2, giữ terminal 1 đang chạy
cd D:\ptudpt\bai4
dotnet run --project BookGraphql/src/BookGraphql.Client -- http://localhost:5200
```

Chụp rõ lệnh, khối gọn, khối đủ trường và lỗi price. Các ảnh đã gửi đáp ứng nội dung này.

## 2. PI 4.2: tự viết tay A, B, C

**Cập nhật:** đã nhận ảnh trang giấy có đủ A/B/C trong chat. Trước khi lưu bản cuối, kiểm tra dòng JSON câu B phải là `{"variables":{"id":"3"}}` (khóa `id` không có `$`) và câu A dùng `"Web"` với W hoa. Chưa có tệp ảnh trong thư mục exercises/anh.

Quy định mới yêu cầu **viết tay**, nên file code hoặc ảnh chụp màn hình đáp án không thay thế được. Viết họ tên **Đàm Văn Việt**, MSSV **dtc245200682**, tiêu đề “Bài 4 – PI 4.2”, rồi viết:

```graphql
# A: kệ sách Web, chỉ lấy tên
query {
  books(genre: "Web") { title }
}

# B: chi tiết theo ID do người dùng nhập
query ChiTiet($id: ID!) {
  book(id: $id) { title author year }
}
```

Dưới câu B ghi riêng phần JSON gửi biến: `{"variables":{"id":"3"}}`. Nếu trình bày đầy đủ request, thêm query và operationName="ChiTiet"; giá trị biến không nối vào chuỗi query.

```graphql
# C: thêm sách và chỉ nhận id, title
mutation {
  addBook(
    title: "Clean Architecture",
    author: "Robert C. Martin"
  ) { id title }
}
```

Chú ý dấu `$`, dấu `!`, ngoặc kép ở chuỗi, đủ ngoặc `{}` và `()`. Đây là bài thiết kế theo schema mở rộng trang 47; **không cần chạy** ba truy vấn này với API BookGraphql cơ bản.

Chụp thẳng, đủ sáng, đọc rõ toàn trang; lưu ảnh gốc vào `D:\ptudpt\bai4\exercises\anh\pi42-viet-tay.jpg` (PNG cũng được), rồi báo tên file. Nếu phải viết hai trang thì lưu hai ảnh. Không tạo ảnh giả chữ viết tay.

## 3. EduSubmit: có thể bổ sung ảnh chạy để minh chứng

Phần này đã có log máy chủ, máy khách và bảng phá thử 8 ca. Ảnh bổ sung có thể chụp bằng hai terminal:

```powershell
# Terminal máy chủ
cd D:\ptudpt\bai4
dotnet run --project EduSubmit/src/Submission.GraphqlApi --no-launch-profile --urls http://localhost:5000
# Terminal máy khách khác
cd D:\ptudpt\bai4
dotnet run --project EduSubmit/src/Submission.GraphqlClient -- http://localhost:5000
```

Nội dung nên thấy: danh sách SV, dashboard GV có count 2/1/0, lỗi score 400, dòng so sánh REST 639 và GraphQL 189 byte. Kéo terminal đến từng đoạn và chụp, không cần sửa code. Lưu vào `EduSubmit/anh/` nếu có.

## 4. Khi xong

Báo đã lưu ảnh và đường dẫn; phần chèn ảnh, cập nhật README, kiểm tra Git, chuẩn bị/push nhánh và một PR sẽ do trợ lý tiếp tục thực hiện. Chưa cần tự tạo PR riêng, tránh mở trùng PR. Mốc giờ: Book trước 12h, Edu trước 21h theo ảnh quy định; ảnh quy định không ghi ngày.
