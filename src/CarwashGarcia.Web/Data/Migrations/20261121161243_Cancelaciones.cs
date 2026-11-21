using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarwashGarcia.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Cancelaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Cancelaciones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FacturaId = table.Column<int>(type: "INTEGER", nullable: false),
                    Motivo = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    SolicitadaPor = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    AutorizadaPor = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cancelaciones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cancelaciones_Facturas_FacturaId",
                        column: x => x.FacturaId,
                        principalTable: "Facturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SolicitudesCancelacion",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FacturaId = table.Column<int>(type: "INTEGER", nullable: false),
                    Solicitante = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    ResueltaPor = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    FechaResolucionUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Motivo = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SolicitudesCancelacion", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SolicitudesCancelacion_Facturas_FacturaId",
                        column: x => x.FacturaId,
                        principalTable: "Facturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Cancelaciones_FacturaId",
                table: "Cancelaciones",
                column: "FacturaId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SolicitudesCancelacion_FacturaId",
                table: "SolicitudesCancelacion",
                column: "FacturaId",
                unique: true,
                filter: "\"Estado\" = 'Pendiente'");

            migrationBuilder.CreateIndex(
                name: "IX_SolicitudesCancelacion_FechaUtc",
                table: "SolicitudesCancelacion",
                column: "FechaUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Cancelaciones");

            migrationBuilder.DropTable(
                name: "SolicitudesCancelacion");
        }
    }
}
