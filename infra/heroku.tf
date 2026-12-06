resource "heroku_app" "api" {
  name   = var.app_name
  region = "eu"
  stack  = "container"
  acm    = false

  config_vars = {
    Hosting__RequireHttps = "true"
  }

  sensitive_config_vars = {
    ConnectionStrings__Unwalked = var.api_connection_string
    Jwt__SigningKey             = var.jwt_signing_key
  }
}

resource "heroku_formation" "web" {
  app_id   = heroku_app.api.id
  type     = "web"
  size     = "basic"
  quantity = 1
}
