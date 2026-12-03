FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY proto/ ./proto/
COPY app/backend/services/UfgPay.WalletService/UfgPay.WalletService.csproj ./app/backend/services/UfgPay.WalletService/
RUN dotnet restore ./app/backend/services/UfgPay.WalletService/UfgPay.WalletService.csproj

COPY app/backend/services/UfgPay.WalletService/ ./app/backend/services/UfgPay.WalletService/
WORKDIR /src/app/backend/services/UfgPay.WalletService
RUN dotnet publish -c Release --no-restore -p:UseAppHost=false -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:5002 \
    DOTNET_EnableDiagnostics=0

USER $APP_UID
EXPOSE 5002 8080
ENTRYPOINT ["dotnet", "UfgPay.WalletService.dll"]
