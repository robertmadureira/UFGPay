# 🏛️ UFG Pay - Sistema Distribuído de Pagamentos Acadêmicos (100% Cloud-Native GCP)

Sistema distribuído de carteira digital, extrato financeiro e pagamentos acadêmicos para a **Universidade Federal de Goiás (UFG)**, integrando Restaurante Universitário (RU Samambaia e Colemar), reprografia (Xerox), lanchonetes e taxas acadêmicas.

Na **Parte 3**, a arquitetura atinge maturidade operacional completa: **zero VMs clássicas no Compute Engine**, contêineres otimizados publicados no **Google Artifact Registry**, execução serverless no **Google Cloud Run** com **HTTPS automático** e **escala `0` a `1` (Scale-to-Zero)**, persistência real no **Cloud SQL PostgreSQL 17**, cache no **Cloud Memorystore for Redis** e tolerância a falhas comprovável ao vivo (**Retries gRPC**, **Degradação Graciosa** e **Saga de Estorno Inter-Serviços**).

---

## 📐 Visão Arquitetural (Cloud Run + gRPC Inter-Serviços + Resiliência)

```mermaid
flowchart TD
    subgraph Client["Cliente Web (HTTPS)"]
        AngularApp["SPA Angular 19+\n(ufgpay-prod-frontend no Cloud Run)\nExtrato • PIX • Catálogo • Painel Chaos Mode"]
    end

    subgraph Edge["Orquestração & Cache (Cloud Run + Memorystore)"]
        Gateway["API Gateway / BFF (.NET 9 no Cloud Run)\nJWT • FluentValidation • Retries gRPC • Swagger"]
        Redis[("Cloud Memorystore Redis\nCache-Aside & Fallback\n(Catálogo 30m / Saldo 60s / Extrato 30s)")]
    end

    subgraph Services["Microsserviços Backend (.NET 9 gRPC HTTP/2 no Cloud Run)"]
        UserService["UfgPay.UserService\nIdentidade & Hash BCrypt"]
        WalletService["UfgPay.WalletService\nCarteira, PIX, Extrato & RefundBalance"]
        CampusService["UfgPay.CampusService\nPreço Oficial & Saga de Vouchers"]
    end

    subgraph Data["Persistência Real Gerenciada (Cloud SQL PostgreSQL 17)"]
        UserDB[("ufg_user_db\n(usuarios)")]
        WalletDB[("ufg_wallet_db\n(contas & transacoes)")]
        CampusDB[("ufg_campus_db\n(estabelecimentos, servicos & pedidos)")]
    end

    AngularApp -->|"HTTPS REST / JSON / JWT"| Gateway
    Gateway <-->|"Cache-Aside & Fallback"| Redis

    Gateway -->|"gRPC TLS + Auto-Retry (3x)"| UserService
    Gateway -->|"gRPC TLS + Auto-Retry (3x)"| WalletService
    Gateway -->|"gRPC TLS + Auto-Retry (3x)"| CampusService
    CampusService ==>|"gRPC Direto Inter-Serviços\n(DebitBalance & RefundBalance)"| WalletService

    UserService -->|"EF Core + Retry"| UserDB
    WalletService -->|"EF Core + Retry"| WalletDB
    CampusService -->|"EF Core + Retry"| CampusDB
```

---

## 🛡️ Mecanismos de Segurança, Integridade e Tolerância a Falhas

1. **Segurança de Credenciais e Preços:**
   - **Senhas com BCrypt (`workFactor: 11`):** Nenhuma senha é armazenada em texto puro; cada usuário recebe *salt* criptográfico exclusivo na coluna `senha_hash`.
   - **Preço Oficial Autorizado no Servidor:** No checkout (`POST /api/v1/campus/checkout`), o cliente informa apenas o `servicoId`. O `CampusService` consulta exclusivamente sua base `ufg_campus_db` para obter o valor oficial antes de debitar.
2. **Comunicação gRPC Inter-Microsserviços & Padrão Saga de Estorno:**
   - O `CampusService` comunica-se diretamente via gRPC com o `WalletService` (`DebitBalance` e `RefundBalance`).
   - Se ocorrer qualquer falha ao emitir/persistir o voucher após o débito, o `CampusService` dispara imediatamente `RefundBalance` via gRPC, registrando uma transação contábil explícita do tipo **`ESTORNO`** em `ufg_wallet_db`.
3. **Retries Automáticos, Timeouts e Degradação Graciosa:**
   - Todos os clientes gRPC operam com `RetryPolicy` nativa (**até 3 tentativas automáticas** com *Exponential Backoff* `0.4s -> 0.8s -> 1.6s`) para `StatusCode.Unavailable` e `DeadlineExceeded`, além de `EnableRetryOnFailure` no EF Core PostgreSQL.
   - Se o `CampusService` ficar indisponível, o catálogo do RU permanece acessível via *Fallback* no **Cache Redis** (`X-Cache: STALE-FALLBACK`), enquanto operações transacionais retornam **`503 Service Unavailable`** padronizado.
4. **Tela de Extrato Financeiro (`/extrato`) & Painel Chaos Mode:**
   - Extrato completo em tempo real exibindo entradas PIX (`DEPOSITO_PIX`), consumos (`DEBITO_CONSUMO`) e compensações automáticas (`ESTORNO`).
   - Botão flutuante **Simular Resiliência** na interface web permitindo simular ao vivo a queda do `CampusService`, a queda do `WalletService` e a falha pós-débito na Saga.

---

## 📡 Principais Endpoints REST (API Gateway)

- **Autenticação (`/api/v1/auth`):**
  - `POST /api/v1/auth/register` — Cadastra aluno/servidor (BCrypt) e inicializa carteira (`201 Created`).
  - `POST /api/v1/auth/login` — Autentica matrícula/senha e emite token JWT (`200 OK` / `401 Unauthorized`).
- **Carteira & Extrato (`/api/v1/wallet` — Requer Bearer Token):**
  - `GET /api/v1/wallet/balance` — Consulta saldo atual com cache Redis de 60s.
  - `GET /api/v1/wallet/statement` — Retorna extrato completo com totalizadores de entradas, saídas e estornos.
  - `POST /api/v1/wallet/topup-pix` — Realiza recarga PIX e invalida caches de saldo e extrato.
- **Catálogo & Checkout (`/api/v1/campus`):**
  - `GET /api/v1/campus/services` — Lista cardápio do RU e serviços do campus (Cache-Aside + Fallback Redis).
  - `POST /api/v1/campus/checkout` — *(Requer Bearer Token)* Executa compra segura com preço oficial e Saga gRPC (`201 Created` / `400` / `503`).
- **Simulador de Falhas (`/api/v1/chaos`):**
  - `GET /api/v1/chaos`, `POST /api/v1/chaos` e `POST /api/v1/chaos/reset` — Controle em tempo real dos cenários de tolerância a falhas.

---

## 🚀 Execução Local (Docker Compose) e Implantação no GCP

### Rodando Localmente
```bash
docker compose up -d --build
```
- **Frontend Angular:** `http://localhost:4200`
- **API Gateway (Swagger):** `http://localhost:5050`

### Implantação 100% Gerenciada no Google Cloud Platform
Consulte o guia passo a passo em [infra/README.md](infra/README.md) para gerar as credenciais da sua conta GCP no Cloud Shell e publicar automaticamente via Terraform + GitHub Actions, e [docs/apresentacao.md](docs/apresentacao.md) para o roteiro completo da apresentação final.
