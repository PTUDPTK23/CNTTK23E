# ===== Bài 8 – Dockerfile hai giai đoạn cho Submission.RealtimeClient =====
# Build context = thư mục EduSubmitCompose (compose.yaml: context: .)

# --- Giai đoạn 1 "build": SDK đầy đủ để restore + biên dịch + publish ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Hợp đồng dùng chung + .csproj trước -> lớp restore được dùng lại khi chỉ sửa code
COPY src/EduSubmit.Contracts/ EduSubmit.Contracts/
COPY src/Submission.RealtimeClient/Submission.RealtimeClient.csproj Submission.RealtimeClient/
RUN dotnet restore Submission.RealtimeClient/Submission.RealtimeClient.csproj
COPY src/Submission.RealtimeClient/ Submission.RealtimeClient/
RUN dotnet publish Submission.RealtimeClient/Submission.RealtimeClient.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# --- Giai đoạn 2 "chạy": chỉ runtime ---
FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Submission.RealtimeClient.dll"]
