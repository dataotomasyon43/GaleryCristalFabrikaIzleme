using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FactoryMonitor.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "backup_history",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    started_at_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    finished_at_utc = table.Column<long>(type: "INTEGER", nullable: true),
                    outcome = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    file_path = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    size_bytes = table.Column<long>(type: "INTEGER", nullable: true),
                    error = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_backup_history", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "brand_assets",
                columns: table => new
                {
                    key = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    data = table.Column<byte[]>(type: "BLOB", nullable: false),
                    updated_at_utc = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_brand_assets", x => x.key);
                });

            migrationBuilder.CreateTable(
                name: "collector_commands",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    request_json = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    created_at_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    completed_at_utc = table.Column<long>(type: "INTEGER", nullable: true),
                    result_json = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_collector_commands", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "collector_status",
                columns: table => new
                {
                    service_name = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    host_name = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    version = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    started_at_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    heartbeat_at_utc = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_collector_status", x => x.service_name);
                });

            migrationBuilder.CreateTable(
                name: "machines",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    name = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    code = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    category = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    sort_order = table.Column<int>(type: "INTEGER", nullable: false),
                    icon = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    has_gas_meter = table.Column<bool>(type: "INTEGER", nullable: false),
                    is_active = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_machines", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "report_templates",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    name = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    report_type = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    definition_json = table.Column<string>(type: "TEXT", maxLength: -1, nullable: false),
                    created_at_utc = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_report_templates", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "roles",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    name = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    permissions = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_roles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "shift_definitions",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    name = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    start_time = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    end_time = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    is_active = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shift_definitions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "system_settings",
                columns: table => new
                {
                    key = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    value = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    updated_at_utc = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_system_settings", x => x.key);
                });

            migrationBuilder.CreateTable(
                name: "daily_aggregates",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    machine_id = table.Column<int>(type: "INTEGER", nullable: false),
                    metric = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    source = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    period_start_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    period_end_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    value = table.Column<double>(type: "REAL", nullable: false),
                    coverage_percent = table.Column<double>(type: "REAL", nullable: false),
                    is_simulated = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_aggregates", x => x.id);
                    table.ForeignKey(
                        name: "fk_daily_aggregates_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "energy_samples",
                columns: table => new
                {
                    machine_id = table.Column<int>(type: "INTEGER", nullable: false),
                    timestamp_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    total_kwh = table.Column<double>(type: "REAL", nullable: true),
                    power_kw = table.Column<double>(type: "REAL", nullable: true),
                    current_average = table.Column<double>(type: "REAL", nullable: true),
                    quality = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    is_simulated = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_energy_samples", x => new { x.machine_id, x.timestamp_utc });
                    table.ForeignKey(
                        name: "fk_energy_samples_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "gas_samples",
                columns: table => new
                {
                    machine_id = table.Column<int>(type: "INTEGER", nullable: false),
                    timestamp_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    total_m3 = table.Column<double>(type: "REAL", nullable: true),
                    quality = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    is_simulated = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_gas_samples", x => new { x.machine_id, x.timestamp_utc });
                    table.ForeignKey(
                        name: "fk_gas_samples_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "hourly_aggregates",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    machine_id = table.Column<int>(type: "INTEGER", nullable: false),
                    metric = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    source = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    period_start_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    period_end_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    value = table.Column<double>(type: "REAL", nullable: false),
                    coverage_percent = table.Column<double>(type: "REAL", nullable: false),
                    is_simulated = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_hourly_aggregates", x => x.id);
                    table.ForeignKey(
                        name: "fk_hourly_aggregates_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "machine_events",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    machine_id = table.Column<int>(type: "INTEGER", nullable: false),
                    timestamp_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    type = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    is_simulated = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_machine_events", x => x.id);
                    table.ForeignKey(
                        name: "fk_machine_events_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "monthly_aggregates",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    machine_id = table.Column<int>(type: "INTEGER", nullable: false),
                    metric = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    source = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    period_start_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    period_end_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    value = table.Column<double>(type: "REAL", nullable: false),
                    coverage_percent = table.Column<double>(type: "REAL", nullable: false),
                    is_simulated = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_monthly_aggregates", x => x.id);
                    table.ForeignKey(
                        name: "fk_monthly_aggregates_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "plc_connections",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    name = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    role = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    machine_id = table.Column<int>(type: "INTEGER", nullable: true),
                    family = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    protocol = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    ip_address = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    port = table.Column<int>(type: "INTEGER", nullable: false),
                    unit_id = table.Column<byte>(type: "INTEGER", nullable: false),
                    timeout_ms = table.Column<int>(type: "INTEGER", nullable: false),
                    reconnect_delay_ms = table.Column<int>(type: "INTEGER", nullable: false),
                    is_enabled = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plc_connections", x => x.id);
                    table.CheckConstraint("ck_plc_connections_enabled_ip", "not is_enabled or ip_address is not null");
                    table.ForeignKey(
                        name: "fk_plc_connections_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "production_samples",
                columns: table => new
                {
                    machine_id = table.Column<int>(type: "INTEGER", nullable: false),
                    timestamp_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    total_ton = table.Column<double>(type: "REAL", nullable: true),
                    ton_per_hour = table.Column<double>(type: "REAL", nullable: true),
                    quality = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    is_simulated = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_production_samples", x => new { x.machine_id, x.timestamp_utc });
                    table.ForeignKey(
                        name: "fk_production_samples_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "screen_layouts",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    machine_id = table.Column<int>(type: "INTEGER", nullable: false),
                    version = table.Column<int>(type: "INTEGER", nullable: false),
                    status = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    canvas_width = table.Column<double>(type: "REAL", nullable: false),
                    canvas_height = table.Column<double>(type: "REAL", nullable: false),
                    created_at_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    published_at_utc = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_screen_layouts", x => x.id);
                    table.ForeignKey(
                        name: "fk_screen_layouts_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "weekly_aggregates",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    machine_id = table.Column<int>(type: "INTEGER", nullable: false),
                    metric = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    source = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    period_start_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    period_end_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    value = table.Column<double>(type: "REAL", nullable: false),
                    coverage_percent = table.Column<double>(type: "REAL", nullable: false),
                    is_simulated = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_weekly_aggregates", x => x.id);
                    table.ForeignKey(
                        name: "fk_weekly_aggregates_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    user_name = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    display_name = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    password_hash = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    role_id = table.Column<int>(type: "INTEGER", nullable: false),
                    is_active = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                    table.ForeignKey(
                        name: "fk_users_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "shift_aggregates",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    shift_definition_id = table.Column<int>(type: "INTEGER", nullable: false),
                    machine_id = table.Column<int>(type: "INTEGER", nullable: false),
                    metric = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    source = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    period_start_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    period_end_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    value = table.Column<double>(type: "REAL", nullable: false),
                    coverage_percent = table.Column<double>(type: "REAL", nullable: false),
                    is_simulated = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shift_aggregates", x => x.id);
                    table.ForeignKey(
                        name: "fk_shift_aggregates_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_shift_aggregates_shift_definitions_shift_definition_id",
                        column: x => x.shift_definition_id,
                        principalTable: "shift_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "communication_events",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    connection_id = table.Column<int>(type: "INTEGER", nullable: false),
                    timestamp_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    type = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    detail = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_communication_events", x => x.id);
                    table.ForeignKey(
                        name: "fk_communication_events_plc_connections_connection_id",
                        column: x => x.connection_id,
                        principalTable: "plc_connections",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "plc_tags",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    connection_id = table.Column<int>(type: "INTEGER", nullable: false),
                    name = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    address = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    data_type = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    word_order = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    byte_order = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    scale = table.Column<double>(type: "REAL", nullable: false),
                    offset = table.Column<double>(type: "REAL", nullable: false),
                    unit = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    decimals = table.Column<int>(type: "INTEGER", nullable: false),
                    polling_group = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    verification = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    is_active = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plc_tags", x => x.id);
                    table.ForeignKey(
                        name: "fk_plc_tags_plc_connections_connection_id",
                        column: x => x.connection_id,
                        principalTable: "plc_connections",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "widget_groups",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    layout_id = table.Column<int>(type: "INTEGER", nullable: false),
                    name = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_widget_groups", x => x.id);
                    table.ForeignKey(
                        name: "fk_widget_groups_screen_layouts_layout_id",
                        column: x => x.layout_id,
                        principalTable: "screen_layouts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "audit_logs",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    timestamp_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    user_id = table.Column<int>(type: "INTEGER", nullable: true),
                    action = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    target = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    detail_json = table.Column<string>(type: "TEXT", maxLength: -1, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_logs", x => x.id);
                    table.ForeignKey(
                        name: "fk_audit_logs_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "alarm_definitions",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    name = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    tag_id = table.Column<int>(type: "INTEGER", nullable: false),
                    condition = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    threshold = table.Column<double>(type: "REAL", nullable: false),
                    hysteresis = table.Column<double>(type: "REAL", nullable: false),
                    delay_seconds = table.Column<int>(type: "INTEGER", nullable: false),
                    severity = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    is_active = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alarm_definitions", x => x.id);
                    table.ForeignKey(
                        name: "fk_alarm_definitions_plc_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "plc_tags",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "data_quality_events",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    tag_id = table.Column<int>(type: "INTEGER", nullable: false),
                    timestamp_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    quality = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    detail = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_data_quality_events", x => x.id);
                    table.ForeignKey(
                        name: "fk_data_quality_events_plc_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "plc_tags",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "energy_tag_mappings",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    machine_id = table.Column<int>(type: "INTEGER", nullable: true),
                    metric = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    tag_id = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_energy_tag_mappings", x => x.id);
                    table.ForeignKey(
                        name: "fk_energy_tag_mappings_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_energy_tag_mappings_plc_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "plc_tags",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "gas_tag_mappings",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    machine_id = table.Column<int>(type: "INTEGER", nullable: true),
                    metric = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    tag_id = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_gas_tag_mappings", x => x.id);
                    table.ForeignKey(
                        name: "fk_gas_tag_mappings_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_gas_tag_mappings_plc_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "plc_tags",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "live_values",
                columns: table => new
                {
                    tag_id = table.Column<int>(type: "INTEGER", nullable: false),
                    value = table.Column<double>(type: "REAL", nullable: true),
                    quality = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    read_at_utc = table.Column<long>(type: "INTEGER", nullable: true),
                    is_simulated = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_live_values", x => x.tag_id);
                    table.ForeignKey(
                        name: "fk_live_values_plc_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "plc_tags",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tag_samples",
                columns: table => new
                {
                    tag_id = table.Column<int>(type: "INTEGER", nullable: false),
                    timestamp_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    value = table.Column<double>(type: "REAL", nullable: true),
                    quality = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    is_simulated = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tag_samples", x => new { x.tag_id, x.timestamp_utc });
                    table.ForeignKey(
                        name: "fk_tag_samples_plc_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "plc_tags",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "screen_widgets",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    layout_id = table.Column<int>(type: "INTEGER", nullable: false),
                    group_id = table.Column<int>(type: "INTEGER", nullable: true),
                    widget_type = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    tag_id = table.Column<int>(type: "INTEGER", nullable: true),
                    x = table.Column<double>(type: "REAL", nullable: false),
                    y = table.Column<double>(type: "REAL", nullable: false),
                    width = table.Column<double>(type: "REAL", nullable: false),
                    height = table.Column<double>(type: "REAL", nullable: false),
                    z_index = table.Column<int>(type: "INTEGER", nullable: false),
                    is_locked = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_screen_widgets", x => x.id);
                    table.ForeignKey(
                        name: "fk_screen_widgets_plc_tags_tag_id",
                        column: x => x.tag_id,
                        principalTable: "plc_tags",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_screen_widgets_screen_layouts_layout_id",
                        column: x => x.layout_id,
                        principalTable: "screen_layouts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_screen_widgets_widget_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "widget_groups",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "alarm_events",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    alarm_definition_id = table.Column<int>(type: "INTEGER", nullable: true),
                    machine_id = table.Column<int>(type: "INTEGER", nullable: true),
                    severity = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    message = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    value = table.Column<double>(type: "REAL", nullable: true),
                    raised_at_utc = table.Column<long>(type: "INTEGER", nullable: false),
                    cleared_at_utc = table.Column<long>(type: "INTEGER", nullable: true),
                    acknowledged_at_utc = table.Column<long>(type: "INTEGER", nullable: true),
                    acknowledged_by_user_id = table.Column<int>(type: "INTEGER", nullable: true),
                    is_simulated = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alarm_events", x => x.id);
                    table.ForeignKey(
                        name: "fk_alarm_events_alarm_definitions_alarm_definition_id",
                        column: x => x.alarm_definition_id,
                        principalTable: "alarm_definitions",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_alarm_events_machines_machine_id",
                        column: x => x.machine_id,
                        principalTable: "machines",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_alarm_events_users_acknowledged_by_user_id",
                        column: x => x.acknowledged_by_user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "widget_properties",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    widget_id = table.Column<int>(type: "INTEGER", nullable: false),
                    key = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    value = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_widget_properties", x => x.id);
                    table.ForeignKey(
                        name: "fk_widget_properties_screen_widgets_widget_id",
                        column: x => x.widget_id,
                        principalTable: "screen_widgets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_alarm_definitions_tag_id",
                table: "alarm_definitions",
                column: "tag_id");

            migrationBuilder.CreateIndex(
                name: "ix_alarm_events_acknowledged_by_user_id",
                table: "alarm_events",
                column: "acknowledged_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_alarm_events_alarm_definition_id",
                table: "alarm_events",
                column: "alarm_definition_id");

            migrationBuilder.CreateIndex(
                name: "ix_alarm_events_machine_id_raised_at_utc",
                table: "alarm_events",
                columns: new[] { "machine_id", "raised_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_alarm_events_raised_at_utc",
                table: "alarm_events",
                column: "raised_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_timestamp_utc",
                table: "audit_logs",
                column: "timestamp_utc");

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_user_id",
                table: "audit_logs",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_communication_events_connection_id_timestamp_utc",
                table: "communication_events",
                columns: new[] { "connection_id", "timestamp_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_daily_aggregates_machine_id_metric_source_period_start_utc",
                table: "daily_aggregates",
                columns: new[] { "machine_id", "metric", "source", "period_start_utc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_data_quality_events_tag_id_timestamp_utc",
                table: "data_quality_events",
                columns: new[] { "tag_id", "timestamp_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_energy_tag_mappings_machine_id_metric",
                table: "energy_tag_mappings",
                columns: new[] { "machine_id", "metric" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_energy_tag_mappings_metric",
                table: "energy_tag_mappings",
                column: "metric",
                unique: true,
                filter: "machine_id is null");

            migrationBuilder.CreateIndex(
                name: "ix_energy_tag_mappings_tag_id",
                table: "energy_tag_mappings",
                column: "tag_id");

            migrationBuilder.CreateIndex(
                name: "ix_gas_tag_mappings_machine_id_metric",
                table: "gas_tag_mappings",
                columns: new[] { "machine_id", "metric" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_gas_tag_mappings_metric",
                table: "gas_tag_mappings",
                column: "metric",
                unique: true,
                filter: "machine_id is null");

            migrationBuilder.CreateIndex(
                name: "ix_gas_tag_mappings_tag_id",
                table: "gas_tag_mappings",
                column: "tag_id");

            migrationBuilder.CreateIndex(
                name: "ix_hourly_aggregates_machine_id_metric_source_period_start_utc",
                table: "hourly_aggregates",
                columns: new[] { "machine_id", "metric", "source", "period_start_utc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_machine_events_machine_id_timestamp_utc",
                table: "machine_events",
                columns: new[] { "machine_id", "timestamp_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_machines_code",
                table: "machines",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_monthly_aggregates_machine_id_metric_source_period_start_utc",
                table: "monthly_aggregates",
                columns: new[] { "machine_id", "metric", "source", "period_start_utc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_plc_connections_machine_id",
                table: "plc_connections",
                column: "machine_id");

            migrationBuilder.CreateIndex(
                name: "ix_plc_connections_name",
                table: "plc_connections",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_plc_tags_connection_id_name",
                table: "plc_tags",
                columns: new[] { "connection_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_report_templates_name",
                table: "report_templates",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_roles_name",
                table: "roles",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_screen_layouts_machine_id_version",
                table: "screen_layouts",
                columns: new[] { "machine_id", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_screen_layouts_published",
                table: "screen_layouts",
                column: "machine_id",
                unique: true,
                filter: "status = 'Published'");

            migrationBuilder.CreateIndex(
                name: "ix_screen_widgets_group_id",
                table: "screen_widgets",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "ix_screen_widgets_layout_id",
                table: "screen_widgets",
                column: "layout_id");

            migrationBuilder.CreateIndex(
                name: "ix_screen_widgets_tag_id",
                table: "screen_widgets",
                column: "tag_id");

            migrationBuilder.CreateIndex(
                name: "ix_shift_aggregates_machine_id_metric_source_period_start_utc",
                table: "shift_aggregates",
                columns: new[] { "machine_id", "metric", "source", "period_start_utc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_shift_aggregates_shift_definition_id",
                table: "shift_aggregates",
                column: "shift_definition_id");

            migrationBuilder.CreateIndex(
                name: "ix_tag_samples_timestamp_utc",
                table: "tag_samples",
                column: "timestamp_utc");

            migrationBuilder.CreateIndex(
                name: "ix_users_role_id",
                table: "users",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "ix_users_user_name",
                table: "users",
                column: "user_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_weekly_aggregates_machine_id_metric_source_period_start_utc",
                table: "weekly_aggregates",
                columns: new[] { "machine_id", "metric", "source", "period_start_utc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_widget_groups_layout_id",
                table: "widget_groups",
                column: "layout_id");

            migrationBuilder.CreateIndex(
                name: "ix_widget_properties_widget_id_key",
                table: "widget_properties",
                columns: new[] { "widget_id", "key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "alarm_events");

            migrationBuilder.DropTable(
                name: "audit_logs");

            migrationBuilder.DropTable(
                name: "backup_history");

            migrationBuilder.DropTable(
                name: "brand_assets");

            migrationBuilder.DropTable(
                name: "collector_commands");

            migrationBuilder.DropTable(
                name: "collector_status");

            migrationBuilder.DropTable(
                name: "communication_events");

            migrationBuilder.DropTable(
                name: "daily_aggregates");

            migrationBuilder.DropTable(
                name: "data_quality_events");

            migrationBuilder.DropTable(
                name: "energy_samples");

            migrationBuilder.DropTable(
                name: "energy_tag_mappings");

            migrationBuilder.DropTable(
                name: "gas_samples");

            migrationBuilder.DropTable(
                name: "gas_tag_mappings");

            migrationBuilder.DropTable(
                name: "hourly_aggregates");

            migrationBuilder.DropTable(
                name: "live_values");

            migrationBuilder.DropTable(
                name: "machine_events");

            migrationBuilder.DropTable(
                name: "monthly_aggregates");

            migrationBuilder.DropTable(
                name: "production_samples");

            migrationBuilder.DropTable(
                name: "report_templates");

            migrationBuilder.DropTable(
                name: "shift_aggregates");

            migrationBuilder.DropTable(
                name: "system_settings");

            migrationBuilder.DropTable(
                name: "tag_samples");

            migrationBuilder.DropTable(
                name: "weekly_aggregates");

            migrationBuilder.DropTable(
                name: "widget_properties");

            migrationBuilder.DropTable(
                name: "alarm_definitions");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropTable(
                name: "shift_definitions");

            migrationBuilder.DropTable(
                name: "screen_widgets");

            migrationBuilder.DropTable(
                name: "roles");

            migrationBuilder.DropTable(
                name: "plc_tags");

            migrationBuilder.DropTable(
                name: "widget_groups");

            migrationBuilder.DropTable(
                name: "plc_connections");

            migrationBuilder.DropTable(
                name: "screen_layouts");

            migrationBuilder.DropTable(
                name: "machines");
        }
    }
}
