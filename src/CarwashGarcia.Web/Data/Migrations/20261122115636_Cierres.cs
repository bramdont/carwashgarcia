using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarwashGarcia.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Cierres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Cierres",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AperturaId = table.Column<int>(type: "INTEGER", nullable: false),
                    Cajero = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    FechaEnvioUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PrimerEnvioUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    FondoInicial = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    ConteoFisico = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Comentario = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    TotalGeneral = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    TotalEfectivo = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    TotalTarjeta = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    TotalTransferencia = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    EfectivoEsperado = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Diferencia = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    ResueltoPor = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    FechaResolucionUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    FueAtrasadoAlAprobar = table.Column<bool>(type: "INTEGER", nullable: false),
                    MotivoRechazo = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cierres", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cierres_Aperturas_AperturaId",
                        column: x => x.AperturaId,
                        principalTable: "Aperturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Cierres_AperturaId_Aprobado",
                table: "Cierres",
                column: "AperturaId",
                unique: true,
                filter: "\"Estado\" = 'Aprobado'");

            migrationBuilder.CreateIndex(
                name: "IX_Cierres_AperturaId_Pendiente",
                table: "Cierres",
                column: "AperturaId",
                unique: true,
                filter: "\"Estado\" = 'Pendiente'");

            migrationBuilder.CreateIndex(
                name: "IX_Cierres_FechaEnvioUtc",
                table: "Cierres",
                column: "FechaEnvioUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Cierres");
        }
    }
}
