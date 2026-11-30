using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarwashGarcia.Web.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class PagoLavadores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PagosLavador",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LavadorId = table.Column<int>(type: "int", nullable: false),
                    LavadorNombre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Desde = table.Column<DateOnly>(type: "date", nullable: false),
                    Hasta = table.Column<DateOnly>(type: "date", nullable: false),
                    MontoBruto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DescuentosAplicados = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ReintegrosAplicados = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MontoNeto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RegistradoPor = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PagosLavador", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PagosLavador_Usuarios_LavadorId",
                        column: x => x.LavadorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PagoLavadorLavadas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PagoId = table.Column<int>(type: "int", nullable: false),
                    FacturaLavadaId = table.Column<int>(type: "int", nullable: false),
                    FacturaId = table.Column<int>(type: "int", nullable: false),
                    ValorPago = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Vigente = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PagoLavadorLavadas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PagoLavadorLavadas_FacturaLavadas_FacturaLavadaId",
                        column: x => x.FacturaLavadaId,
                        principalTable: "FacturaLavadas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PagoLavadorLavadas_Facturas_FacturaId",
                        column: x => x.FacturaId,
                        principalTable: "Facturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PagoLavadorLavadas_PagosLavador_PagoId",
                        column: x => x.PagoId,
                        principalTable: "PagosLavador",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PagosRevertidos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PagoId = table.Column<int>(type: "int", nullable: false),
                    LavadorId = table.Column<int>(type: "int", nullable: false),
                    LavadorNombre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FechaPagoUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Desde = table.Column<DateOnly>(type: "date", nullable: false),
                    Hasta = table.Column<DateOnly>(type: "date", nullable: false),
                    MontoBruto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DescuentosAplicados = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ReintegrosAplicados = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MontoNeto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RegistradoPor = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FechaReversionUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RevertidoPor = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PagosRevertidos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PagosRevertidos_PagosLavador_PagoId",
                        column: x => x.PagoId,
                        principalTable: "PagosLavador",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PagosRevertidos_Usuarios_LavadorId",
                        column: x => x.LavadorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DescuentosPendientes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LavadorId = table.Column<int>(type: "int", nullable: false),
                    Monto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OrigenFacturaLavadaId = table.Column<int>(type: "int", nullable: true),
                    OrigenReintegroId = table.Column<int>(type: "int", nullable: true),
                    PagoRevertidoOrigenId = table.Column<int>(type: "int", nullable: true),
                    PagoAplicadoId = table.Column<int>(type: "int", nullable: true),
                    PagoRevertidoAnuloId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DescuentosPendientes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DescuentosPendientes_FacturaLavadas_OrigenFacturaLavadaId",
                        column: x => x.OrigenFacturaLavadaId,
                        principalTable: "FacturaLavadas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DescuentosPendientes_PagosLavador_PagoAplicadoId",
                        column: x => x.PagoAplicadoId,
                        principalTable: "PagosLavador",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DescuentosPendientes_PagosLavador_PagoRevertidoAnuloId",
                        column: x => x.PagoRevertidoAnuloId,
                        principalTable: "PagosLavador",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DescuentosPendientes_PagosLavador_PagoRevertidoOrigenId",
                        column: x => x.PagoRevertidoOrigenId,
                        principalTable: "PagosLavador",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DescuentosPendientes_Usuarios_LavadorId",
                        column: x => x.LavadorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReintegrosPendientes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LavadorId = table.Column<int>(type: "int", nullable: false),
                    Monto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OrigenDescuentoId = table.Column<int>(type: "int", nullable: false),
                    PagoRevertidoOrigenId = table.Column<int>(type: "int", nullable: false),
                    PagoAplicadoId = table.Column<int>(type: "int", nullable: true),
                    PagoRevertidoAnuloId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReintegrosPendientes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReintegrosPendientes_DescuentosPendientes_OrigenDescuentoId",
                        column: x => x.OrigenDescuentoId,
                        principalTable: "DescuentosPendientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReintegrosPendientes_PagosLavador_PagoAplicadoId",
                        column: x => x.PagoAplicadoId,
                        principalTable: "PagosLavador",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReintegrosPendientes_PagosLavador_PagoRevertidoAnuloId",
                        column: x => x.PagoRevertidoAnuloId,
                        principalTable: "PagosLavador",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReintegrosPendientes_PagosLavador_PagoRevertidoOrigenId",
                        column: x => x.PagoRevertidoOrigenId,
                        principalTable: "PagosLavador",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReintegrosPendientes_Usuarios_LavadorId",
                        column: x => x.LavadorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DescuentosPendientes_LavadorId_Estado",
                table: "DescuentosPendientes",
                columns: new[] { "LavadorId", "Estado" });

            migrationBuilder.CreateIndex(
                name: "IX_DescuentosPendientes_OrigenFacturaLavadaId",
                table: "DescuentosPendientes",
                column: "OrigenFacturaLavadaId",
                unique: true,
                filter: "\"OrigenFacturaLavadaId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DescuentosPendientes_OrigenReintegroId",
                table: "DescuentosPendientes",
                column: "OrigenReintegroId",
                unique: true,
                filter: "\"OrigenReintegroId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DescuentosPendientes_PagoAplicadoId",
                table: "DescuentosPendientes",
                column: "PagoAplicadoId");

            migrationBuilder.CreateIndex(
                name: "IX_DescuentosPendientes_PagoRevertidoAnuloId",
                table: "DescuentosPendientes",
                column: "PagoRevertidoAnuloId");

            migrationBuilder.CreateIndex(
                name: "IX_DescuentosPendientes_PagoRevertidoOrigenId",
                table: "DescuentosPendientes",
                column: "PagoRevertidoOrigenId");

            migrationBuilder.CreateIndex(
                name: "IX_PagoLavadorLavadas_FacturaId",
                table: "PagoLavadorLavadas",
                column: "FacturaId");

            migrationBuilder.CreateIndex(
                name: "IX_PagoLavadorLavadas_FacturaLavadaId",
                table: "PagoLavadorLavadas",
                column: "FacturaLavadaId");

            migrationBuilder.CreateIndex(
                name: "IX_PagoLavadorLavadas_FacturaLavadaId_Vigente",
                table: "PagoLavadorLavadas",
                column: "FacturaLavadaId",
                unique: true,
                filter: "\"Vigente\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_PagoLavadorLavadas_PagoId",
                table: "PagoLavadorLavadas",
                column: "PagoId");

            migrationBuilder.CreateIndex(
                name: "IX_PagosLavador_FechaUtc",
                table: "PagosLavador",
                column: "FechaUtc");

            migrationBuilder.CreateIndex(
                name: "IX_PagosLavador_LavadorId_FechaUtc",
                table: "PagosLavador",
                columns: new[] { "LavadorId", "FechaUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PagosRevertidos_FechaReversionUtc",
                table: "PagosRevertidos",
                column: "FechaReversionUtc");

            migrationBuilder.CreateIndex(
                name: "IX_PagosRevertidos_LavadorId",
                table: "PagosRevertidos",
                column: "LavadorId");

            migrationBuilder.CreateIndex(
                name: "IX_PagosRevertidos_PagoId",
                table: "PagosRevertidos",
                column: "PagoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReintegrosPendientes_LavadorId_Estado",
                table: "ReintegrosPendientes",
                columns: new[] { "LavadorId", "Estado" });

            migrationBuilder.CreateIndex(
                name: "IX_ReintegrosPendientes_OrigenDescuentoId",
                table: "ReintegrosPendientes",
                column: "OrigenDescuentoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReintegrosPendientes_PagoAplicadoId",
                table: "ReintegrosPendientes",
                column: "PagoAplicadoId");

            migrationBuilder.CreateIndex(
                name: "IX_ReintegrosPendientes_PagoRevertidoAnuloId",
                table: "ReintegrosPendientes",
                column: "PagoRevertidoAnuloId");

            migrationBuilder.CreateIndex(
                name: "IX_ReintegrosPendientes_PagoRevertidoOrigenId",
                table: "ReintegrosPendientes",
                column: "PagoRevertidoOrigenId");

            migrationBuilder.AddForeignKey(
                name: "FK_DescuentosPendientes_ReintegrosPendientes_OrigenReintegroId",
                table: "DescuentosPendientes",
                column: "OrigenReintegroId",
                principalTable: "ReintegrosPendientes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DescuentosPendientes_PagosLavador_PagoAplicadoId",
                table: "DescuentosPendientes");

            migrationBuilder.DropForeignKey(
                name: "FK_DescuentosPendientes_PagosLavador_PagoRevertidoAnuloId",
                table: "DescuentosPendientes");

            migrationBuilder.DropForeignKey(
                name: "FK_DescuentosPendientes_PagosLavador_PagoRevertidoOrigenId",
                table: "DescuentosPendientes");

            migrationBuilder.DropForeignKey(
                name: "FK_ReintegrosPendientes_PagosLavador_PagoAplicadoId",
                table: "ReintegrosPendientes");

            migrationBuilder.DropForeignKey(
                name: "FK_ReintegrosPendientes_PagosLavador_PagoRevertidoAnuloId",
                table: "ReintegrosPendientes");

            migrationBuilder.DropForeignKey(
                name: "FK_ReintegrosPendientes_PagosLavador_PagoRevertidoOrigenId",
                table: "ReintegrosPendientes");

            migrationBuilder.DropForeignKey(
                name: "FK_DescuentosPendientes_ReintegrosPendientes_OrigenReintegroId",
                table: "DescuentosPendientes");

            migrationBuilder.DropTable(
                name: "PagoLavadorLavadas");

            migrationBuilder.DropTable(
                name: "PagosRevertidos");

            migrationBuilder.DropTable(
                name: "PagosLavador");

            migrationBuilder.DropTable(
                name: "ReintegrosPendientes");

            migrationBuilder.DropTable(
                name: "DescuentosPendientes");
        }
    }
}
