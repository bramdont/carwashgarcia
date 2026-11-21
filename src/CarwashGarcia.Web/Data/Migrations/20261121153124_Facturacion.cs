using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarwashGarcia.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Facturacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Facturas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Numero = table.Column<int>(type: "INTEGER", nullable: false),
                    AperturaId = table.Column<int>(type: "INTEGER", nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Cliente = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    CajeroUsuario = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    CajeroNombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    AplicaItbis = table.Column<bool>(type: "INTEGER", nullable: false),
                    MetodoPago = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    ReferenciaPago = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    Subtotal = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Itbis = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Total = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 25, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Facturas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Facturas_Aperturas_AperturaId",
                        column: x => x.AperturaId,
                        principalTable: "Aperturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Secuencias",
                columns: table => new
                {
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Ultimo = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Secuencias", x => x.Nombre);
                });

            migrationBuilder.CreateTable(
                name: "FacturaLavadas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FacturaId = table.Column<int>(type: "INTEGER", nullable: false),
                    TipoLavadoId = table.Column<int>(type: "INTEGER", nullable: false),
                    TipoVehiculoId = table.Column<int>(type: "INTEGER", nullable: false),
                    Lavado = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Vehiculo = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Placa = table.Column<string>(type: "TEXT", maxLength: 15, nullable: true),
                    LavadorId = table.Column<int>(type: "INTEGER", nullable: false),
                    LavadorNombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    PrecioBase = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    ExentoItbis = table.Column<bool>(type: "INTEGER", nullable: false),
                    Itbis = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    ValorPago = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacturaLavadas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FacturaLavadas_Facturas_FacturaId",
                        column: x => x.FacturaId,
                        principalTable: "Facturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FacturaLavadas_TiposLavado_TipoLavadoId",
                        column: x => x.TipoLavadoId,
                        principalTable: "TiposLavado",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FacturaLavadas_TiposVehiculo_TipoVehiculoId",
                        column: x => x.TipoVehiculoId,
                        principalTable: "TiposVehiculo",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FacturaLavadas_Usuarios_LavadorId",
                        column: x => x.LavadorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FacturaProductos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FacturaId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProductoId = table.Column<int>(type: "INTEGER", nullable: false),
                    Producto = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Cantidad = table.Column<int>(type: "INTEGER", nullable: false),
                    PrecioBase = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    ExentoItbis = table.Column<bool>(type: "INTEGER", nullable: false),
                    Itbis = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacturaProductos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FacturaProductos_Facturas_FacturaId",
                        column: x => x.FacturaId,
                        principalTable: "Facturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FacturaProductos_Productos_ProductoId",
                        column: x => x.ProductoId,
                        principalTable: "Productos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Secuencias",
                columns: new[] { "Nombre", "Ultimo" },
                values: new object[] { "Factura", 0 });

            migrationBuilder.CreateIndex(
                name: "IX_Movimientos_FacturaId",
                table: "Movimientos",
                column: "FacturaId");

            migrationBuilder.CreateIndex(
                name: "IX_FacturaLavadas_FacturaId",
                table: "FacturaLavadas",
                column: "FacturaId");

            migrationBuilder.CreateIndex(
                name: "IX_FacturaLavadas_LavadorId",
                table: "FacturaLavadas",
                column: "LavadorId");

            migrationBuilder.CreateIndex(
                name: "IX_FacturaLavadas_TipoLavadoId",
                table: "FacturaLavadas",
                column: "TipoLavadoId");

            migrationBuilder.CreateIndex(
                name: "IX_FacturaLavadas_TipoVehiculoId",
                table: "FacturaLavadas",
                column: "TipoVehiculoId");

            migrationBuilder.CreateIndex(
                name: "IX_FacturaProductos_FacturaId",
                table: "FacturaProductos",
                column: "FacturaId");

            migrationBuilder.CreateIndex(
                name: "IX_FacturaProductos_ProductoId",
                table: "FacturaProductos",
                column: "ProductoId");

            migrationBuilder.CreateIndex(
                name: "IX_Facturas_AperturaId",
                table: "Facturas",
                column: "AperturaId");

            migrationBuilder.CreateIndex(
                name: "IX_Facturas_FechaUtc",
                table: "Facturas",
                column: "FechaUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Facturas_Numero",
                table: "Facturas",
                column: "Numero",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Movimientos_Facturas_FacturaId",
                table: "Movimientos",
                column: "FacturaId",
                principalTable: "Facturas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Movimientos_Facturas_FacturaId",
                table: "Movimientos");

            migrationBuilder.DropTable(
                name: "FacturaLavadas");

            migrationBuilder.DropTable(
                name: "FacturaProductos");

            migrationBuilder.DropTable(
                name: "Secuencias");

            migrationBuilder.DropTable(
                name: "Facturas");

            migrationBuilder.DropIndex(
                name: "IX_Movimientos_FacturaId",
                table: "Movimientos");
        }
    }
}
