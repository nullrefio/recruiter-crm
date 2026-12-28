using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.RecruiterCrm.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261024120000_InitialCreate")]
public partial class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:CollationDefinition:ci_collation", "en-u-ks-primary,en-u-ks-primary,icu,False");

        migrationBuilder.CreateTable(
            name: "team",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                lead_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_team", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "app_user",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false, collation: "ci_collation"),
                password_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                role = table.Column<int>(type: "integer", nullable: false),
                team_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                time_zone_id = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, collation: "ci_collation"),
                last_login_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_app_user", x => x.id);
                table.ForeignKey(
                    name: "fk_app_user_team_team_id",
                    column: x => x.team_id,
                    principalTable: "team",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "brand",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci_collation"),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                website_url = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "ci_collation"),
                postal_address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_brand", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "prospect",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                npi = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                taxonomy_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                profession = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true, collation: "ci_collation"),
                specialty = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true, collation: "ci_collation"),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                time_zone_id = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true, collation: "ci_collation"),
                brand_id = table.Column<Guid>(type: "uuid", nullable: true),
                owner_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                stage = table.Column<int>(type: "integer", nullable: false),
                stage_changed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                notes = table.Column<string>(type: "text", nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_prospect", x => x.id);
                table.ForeignKey(
                    name: "fk_prospect_brand_brand_id",
                    column: x => x.brand_id,
                    principalTable: "brand",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_prospect_app_user_owner_user_id",
                    column: x => x.owner_user_id,
                    principalTable: "app_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "contact_point",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                prospect_id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<int>(type: "integer", nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                value = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false, collation: "ci_collation"),
                entered_value = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true, collation: "ci_collation"),
                source = table.Column<int>(type: "integer", nullable: false),
                is_verified = table.Column<bool>(type: "boolean", nullable: false),
                verified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                is_primary = table.Column<bool>(type: "boolean", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_contact_point", x => x.id);
                table.ForeignKey(
                    name: "fk_contact_point_prospect_prospect_id",
                    column: x => x.prospect_id,
                    principalTable: "prospect",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "consent_record",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                prospect_id = table.Column<Guid>(type: "uuid", nullable: false),
                contact_point_id = table.Column<Guid>(type: "uuid", nullable: false),
                channel = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                method = table.Column<int>(type: "integer", nullable: false),
                wording_shown = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                evidence_reference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                consent_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                withdrawn_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                withdrawn_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                captured_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_consent_record", x => x.id);
                table.ForeignKey(
                    name: "fk_consent_record_prospect_prospect_id",
                    column: x => x.prospect_id,
                    principalTable: "prospect",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_consent_record_contact_point_contact_point_id",
                    column: x => x.contact_point_id,
                    principalTable: "contact_point",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "suppression",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<int>(type: "integer", nullable: false),
                normalized_value = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false, collation: "ci_collation"),
                reason = table.Column<int>(type: "integer", nullable: false),
                detail = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                prospect_id = table.Column<Guid>(type: "uuid", nullable: true),
                added_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_suppression", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "message_template",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false, collation: "ci_collation"),
                channel = table.Column<int>(type: "integer", nullable: false),
                subject = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "ci_collation"),
                body = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                brand_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_message_template", x => x.id);
                table.ForeignKey(
                    name: "fk_message_template_brand_brand_id",
                    column: x => x.brand_id,
                    principalTable: "brand",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "sequence",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false, collation: "ci_collation"),
                description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                owner_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sequence", x => x.id);
                table.ForeignKey(
                    name: "fk_sequence_app_user_owner_user_id",
                    column: x => x.owner_user_id,
                    principalTable: "app_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "sequence_step",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                sequence_id = table.Column<Guid>(type: "uuid", nullable: false),
                step_number = table.Column<int>(type: "integer", nullable: false),
                channel = table.Column<int>(type: "integer", nullable: false),
                message_template_id = table.Column<Guid>(type: "uuid", nullable: false),
                delay_hours = table.Column<int>(type: "integer", nullable: false),
                send_window_start_hour = table.Column<int>(type: "integer", nullable: false),
                send_window_end_hour = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sequence_step", x => x.id);
                table.ForeignKey(
                    name: "fk_sequence_step_sequence_sequence_id",
                    column: x => x.sequence_id,
                    principalTable: "sequence",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_sequence_step_message_template_message_template_id",
                    column: x => x.message_template_id,
                    principalTable: "message_template",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "enrollment",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                prospect_id = table.Column<Guid>(type: "uuid", nullable: false),
                sequence_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                current_step_number = table.Column<int>(type: "integer", nullable: false),
                next_send_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                enrolled_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                enrolled_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                completed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                stopped_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_enrollment", x => x.id);
                table.ForeignKey(
                    name: "fk_enrollment_prospect_prospect_id",
                    column: x => x.prospect_id,
                    principalTable: "prospect",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_enrollment_sequence_sequence_id",
                    column: x => x.sequence_id,
                    principalTable: "sequence",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "message",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                prospect_id = table.Column<Guid>(type: "uuid", nullable: false),
                contact_point_id = table.Column<Guid>(type: "uuid", nullable: true),
                enrollment_id = table.Column<Guid>(type: "uuid", nullable: true),
                sequence_step_id = table.Column<Guid>(type: "uuid", nullable: true),
                channel = table.Column<int>(type: "integer", nullable: false),
                direction = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                from_address = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false, collation: "ci_collation"),
                to_address = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false, collation: "ci_collation"),
                subject = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "ci_collation"),
                body = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                provider_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                provider_message_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                error_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                error_message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                sent_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                delivered_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                received_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_message", x => x.id);
                table.ForeignKey(
                    name: "fk_message_prospect_prospect_id",
                    column: x => x.prospect_id,
                    principalTable: "prospect",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_message_contact_point_contact_point_id",
                    column: x => x.contact_point_id,
                    principalTable: "contact_point",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_message_enrollment_enrollment_id",
                    column: x => x.enrollment_id,
                    principalTable: "enrollment",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_message_sequence_step_sequence_step_id",
                    column: x => x.sequence_step_id,
                    principalTable: "sequence_step",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "follow_up_task",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                prospect_id = table.Column<Guid>(type: "uuid", nullable: false),
                assigned_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                notes = table.Column<string>(type: "text", nullable: true, collation: "ci_collation"),
                is_done = table.Column<bool>(type: "boolean", nullable: false),
                due_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                completed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                completed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_follow_up_task", x => x.id);
                table.ForeignKey(
                    name: "fk_follow_up_task_prospect_prospect_id",
                    column: x => x.prospect_id,
                    principalTable: "prospect",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_follow_up_task_app_user_assigned_user_id",
                    column: x => x.assigned_user_id,
                    principalTable: "app_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "saved_search",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                owner_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                criteria_json = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                last_run_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                last_result_count = table.Column<int>(type: "integer", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_saved_search", x => x.id);
                table.ForeignKey(
                    name: "fk_saved_search_app_user_owner_user_id",
                    column: x => x.owner_user_id,
                    principalTable: "app_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "handoff",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                prospect_id = table.Column<Guid>(type: "uuid", nullable: false),
                handed_off_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                handed_off_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                hirehub_candidate_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                sync_status = table.Column<int>(type: "integer", nullable: false),
                sync_attempt_count = table.Column<int>(type: "integer", nullable: false),
                last_sync_attempt_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                synced_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                last_error = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_handoff", x => x.id);
                table.ForeignKey(
                    name: "fk_handoff_prospect_prospect_id",
                    column: x => x.prospect_id,
                    principalTable: "prospect",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "activity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                prospect_id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<int>(type: "integer", nullable: false),
                direction = table.Column<int>(type: "integer", nullable: false),
                subject = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "ci_collation"),
                body = table.Column<string>(type: "text", nullable: true, collation: "ci_collation"),
                outcome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                duration_seconds = table.Column<int>(type: "integer", nullable: true),
                occurred_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                logged_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                message_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_activity", x => x.id);
                table.ForeignKey(
                    name: "fk_activity_prospect_prospect_id",
                    column: x => x.prospect_id,
                    principalTable: "prospect",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_activity_message_message_id",
                    column: x => x.message_id,
                    principalTable: "message",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Activity_Id",
            table: "activity",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_activity_logged_by_user_id",
            table: "activity",
            column: "logged_by_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_activity_message_id",
            table: "activity",
            column: "message_id");

        migrationBuilder.CreateIndex(
            name: "ix_activity_prospect_id",
            table: "activity",
            column: "prospect_id");

        migrationBuilder.CreateIndex(
            name: "ix_activity_prospect_id_occurred_timestamp",
            table: "activity",
            columns: new[] { "prospect_id", "occurred_timestamp" });

        migrationBuilder.CreateIndex(
            name: "ix_app_user_email",
            table: "app_user",
            column: "email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_app_user_role",
            table: "app_user",
            column: "role");

        migrationBuilder.CreateIndex(
            name: "ix_app_user_team_id",
            table: "app_user",
            column: "team_id");

        migrationBuilder.CreateIndex(
            name: "IX_AppUser_Id",
            table: "app_user",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_brand_code",
            table: "brand",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Brand_Id",
            table: "brand",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_consent_record_contact_point_id",
            table: "consent_record",
            column: "contact_point_id");

        migrationBuilder.CreateIndex(
            name: "ix_consent_record_contact_point_id_channel",
            table: "consent_record",
            columns: new[] { "contact_point_id", "channel" });

        migrationBuilder.CreateIndex(
            name: "ix_consent_record_prospect_id",
            table: "consent_record",
            column: "prospect_id");

        migrationBuilder.CreateIndex(
            name: "IX_ConsentRecord_Id",
            table: "consent_record",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_contact_point_prospect_id",
            table: "contact_point",
            column: "prospect_id");

        migrationBuilder.CreateIndex(
            name: "ix_contact_point_prospect_id_type_value",
            table: "contact_point",
            columns: new[] { "prospect_id", "type", "value" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_contact_point_type_value",
            table: "contact_point",
            columns: new[] { "type", "value" });

        migrationBuilder.CreateIndex(
            name: "IX_ContactPoint_Id",
            table: "contact_point",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "IX_Enrollment_Id",
            table: "enrollment",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_enrollment_prospect_id",
            table: "enrollment",
            column: "prospect_id");

        migrationBuilder.CreateIndex(
            name: "ix_enrollment_prospect_id_sequence_id",
            table: "enrollment",
            columns: new[] { "prospect_id", "sequence_id" },
            unique: true,
            filter: "status = 1");

        migrationBuilder.CreateIndex(
            name: "ix_enrollment_sequence_id",
            table: "enrollment",
            column: "sequence_id");

        migrationBuilder.CreateIndex(
            name: "ix_enrollment_status_next_send_timestamp",
            table: "enrollment",
            columns: new[] { "status", "next_send_timestamp" });

        migrationBuilder.CreateIndex(
            name: "ix_follow_up_task_assigned_user_id",
            table: "follow_up_task",
            column: "assigned_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_follow_up_task_assigned_user_id_is_done_due_timestamp",
            table: "follow_up_task",
            columns: new[] { "assigned_user_id", "is_done", "due_timestamp" });

        migrationBuilder.CreateIndex(
            name: "ix_follow_up_task_prospect_id",
            table: "follow_up_task",
            column: "prospect_id");

        migrationBuilder.CreateIndex(
            name: "IX_FollowUpTask_Id",
            table: "follow_up_task",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "IX_Handoff_Id",
            table: "handoff",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_handoff_prospect_id",
            table: "handoff",
            column: "prospect_id");

        migrationBuilder.CreateIndex(
            name: "ix_handoff_sync_status",
            table: "handoff",
            column: "sync_status");

        migrationBuilder.CreateIndex(
            name: "ix_message_contact_point_id",
            table: "message",
            column: "contact_point_id");

        migrationBuilder.CreateIndex(
            name: "ix_message_enrollment_id",
            table: "message",
            column: "enrollment_id");

        migrationBuilder.CreateIndex(
            name: "IX_Message_Id",
            table: "message",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_message_prospect_id",
            table: "message",
            column: "prospect_id");

        migrationBuilder.CreateIndex(
            name: "ix_message_provider_name_provider_message_id",
            table: "message",
            columns: new[] { "provider_name", "provider_message_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_message_sequence_step_id",
            table: "message",
            column: "sequence_step_id");

        migrationBuilder.CreateIndex(
            name: "ix_message_status",
            table: "message",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "ix_message_template_brand_id",
            table: "message_template",
            column: "brand_id");

        migrationBuilder.CreateIndex(
            name: "ix_message_template_name",
            table: "message_template",
            column: "name");

        migrationBuilder.CreateIndex(
            name: "IX_MessageTemplate_Id",
            table: "message_template",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_prospect_brand_id",
            table: "prospect",
            column: "brand_id");

        migrationBuilder.CreateIndex(
            name: "IX_Prospect_Id",
            table: "prospect",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_prospect_last_name_first_name",
            table: "prospect",
            columns: new[] { "last_name", "first_name" });

        migrationBuilder.CreateIndex(
            name: "ix_prospect_npi",
            table: "prospect",
            column: "npi",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_prospect_owner_user_id",
            table: "prospect",
            column: "owner_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_prospect_owner_user_id_stage",
            table: "prospect",
            columns: new[] { "owner_user_id", "stage" });

        migrationBuilder.CreateIndex(
            name: "ix_saved_search_owner_user_id",
            table: "saved_search",
            column: "owner_user_id");

        migrationBuilder.CreateIndex(
            name: "IX_SavedSearch_Id",
            table: "saved_search",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "IX_Sequence_Id",
            table: "sequence",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_sequence_name",
            table: "sequence",
            column: "name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sequence_owner_user_id",
            table: "sequence",
            column: "owner_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_sequence_step_message_template_id",
            table: "sequence_step",
            column: "message_template_id");

        migrationBuilder.CreateIndex(
            name: "ix_sequence_step_sequence_id",
            table: "sequence_step",
            column: "sequence_id");

        migrationBuilder.CreateIndex(
            name: "ix_sequence_step_sequence_id_step_number",
            table: "sequence_step",
            columns: new[] { "sequence_id", "step_number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SequenceStep_Id",
            table: "sequence_step",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "IX_Suppression_Id",
            table: "suppression",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_suppression_prospect_id",
            table: "suppression",
            column: "prospect_id");

        migrationBuilder.CreateIndex(
            name: "ix_suppression_type_normalized_value",
            table: "suppression",
            columns: new[] { "type", "normalized_value" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Team_Id",
            table: "team",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_team_lead_user_id",
            table: "team",
            column: "lead_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_team_name",
            table: "team",
            column: "name",
            unique: true);
    }
}
