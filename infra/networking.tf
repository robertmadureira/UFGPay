# =============================================================================
# Rede VPC Customizada e Subnet para Direct VPC Egress (Zero VMs)
# =============================================================================

resource "google_compute_network" "vpc" {
  name                    = "${local.name_prefix}-vpc"
  auto_create_subnetworks = false
  routing_mode            = "REGIONAL"
  project                 = var.project_id

  depends_on = [google_project_service.apis["compute.googleapis.com"]]
}

resource "google_compute_subnetwork" "subnet" {
  name                     = "${local.name_prefix}-subnet-${var.region}"
  ip_cidr_range            = var.vpc_subnet_cidr
  region                   = var.region
  network                  = google_compute_network.vpc.id
  private_ip_google_access = true
  project                  = var.project_id
}

# =============================================================================
# Private Services Access (Peering Privado para Cloud SQL e Memorystore Redis)
# =============================================================================

resource "google_compute_global_address" "private_ip_alloc" {
  name          = "${local.name_prefix}-private-ip-alloc"
  purpose       = "VPC_PEERING"
  address_type  = "INTERNAL"
  prefix_length = 16
  network       = google_compute_network.vpc.id
  project       = var.project_id

  depends_on = [google_project_service.apis["servicenetworking.googleapis.com"]]
}

resource "google_service_networking_connection" "private_vpc_connection" {
  network                 = google_compute_network.vpc.id
  service                 = "servicenetworking.googleapis.com"
  reserved_peering_ranges = [google_compute_global_address.private_ip_alloc.name]

  depends_on = [google_compute_global_address.private_ip_alloc]
}

# =============================================================================
# Regra de Firewall Interna da VPC
# =============================================================================

resource "google_compute_firewall" "allow_internal" {
  name        = "${local.name_prefix}-allow-internal"
  network     = google_compute_network.vpc.id
  project     = var.project_id
  description = "Permite comunicacao privada do Direct VPC Egress do Cloud Run com Cloud SQL e Redis"

  allow {
    protocol = "tcp"
    ports    = ["0-65535"]
  }
  allow {
    protocol = "udp"
    ports    = ["0-65535"]
  }
  allow {
    protocol = "icmp"
  }

  source_ranges = [var.vpc_subnet_cidr]
}
