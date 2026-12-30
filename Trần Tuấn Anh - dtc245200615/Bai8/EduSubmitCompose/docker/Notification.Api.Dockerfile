FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/EduSubmit.Contracts/EduSubmit.Contracts.csproj EduSubmit.Contracts/
COPY src/Notification.Api/Notification.Api.csproj Notification.Api/
RUN dotnet restore Notification.Api/Notification.Api.csproj
COPY src/EduSubmit.Contracts/ EduSubmit.Contracts/
COPY src/Notification.Api/ Notification.Api/
RUN dotnet publish Notification.Api/Notification.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
HEALTHCHECK --interval=5s --timeout=5s CMD ["dotnet", "Notification.Api.dll", "--health"]
ENTRYPOINT ["dotnet", "Notification.Api.dll"]
