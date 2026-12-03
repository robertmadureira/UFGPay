# ☁️ Infraestrutura 100% Gerenciada (Terraform + Google Cloud Run)

Este diretório contém toda a especificação de **Infraestrutura como Código (IaC)** com **Terraform** e integração contínua no **GitHub Actions** para implantar o ecossistema distribuído **UFG Pay** usando exclusivamente **Serviços Gerenciados no Google Cloud Platform (GCP)** — **sem nenhuma VM clássica no Compute Engine**.

---

## 🏛️ Topologia 100% Gerenciada no GCP (`southamerica-east1`)

```mermaid
flowchart TD
    subgraph GCP["Google Cloud Platform (São Paulo - southamerica-east1)"]
        subgraph Serverless["Google Cloud Run (Escala Automática 0 a 1 • HTTPS Gerenciado)"]
            Front["ufgpay-prod-frontend\n(SPA Angular 19 + Nginx)\nHTTPS Público .run.app\nmin: 0 | max: 1"]
            GW["ufgpay-prod-gateway\n(ASP.NET Core .NET 9 REST/BFF)\nJWT • Retries gRPC • Swagger\nHTTPS Público .run.app\nmin: 0 | max: 1"]
            UserSvc["ufgpay-prod-user-service\n(.NET 9 gRPC h2c)\nIdentidade & BCrypt\nmin: 0 | max: 1"]
            WalletSvc["ufgpay-prod-wallet-service\n(.NET 9 gRPC h2c)\nCarteira, PIX, Extrato & Estorno\nmin: 0 | max: 1"]
            CampusSvc["ufgpay-prod-campus-service\n(.NET 9 gRPC h2c)\nCatálogo RU & Saga Checkout\nmin: 0 | max: 1"]
            DbJob["ufgpay-prod-db-init-job\n(Cloud Run Job)\nMigrations & Seed SQL"]
        end

        subgraph PrivateVPC["Rede VPC Isolada (Direct VPC Egress - Zero VMs)"]
            SQL[("Cloud SQL PostgreSQL 17\nIP Privado\n• ufg_user_db\n• ufg_wallet_db\n• ufg_campus_db")]
            Redis[("Cloud Memorystore Redis 7.2\nIP Privado\nCache Catálogo (30m) & Saldo (60s)")]
        end

        AR["Google Artifact Registry\n(ufgpay-prod-docker-repo)\n5 Imagens Otimizadas"]
        SM["Google Secret Manager\nDB Password • JWT Secret • DB Connections"]
    end

    Front -->|"HTTPS REST"| GW
    GW <-->|"Cache-Aside"| Redis
    GW -->|"gRPC TLS + Auto-Retry"| UserSvc
    GW -->|"gRPC TLS + Auto-Retry"| WalletSvc
    GW -->|"gRPC TLS + Auto-Retry"| CampusSvc
    CampusSvc ==>|"gRPC Inter-Serviços\n(DebitBalance / RefundBalance)"| WalletSvc

    UserSvc --> SQL
    WalletSvc --> SQL
    CampusSvc --> SQL
    DbJob --> SQL
```

---

## ⚡ Escala Automática `0` a `1` (Scale-to-Zero)

Todos os 5 serviços no Cloud Run são provisionados com:
- `min_instance_count = 0`: **Desligam automaticamente** após alguns minutos sem tráfego (consumo zero de CPU/memória quando ocioso).
- `max_instance_count = 1`: **Ligam instantaneamente sob demanda** ao receberem a primeira requisição HTTPS ou gRPC, com `startup_cpu_boost = true` para acelerar o *cold start*.
- **Zero Instâncias no Compute Engine**: O acesso privado ao Cloud SQL e ao Memorystore Redis utiliza **Direct VPC Egress** nativo do Cloud Run, mantendo a aba *Compute Engine > Instâncias de VM* com **0 máquinas virtuais**.

---

## 📁 Arquivos Terraform

