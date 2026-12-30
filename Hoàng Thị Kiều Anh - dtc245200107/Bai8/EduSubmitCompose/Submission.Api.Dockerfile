FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/Submission.Api/Submission.Api.csproj -c Release -o /out
FROM mcr.microsoft.com/dotnet/.0
WORKDIR /app
COPY --from=build /out .HEALTHCHECK --interval=10s --timeout=3s CMD dotnet Submission.Api.dll --health || exit 1
ENTRYPOINT ["dotnet", "Submission.Api.dll"]

