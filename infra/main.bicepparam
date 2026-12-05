using 'main.bicep'

param budgetStartDate = readEnvironmentVariable('HEXCHESS_BUDGET_START', '2026-12-01')
param budgetContactEmails = empty(readEnvironmentVariable('HEXCHESS_BUDGET_EMAILS', '')) ? [] : split(readEnvironmentVariable('HEXCHESS_BUDGET_EMAILS', ''), ',')
