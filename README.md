# 🏛️ UFG Pay — Sistema Distribuído de Pagamentos Acadêmicos (GCP Serverless)

Sistema distribuído de carteira digital, extrato financeiro e pagamentos acadêmicos para a **Universidade Federal de Goiás (UFG)**, integrando Restaurante Universitário (RU Samambaia e Colemar), reprografia (Xerox), lanchonetes e taxas da biblioteca.


Na **Parte 3**, toda a infraestrutura foi migrada para **100% Serviços Gerenciados no Google Cloud Platform (GCP)** — **zero instâncias de VM no Compute Engine** — com contêineres *multi-stage* publicados no **Google Artifact Registry**, execução *serverless* no **Google Cloud Run** com **HTTPS automático** e **escala `0 → 1` (*scale-to-zero*)**, persistência real no **Cloud SQL PostgreSQL 17**, cache distribuído no **Cloud Memorystore for Redis** e tolerância a falhas comprovável ao vivo (**Retries gRPC**, **Degradação Graciosa**, **Saga de Estorno Inter-Serviços** e **Chaos Mode**).

---

## 🌐 Endpoints Públicos HTTPS (Google Cloud Run — `southamerica-east1`)

| Componente | Serviço no Cloud Run | Protocolo | URL Pública HTTPS |
| :--- | :--- | :--- | :--- |
| **Frontend Web (SPA)** | `ufgpay-prod-frontend` | Angular 19 / HTTPS | https://ufgpay-prod-frontend-252322969692.southamerica-east1.run.app |
| **API Gateway / Swagger** | `ufgpay-prod-gateway` | REST BFF / HTTPS | https://ufgpay-prod-gateway-252322969692.southamerica-east1.run.app |
| **UserService** | `ufgpay-prod-user-service` | gRPC HTTP/2 (`h2c`) | https://ufgpay-prod-user-service-252322969692.southamerica-east1.run.app |
| **WalletService** | `ufgpay-prod-wallet-service` | gRPC HTTP/2 (`h2c`) | https://ufgpay-prod-wallet-service-252322969692.southamerica-east1.run.app |
| **CampusService** | `ufgpay-prod-campus-service` | gRPC HTTP/2 (`h2c`) | https://ufgpay-prod-campus-service-252322969692.southamerica-east1.run.app |

> **Escala automática (`0 → 1`):** todos os 5 serviços desligam automaticamente quando ociosos (`min_instance_count = 0`) e iniciam sob demanda na primeira requisição (`max_instance_count = 1`).

---

## 📐 Arquitetura em Serviços Gerenciados (GCP)

```mermaid
flowchart TD
    Browser["Navegador Web (HTTPS)\nAluno / Servidor"]

    subgraph GCP["Google Cloud Platform (southamerica-east1 • 0 VMs Compute Engine)"]
        AR["Google Artifact Registry\n5 Imagens Docker Otimizadas"]
        SM["Google Secret Manager\nJWT • Senhas • Connection Strings"]

        subgraph CloudRun["Google Cloud Run (Serverless • Escala 0 → 1 • HTTPS Automático)"]
            Front["ufgpay-prod-frontend\n(Angular 19 + Nginx)\nExtrato • PIX • Catálogo • Chaos UI"]
            GW["ufgpay-prod-gateway\n(ASP.NET Core .NET 9 BFF)\nJWT • FluentValidation • Retries • Swagger"]
            UserSvc["ufgpay-prod-user-service\n(.NET 9 gRPC HTTP/2)\nIdentidade & BCrypt"]
            WalletSvc["ufgpay-prod-wallet-service\n(.NET 9 gRPC HTTP/2)\nCarteira, PIX, Extrato & Estorno"]
            CampusSvc["ufgpay-prod-campus-service\n(.NET 9 gRPC HTTP/2)\nPreço Oficial & Saga Vouchers"]
            DbJob["ufgpay-prod-db-init-job\n(Cloud Run Job)\nMigrations & Seed SQL"]
        end

        subgraph VPC["Rede VPC Privada (Direct VPC Egress)"]
            Redis[("Cloud Memorystore Redis 7.2\nCache Catálogo (30m) • Saldo (60s)\nExtrato (30s) • Fallback")]
            SQL[("Cloud SQL PostgreSQL 17\n• ufg_user_db\n• ufg_wallet_db\n• ufg_campus_db")]
        end
    end

    Browser -->|"HTTPS"| Front
    Front -->|"HTTPS REST / JWT"| GW
    GW <-->|"Cache-Aside / Fallback"| Redis
    GW -->|"gRPC TLS + Retry (3x)"| UserSvc
    GW -->|"gRPC TLS + Retry (3x)"| WalletSvc
    GW -->|"gRPC TLS + Retry (3x)"| CampusSvc
    CampusSvc ==>|"gRPC Inter-Serviços\n(DebitBalance & RefundBalance)"| WalletSvc

    UserSvc -->|"EF Core + Retry"| SQL
    WalletSvc -->|"EF Core + Retry"| SQL
    CampusSvc -->|"EF Core + Retry"| SQL
    DbJob -->|"SQL Init & Seed"| SQL
    AR -.-> CloudRun
    SM -.-> CloudRun
```

