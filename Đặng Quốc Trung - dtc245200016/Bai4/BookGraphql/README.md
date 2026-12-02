# BookGraphql

`Book` trong SDL ánh xạ với record `Book` của C#: tên trường GraphQL dùng
camelCase (`id`, `title`) còn thuộc tính C# dùng PascalCase (`Id`, `Title`).
`ID!` và `String!` là giá trị không null; `Int` có thể null theo SDL;
`[Book!]!` là danh sách không null và mỗi phần tử `Book` cũng không null.

SDL mô tả hợp đồng dữ liệu trong `schema.graphql`. API của bài thực hành dùng
bộ thực thi Regex tối giản và không phải một GraphQL engine đầy đủ.
