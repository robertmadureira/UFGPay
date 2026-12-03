# =============================================================================
# Google Secret Manager (Senhas, Chave JWT e Connection Strings Seguras)
# =============================================================================

resource "random_password" "db_password" {
  length           = 28
  special          = true
  override_special = "!@#%^*()-_=+"
}

resource "random_password" "jwt_secret" {
  length  = 64
  special = false
}

# 1. Senha bruta do PostgreSQL (usada pelo Cloud Run Job de Migrations e consulta SQL)
resource "google_secret_manager_secret" "db_password" {
  secret_id = "${local.name_prefix}-db-password"
  project   = var.project_id

  replication {
    auto {}
  }

  depends_on = [google_project_service.apis["secretmanager.googleapis.com"]]
}

resource "google_secret_manager_secret_version" "db_password" {
  secret      = google_secret_manager_secret.db_password.id
  secret_data = random_password.db_password.result
}

# 2. Chave Secreta de Assinatura JWT (Gateway)
resource "google_secret_manager_secret" "jwt_secret" {
  secret_id = "${local.name_prefix}-jwt-secret"
  project   = var.project_id

  replication {
    auto {}
  }

  depends_on = [google_project_service.apis["secretmanager.googleapis.com"]]
}

resource "google_secret_manager_secret_version" "jwt_secret" {
  secret      = google_secret_manager_secret.jwt_secret.id
  secret_data = random_password.jwt_secret.result
}

# 3. Connection Strings Isoladas por Microsserviço (Database-per-Service)
resource "google_secret_manager_secret" "user_db_conn" {
  secret_id = "${local.name_prefix}-user-db-conn"
  project   = var.project_id

  replication {
    auto {}
  }

  depends_on = [google_project_service.apis["secretmanager.googleapis.com"]]
}

resource "google_secret_manager_secret_version" "user_db_conn" {
  secret      = google_secret_manager_secret.user_db_conn.id
  secret_data = "Host=${google_sql_database_instance.postgres.private_ip_address};Port=5432;Database=${google_sql_database.user_db.name};Username=${google_sql_user.app_user.name};Password=${random_password.db_password.result}"
}

resource "google_secret_manager_secret" "wallet_db_conn" {
  secret_id = "${local.name_prefix}-wallet-db-conn"
  project   = var.project_id

  replication {
    auto {}
  }

  depends_on = [google_project_service.apis["secretmanager.googleapis.com"]]
}

resource "google_secret_manager_secret_version" "wallet_db_conn" {
  secret      = google_secret_manager_secret.wallet_db_conn.id
  secret_data = "Host=${google_sql_database_instance.postgres.private_ip_address};Port=5432;Database=${google_sql_database.wallet_db.name};Username=${google_sql_user.app_user.name};Password=${random_password.db_password.result}"
}

resource "google_secret_manager_secret" "campus_db_conn" {
  secret_id = "${local.name_prefix}-campus-db-conn"
  project   = var.project_id

  replication {
    auto {}
  }

  depends_on = [google_project_service.apis["secretmanager.googleapis.com"]]
}

resource "google_secret_manager_secret_version" "campus_db_conn" {
  secret      = google_secret_manager_secret.campus_db_conn.id
  secret_data = "Host=${google_sql_database_instance.postgres.private_ip_address};Port=5432;Database=${google_sql_database.campus_db.name};Username=${google_sql_user.app_user.name};Password=${random_password.db_password.result}"
}
