// Monthly cost budget on the resource group, with e-mail alerts. The amount and the address are parameters (the address is
// personal data and the repository is public, so it comes from the azd environment and is never committed).

param budgetName string

@description('Monthly amount in the billing currency.')
param amount int

param contactEmail string

// Fixed on purpose. Changing the start date of an existing budget is not guaranteed to be accepted (it is treated as
// immutable by common tooling), so a date that follows the clock (utcNow) could make the first deployment of a new month
// fail. The date is not sensitive.
@description('First day of the month in which the budget starts. Must be the first of a month.')
param startDate string = '2026-12-01'

resource budget 'Microsoft.Consumption/budgets@2023-11-01' = {
  name: budgetName
  properties: {
    category: 'Cost'
    amount: amount
    timeGrain: 'Monthly'
    timePeriod: { startDate: startDate }
    notifications: {
      actual80: {
        enabled: true
        operator: 'GreaterThan'
        threshold: 80
        thresholdType: 'Actual'
        contactEmails: [contactEmail]
      }
      forecast100: {
        enabled: true
        operator: 'GreaterThan'
        threshold: 100
        thresholdType: 'Forecasted'
        contactEmails: [contactEmail]
      }
    }
  }
}
