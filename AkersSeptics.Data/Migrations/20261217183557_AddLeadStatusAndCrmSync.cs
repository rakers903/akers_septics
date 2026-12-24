using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AkersSeptics.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLeadStatusAndCrmSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastCrmSyncAt",
                table: "Leads",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Leads",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "New");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_MarkateLeadId",
                table: "Leads",
                column: "MarkateLeadId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Leads_MarkateLeadId",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "LastCrmSyncAt",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Leads");
        }
    }
}
