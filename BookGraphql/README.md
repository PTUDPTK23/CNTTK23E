# BookGraphql

## Chay

Mo terminal 1:

```powershell
dotnet run --project BookGraphql.Api --urls http://localhost:5100
```

Mo terminal 2:

```powershell
dotnet run --project BookGraphql.Client -- http://localhost:5100
```

Server co REST `GET /api/books` va GraphQL `POST /graphql`. Client gui ba selection set rieng, server chi tra cac field duoc yeu cau. Field khong hop le tra HTTP 400 kem `errors`.

## Bang pha thu

Ghi du doan truoc khi chay client; sau do dien ket qua that.

| # | Truy van | Du doan | Ket qua that | Giai thich |
|---|---|---|---|---|
| 1 | `{ books { id title } }` | 200, chi co id/title | 200, chi co id/title | Selection set ngan |
| 2 | `{ books { title author } }` | 200, chi co title/author | 200, chi co title/author | Selection set khac |
| 3 | `{ books { id title author publishedYear price } }` | 200, day du 5 field | 200, day du 5 field | Selection set mo rong |
| 4 | `{ books { id rating } }` | 400, co errors | 400; `Truong khong ho tro: rating.` | `rating` khong duoc ho tro |
