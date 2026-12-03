# =============================================================================
# Google Cloud Run v2 (100% Serverless • HTTPS Automático • Escala 0 a 1)
# =============================================================================

locals {
  ar_base = "${var.region}-docker.pkg.dev/${var.project_id}/${google_artifact_registry_repository.docker_repo.repository_id}"
}

# -----------------------------------------------------------------------------
# 1. Microsserviço gRPC: UfgPay.UserService (Identidade & BCrypt)
# -----------------------------------------------------------------------------
resource "google_cloud_run_v2_service" "user_service" {
  name                = "${local.name_prefix}-user-service"
  location            = var.region
  project             = var.project_id
  ingress             = "INGRESS_TRAFFIC_ALL"
  deletion_protection = false

  template {
    service_account = google_service_account.app_sa.email

    scaling {
      min_instance_count = var.cloud_run_min_instances
      max_instance_count = var.cloud_run_max_instances
    }

    vpc_access {
      network_interfaces {
        network    = google_compute_network.vpc.name
        subnetwork = google_compute_subnetwork.subnet.name
      }
      egress = "PRIVATE_RANGES_ONLY"
    }

    containers {
      image = "${local.ar_base}/user-service:${var.image_tag}"

      ports {
        name           = "h2c"
        container_port = 8080
      }

      resources {
        cpu_idle          = true
        startup_cpu_boost = true
        limits = {
          cpu    = "1"
          memory = "512Mi"
        }
      }

      env {
        name  = "ASPNETCORE_ENVIRONMENT"
        value = "Production"
      }

      env {
        name = "ConnectionStrings__DefaultConnection"
        value_source {
          secret_key_ref {
            secret  = google_secret_manager_secret.user_db_conn.secret_id
            version = "latest"
          }
        }
      }
    }
  }

  depends_on = [
    google_project_service.apis["run.googleapis.com"],
    google_project_iam_member.app_secret_accessor,
    google_secret_manager_secret_version.user_db_conn
  ]
}

resource "google_cloud_run_v2_service_iam_member" "user_service_public" {
  project  = var.project_id
  location = var.region
  name     = google_cloud_run_v2_service.user_service.name
  role     = "roles/run.invoker"
  member   = "allUsers"
}

# -----------------------------------------------------------------------------
# 2. Microsserviço gRPC: UfgPay.WalletService (Carteira, PIX, Extrato & Estorno)
# -----------------------------------------------------------------------------
resource "google_cloud_run_v2_service" "wallet_service" {
  name                = "${local.name_prefix}-wallet-service"
  location            = var.region
  project             = var.project_id
  ingress             = "INGRESS_TRAFFIC_ALL"
  deletion_protection = false

  template {
    service_account = google_service_account.app_sa.email

    scaling {
      min_instance_count = var.cloud_run_min_instances
      max_instance_count = var.cloud_run_max_instances
    }

    vpc_access {
      network_interfaces {
        network    = google_compute_network.vpc.name
        subnetwork = google_compute_subnetwork.subnet.name
      }
      egress = "PRIVATE_RANGES_ONLY"
    }

    containers {
      image = "${local.ar_base}/wallet-service:${var.image_tag}"

      ports {
        name           = "h2c"
        container_port = 8080
      }

      resources {
        cpu_idle          = true
        startup_cpu_boost = true
        limits = {
          cpu    = "1"
          memory = "512Mi"
        }
      }

      env {
        name  = "ASPNETCORE_ENVIRONMENT"
        value = "Production"
      }

      env {
        name = "ConnectionStrings__DefaultConnection"
        value_source {
          secret_key_ref {
            secret  = google_secret_manager_secret.wallet_db_conn.secret_id
            version = "latest"
          }
        }
      }
    }
  }

  depends_on = [
    google_project_service.apis["run.googleapis.com"],
    google_project_iam_member.app_secret_accessor,
    google_secret_manager_secret_version.wallet_db_conn
  ]
}

resource "google_cloud_run_v2_service_iam_member" "wallet_service_public" {
  project  = var.project_id
  location = var.region
  name     = google_cloud_run_v2_service.wallet_service.name
  role     = "roles/run.invoker"
  member   = "allUsers"
}

