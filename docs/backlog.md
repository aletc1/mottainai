# Backlog

Things found while building a session that belong to a later one. Each entry says what, why and where it goes.

## For S11 (hardening)

- **A screen for the family's time zone.** `tenants.time_zone` exists (default `Europe/Madrid`, shown in `/auth/me`) but nothing sets it: a family outside Spain needs an Owner-only endpoint and a control on the Account page, with the zone validated against `TenantTimeZone.Resolve` (the chiseled production image may carry no tz database, so only Europe/Madrid is guaranteed there).
- **A covering index for the dashboard's grouped scans.** `GET /api/dashboard/overview` and `/categories` group the booked movements of a family by category, currency and month. If they are slow on the real history, try
  `CREATE INDEX ... ON transactions (tenant_id, status, booking_date) INCLUDE (category_id, amount, currency)`. The dashboard itself adds no index; measure in production before adding it.
- **Charts rely on `style-src 'unsafe-inline'`.** S9's policy allows it (`SecurityHeadersMiddleware`), and Recharts writes inline `style` attributes. The dashboard does not use shadcn's injected `<style>` element (`config={{}}`). Tightening `style-src` later would mean another chart approach or a nonce. The manifest and the icons are same-origin and need nothing.
- **Rate limit of `/auth`.** Every page load asks `/auth/me`; the production limit is 120 a minute per address, which a person clicking quickly across several pages of the dashboard can approach. The e2e stack raises it (`Auth__AuthRequestsPerMinute`). Consider a separate, higher bucket for `GET /auth/me` and `/auth/csrf`.

## Dashboard follow-ups

- Collapse the filters of the transactions page behind a "Filters" disclosure below 640 px; on a phone they take more than a screen.
- A selector for which balance type (`CLBD`, `ITAV`) the accounts total uses; today it is the one balance the account shows.
- The average could skip a month a person marks as unusual (a holiday, a one-off purchase).