---

## 🛠️ Tecnologias, Containerização e Persistência

- **Frontend:** Angular 19 (*Standalone Components*, *Signals*, RxJS), TypeScript, SCSS e **Nginx 1.27 Alpine** com injeção dinâmica da variável `API_GATEWAY_URL` em `/env.js` no boot do contêiner.
- **API Gateway / BFF:** ASP.NET Core (.NET 9), `JwtBearer`, `FluentValidation`, `StackExchange.Redis`, Swagger/OpenAPI e logs estruturados no **Cloud Logging**.
- **Microsserviços Backend:** 3 serviços independentes em ASP.NET Core gRPC (.NET 9 + Protocol Buffers `proto3`), Entity Framework Core 9 e **BCrypt (`workFactor: 11`)** para *hashing* irreversível de senhas com *salt* único.
- **Dockerfiles Multi-Stage Otimizados:** `.dockerignore` na raiz e no frontend, cache separado de camadas (`dotnet restore` / `npm ci`), runtime mínimo (`aspnet:9.0` e `nginx:1.27-alpine`), execução não-root (`USER $APP_UID`) e adaptação automática à porta `PORT` do Cloud Run.
- **Persistência Real (*Database-per-Service* no Cloud SQL PostgreSQL 17):**
  - `ufg_user_db`: tabela `usuarios` (`matricula` e `email` únicos, `senha_hash` BCrypt).
  - `ufg_wallet_db`: tabelas `contas` (`saldo_centavos BIGINT CHECK >= 0`, sem ponto flutuante) e `transacoes` (histórico *append-only* com `DEPOSITO_PIX`, `DEBITO_CONSUMO` e `ESTORNO`).
  - `ufg_campus_db`: tabelas `estabelecimentos`, `servicos_campus` (preços oficiais) e `pedidos_consumo` (`codigo_voucher` único).
- **Infraestrutura como Código & CI/CD:** Terraform em `infra/` (`cloud_run.tf`, `database.tf`, `redis.tf`, `networking.tf`, `artifact_registry.tf`, `secrets.tf`) e pipeline automatizada em `.github/workflows/deploy-prod.yml`.

---

## 🛡️ Resiliência, Tolerância a Falhas e Chaos Mode

1. **Retries Automáticos + Timeouts:** clientes gRPC no Gateway e na comunicação `CampusService → WalletService` executam até **3 tentativas automáticas** com *Exponential Backoff* (`0,4 s → 0,8 s → 1,6 s`) para `Unavailable` e `DeadlineExceeded`, registrados em log para auditoria no **Cloud Logging**. No acesso ao PostgreSQL, o EF Core utiliza `EnableRetryOnFailure`.
2. **Degradação Graciosa via Redis:** com `AbortOnConnectFail = false`, se o `CampusService` cair, o catálogo do RU permanece acessível via cache (`X-Cache: STALE-FALLBACK`), enquanto operações transacionais retornam **`HTTP 503 Service Unavailable`** padronizado.
3. **Preço Oficial no Domínio & Saga Compensatória Inter-Serviços:** no checkout (`POST /api/v1/campus/checkout`), o cliente envia apenas o `servicoId`. O `CampusService` consulta o preço oficial no `ufg_campus_db`, debita via gRPC no `WalletService` e, diante de qualquer erro ao gerar o voucher, dispara automaticamente **`WalletService.RefundBalance`** via gRPC, registrando um **`ESTORNO`** visível na tela de **Extrato (`/extrato`)**.
4. **Simulador de Resiliência (*Chaos Mode*):** botão flutuante na interface web conectado a `POST /api/v1/chaos` $\rightarrow$ RPC `SetChaosState` nos microsserviços, permitindo testar ao vivo:
   - **Derrubar `CampusService`** (queda total `Unavailable` $\rightarrow$ fallback Redis + 3 retries + HTTP 503);
   - **Derrubar `WalletService`** (queda total `Unavailable` $\rightarrow$ cache de saldo 60s + 3 retries + HTTP 503 sem emitir voucher);
   - **Falha Pós-Débito (Saga)** (serviços no ar, erro forçado após débito $\rightarrow$ estorno automático `ESTORNO` gravado no banco e exibido no Extrato).