| Arquivo | Responsabilidade |
| :--- | :--- |
| `versions.tf` | Providers `google`, `google-beta` (`~> 6.0`), `random` e backend remoto no GCS. |
| `variables.tf` | Parâmetros configuráveis (`project_id`, `region`, escala `0..1`, tiers de Cloud SQL e Redis). |
| `main.tf` | Habilitação automatizada das APIs gerenciadas (`run`, `sqladmin`, `redis`, `artifactregistry`, `secretmanager`). |
| `networking.tf` | VPC privada, subnet regional e Private Services Access (VPC Peering) sem VMs. |
| `artifact_registry.tf` | Repositório Docker privado para as 5 imagens da arquitetura + utilitário de migrations. |
| `database.tf` | Instância Cloud SQL PostgreSQL 17 privada com as 3 bases (`ufg_user_db`, `ufg_wallet_db`, `ufg_campus_db`). |
| `redis.tf` | Instância gerenciada Google Cloud Memorystore for Redis 7.2. |
| `secrets.tf` | Geração segura de senhas, chave JWT e strings de conexão no Google Secret Manager. |
| `iam.tf` | Service Account dedicada (`ufgpay-prod-app-sa`) seguindo menor privilégio. |
| `cloud_run.tf` | 5 serviços `google_cloud_run_v2_service` (HTTPS + gRPC `h2c` + Variáveis no Painel GCP) e 1 `google_cloud_run_v2_job`. |
| `outputs.tf` | URLs HTTPS públicas geradas automaticamente para Frontend, Gateway (Swagger) e Microsserviços. |

---

## 🔑 Como Configurar sua Nova Conta GCP em 2 Minutos (via Cloud Shell)

1. Acesse [https://console.cloud.google.com](https://console.cloud.google.com) na sua nova conta e ative os créditos do **Free Trial / Billing**.
2. Clique no ícone do **Activate Cloud Shell** (`>_` no canto superior direito do Console GCP) e cole o bloco abaixo:

```bash
# 1. Defina um ID único para o novo projeto GCP
export PROJECT_ID="ufgpay-prod-$(date +%s | tail -c 6)"
echo "Criando projeto: $PROJECT_ID"

gcloud projects create "$PROJECT_ID" --name="UFG Pay Cloud"
gcloud config set project "$PROJECT_ID"

# 2. Vincula automaticamente sua conta de faturamento ativa ao novo projeto
BILLING_ID=$(gcloud billing accounts list --filter="open=true" --format="value(ACCOUNT_ID)" | head -n 1)
gcloud billing projects link "$PROJECT_ID" --billing-account="$BILLING_ID"

# 3. Habilita IAM e cria a Service Account do GitHub Actions / Terraform
gcloud services enable iam.googleapis.com cloudresourcemanager.googleapis.com serviceusage.googleapis.com --project="$PROJECT_ID"

gcloud iam service-accounts create github-deployer \
  --display-name="GitHub Actions Deployer" \
  --project="$PROJECT_ID"

SA_EMAIL="github-deployer@${PROJECT_ID}.iam.gserviceaccount.com"

for ROLE in roles/editor roles/run.admin roles/secretmanager.admin roles/servicenetworking.networksAdmin roles/storage.admin roles/resourcemanager.projectIamAdmin roles/iam.securityAdmin; do
  gcloud projects add-iam-policy-binding "$PROJECT_ID" \
    --member="serviceAccount:${SA_EMAIL}" \
    --role="$ROLE" --quiet >/dev/null
done

# 4. Gera a chave JSON e exibe os 2 valores para cadastrar no GitHub Secrets
gcloud iam service-accounts keys create ~/gcp-sa-key.json --iam-account="$SA_EMAIL"

echo "==========================================================="
echo "COPIE OS DOIS SEGREDOS ABAIXO PARA O SEU GITHUB REPOSITORY"
echo "(Settings -> Secrets and variables -> Actions):"
echo ""
echo "1) Nome do Secret: GCP_PROJECT_ID"
echo "   Valor: $PROJECT_ID"
echo ""
echo "2) Nome do Secret: GCP_SA_KEY"
echo "   Valor (copie todo o JSON abaixo):"
cat ~/gcp-sa-key.json
echo "==========================================================="
```

3. No GitHub do repositório (**Settings $\rightarrow$ Secrets and variables $\rightarrow$ Actions**), crie/atualize `GCP_PROJECT_ID` e `GCP_SA_KEY` e faça `git push origin master` (ou clique em **Run workflow** na aba **Actions**)!
