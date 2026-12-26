using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarwashGarcia.Web.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class CreditoYCobros : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CobroId",
                table: "MovimientosCaja",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CobrosEfectivo",
                table: "Cierres",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CobrosTarjeta",
                table: "Cierres",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CobrosTransferencia",
                table: "Cierres",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalCredito",
                table: "Cierres",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "AvisosCredito",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FacturaId = table.Column<int>(type: "int", nullable: false),
                    FacturaNumero = table.Column<int>(type: "int", nullable: false),
                    Cliente = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Monto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Usuario = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    UsuarioNombre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    VistoPor = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    VistoUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvisosCredito", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AvisosCredito_Facturas_FacturaId",
                        column: x => x.FacturaId,
                        principalTable: "Facturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Cobros",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClienteId = table.Column<int>(type: "int", nullable: false),
                    Cliente = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Monto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Metodo = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    Referencia = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AperturaId = table.Column<int>(type: "int", nullable: false),
                    AbonoInicial = table.Column<bool>(type: "bit", nullable: false),
                    Usuario = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    UsuarioNombre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    RevertidoPor = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    FechaReversionUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MotivoReversion = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cobros", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cobros_Aperturas_AperturaId",
                        column: x => x.AperturaId,
                        principalTable: "Aperturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Cobros_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CuentasPorCobrar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FacturaId = table.Column<int>(type: "int", nullable: false),
                    ClienteId = table.Column<int>(type: "int", nullable: false),
                    Monto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Vencimiento = table.Column<DateOnly>(type: "date", nullable: false),
                    PasadaDespues = table.Column<bool>(type: "bit", nullable: false),
                    Usuario = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CuentasPorCobrar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CuentasPorCobrar_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CuentasPorCobrar_Facturas_FacturaId",
                        column: x => x.FacturaId,
                        principalTable: "Facturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CobroDetalles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CobroId = table.Column<int>(type: "int", nullable: false),
                    CuentaId = table.Column<int>(type: "int", nullable: false),
                    Monto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CobroDetalles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CobroDetalles_Cobros_CobroId",
                        column: x => x.CobroId,
                        principalTable: "Cobros",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CobroDetalles_CuentasPorCobrar_CuentaId",
                        column: x => x.CuentaId,
                        principalTable: "CuentasPorCobrar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosCaja_CobroId_Concepto",
                table: "MovimientosCaja",
                columns: new[] { "CobroId", "Concepto" },
                unique: true,
                filter: "[CobroId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AvisosCredito_FacturaId",
                table: "AvisosCredito",
                column: "FacturaId");

            migrationBuilder.CreateIndex(
                name: "IX_AvisosCredito_VistoUtc",
                table: "AvisosCredito",
                column: "VistoUtc");

            migrationBuilder.CreateIndex(
                name: "IX_CobroDetalles_CobroId_CuentaId",
                table: "CobroDetalles",
                columns: new[] { "CobroId", "CuentaId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CobroDetalles_CuentaId",
                table: "CobroDetalles",
                column: "CuentaId");

            migrationBuilder.CreateIndex(
                name: "IX_Cobros_AperturaId",
                table: "Cobros",
                column: "AperturaId");

            migrationBuilder.CreateIndex(
                name: "IX_Cobros_ClienteId",
                table: "Cobros",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_Cobros_FechaUtc",
                table: "Cobros",
                column: "FechaUtc");

            migrationBuilder.CreateIndex(
                name: "IX_CuentasPorCobrar_ClienteId",
                table: "CuentasPorCobrar",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_CuentasPorCobrar_FacturaId",
                table: "CuentasPorCobrar",
                column: "FacturaId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MovimientosCaja_Cobros_CobroId",
                table: "MovimientosCaja",
                column: "CobroId",
                principalTable: "Cobros",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MovimientosCaja_Cobros_CobroId",
                table: "MovimientosCaja");

            migrationBuilder.DropTable(
                name: "AvisosCredito");

            migrationBuilder.DropTable(
                name: "CobroDetalles");

            migrationBuilder.DropTable(
                name: "Cobros");

            migrationBuilder.DropTable(
                name: "CuentasPorCobrar");

            migrationBuilder.DropIndex(
                name: "IX_MovimientosCaja_CobroId_Concepto",
                table: "MovimientosCaja");

            migrationBuilder.DropColumn(
                name: "CobroId",
                table: "MovimientosCaja");

            migrationBuilder.DropColumn(
                name: "CobrosEfectivo",
                table: "Cierres");

            migrationBuilder.DropColumn(
                name: "CobrosTarjeta",
                table: "Cierres");

            migrationBuilder.DropColumn(
                name: "CobrosTransferencia",
                table: "Cierres");

            migrationBuilder.DropColumn(
                name: "TotalCredito",
                table: "Cierres");
        }
    }
}
