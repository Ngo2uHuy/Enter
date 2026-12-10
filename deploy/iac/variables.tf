# WP-00: input contract, chưa có resource/provider hoặc quyền apply.
# WP-08 triển khai topology/FPT Cloud VN/CloudNativePG theo ADR-005 và evidence thực.
variable "environment" {
  type = string
  validation {
    condition     = contains(["verification", "staging", "production"], var.environment)
    error_message = "environment phải là verification, staging hoặc production."
  }
}

variable "cell_id" {
  type = string
  validation {
    condition     = can(regex("^[a-z][a-z0-9-]{1,62}$", var.cell_id))
    error_message = "cell_id phải là định danh lowercase dài 2–63 ký tự."
  }
}

variable "runtime_images" {
  type = object({ api = string, worker = string })
  validation {
    condition     = alltrue([for image in values(var.runtime_images) : can(regex("^.+@sha256:[0-9a-f]{64}$", image))])
    error_message = "Runtime image phải khóa sha256 digest từ artifact đã kiểm chứng."
  }
}

variable "database_secret_ref" {
  type        = string
  description = "Tên tham chiếu secret cho role runtime least privilege; không truyền connection string vào tfvars/state."
  validation {
    condition     = can(regex("^[a-zA-Z0-9][a-zA-Z0-9/_-]{1,127}$", var.database_secret_ref))
    error_message = "Chỉ nhận secret reference; không nhận secret value hoặc connection string."
  }
}
