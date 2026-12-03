FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY proto/ ./proto/
COPY app/backend/services/UfgPay.CampusService/UfgPay.CampusService.csproj ./app/backend/services/UfgPay.CampusService/
RUN dotnet restore ./app/backend/services/UfgPay.CampusService/UfgPay.CampusService.csproj

COPY app/backend/services/UfgPay.CampusService/ ./app/backend/services/UfgPay.CampusService/
WORKDIR /src/app/backend/services/UfgPay.CampusService
RUN dotnet publish -c Release --no-restore -p:UseAppHost=false -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:5003 \
    DOTNET_EnableDiagnostics=0

USER $APP_UID
EXPOSE 5003 8080
ENTRYPOINT ["dotnet", "UfgPay.CampusService.dll"]
