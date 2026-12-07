using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SmartQueue.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "customers",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    counter = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    called_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_customers", x => x.id);
                    table.CheckConstraint("ck_customers_counter_positive", "\"counter\" IS NULL OR \"counter\" >= 1");
                    table.CheckConstraint("ck_customers_name_not_blank", "char_length(btrim(\"name\")) > 0");
                    table.CheckConstraint("ck_customers_serving_has_counter", "\"status\" <> 'Serving' OR \"counter\" IS NOT NULL");
                    table.CheckConstraint("ck_customers_status", "\"status\" IN ('Waiting', 'Serving', 'Completed', 'Cancelled')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_customers_waiting",
                table: "customers",
                column: "id",
                filter: "\"status\" = 'Waiting'");

            migrationBuilder.CreateIndex(
                name: "ux_customers_counter_serving",
                table: "customers",
                column: "counter",
                unique: true,
                filter: "\"status\" = 'Serving'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "customers");
        }
    }
}
