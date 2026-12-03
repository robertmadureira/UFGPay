FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY proto/ ./proto/
COPY app/backend/services/UfgPay.UserService/UfgPay.UserService.csproj ./app/backend/services/UfgPay.UserService/
RUN dotnet restore ./app/backend/services/UfgPay.UserService/UfgPay.UserService.csproj

COPY app/backend/services/UfgPay.UserService/ ./app/backend/services/UfgPay.UserService/
WORKDIR /src/app/backend/services/UfgPay.UserService
RUN dotnet publish -c Release --no-restore -p:UseAppHost=false -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:5001 \
    DOTNET_EnableDiagnostics=0

USER $APP_UID
EXPOSE 5001 8080
ENTRYPOINT ["dotnet", "UfgPay.UserService.dll"]
