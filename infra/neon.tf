resource "neon_project" "db" {
  name       = var.neon_project_name
  region_id  = "aws-eu-central-1"
  pg_version = 17

  history_retention_seconds = 21600

  branch {
    name      = "production"
    role_name = var.neon_owner_role
  }

  lifecycle {
    prevent_destroy = true
    ignore_changes  = [branch]
  }
}

resource "neon_database" "unwalked" {
  project_id = neon_project.db.id
  branch_id  = neon_project.db.default_branch_id
  name       = "unwalked"
  owner_name = var.neon_owner_role

  lifecycle {
    prevent_destroy = true
  }
}
