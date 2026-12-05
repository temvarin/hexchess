using 'main.bicep'

param registry = 'ghcr.io/temvarin'
param imageTag = readEnvironmentVariable('HEXCHESS_IMAGE_TAG', 'latest')
param budgetStartDate = readEnvironmentVariable('HEXCHESS_BUDGET_START', '2026-12-01')
