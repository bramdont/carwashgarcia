using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarwashGarcia.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class CostoDeCompra : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Costo",
                table: "Productos",
                type: "TEXT",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Costo",
                table: "FacturaProductos",
                type: "TEXT",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AvisosCosto",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProductoId = table.Column<int>(type: "INTEGER", nullable: false),
                    Producto = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    CostoAnterior = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    CostoNuevo = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Usuario = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    UsuarioNombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    VistoPor = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    VistoUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvisosCosto", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AvisosCosto_Productos_ProductoId",
                        column: x => x.ProductoId,
                        principalTable: "Productos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AvisosCosto_ProductoId",
                table: "AvisosCosto",
                column: "ProductoId");

            migrationBuilder.CreateIndex(
                name: "IX_AvisosCosto_VistoUtc",
                table: "AvisosCosto",
                column: "VistoUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AvisosCosto");

            migrationBuilder.DropColumn(
                name: "Costo",
                table: "Productos");

            migrationBuilder.DropColumn(
                name: "Costo",
                table: "FacturaProductos");
        }
    }
}