# -----------------------------------------------------------------------------
# 3. Microsserviço gRPC: UfgPay.CampusService (Catálogo RU & Saga -> WalletService)
# -----------------------------------------------------------------------------
resource "google_cloud_run_v2_service" "campus_service" {
  name                = "${local.name_prefix}-campus-service"
  location            = var.region
  project             = var.project_id
  ingress             = "INGRESS_TRAFFIC_ALL"
  deletion_protection = false

  template {
    service_account = google_service_account.app_sa.email

    scaling {
      min_instance_count = var.cloud_run_min_instances
      max_instance_count = var.cloud_run_max_instances
    }

    vpc_access {
      network_interfaces {
        network    = google_compute_network.vpc.name
        subnetwork = google_compute_subnetwork.subnet.name
      }
      egress = "PRIVATE_RANGES_ONLY"
    }

    containers {
      image = "${local.ar_base}/campus-service:${var.image_tag}"

      ports {
        name           = "h2c"
        container_port = 8080
      }

      resources {
        cpu_idle          = true
        startup_cpu_boost = true
        limits = {
          cpu    = "1"
          memory = "512Mi"
        }
      }

      env {
        name  = "ASPNETCORE_ENVIRONMENT"
        value = "Production"
      }

      env {
        name  = "Services__WalletService"
        value = google_cloud_run_v2_service.wallet_service.uri
      }

      env {
        name = "ConnectionStrings__DefaultConnection"
        value_source {
          secret_key_ref {
            secret  = google_secret_manager_secret.campus_db_conn.secret_id
            version = "latest"
          }
        }
      }
    }
  }

  depends_on = [
    google_project_service.apis["run.googleapis.com"],
    google_project_iam_member.app_secret_accessor,
    google_secret_manager_secret_version.campus_db_conn,
    google_cloud_run_v2_service_iam_member.wallet_service_public
  ]
}

resource "google_cloud_run_v2_service_iam_member" "campus_service_public" {
  project  = var.project_id
  location = var.region
  name     = google_cloud_run_v2_service.campus_service.name
  role     = "roles/run.invoker"
  member   = "allUsers"
}

# -----------------------------------------------------------------------------
# 4. API Gateway / BFF: UfgPay.Gateway (REST HTTPS + Swagger + Cache Redis + Retries)
# -----------------------------------------------------------------------------
resource "google_cloud_run_v2_service" "gateway" {
  name                = "${local.name_prefix}-gateway"
  location            = var.region
  project             = var.project_id
  ingress             = "INGRESS_TRAFFIC_ALL"
  deletion_protection = false

  template {
    service_account = google_service_account.app_sa.email

    scaling {
      min_instance_count = var.cloud_run_min_instances
      max_instance_count = var.cloud_run_max_instances
    }

    vpc_access {
      network_interfaces {
        network    = google_compute_network.vpc.name
        subnetwork = google_compute_subnetwork.subnet.name
      }
      egress = "PRIVATE_RANGES_ONLY"
    }

    containers {
      image = "${local.ar_base}/gateway:${var.image_tag}"

      ports {
        name           = "http1"
        container_port = 8080
      }

      resources {
        cpu_idle          = true
        startup_cpu_boost = true
        limits = {
          cpu    = "1"
          memory = "512Mi"
        }
      }

      env {
        name  = "ASPNETCORE_ENVIRONMENT"
        value = "Production"
      }

      env {
        name  = "ConnectionStrings__Redis"
        value = "${google_redis_instance.cache.host}:${google_redis_instance.cache.port}"
      }

      env {
        name  = "Services__UserService"
        value = google_cloud_run_v2_service.user_service.uri
      }

      env {
        name  = "Services__WalletService"
        value = google_cloud_run_v2_service.wallet_service.uri
      }

      env {
        name  = "Services__CampusService"
        value = google_cloud_run_v2_service.campus_service.uri
      }

      env {
        name  = "Jwt__Issuer"
        value = "UfgPay.Gateway"
      }

      env {
        name  = "Jwt__Audience"
        value = "UfgPay.Web"
      }

      env {
        name = "Jwt__Secret"
        value_source {
          secret_key_ref {
            secret  = google_secret_manager_secret.jwt_secret.secret_id
            version = "latest"
          }
        }
      }
    }
  }

  depends_on = [
    google_project_service.apis["run.googleapis.com"],
    google_project_iam_member.app_secret_accessor,
    google_secret_manager_secret_version.jwt_secret,
    google_cloud_run_v2_service_iam_member.user_service_public,
    google_cloud_run_v2_service_iam_member.wallet_service_public,
    google_cloud_run_v2_service_iam_member.campus_service_public
  ]
}

