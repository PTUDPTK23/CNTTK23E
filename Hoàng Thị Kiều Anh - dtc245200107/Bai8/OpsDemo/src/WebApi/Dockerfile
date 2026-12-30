FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/WebApi/WebApi.csproj -c Release -o /out
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
HEALTHCHECK --interval=10s --timeout=3s CMD dotnet WebApi.dll --health || exit 1
ENTRYPOINT ["dotnet","WebApi.dll"]
