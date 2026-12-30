# ===== Bài 8 – Dockerfile hai giai đoạn cho WebApi =====
# Build context = thư mục OpsDemo (xem compose.yaml: context: .)

# --- Giai đoạn 1 "build": image SDK (có trình biên dịch) ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Chép .csproj và tệp dùng chung TRƯỚC rồi restore: sửa code mà không thêm gói thì dùng lại được lớp cache này
COPY src/Shared/ Shared/
COPY src/WebApi/WebApi.csproj WebApi/
RUN dotnet restore WebApi/WebApi.csproj
# Chép phần code còn lại rồi publish
COPY src/WebApi/ WebApi/
RUN dotnet publish WebApi/WebApi.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# --- Giai đoạn 2 "chạy": image aspnet (chỉ có runtime, nhỏ hơn khoảng 4 lần) ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
# Image aspnet không có curl -> chương trình tự khám: "dotnet WebApi.dll --health"
HEALTHCHECK --interval=10s --timeout=5s --start-period=10s --retries=3 \
  CMD ["dotnet", "WebApi.dll", "--health"]
ENTRYPOINT ["dotnet", "WebApi.dll"]
