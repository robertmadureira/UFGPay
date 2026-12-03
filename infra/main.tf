# =============================================================================
# Habilitação Automática das APIs de Serviços Gerenciados do Google Cloud
# =============================================================================

locals {
  name_prefix = "ufgpay-${var.environment}"

  services_to_enable = [
    "cloudresourcemanager.googleapis.com", # Gerenciamento de recursos do projeto
    "serviceusage.googleapis.com",         # Habilitação de APIs
    "iam.googleapis.com",                  # Identity and Access Management
    "compute.googleapis.com",              # Rede VPC, Direct VPC Egress e Peering Privado
    "run.googleapis.com",                  # Google Cloud Run (Services & Jobs 100% Serverless)
    "sqladmin.googleapis.com",             # Cloud SQL Admin API (PostgreSQL 17)
    "redis.googleapis.com",                # Google Cloud Memorystore for Redis
    "servicenetworking.googleapis.com",    # Private Services Access (VPC Peering)
    "artifactregistry.googleapis.com",     # Google Artifact Registry (Imagens Docker)
    "secretmanager.googleapis.com",        # Secret Manager (Senhas e Chave JWT)
    "monitoring.googleapis.com",           # Cloud Monitoring
    "logging.googleapis.com"               # Cloud Logging
  ]
}

resource "google_project_service" "apis" {
  for_each = toset(local.services_to_enable)

  project            = var.project_id
  service            = each.key
  disable_on_destroy = false
}
