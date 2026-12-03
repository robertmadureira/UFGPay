variable "project_id" {
  description = "ID do Projeto no Google Cloud (ex: ufgpay-cloud-2026)"
  type        = string
}

variable "region" {
  description = "Região principal do GCP para provisionamento (São Paulo)"
  type        = string
  default     = "southamerica-east1"
}

variable "zone" {
  description = "Zona padrão dentro da região escolhida"
  type        = string
  default     = "southamerica-east1-a"
}

variable "environment" {
  description = "Identificador do ambiente (dev, staging, prod)"
  type        = string
  default     = "prod"
}

variable "image_tag" {
  description = "Tag das imagens Docker publicadas no Artifact Registry"
  type        = string
  default     = "latest"
}

# -----------------------------------------------------------------------------
# Networking (VPC Privada para Cloud SQL, Memorystore e Direct VPC Egress)
# -----------------------------------------------------------------------------
variable "vpc_subnet_cidr" {
  description = "Faixa CIDR da subnet privada usada pelo Direct VPC Egress do Cloud Run"
  type        = string
  default     = "10.10.0.0/20"
}

# -----------------------------------------------------------------------------
# Google Cloud Run (Escala Automática 0 a 1 - Liga sob demanda / Desliga ocioso)
# -----------------------------------------------------------------------------
variable "cloud_run_min_instances" {
  description = "Mínimo de instâncias ativas (0 = desliga automaticamente quando sem uso)"
  type        = number
  default     = 0
}

variable "cloud_run_max_instances" {
  description = "Máximo de instâncias por serviço Cloud Run"
  type        = number
  default     = 1
}

# -----------------------------------------------------------------------------
# Cloud SQL (PostgreSQL 17 Gerenciado)
# -----------------------------------------------------------------------------
variable "db_tier" {
  description = "Tier de máquina da instância Cloud SQL (ex: db-custom-1-3840 ou db-f1-micro)"
  type        = string
  default     = "db-custom-1-3840"
}

variable "db_edition" {
  description = "Edição do Cloud SQL (ENTERPRISE ou ENTERPRISE_PLUS)"
  type        = string
  default     = "ENTERPRISE"
}

variable "db_availability_type" {
  description = "Disponibilidade da instância Cloud SQL (ZONAL ou REGIONAL)"
  type        = string
  default     = "ZONAL"
}

variable "db_version" {
  description = "Versão do banco de dados PostgreSQL no Cloud SQL"
  type        = string
  default     = "POSTGRES_17"
}

variable "db_disk_size_gb" {
  description = "Tamanho inicial do disco SSD do Cloud SQL em GB"
  type        = number
  default     = 20
}

variable "db_deletion_protection" {
  description = "Protege a instância de Cloud SQL contra exclusão acidental"
  type        = bool
  default     = false
}

# -----------------------------------------------------------------------------
# Memorystore for Redis (Cache Distribuído Gerenciado)
# -----------------------------------------------------------------------------
variable "redis_memory_size_gb" {
  description = "Capacidade de memória da instância Redis em GB"
  type        = number
  default     = 1
}

variable "redis_tier" {
  description = "Nível de serviço do Memorystore for Redis (BASIC ou STANDARD_HA)"
  type        = string
  default     = "BASIC"
}
