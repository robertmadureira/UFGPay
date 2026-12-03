# =============================================================================
# Outputs da Infraestrutura 100% Gerenciada (UFG Pay no Google Cloud Run)
# =============================================================================

output "gcp_project_id" {
  description = "ID do Projeto GCP provisionado"
  value       = var.project_id
}

output "gcp_region" {
  description = "Região utilizada no GCP"
  value       = var.region
}

output "artifact_registry_repo" {
  description = "URL do Repositório Docker no Google Artifact Registry"
  value       = "${var.region}-docker.pkg.dev/${var.project_id}/${google_artifact_registry_repository.docker_repo.repository_id}"
}

output "frontend_url" {
  description = "URL HTTPS pública oficial do Frontend (Google Cloud Run)"
  value       = google_cloud_run_v2_service.frontend.uri
}

output "gateway_url" {
  description = "URL HTTPS pública oficial do API Gateway & Swagger (Google Cloud Run)"
  value       = google_cloud_run_v2_service.gateway.uri
}

output "user_service_url" {
  description = "URL HTTPS/gRPC do UserService no Cloud Run"
  value       = google_cloud_run_v2_service.user_service.uri
}

output "wallet_service_url" {
  description = "URL HTTPS/gRPC do WalletService no Cloud Run"
  value       = google_cloud_run_v2_service.wallet_service.uri
}

output "campus_service_url" {
  description = "URL HTTPS/gRPC do CampusService no Cloud Run"
  value       = google_cloud_run_v2_service.campus_service.uri
}

output "db_init_job_name" {
  description = "Nome do Cloud Run Job responsável pelas migrations e seed SQL"
  value       = google_cloud_run_v2_job.db_init.name
}

output "cloud_sql_instance_name" {
  description = "Nome da instância do Cloud SQL PostgreSQL 17"
  value       = google_sql_database_instance.postgres.name
}

output "cloud_sql_private_ip" {
  description = "Endereço IP Privado da instância do Cloud SQL PostgreSQL"
  value       = google_sql_database_instance.postgres.private_ip_address
}

output "cloud_sql_user" {
  description = "Usuário da aplicação no PostgreSQL"
  value       = google_sql_user.app_user.name
}

output "redis_host" {
  description = "IP Privado do cluster Memorystore for Redis"
  value       = google_redis_instance.cache.host
}

output "redis_port" {
  description = "Porta do serviço Redis"
  value       = google_redis_instance.cache.port
}
