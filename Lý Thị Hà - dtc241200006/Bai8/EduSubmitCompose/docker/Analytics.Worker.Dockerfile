# ===== Bài 8 – BT4 (cộng điểm): Dockerfile cho Analytics.Worker =====
# Chép khuôn từ Grading.Worker.Dockerfile, chỉ đổi tên project (không sửa dịch vụ cũ)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/EduSubmit.Contracts/ EduSubmit.Contracts/
COPY src/Analytics.Worker/Analytics.Worker.csproj Analytics.Worker/
RUN dotnet restore Analytics.Worker/Analytics.Worker.csproj
COPY src/Analytics.Worker/ Analytics.Worker/
RUN dotnet publish Analytics.Worker/Analytics.Worker.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Analytics.Worker.dll"]
