FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Camada otimizada de cache de pacotes NuGet e contratos Protobuf
COPY proto/ ./proto/
COPY app/backend/gateway/UfgPay.Gateway/UfgPay.Gateway.csproj ./app/backend/gateway/UfgPay.Gateway/
RUN dotnet restore ./app/backend/gateway/UfgPay.Gateway/UfgPay.Gateway.csproj

# Copia código-fonte e publica artefato enxuto
COPY app/backend/gateway/UfgPay.Gateway/ ./app/backend/gateway/UfgPay.Gateway/
WORKDIR /src/app/backend/gateway/UfgPay.Gateway
RUN dotnet publish -c Release --no-restore -p:UseAppHost=false -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:5000 \
    DOTNET_EnableDiagnostics=0

USER $APP_UID
EXPOSE 5000 8080
ENTRYPOINT ["dotnet", "UfgPay.Gateway.dll"]
