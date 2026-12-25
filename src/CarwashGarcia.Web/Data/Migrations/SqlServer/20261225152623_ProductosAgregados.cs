using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarwashGarcia.Web.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class ProductosAgregados : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IncluirUnidas",
                table: "SolicitudesCancelacion",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "FacturaOrigenId",
                table: "Facturas",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Facturas_FacturaOrigenId",
                table: "Facturas",
                column: "FacturaOrigenId");

            migrationBuilder.AddForeignKey(
                name: "FK_Facturas_Facturas_FacturaOrigenId",
                table: "Facturas",
                column: "FacturaOrigenId",
                principalTable: "Facturas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Facturas_Facturas_FacturaOrigenId",
                table: "Facturas");

            migrationBuilder.DropIndex(
                name: "IX_Facturas_FacturaOrigenId",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "IncluirUnidas",
                table: "SolicitudesCancelacion");

            migrationBuilder.DropColumn(
                name: "FacturaOrigenId",
                table: "Facturas");
        }
    }
}
