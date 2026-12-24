using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarwashGarcia.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class MontoRecibidoFactura : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "MontoRecibido",
                table: "Facturas",
                type: "TEXT",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MontoRecibido",
                table: "Facturas");
        }
    }
}