resource "google_cloud_run_v2_service_iam_member" "gateway_public" {
  project  = var.project_id
  location = var.region
  name     = google_cloud_run_v2_service.gateway.name
  role     = "roles/run.invoker"
  member   = "allUsers"
}

# -----------------------------------------------------------------------------
# 5. Frontend Web SPA: ufg-pay-web (Angular 19 + Nginx • HTTPS Público)
# -----------------------------------------------------------------------------
resource "google_cloud_run_v2_service" "frontend" {
  name                = "${local.name_prefix}-frontend"
  location            = var.region
  project             = var.project_id
  ingress             = "INGRESS_TRAFFIC_ALL"
  deletion_protection = false

  template {
    service_account = google_service_account.app_sa.email

    scaling {
      min_instance_count = var.cloud_run_min_instances
      max_instance_count = var.cloud_run_max_instances
    }

    containers {
      image = "${local.ar_base}/frontend:${var.image_tag}"

      ports {
        name           = "http1"
        container_port = 8080
      }

      resources {
        cpu_idle          = true
        startup_cpu_boost = true
        limits = {
          cpu    = "1"
          memory = "256Mi"
        }
      }

      env {
        name  = "API_GATEWAY_URL"
        value = google_cloud_run_v2_service.gateway.uri
      }
    }
  }

  depends_on = [
    google_project_service.apis["run.googleapis.com"],
    google_cloud_run_v2_service_iam_member.gateway_public
  ]
}

resource "google_cloud_run_v2_service_iam_member" "frontend_public" {
  project  = var.project_id
  location = var.region
  name     = google_cloud_run_v2_service.frontend.name
  role     = "roles/run.invoker"
  member   = "allUsers"
}

