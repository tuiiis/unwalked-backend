variable "app_name" {
  type    = string
  default = "unwalked-api"
}

variable "neon_project_name" {
  type    = string
  default = "unwalked"
}

variable "neon_owner_role" {
  type    = string
  default = "unwalked_owner"
}

variable "adopt_existing" {
  type        = bool
  default     = false
  description = "Import the running Heroku app and Neon project instead of creating new ones."
}

variable "neon_project_id" {
  type        = string
  default     = ""
  description = "Id of the existing Neon project, for example shiny-cell-31746257. Needed when adopt_existing is true."
}

variable "neon_branch_id" {
  type        = string
  default     = ""
  description = "Id of its main branch, for example br-snowy-mountain-a5jkb18i. Needed when adopt_existing is true."
}

variable "api_connection_string" {
  type        = string
  sensitive   = true
  description = "Connection string of the unwalked_api login, API_CONNECTION_STRING in .env.neon."
}

variable "jwt_signing_key" {
  type        = string
  sensitive   = true
  description = "At least 32 characters, for example from openssl rand -base64 48."

  validation {
    condition     = length(var.jwt_signing_key) >= 32
    error_message = "The signing key must be at least 32 characters."
  }
}
