using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarwashGarcia.Web.Data.Migrations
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
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CobrosEfectivo",
                table: "Cierres",
                type: "TEXT",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CobrosTarjeta",
                table: "Cierres",
                type: "TEXT",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CobrosTransferencia",
                table: "Cierres",
                type: "TEXT",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalCredito",
                table: "Cierres",
                type: "TEXT",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "AvisosCredito",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FacturaId = table.Column<int>(type: "INTEGER", nullable: false),
                    FacturaNumero = table.Column<int>(type: "INTEGER", nullable: false),
                    Cliente = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Usuario = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    UsuarioNombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    VistoPor = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    VistoUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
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
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClienteId = table.Column<int>(type: "INTEGER", nullable: false),
                    Cliente = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Metodo = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    Referencia = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    AperturaId = table.Column<int>(type: "INTEGER", nullable: false),
                    AbonoInicial = table.Column<bool>(type: "INTEGER", nullable: false),
                    Usuario = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    UsuarioNombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    RevertidoPor = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    FechaReversionUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    MotivoReversion = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true)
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
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FacturaId = table.Column<int>(type: "INTEGER", nullable: false),
                    ClienteId = table.Column<int>(type: "INTEGER", nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Vencimiento = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    PasadaDespues = table.Column<bool>(type: "INTEGER", nullable: false),
                    Usuario = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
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
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CobroId = table.Column<int>(type: "INTEGER", nullable: false),
                    CuentaId = table.Column<int>(type: "INTEGER", nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false)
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
                unique: true);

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