# -----------------------------------------------------------------------------
# 6. Cloud Run Job Serverless: Inicialização de Schemas e Seed Real no Cloud SQL
# -----------------------------------------------------------------------------
resource "google_cloud_run_v2_job" "db_init" {
  name                = "${local.name_prefix}-db-init-job"
  location            = var.region
  project             = var.project_id
  deletion_protection = false

  template {
    template {
      service_account = google_service_account.app_sa.email
      max_retries     = 2
      timeout         = "300s"

      vpc_access {
        network_interfaces {
          network    = google_compute_network.vpc.name
          subnetwork = google_compute_subnetwork.subnet.name
        }
        egress = "PRIVATE_RANGES_ONLY"
      }

      containers {
        image   = "${local.ar_base}/db-migrator:${var.image_tag}"
        command = ["/bin/sh", "-c"]
        args = [
          <<-EOT
          set -e
          echo "Aplicando schemas e dados reais (Seed) nas 3 bases isoladas do Cloud SQL..."

          PGPASSWORD="$DB_PASSWORD" psql -h "$DB_HOST" -U "$DB_USER" -d ufg_user_db <<'EOSQL'
          CREATE EXTENSION IF NOT EXISTS "uuid-ossp";
          CREATE TABLE IF NOT EXISTS usuarios (
              id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
              matricula VARCHAR(20) NOT NULL,
              nome VARCHAR(150) NOT NULL,
              email VARCHAR(150) NOT NULL,
              senha_hash VARCHAR(255) NOT NULL,
              tipo_vinculo VARCHAR(30) NOT NULL,
              ativo BOOLEAN NOT NULL DEFAULT TRUE,
              criado_em TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
          );
          CREATE UNIQUE INDEX IF NOT EXISTS idx_usuarios_matricula ON usuarios(matricula);
          CREATE UNIQUE INDEX IF NOT EXISTS idx_usuarios_email ON usuarios(email);
          EOSQL

          PGPASSWORD="$DB_PASSWORD" psql -h "$DB_HOST" -U "$DB_USER" -d ufg_wallet_db <<'EOSQL'
          CREATE EXTENSION IF NOT EXISTS "uuid-ossp";
          CREATE TABLE IF NOT EXISTS contas (
              id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
              user_id UUID NOT NULL,
              saldo_centavos BIGINT NOT NULL DEFAULT 0,
              bloqueada BOOLEAN NOT NULL DEFAULT FALSE,
              atualizado_em TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP,
              CONSTRAINT chk_saldo_positivo CHECK (saldo_centavos >= 0)
          );
          CREATE TABLE IF NOT EXISTS transacoes (
              id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
              user_id UUID NOT NULL,
              tipo VARCHAR(20) NOT NULL,
              valor_centavos BIGINT NOT NULL,
              descricao VARCHAR(255) NOT NULL,
              criado_em TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
          );
          CREATE UNIQUE INDEX IF NOT EXISTS idx_contas_user_id ON contas(user_id);
          CREATE INDEX IF NOT EXISTS idx_transacoes_user_id ON transacoes(user_id);
          EOSQL

          PGPASSWORD="$DB_PASSWORD" psql -h "$DB_HOST" -U "$DB_USER" -d ufg_campus_db <<'EOSQL'
          CREATE EXTENSION IF NOT EXISTS "uuid-ossp";
          CREATE TABLE IF NOT EXISTS estabelecimentos (
              id VARCHAR(50) PRIMARY KEY,
              nome VARCHAR(100) NOT NULL,
              categoria VARCHAR(50) NOT NULL,
              ativo BOOLEAN NOT NULL DEFAULT TRUE
          );
          CREATE TABLE IF NOT EXISTS servicos_campus (
              id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
              estabelecimento_id VARCHAR(50) REFERENCES estabelecimentos(id),
              nome VARCHAR(100) NOT NULL,
              preco_centavos BIGINT NOT NULL,
              ativo BOOLEAN NOT NULL DEFAULT TRUE
          );
          CREATE TABLE IF NOT EXISTS pedidos_consumo (
              id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
              user_id UUID NOT NULL,
              servico_id UUID REFERENCES servicos_campus(id),
              valor_centavos BIGINT NOT NULL,
              status VARCHAR(20) NOT NULL,
              codigo_voucher VARCHAR(64) NOT NULL,
              criado_em TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
          );
          CREATE INDEX IF NOT EXISTS idx_pedidos_user_id ON pedidos_consumo(user_id);
          CREATE UNIQUE INDEX IF NOT EXISTS idx_pedidos_voucher ON pedidos_consumo(codigo_voucher);

          INSERT INTO estabelecimentos (id, nome, categoria, ativo) VALUES
          ('ru_samambaia', 'Restaurante Universitário - Câmpus Samambaia', 'Alimentação', true),
          ('ru_colemar', 'Restaurante Universitário - Câmpus Colemar Natal e Silva', 'Alimentação', true),
          ('reprografia_central', 'Reprografia Central (Xerox & Gráfica)', 'Serviços Gráficos', true),
          ('lanchonete_inf', 'Lanchonete do Instituto de Informática', 'Alimentação', true),
          ('biblioteca_central', 'Biblioteca Central (BC-UFG)', 'Taxas Acadêmicas', true)
          ON CONFLICT (id) DO NOTHING;

          INSERT INTO servicos_campus (id, estabelecimento_id, nome, preco_centavos, ativo) VALUES
          ('a0000000-0000-0000-0000-000000000001', 'ru_samambaia', 'Refeição RU - Almoço / Jantar (Estudante)', 400, true),
          ('a0000000-0000-0000-0000-000000000011', 'ru_samambaia', 'Café da Manhã RU - Estudante', 250, true),
          ('a0000000-0000-0000-0000-000000000002', 'ru_colemar', 'Refeição RU - Almoço / Jantar (Estudante)', 400, true),
          ('a0000000-0000-0000-0000-000000000003', 'reprografia_central', 'Impressão / Cópia P&B (Unidade)', 25, true),
          ('a0000000-0000-0000-0000-000000000005', 'lanchonete_inf', 'Café Expresso 50ml', 350, true),
          ('a0000000-0000-0000-0000-000000000016', 'lanchonete_inf', 'Pão de Queijo Tradicional Goiano', 450, true),
          ('a0000000-0000-0000-0000-000000000021', 'biblioteca_central', 'Quitação de Taxa de Empréstimo Biblioteca', 200, true)
          ON CONFLICT (id) DO NOTHING;
          EOSQL

          echo "Migrations e Seeds concluídos com sucesso nos 3 bancos PostgreSQL!"
          EOT
        ]

        env {
          name  = "DB_HOST"
          value = google_sql_database_instance.postgres.private_ip_address
        }

        env {
          name  = "DB_USER"
          value = google_sql_user.app_user.name
        }

        env {
          name = "DB_PASSWORD"
          value_source {
            secret_key_ref {
              secret  = google_secret_manager_secret.db_password.secret_id
              version = "latest"
            }
          }
        }
      }
    }
  }

  depends_on = [
    google_project_service.apis["run.googleapis.com"],
    google_project_iam_member.app_secret_accessor,
    google_secret_manager_secret_version.db_password,
    google_sql_database.user_db,
    google_sql_database.wallet_db,
    google_sql_database.campus_db
  ]
}
