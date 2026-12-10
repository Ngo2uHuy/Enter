# WP-08 / OPS-01/03/04/06: S1 cell IaC contract (FPT Cloud VN HN primary + HCM DR, CloudNativePG PG18).
# Template lập kế hoạch/IaC; KHÔNG phải báo giá, không chứa credentials và KHÔNG tự apply/deploy (AGENTS #9).

variable "primary_region" {
  type    = string
  default = "vn-hn"
  validation {
    condition     = contains(["vn-hn", "vn-hcm"], var.primary_region)
    error_message = "Residency bắt buộc trong vùng Việt Nam (vn-hn hoặc vn-hcm)."
  }
}

variable "dr_region" {
  type    = string
  default = "vn-hcm"
  validation {
    condition     = contains(["vn-hn", "vn-hcm"], var.dr_region)
    error_message = "Vùng DR bắt buộc trong Việt Nam."
  }
}

variable "pg_major_version" {
  type    = number
  default = 18
  validation {
    condition     = contains([17, 18], var.pg_major_version)
    error_message = "Chỉ hỗ trợ PostgreSQL 18 (production baseline) hoặc 17 (compatibility matrix)."
  }
}

variable "pg_sync_min_replicas" {
  type    = number
  default = 1
  validation {
    condition     = var.pg_sync_min_replicas >= 1
    error_message = "Không được tắt synchronous standby (minSyncReplicas >= 1 theo ADR-005 / DECISIONS §3)."
  }
}

variable "cloud_planning_cap_vnd_month" {
  type    = number
  default = 200000000
  validation {
    condition     = var.cloud_planning_cap_vnd_month > 0
    error_message = "Trần lập kế hoạch cloud phải dương."
  }
}

locals {
  s1_sizing_inputs = {
    api_replicas         = 3
    api_cpu_cores        = 4
    api_memory_gib       = 8
    worker_replicas      = 2
    worker_cpu_cores     = 4
    worker_memory_gib    = 8
    pg_instances         = 3
    pg_cpu_cores         = 8
    pg_memory_gib        = 32
    pg_volume_start_gib  = 500
    keycloak_replicas    = 2
    dr_async_rpo_sec     = 300
    dr_rto_sec           = 3600
    pitr_retention_days  = 35
    monthly_backups_keep = 13
    statutory_archive_yr = 10
    tech_log_days        = 30
    trace_days           = 7
  }

  s1_cost_allocation_vnd_month = {
    compute_vnd            = 70000000
    db_storage_vnd         = 40000000
    backup_dr_vnd          = 40000000
    security_obs_vnd       = 20000000
    non_prod_vnd           = 30000000
    total_planned_vnd      = 200000000
    is_vendor_quote        = false
    is_benchmark_evidence  = false
  }
}

output "s1_cell_contract" {
  description = "Hợp đồng topology/residency/retention S1 dùng cho kiểm chứng WP-10 (chưa phải bằng chứng runtime)."
  value = {
    environment              = var.environment
    cell_id                  = var.cell_id
    primary_region           = var.primary_region
    dr_region                = var.dr_region
    distinct_dr_region       = var.primary_region != var.dr_region
    pg_major_version         = var.pg_major_version
    pg_sync_min_replicas     = var.pg_sync_min_replicas
    sizing_inputs            = local.s1_sizing_inputs
    cost_planning_vnd_month  = local.s1_cost_allocation_vnd_month
    within_planning_cap      = local.s1_cost_allocation_vnd_month.total_planned_vnd <= var.cloud_planning_cap_vnd_month
  }
}
