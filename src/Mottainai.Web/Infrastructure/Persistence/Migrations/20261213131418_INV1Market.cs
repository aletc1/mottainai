using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mottainai.Web.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class INV1Market : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // xmin (the row version of market_refresh_runs) is a system column every table already has: nothing to create.
            migrationBuilder.CreateTable(
                name: "fx_rates",
                columns: table => new
                {
                    rate_date = table.Column<DateOnly>(type: "date", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    eur_rate = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: false),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fx_rates", x => new { x.rate_date, x.currency });
                });

            migrationBuilder.CreateTable(
                name: "market_instruments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    isin = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    asset_class = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    asset_class_origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    etp_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    display_ticker = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    subtitle = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    country = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    venue = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    logo_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    derivatives = table.Column<string[]>(type: "text[]", nullable: false),
                    popularity_rank = table.Column<int>(type: "integer", nullable: true),
                    search_text = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_instruments", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "market_refresh_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    scope = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    window_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    trigger = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lease_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    attempt = table.Column<int>(type: "integer", nullable: false),
                    total = table.Column<int>(type: "integer", nullable: false),
                    ok = table.Column<int>(type: "integer", nullable: false),
                    failed = table.Column<int>(type: "integer", nullable: false),
                    skipped = table.Column<int>(type: "integer", nullable: false),
                    error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_refresh_runs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "market_source_health",
                columns: table => new
                {
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    last_success_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_failure_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    consecutive_failures = table.Column<int>(type: "integer", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_source_health", x => x.source);
                });

            migrationBuilder.CreateTable(
                name: "asset_descriptions",
                columns: table => new
                {
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    source_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    wikidata_id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    licence = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_asset_descriptions", x => new { x.instrument_id, x.language });
                    table.ForeignKey(
                        name: "fk_asset_descriptions_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "broker_catalog",
                columns: table => new
                {
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    raw_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    sector_text = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    country = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    issuer = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    indices = table.Column<string[]>(type: "text[]", nullable: false),
                    derivatives = table.Column<string[]>(type: "text[]", nullable: false),
                    popularity_rank = table.Column<int>(type: "integer", nullable: true),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_broker_catalog", x => new { x.source, x.instrument_id });
                    table.ForeignKey(
                        name: "fk_broker_catalog_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "company_profiles",
                columns: table => new
                {
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    sector = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    industry = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    country = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    logo_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    website = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_company_profiles", x => new { x.instrument_id, x.source });
                    table.ForeignKey(
                        name: "fk_company_profiles_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "index_memberships",
                columns: table => new
                {
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    index_key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    as_of = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_index_memberships", x => new { x.instrument_id, x.index_key });
                    table.ForeignKey(
                        name: "fk_index_memberships_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "instrument_risk_metrics",
                columns: table => new
                {
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    basis = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    as_of_date = table.Column<DateOnly>(type: "date", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    years_of_history = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: false),
                    annualised_return10y = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    annualised_return5y = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    volatility = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    max_drawdown = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    best_year = table.Column<int>(type: "integer", nullable: true),
                    best_year_return = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    worst_year = table.Column<int>(type: "integer", nullable: true),
                    worst_year_return = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    total_return = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    worst12months = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    return_risk_ratio = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    positive_months_pct = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    computed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_instrument_risk_metrics", x => new { x.instrument_id, x.basis });
                    table.ForeignKey(
                        name: "fk_instrument_risk_metrics_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "instrument_symbols",
                columns: table => new
                {
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    symbol = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    exchange_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_instrument_symbols", x => new { x.instrument_id, x.provider });
                    table.ForeignKey(
                        name: "fk_instrument_symbols_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "market_daily_bars",
                columns: table => new
                {
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bar_date = table.Column<DateOnly>(type: "date", nullable: false),
                    open = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                    high = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                    low = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                    close = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: false),
                    adj_close = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: false),
                    volume = table.Column<long>(type: "bigint", nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_daily_bars", x => new { x.instrument_id, x.bar_date });
                    table.ForeignKey(
                        name: "fk_market_daily_bars_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "market_dividend_stats",
                columns: table => new
                {
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    annual_rate = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                    next_ex_date = table.Column<DateOnly>(type: "date", nullable: true),
                    payout_ratio = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    distribution = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_dividend_stats", x => x.instrument_id);
                    table.ForeignKey(
                        name: "fk_market_dividend_stats_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "market_dividends",
                columns: table => new
                {
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ex_date = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_dividends", x => new { x.instrument_id, x.ex_date });
                    table.ForeignKey(
                        name: "fk_market_dividends_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "market_intraday_cache",
                columns: table => new
                {
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_date = table.Column<DateOnly>(type: "date", nullable: false),
                    bars = table.Column<string>(type: "jsonb", nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_intraday_cache", x => new { x.instrument_id, x.session_date });
                    table.ForeignKey(
                        name: "fk_market_intraday_cache_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "market_quotes",
                columns: table => new
                {
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    price = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: false),
                    change = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                    change_percent = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    day_low = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                    day_high = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                    low52week = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                    high52week = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                    previous_close = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                    volume = table.Column<long>(type: "bigint", nullable: true),
                    exchange = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    market_time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_market_quotes", x => x.instrument_id);
                    table.ForeignKey(
                        name: "fk_market_quotes_market_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "market_instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_broker_catalog_instrument_id",
                table: "broker_catalog",
                column: "instrument_id");

            migrationBuilder.CreateIndex(
                name: "ix_market_instruments_is_active_asset_class_popularity_rank",
                table: "market_instruments",
                columns: new[] { "is_active", "asset_class", "popularity_rank" });

            migrationBuilder.CreateIndex(
                name: "ix_market_instruments_isin",
                table: "market_instruments",
                column: "isin",
                unique: true,
                filter: "isin IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_market_instruments_key",
                table: "market_instruments",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_market_refresh_runs_status_lease_until",
                table: "market_refresh_runs",
                columns: new[] { "status", "lease_until" });

            migrationBuilder.CreateIndex(
                name: "ux_market_runs_running",
                table: "market_refresh_runs",
                columns: new[] { "kind", "scope" },
                unique: true,
                filter: "status = 'Running'");

            migrationBuilder.CreateIndex(
                name: "ux_market_runs_window",
                table: "market_refresh_runs",
                columns: new[] { "kind", "scope", "window_at" },
                unique: true,
                filter: "window_at IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "asset_descriptions");

            migrationBuilder.DropTable(
                name: "broker_catalog");

            migrationBuilder.DropTable(
                name: "company_profiles");

            migrationBuilder.DropTable(
                name: "fx_rates");

            migrationBuilder.DropTable(
                name: "index_memberships");

            migrationBuilder.DropTable(
                name: "instrument_risk_metrics");

            migrationBuilder.DropTable(
                name: "instrument_symbols");

            migrationBuilder.DropTable(
                name: "market_daily_bars");

            migrationBuilder.DropTable(
                name: "market_dividend_stats");

            migrationBuilder.DropTable(
                name: "market_dividends");

            migrationBuilder.DropTable(
                name: "market_intraday_cache");

            migrationBuilder.DropTable(
                name: "market_quotes");

            migrationBuilder.DropTable(
                name: "market_refresh_runs");

            migrationBuilder.DropTable(
                name: "market_source_health");

            migrationBuilder.DropTable(
                name: "market_instruments");
        }
    }
}
