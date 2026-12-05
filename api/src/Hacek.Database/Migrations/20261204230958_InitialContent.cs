using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hacek.Database.Migrations
{
    /// <inheritdoc />
    public partial class InitialContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:vector", ",,");

            migrationBuilder.CreateTable(
                name: "articles",
                columns: table => new
                {
                    slug = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    approved = table.Column<bool>(type: "boolean", nullable: false),
                    world = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    trick = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    lead = table.Column<string>(type: "text", nullable: false),
                    example = table.Column<string>(type: "jsonb", nullable: false),
                    flag_zone_ids = table.Column<string[]>(type: "text[]", nullable: false),
                    why_it_works = table.Column<string[]>(type: "text[]", nullable: false),
                    what_to_do = table.Column<string[]>(type: "text[]", nullable: false),
                    real_case = table.Column<string>(type: "jsonb", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_articles", x => x.slug);
                });

            migrationBuilder.CreateTable(
                name: "brands",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    parody_of = table.Column<string>(type: "text", nullable: false),
                    domain = table.Column<string>(type: "text", nullable: false),
                    fake_domains = table.Column<string[]>(type: "text[]", nullable: false),
                    currency = table.Column<string>(type: "text", nullable: true),
                    premium = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_brands", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "scenarios",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    approved = table.Column<bool>(type: "boolean", nullable: false),
                    is_scam = table.Column<bool>(type: "boolean", nullable: false),
                    trigger = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    world = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    level = table.Column<int>(type: "integer", nullable: false),
                    kinds = table.Column<string[]>(type: "text[]", nullable: false),
                    flag_zone_ids = table.Column<string[]>(type: "text[]", nullable: false),
                    options = table.Column<string>(type: "jsonb", nullable: false),
                    correct_option_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    breakdown = table.Column<string>(type: "jsonb", nullable: false),
                    content = table.Column<string>(type: "jsonb", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scenarios", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "stats",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    approved = table.Column<bool>(type: "boolean", nullable: false),
                    value = table.Column<string>(type: "text", nullable: false),
                    label = table.Column<string>(type: "text", nullable: false),
                    source_url = table.Column<string>(type: "text", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stats", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_articles_approved_world",
                table: "articles",
                columns: new[] { "approved", "world" });

            migrationBuilder.CreateIndex(
                name: "IX_brands_name",
                table: "brands",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_scenarios_approved_world_trigger",
                table: "scenarios",
                columns: new[] { "approved", "world", "trigger" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "articles");

            migrationBuilder.DropTable(
                name: "brands");

            migrationBuilder.DropTable(
                name: "scenarios");

            migrationBuilder.DropTable(
                name: "stats");
        }
    }
}
