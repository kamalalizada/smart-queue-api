FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/SmartQueue.Api/SmartQueue.Api.csproj SmartQueue.Api/
RUN dotnet restore SmartQueue.Api/SmartQueue.Api.csproj
COPY src/SmartQueue.Api/ SmartQueue.Api/
RUN dotnet publish SmartQueue.Api/SmartQueue.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "SmartQueue.Api.dll"]
