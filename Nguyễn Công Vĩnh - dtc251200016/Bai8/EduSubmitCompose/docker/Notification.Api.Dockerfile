# ===== Bài 8 – Dockerfile hai giai đoạn cho Notification.Api =====
# Build context = thư mục EduSubmitCompose (compose.yaml: context: .)

# --- Giai đoạn 1 "build": SDK đầy đủ để restore + biên dịch + publish ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Hợp đồng dùng chung + .csproj trước -> lớp restore được dùng lại khi chỉ sửa code
COPY src/EduSubmit.Contracts/ EduSubmit.Contracts/
COPY src/Notification.Api/Notification.Api.csproj Notification.Api/
RUN dotnet restore Notification.Api/Notification.Api.csproj
COPY src/Notification.Api/ Notification.Api/
RUN dotnet publish Notification.Api/Notification.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# --- Giai đoạn 2 "chạy": chỉ runtime ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
# Không có curl trong image -> chương trình tự khám sức khỏe bằng "--health"
HEALTHCHECK --interval=10s --timeout=5s --start-period=15s --retries=3 \
  CMD ["dotnet", "Notification.Api.dll", "--health"]
ENTRYPOINT ["dotnet", "Notification.Api.dll"]
