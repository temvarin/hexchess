// HexChess on Azure for Students (swedencentral: single Consumption ACA min=0/max=1 + Blob Storage CAS, ~$0.01/month).
// Validate: az bicep build --file infra/main.bicep --stdout > $null && az bicep lint --file infra/main.bicep
// Deploy:   az deployment group create -g rg-hexchess -f infra/main.bicep -p infra/main.bicepparam

targetScope = 'resourceGroup'

@description('Allowed Azure for Students region (e.g. swedencentral).')
param location string = resourceGroup().location

@description('Base prefix for resource names.')
param namePrefix string = 'hexchess'

@description('Container registry and owner (e.g. ghcr.io/temvarin).')
param registry string = 'ghcr.io/temvarin'

@description('Container image tag (typically git commit SHA).')
param imageTag string = 'latest'

@description('Monthly budget threshold in billing currency.')
param budgetAmount int = 3

@description('Budget start date (yyyy-MM-01).')
param budgetStartDate string = '2026-12-01'

@description('Optional alert email addresses; budget resource is created when non-empty.')
param budgetContactEmails array = []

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
// 3. Managed Identity + Azure Container Apps (minReplicas: 0, maxReplicas: 1)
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

resource managedEnv 'Microsoft.App/managedEnvironments@2025-01-01' = {
  name: 'cae-${namePrefix}'
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: workspace.properties.customerId
        sharedKey: workspace.listKeys().primarySharedKey
      }
    }
  }
}

resource containerApp 'Microsoft.App/containerApps@2025-01-01' = {
  name: namePrefix
  location: location
  dependsOn: [roomsContributor]
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${appIdentity.id}': {} }
  }
  properties: {
    environmentId: managedEnv.id
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        transport: 'http'
        allowInsecure: false
      }
    }
    template: {
      containers: [
        {
          name: namePrefix
          image: '${registry}/${namePrefix}:${imageTag}'
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            { name: 'HexChess__StorageUri', value: blobEndpoint }
            { name: 'AZURE_CLIENT_ID', value: appIdentity.properties.clientId }
            { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: insights.properties.ConnectionString }
          ]
          probes: [
            {
              type: 'Liveness'
              httpGet: { path: '/healthz', port: 8080 }
              periodSeconds: 30
            }
            {
              type: 'Startup'
              httpGet: { path: '/healthz', port: 8080 }
              periodSeconds: 2
              timeoutSeconds: 3
              failureThreshold: 30
            }
          ]
        }
      ]
      scale: {
        minReplicas: 0
        maxReplicas: 1
        rules: [
          {
            name: 'http'
            http: { metadata: { concurrentRequests: '25' } }
          }
        ]
      }
    }
  }
}

output appFqdn string = containerApp.properties.configuration.ingress.fqdn
output storageAccountName string = storage.name
