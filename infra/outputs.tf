output "api_url" {
  value = heroku_app.api.web_url
}

output "neon_host" {
  description = "Host for tools/deploy-neon.sh"
  value       = neon_project.db.database_host
}

output "neon_project_id" {
  value = neon_project.db.id
}
