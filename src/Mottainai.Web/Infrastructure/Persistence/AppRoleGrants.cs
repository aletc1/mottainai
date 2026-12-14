using Microsoft.EntityFrameworkCore;

namespace Mottainai.Web.Infrastructure.Persistence;

/// <summary>
/// Narrows what the application role (<c>mottainai_app</c>) may do on the few tables where data manipulation on everything is too much.
/// <c>infra/dbinit/roles.sql</c> gives it DML on every table the owner creates, but those tables do not exist when that script runs, so
/// this runs after every migration, as the owner. Without the role (local development, where the user is a superuser) it does nothing.
/// </summary>
public static class AppRoleGrants
{
    private const string Sql = """
        DO $$
        BEGIN
          IF EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = 'mottainai_app') THEN
            -- The application never touches the migration history.
            REVOKE ALL ON TABLE "__EFMigrationsHistory" FROM mottainai_app;
            -- Reference data is changed by the migrate step only.
            REVOKE INSERT, UPDATE, DELETE, TRUNCATE ON TABLE mcc_map FROM mottainai_app;
            -- The audit trail can be appended to and read, never altered.
            REVOKE UPDATE, DELETE, TRUNCATE ON TABLE audit_log FROM mottainai_app;
            -- The key ring that protects the session cookies is only ever read and appended to.
            REVOKE UPDATE, DELETE, TRUNCATE ON TABLE data_protection_keys FROM mottainai_app;
            -- A run of the weekly funnel is an immutable snapshot: written once, never changed (INV-6). Its metrics may be dropped after the retention window, never edited.
            REVOKE UPDATE, DELETE ON TABLE funnel_runs, funnel_evaluations, focus_changes FROM mottainai_app;
            REVOKE UPDATE ON TABLE funnel_metrics FROM mottainai_app;
          END IF;
        END
        $$;
        """;

    public static Task ApplyAsync(MottainaiDbContext db, CancellationToken cancellationToken = default) =>
        db.Database.ExecuteSqlRawAsync(Sql, cancellationToken);
}
