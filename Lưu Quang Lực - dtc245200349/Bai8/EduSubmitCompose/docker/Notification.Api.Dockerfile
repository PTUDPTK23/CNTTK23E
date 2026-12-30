FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/Notification.Api/Notification.Api.csproj -c Release -o /out
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
EXPOSE 8080
HEALTHCHECK --interval=5s --timeout=5s --start-period=10s --retries=8 CMD ["dotnet","Notification.Api.dll","--health"]
ENTRYPOINT ["dotnet","Notification.Api.dll"]