---

## 📁 Estrutura do Repositório

```text
UFGPay/
├── .github/workflows/deploy-prod.yml   # CI/CD: Build 5 imagens -> Artifact Registry -> Terraform -> DB Job
├── proto/                              # Contratos gRPC (.proto): user, wallet (incl. Refund/Statement) e campus
├── app/
│   ├── backend/
│   │   ├── gateway/UfgPay.Gateway/     # API Gateway REST/BFF, Retries gRPC, Redis Cache, ChaosController, Dockerfile
│   │   └── services/
│   │       ├── UfgPay.UserService/     # gRPC Identidade, BCrypt, Migrations, Dockerfile
│   │       ├── UfgPay.WalletService/   # gRPC Carteira, PIX, Extrato, Estorno, Migrations, Dockerfile
│   │       └── UfgPay.CampusService/   # gRPC Catálogo, Cliente gRPC Wallet, Saga, SeedData, Dockerfile
│   └── frontend/ufg-pay-web/           # SPA Angular 19 (Dashboard, PIX, Campus, Extrato, Chaos Panel), Nginx, Dockerfile
├── infra/                              # Terraform IaC (Cloud Run 0..1, Cloud SQL, Memorystore Redis, VPC, Secrets)
├── docs/
│   ├── apresentacao.html               # Slides interativos com timer 15min, links GCP e queries SQL/Logging
│   └── Relatorio_Tecnico_UFGPay_final.pdf
├── docker-compose.yml                  # Ambiente local completo
├── .dockerignore                       # Otimização do contexto de build Docker
└── .gitignore                          # Exclusão de artefatos bin/obj/dist/tfstate
```

---

## 📡 Principais Endpoints REST (API Gateway)

- **Autenticação (`/api/v1/auth`):**
  - `POST /api/v1/auth/register` — Cadastra usuário com BCrypt e inicializa carteira (`201 Created`).
  - `POST /api/v1/auth/login` — Autentica matrícula/senha e retorna JWT (`200 OK` / `401 Unauthorized`).
- **Carteira & Extrato (`/api/v1/wallet` — Requer Bearer Token):**
  - `GET /api/v1/wallet/balance` — Consulta saldo atual (cache Redis 60 s).
  - `GET /api/v1/wallet/statement` — Retorna extrato completo com totais de depósitos, gastos e estornos.
  - `POST /api/v1/wallet/topup-pix` — Realiza recarga PIX e invalida caches de saldo e extrato.
- **Catálogo & Checkout (`/api/v1/campus`):**
  - `GET /api/v1/campus/services` — Lista cardápio do RU e serviços (Cache-Aside 30 min + Fallback Redis).
  - `POST /api/v1/campus/checkout` — *(Requer Bearer Token)* Checkout seguro com preço oficial e Saga gRPC (`201` / `400` / `503`).
- **Simulador de Resiliência (`/api/v1/chaos`):**
  - `GET /api/v1/chaos`, `POST /api/v1/chaos`, `POST /api/v1/chaos/reset` — Controle em tempo real das flags de falha.

---

## 🚀 Como Executar Localmente e Implantar no GCP

### Execução Local (Docker Compose)
```bash
docker compose up -d --build
```
- **Frontend Angular:** `http://localhost:4200`
- **API Gateway (Swagger):** `http://localhost:5050`

### Implantação 100% Gerenciada no Google Cloud Platform
- **Guia de Infraestrutura e Chaves GCP:** [infra/README.md](infra/README.md)
- **Slides Interativos da Apresentação:** [docs/apresentacao.html](docs/apresentacao.html)
