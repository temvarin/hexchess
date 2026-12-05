// HexChess on Azure for Students (norwayeast: App Service Linux F1 + Blob Storage CAS, ~$0.01/month).
// Validate: az bicep build --file infra/main.bicep --stdout > $null && az bicep lint --file infra/main.bicep
// Deploy:   az deployment group create -g rg-hexchess -f infra/main.bicep -p infra/main.bicepparam

targetScope = 'resourceGroup'

@description('Allowed Azure for Students region (e.g. norwayeast).')
param location string = resourceGroup().location

@description('Base prefix for resource names.')
param namePrefix string = 'hexchess'

@description('Monthly budget threshold in billing currency.')
param budgetAmount int = 3

@description('Budget start date (yyyy-MM-01).')
param budgetStartDate string = '2026-12-01'

@description('Optional alert email addresses; budget resource is created when non-empty.')
param budgetContactEmails array = []

var suffix = take(uniqueString(resourceGroup().id), 6)
var storageName = take('st${replace(namePrefix, '-', '')}${uniqueString(resourceGroup().id)}', 24)
var blobEndpoint = 'https://${storageName}.blob.${az.environment().suffixes.storage}/'
var blobDataContributorRoleId = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'

// -----------------------------------------------------------------------------
// 1. Observability (free 5 GB/month tier, 0.1 GB/day ingestion cap) & Budget
// -----------------------------------------------------------------------------

resource workspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-${namePrefix}'
  location: location
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
    workspaceCapping: { dailyQuotaGb: json('0.1') }
  }
}

resource insights 'Microsoft.Insights/components@2020-02-02' = {
  name: 'appi-${namePrefix}'
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: workspace.id
    IngestionMode: 'LogAnalytics'
  }
}

resource budget 'Microsoft.Consumption/budgets@2023-05-01' = if (!empty(budgetContactEmails)) {
  name: 'budget-${namePrefix}'
  properties: {
    category: 'Cost'
    amount: budgetAmount
    timeGrain: 'Monthly'
    timePeriod: { startDate: budgetStartDate }
    notifications: {
      half: {
        enabled: true
        operator: 'GreaterThan'
        threshold: 50
        thresholdType: 'Actual'
        contactEmails: budgetContactEmails
      }
      all: {
        enabled: true
        operator: 'GreaterThan'
        threshold: 100
        thresholdType: 'Actual'
        contactEmails: budgetContactEmails
      }
    }
  }
}

// -----------------------------------------------------------------------------
// 2. Storage Account (zero shared keys, Managed Identity RBAC, 7-day room TTL)
// -----------------------------------------------------------------------------

resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: storageName
  location: location
  kind: 'StorageV2'
  sku: { name: 'Standard_LRS' }
  properties: {
    accessTier: 'Hot'
    allowBlobPublicAccess: false
    allowSharedKeyAccess: false
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
  }

  resource blobService 'blobServices' = {
    name: 'default'

    resource rooms 'containers' = {
      name: 'rooms'
      properties: { publicAccess: 'None' }
    }
  }

  resource lifecycle 'managementPolicies' = {
    name: 'default'
    properties: {
      policy: {
        rules: [
          {
            enabled: true
            name: 'expire-abandoned-rooms'
            type: 'Lifecycle'
            definition: {
              filters: {
                blobTypes: ['blockBlob']
                prefixMatch: ['rooms/']
              }
              actions: {
                baseBlob: {
                  delete: { daysAfterCreationGreaterThan: 7 }
                }
              }
            }
          }
        ]
      }
    }
  }
}

// -----------------------------------------------------------------------------
// 3. Managed Identity + App Service Linux Free (F1, .NET 10)
// -----------------------------------------------------------------------------

resource appIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-${namePrefix}'
  location: location
}

resource roomsContributor 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage::blobService::rooms
  name: guid(storage::blobService::rooms.id, appIdentity.id, blobDataContributorRoleId)
  properties: {
    principalId: appIdentity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', blobDataContributorRoleId)
  }
}

resource appPlan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: 'asp-${namePrefix}'
  location: location
  kind: 'linux'
  sku: {
    name: 'F1'
    tier: 'Free'
  }
  properties: {
    reserved: true
  }
}

resource webApp 'Microsoft.Web/sites@2024-04-01' = {
  name: 'app-${namePrefix}-${suffix}'
  location: location
  kind: 'app,linux'
  dependsOn: [roomsContributor]
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${appIdentity.id}': {} }
  }
  properties: {
    serverFarmId: appPlan.id
    httpsOnly: true
    publicNetworkAccess: 'Enabled'
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      appCommandLine: 'dotnet HexChess.Server.dll'
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
      http20Enabled: true
      appSettings: [
        { name: 'HexChess__StorageUri', value: blobEndpoint }
        { name: 'AZURE_CLIENT_ID', value: appIdentity.properties.clientId }
        { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: insights.properties.ConnectionString }
      ]
    }
  }
}

resource noFtpPassword 'Microsoft.Web/sites/basicPublishingCredentialsPolicies@2024-04-01' = {
  parent: webApp
  name: 'ftp'
  properties: { allow: false }
}

resource noScmPassword 'Microsoft.Web/sites/basicPublishingCredentialsPolicies@2024-04-01' = {
  parent: webApp
  name: 'scm'
  properties: { allow: false }
}

output appFqdn string = webApp.properties.defaultHostName
output webAppName string = webApp.name
output storageAccountName string = storage.name
