# BookGraphql — Bài 4: GraphQL Server & HttpClient

- **Sinh viên:** Lường Thị Giang
- **Mã sinh viên:** DTC245200988
- **Lớp:** CNTTK23E

## 1. Tổng quan & Kiến trúc

Dự án gồm hai tiến trình độc lập giao tiếp qua điểm cuối duy nhất `POST /graphql`:

- **Máy chủ (`src/BookGraphql.Api`)**: Lắng nghe tại `http://localhost:5200`, kiểm tra truy vấn 4 nấc, lọc trường theo yêu cầu (`ShapeBook`), và trả về cấu trúc `GraphqlResponse` gồm `data` hoặc `errors` (đặt `[JsonIgnore]` cho `HasErrors` để JSON chuẩn hơn).
- **Máy khách (`src/BookGraphql.Client`)**: Gửi truy vấn bằng `HttpClient.PostAsJsonAsync("/graphql", ...)`, kiểm tra mã trạng thái và `errors` trước khi đọc `data` bằng `JsonElement` theo từng truy vấn.
- **Tệp kiểm thử (`requests.http`)**: Chứa các kịch bản kiểm thử các ca truy vấn hợp lệ, lỗi trường, truy vấn rỗng, sai phân biệt hoa/thường và sai phương thức HTTP.

## 2. Các bước thực hiện (B1 – B8)

### B1. Khởi tạo cấu trúc dự án `BookGraphql`

![Bước 1]![alt text](image.png)

### B2. Xây dựng mô hình dữ liệu & `GraphqlResponse`

![Bước 2]![alt text](image-1.png)

### B3. Cài đặt điểm cuối `POST /graphql` và kiểm tra truy vấn trên Server

![Bước 3]![alt text](image-2.png)

### B4. Xây dựng `BookGraphql.Client` gửi truy vấn và đọc `JsonElement`

![Bước 4]![alt text](image-3.png)

### B5. Khởi chạy máy chủ (`src/BookGraphql.Api`)

![Bước 5]![alt text](image-4.png)

### B6. Chạy máy khách (`src/BookGraphql.Client`) với các truy vấn

![Bước 6]![alt text](image-5.png)

### B7. Kiểm thử trường hợp lỗi & các ca phá thử

![Bước 7]![alt text](image-7.png)
7.2 ![alt text](image-8.png)
7.3 ![alt text](image-9.png)
7.4 ![alt text](image-10.png)
7.5 ![alt text](image-11.png)

### B8. Hoàn thiện tài liệu `README.md`, commit & đẩy code

![Bước 8] ![alt text](image-12.png)

## 3. Cách chạy hai tiến trình

- **Terminal 1 (Máy chủ)**:
  ```powershell
  dotnet run --project src/BookGraphql.Api --urls http://localhost:5200
  ```
