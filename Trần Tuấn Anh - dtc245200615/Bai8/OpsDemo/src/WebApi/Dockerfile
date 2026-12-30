FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Shared/ Shared/
COPY src/WebApi/ WebApi/
RUN dotnet publish WebApi/WebApi.csproj -c Release -o /app
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
HEALTHCHECK --interval=5s --timeout=5s CMD ["dotnet", "WebApi.dll", "--health"]
ENTRYPOINT ["dotnet", "WebApi.dll"]
