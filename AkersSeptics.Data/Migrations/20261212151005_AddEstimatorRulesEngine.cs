using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AkersSeptics.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddEstimatorRulesEngine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EstimateRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RepairType = table.Column<int>(type: "integer", nullable: false),
                    BaseLow = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    BaseHigh = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    MinimumSpread = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EstimateRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Estimates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RepairType = table.Column<int>(type: "integer", nullable: false),
                    AnswersJson = table.Column<string>(type: "text", nullable: false),
                    Low = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    High = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    EstimateRuleId = table.Column<Guid>(type: "uuid", nullable: false),
                    AppliedModifierIds = table.Column<string>(type: "text", nullable: false),
                    LeadId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Estimates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EstimateModifiers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EstimateRuleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Trigger = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    LowDelta = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    HighDelta = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EstimateModifiers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EstimateModifiers_EstimateRules_EstimateRuleId",
                        column: x => x.EstimateRuleId,
                        principalTable: "EstimateRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EstimateModifiers_EstimateRuleId_Trigger",
                table: "EstimateModifiers",
                columns: new[] { "EstimateRuleId", "Trigger" });

            migrationBuilder.CreateIndex(
                name: "IX_EstimateRules_RepairType_IsActive",
                table: "EstimateRules",
                columns: new[] { "RepairType", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_Estimates_LeadId",
                table: "Estimates",
                column: "LeadId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EstimateModifiers");

            migrationBuilder.DropTable(
                name: "Estimates");

            migrationBuilder.DropTable(
                name: "EstimateRules");
        }
    }
}
