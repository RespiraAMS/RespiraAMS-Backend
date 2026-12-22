using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Respira.Patient.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Patient_migrations_v5_remove_treatment_plan_diagnosis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Diagnosis",
                table: "treatment_plans");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Diagnosis",
                table: "treatment_plans",
                type: "text",
                nullable: false,
                defaultValue: "");
        }
    }
}
