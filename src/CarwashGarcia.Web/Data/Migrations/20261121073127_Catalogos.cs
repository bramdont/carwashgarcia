using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarwashGarcia.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Catalogos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DatosNegocio",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    Direccion = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    Rnc = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Logo = table.Column<byte[]>(type: "BLOB", nullable: true),
                    LogoContentType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DatosNegocio", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TiposLavado",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    ExentoItbis = table.Column<bool>(type: "INTEGER", nullable: false),
                    PorDefecto = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TiposLavado", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TiposVehiculo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TiposVehiculo", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Combinaciones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TipoLavadoId = table.Column<int>(type: "INTEGER", nullable: false),
                    TipoVehiculoId = table.Column<int>(type: "INTEGER", nullable: false),
                    Tarifa = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: true),
                    ValorPago = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Combinaciones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Combinaciones_TiposLavado_TipoLavadoId",
                        column: x => x.TipoLavadoId,
                        principalTable: "TiposLavado",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Combinaciones_TiposVehiculo_TipoVehiculoId",
                        column: x => x.TipoVehiculoId,
                        principalTable: "TiposVehiculo",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Combinaciones_TipoLavadoId_TipoVehiculoId",
                table: "Combinaciones",
                columns: new[] { "TipoLavadoId", "TipoVehiculoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Combinaciones_TipoVehiculoId",
                table: "Combinaciones",
                column: "TipoVehiculoId");

            migrationBuilder.CreateIndex(
                name: "IX_TiposLavado_Nombre",
                table: "TiposLavado",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TiposVehiculo_Nombre",
                table: "TiposVehiculo",
                column: "Nombre",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Combinaciones");

            migrationBuilder.DropTable(
                name: "DatosNegocio");

            migrationBuilder.DropTable(
                name: "TiposLavado");

            migrationBuilder.DropTable(
                name: "TiposVehiculo");
        }
    }
}
