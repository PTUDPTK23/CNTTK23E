FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Notification.Api/Notification.Api.csproj src/Notification.Api/
COPY src/EduSubmit.Contracts/EduSubmit.Contracts.csproj src/EduSubmit.Contracts/
RUN dotnet restore src/Notification.Api/Notification.Api.csproj
COPY src/ src/
ENV DOTNET_PROCESSOR_COUNT=2
RUN dotnet publish src/Notification.Api/Notification.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
HEALTHCHECK --interval=10s --timeout=5s --start-period=15s --retries=3 CMD ["dotnet", "Notification.Api.dll", "--health"]
ENTRYPOINT ["dotnet", "Notification.Api.dll"]
