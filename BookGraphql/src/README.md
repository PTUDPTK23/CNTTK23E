@baseUrl = http://localhost:5200

### 1. Kiem tra thong tin dich vu
GET {{baseUrl}}/

### 2. Truy van rut gon (id, title)
POST {{baseUrl}}/graphql
Content-Type: application/json

{
  "query": "query { books { id title } }"
}

### 3. Truy van day du cac truong
POST {{baseUrl}}/graphql
Content-Type: application/json

{
  "query": "query { books { id title author year genre } }"
}

### 4. Truy van loi: truong price khong ho tro
POST {{baseUrl}}/graphql
Content-Type: application/json

{
  "query": "query { books { id price } }"
}

### 5. Truy van loi: truy van rong
POST {{baseUrl}}/graphql
Content-Type: application/json

{
  "query": ""
}

### 6. Truy van loi: sai dinh dang books {}
POST {{baseUrl}}/graphql
Content-Type: application/json

{
  "query": "query { book(id: 1) { title } }"
}