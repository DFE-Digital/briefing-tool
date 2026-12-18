resource "azurerm_user_assigned_identity" "brief-foundry" {
  location            = azurerm_resource_group.default.location
  name                = "${local.resource_prefix}-uami-brief-foundry"
  resource_group_name = azurerm_resource_group.default.name
  tags                = local.tags
}

resource "azurerm_cognitive_account" "briefing-tool-foundry" {
  name                = "${local.resource_prefix}-buddy-foundry"
  location            = azurerm_resource_group.default.location
  resource_group_name = azurerm_resource_group.default.name
  kind                = "AIServices"

  sku_name = "S0"

  public_network_access_enabled = true

  custom_subdomain_name = local.foundry_custom_domain

  project_management_enabled = true

  local_auth_enabled = true

  storage {
    storage_account_id = local.foundry_storage_account_id
    identity_client_id = azurerm_user_assigned_identity.brief-foundry.client_id
  }

  network_acls {
    default_action = "Deny"
    ip_rules       = local.foundry_ipv4_allow_list # Use global protect ACL

    virtual_network_rules {
      subnet_id = module.azure_container_apps_hosting.networking.subnet_id
    }
  }

  identity {
    type = "UserAssigned"
    identity_ids = [
      azurerm_user_assigned_identity.brief-foundry.id
    ]
  }

  depends_on = [ 
    azurerm_user_assigned_identity.brief-foundry
  ]

  tags = local.tags
}

resource "azurerm_cognitive_account_project" "default" {
  name                 = "${local.resource_prefix}-project"
  cognitive_account_id = azurerm_cognitive_account.briefing-tool-foundry.id
  location             = azurerm_resource_group.default.location
  description          = "AI services project for the briefing-tool"
  display_name         = "${local.resource_prefix}-project"

  identity {
    type = "SystemAssigned"
  }

  depends_on = [ 
    azurerm_cognitive_account.briefing-tool-foundry
  ]

  tags = local.tags
}

resource "azurerm_cognitive_account_rai_blocklist" "default" {
  name                 = "brief-buddy-guardrail"
  cognitive_account_id = azurerm_cognitive_account.briefing-tool-foundry.id
  description          = "Brief Buddy Rai Blocklist"
}

resource "azapi_resource" "blocklist_item" {
  for_each = local.foundry_block_list

  type      = "Microsoft.CognitiveServices/accounts/raiBlocklists/raiBlocklistItems@2023-10-01-preview"
  name      = "brief-buddy-blocklist-${each.key}"
  parent_id = azurerm_cognitive_account_rai_blocklist.default.id
  schema_validation_enabled = false

  body = jsonencode({
    properties = {
      isRegex = each.value.isRegex
      pattern = each.value.pattern
    }
  })
}

resource "azapi_resource" "buddy_connection" {
  type      = "Microsoft.CognitiveServices/accounts/connections@2026-11-15-preview"
  name      = "${local.resource_prefix}-${local.foundry_connection_name}-connection"
  parent_id = azurerm_cognitive_account.briefing-tool-foundry.id

  schema_validation_enabled = false

  body = {
    properties = {
      category = "ModelGateway"
      target   = local.foundry_connection_target
      authType = "ApiKey"
      credentials = {
        key =  local.foundry_connection_api_key
      }
      metadata = {
        authConfig          = local.foundry_connection_auth_config
        authHeaderFormat    = local.foundry_connection_header_format
        authHeaderName      = local.foundry_connection_header_name
        customHeaders       = "{}"
        deploymentInPath    = "true"
        inferenceAPIVersion = "2024-10-21"
        models              = local.foundry_connection_models
      }
    }
  }
}
