using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarwashGarcia.Web.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class IndiceFacturasFechaEstado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Facturas_FechaUtc",
                table: "Facturas");

            migrationBuilder.CreateIndex(
                name: "IX_Facturas_FechaUtc_Estado",
                table: "Facturas",
                columns: new[] { "FechaUtc", "Estado" })
                .Annotation("SqlServer:Include", new[] { "MetodoPago", "Total" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Facturas_FechaUtc_Estado",
                table: "Facturas");

            migrationBuilder.CreateIndex(
                name: "IX_Facturas_FechaUtc",
                table: "Facturas",
                column: "FechaUtc");
        }
    }
}
