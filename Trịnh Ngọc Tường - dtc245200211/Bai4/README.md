# Báo cáo Thực hành Bài 4: Các kiểu API phía máy khách – REST và GraphQL

- **Sinh viên thực hiện:** Trịnh Ngọc Tường
- **Mã sinh viên:** `dtc245200211`
- **Lớp:** K23.K1.D2.2627.CNTT K23E
- **Học phần:** Phát triển ứng dụng phân tán
- **Giảng viên hướng dẫn:** TS. Dương Thu Mây

---

## 1. Cấu trúc thư mục nộp bài `Bai4`

```text
Bai4/
├── README.md                              # Báo cáo tổng hợp Bài 4 (Phần 2 & Phần 3)
├── BookGraphql/                           # Phần 2: Thực hành GraphQL cơ bản (cổng 5200)
│   ├── BookGraphql.slnx
│   ├── .gitignore
│   ├── README.md                          # Kết quả chạy, Bảng Phá thử (6 dòng), Luyện tập PI 4.2
│   ├── requests.http                      # 9 ca kiểm thử
│   ├── anh/                               # Ảnh chụp màn hình chạy thật BookGraphql
│   └── src/
│       ├── BookGraphql.Api/
│       └── BookGraphql.Client/
└── GraphqlSubmissionSystem/               # Phần 3: Áp dụng GraphQL vào EduSubmit (cổng 5000)
    ├── GraphqlSubmissionSystem.slnx
    ├── .gitignore
    ├── README.md                          # 5 câu hỏi thiết kế, Giải thích kỹ thuật, Phá thử 8 ca, BT4 SDL
    ├── requests.http                      # 14 ca kiểm thử (REST + GraphQL + BT1 maxPoints + 8 ca Phá thử)
    ├── anh/                               # Ảnh chụp màn hình chạy thật EduSubmit GraphQL
    └── src/
        ├── Submission.GraphqlApi/         # Program.cs + SimpleGraphqlExecutor.cs
        └── Submission.GraphqlClient/      # 3 truy vấn + đo byte REST vs GraphQL
```

---

## 2. Thiết kế EduSubmit GraphQL (5 câu hỏi thiết kế – Slide 52)

1. **① Trường nào?** Danh sách sinh viên: `id`, `title`, `isOpen`. Bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `maxPoints`, `submissionCount`.
2. **② Kiểu và quan hệ?** `Assignment { id, title, description, dueDate, isOpen, maxPoints, submissionCount }`; một `Assignment` có nhiều `Submission`.
3. **③ Điểm vào?** `Query.assignments` qua một điểm cuối duy nhất `POST /graphql`.
4. **④ Resolver?** 5 trường đọc trực tiếp từ thuộc tính (`id`, `title`, `description`, `isOpen`, `maxPoints`); `dueDate` định dạng `yyyy-MM-dd`; `submissionCount` tính từ `Submissions.Count`.
5. **⑤ Lỗi?** Truy vấn rỗng, sai dạng `assignments { ... }`, hoặc có trường ngoài lược đồ hỗ trợ -> `400 Bad Request` kèm `{ "data": null, "errors": [...] }`. Hợp lệ -> `200 OK` kèm `{ "data": ..., "errors": null }`.

---

## 3. Giải thích kỹ thuật (Tiêu chí 3)

- **Vì sao dùng `Dictionary<string, object?>` ở máy chủ?** Để chỉ đưa vào kết quả đúng các khóa được máy khách hỏi trong `requestedFields`, tránh trả dư các trường khác (hoặc khóa có giá trị `null`), giải quyết triệt để *over-fetching*.
- **Vì sao dùng `JsonElement?` ở máy khách?** Vì hình dạng JSON trả về thay đổi theo từng truy vấn nên không thể dùng một DTO cố định; `JsonElement?` cho phép đọc động dữ liệu sau khi kiểm tra mã trạng thái HTTP và `Errors`.
- **REST hay GraphQL cho EduSubmit?** Kết hợp cả hai: dùng **REST** cho các thao tác cốt lõi (tạo, nộp bài, đọc trạng thái một lượt nộp) và dùng **GraphQL** cho các màn hình tổng hợp/chọn trường (giúp phản hồi màn hình danh sách giảm từ **624 byte** xuống **189 byte**, nhẹ hơn **69.7%**).

---

## 4. Báo cáo chi tiết từng phần

- **Phần 2 – `BookGraphql`:** Xem chi tiết tại [BookGraphql/README.md](BookGraphql/README.md) (gồm kết quả chạy 3 truy vấn, Bảng Phá thử 6 dòng, Luyện tập PI 4.2 viết 3 truy vấn A, B, C và 9 ca `requests.http`).
- **Phần 3 – `GraphqlSubmissionSystem`:** Xem chi tiết tại [GraphqlSubmissionSystem/README.md](GraphqlSubmissionSystem/README.md) (gồm 5 câu hỏi thiết kế, Giải thích kỹ thuật, kết quả chạy 3 truy vấn + đo byte, Bảng Phá thử 8 ca, BT1 `maxPoints`, BT4 SDL và 14 ca `requests.http`).
