# Bai4 - GraphqlSubmissionSystem

> Hai bai thuc hanh: `BookGraphql` va `EduSubmit`. Moi ung dung co API, HttpClient va bang pha thu voi du doan ghi truoc khi chay.

## Thiet ke

1. Man hinh sinh vien can `id`, `title`, `isOpen`. Bang dieu khien giang vien can `id`, `title`, `dueDate`, `submissionCount` va `maxPoints`.
2. Kieu `Assignment` gom cac truong tren va co mot danh sach `Submission`; mot bai tap co nhieu luot nop.
3. Diem vao la `Query.assignments`; truy van duoc gui bang `POST /graphql`.
4. `ShapeAssignment` doc cac truong co san; `dueDate` duoc dinh dang `yyyy-MM-dd`, `submissionCount` la `Submissions.Count`, `maxPoints` duoc doc tu du lieu mau.
5. Truy van rong, sai dang hoac chua ho tro truong tra `400` va `errors`; truy van hop le tra `200` va `data`.

## Chay

BookGraphql, mo hai terminal:

```powershell
dotnet run --project BookGraphql/BookGraphql.Api --urls http://localhost:5100
dotnet run --project BookGraphql/BookGraphql.Client -- http://localhost:5100
```

EduSubmit, mo hai terminal khac:

```powershell
dotnet run --project EduSubmit/Submission.GraphqlApi --urls http://localhost:5000
dotnet run --project EduSubmit/Submission.GraphqlClient -- http://localhost:5000
```

REST:

```text
GET /api/assignments
```

GraphQL:

```text
POST /graphql
Content-Type: application/json
```

## Vi sao dung Dictionary va JsonElement

`Dictionary<string, object?>` giup chi giu cac khoa duoc yeu cau trong truy van; vi vay hinh dang JSON thay doi theo may khach ma khong can tao DTO rieng cho tung man hinh.
May khach dung `JsonElement` voi `GraphqlResponse` vi phan `data` khong co cung mot cau truc co dinh va duoc doc dong theo hinh dang truy van.

## Lua chon REST hay GraphQL

EduSubmit giu REST cho cac thao tac tao bai tap, nop bai va doc mot tai nguyen vi hop dong on dinh va de bo nho dem. GraphQL duoc dung cho cac man hinh tong hop/hien thi nhieu to hop truong, vi giam truy xuat thua va giam so luot goi.

## Bang pha thu

| Thao tac | Du doan | Ket qua that | Giai thich |
|---|---|---|---|
| `{ assignments { Title } }` | 400 | 400, truong khong ho tro | Ten truong GraphQL phan biet hoa thuong |
| `{ assignments { title submissions { status } } }` | 400 | 400, truy van can co dang | May chu hoc tap chua ho tro truy van long |
| `{ assignment(id: 1) { title } }` | 400 | 400, truy van can co dang | May chu hien tai chua ho tro argument |
| `{ assignments { id id title } }` | 200, id mot lan | 200, id mot lan | `Distinct` loai bo truong lap |
| POST khong co Content-Type | 415 | 415 | ASP.NET Core can `application/json` |

## EduSubmit: 8 ca pha thu

Ghi cot du doan truoc khi gui tung truy van. Ket qua that can ghi lai sau khi chay client.

| # | Ca pha thu | Du doan | Ket qua that | Giai thich |
|---|---|---|---|---|
| 1 | `{ assignments { id title isOpen } }` | 200 + data | 200 + data | Truy van hop le cho man hinh sinh vien |
| 2 | `{ assignments { id title dueDate submissionCount maxPoints } }` | 200 + data | 200 + data; counts 2, 1, 0 | Resolver tinh submissionCount tu danh sach Submissions |
| 3 | `{ assignments { id score } }` | 400 + errors | 400; `Truong khong ho tro: score.` | `score` khong nam trong schema |
| 4 | Truy van rong | 400 + errors | 400; `Truy van GraphQL khong duoc rong.` | Khong co selection set |
| 5 | `{ assignments { Title } }` | 400 + errors | 400; `Truong khong ho tro: Title.` | Ten field GraphQL phan biet hoa thuong |
| 6 | `{ assignments { title submissions { status } } }` | 400 + errors | 400; truy van khong dung dang | Chua ho tro selection long |
| 7 | `{ assignment(id: 1) { title } }` | 400 + errors | 400; truy van khong dung dang | Chua ho tro root field/argument nay |
| 8 | POST khong co `Content-Type: application/json` | 415 | 415 | Kieu noi dung request khong duoc ho tro |

## BookGraphql: 4 ca pha thu

| # | Ca pha thu | Du doan | Ket qua that | Giai thich |
|---|---|---|---|---|
| 1 | Truy van sach voi `id title` | 200 + data | | Danh sach chi tra field duoc yeu cau |
| 2 | Truy van sach voi `title author` | 200 + data | | Selection set khac cho man hinh thu hai |
| 3 | Truy van sach voi `id title author` | 200 + data | | Selection set thu ba |
| 4 | Yeu cau field khong ton tai | 400 + errors | | Server tu choi field ngoai schema |

## Chup minh chung tung buoc

1. Chay API BookGraphql trong terminal 1. Dung `Win+Shift+S` chup dong `Now listening on http://localhost:5100`, luu `01-book-api.png`.
2. Chay client BookGraphql trong terminal 2. Chup ba JSON va dong loi `HTTP 400`, luu `02-book-client.png`.
3. Chay API EduSubmit trong terminal 3. Chup dong `Now listening on http://localhost:5000`, luu `03-edusubmit-api.png`.
4. Chay client EduSubmit trong terminal 4. Chup hai JSON hop le, `HTTP 400`, va cac dong pha thu `400/415`, luu `04-edusubmit-client.png`.
5. Chup hai bang pha thu sau khi da dien cot ket qua that; du doan phai duoc ghi truoc khi chay.
