locals {
  adopted = var.adopt_existing ? toset(["existing"]) : toset([])
}

import {
  for_each = local.adopted
  to       = heroku_app.api
  id       = var.app_name
}

import {
  for_each = local.adopted
  to       = heroku_formation.web
  id       = "${var.app_name}:web"
}

import {
  for_each = local.adopted
  to       = neon_project.db
  id       = var.neon_project_id
}

import {
  for_each = local.adopted
  to       = neon_database.unwalked
  id       = "${var.neon_project_id}/${var.neon_branch_id}/unwalked"
}
