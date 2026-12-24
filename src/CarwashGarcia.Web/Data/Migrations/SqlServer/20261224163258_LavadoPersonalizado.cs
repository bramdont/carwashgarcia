using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarwashGarcia.Web.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class LavadoPersonalizado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Eliminado",
                table: "TiposLavado",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "MontoAlFacturar",
                table: "TiposLavado",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Bases que ya funcionan: el lavado personalizado pasa a pedir su monto al facturar y, si no existe, se crea.
            // En una base nueva la tabla está vacía y lo crea DbSeeder.
            migrationBuilder.Sql("UPDATE TiposLavado SET MontoAlFacturar = 1 WHERE LOWER(Nombre) = 'personalizado'");
            migrationBuilder.Sql("INSERT INTO TiposLavado (Nombre, ExentoItbis, PorDefecto, MontoAlFacturar, Eliminado) " +
                "SELECT 'Personalizado', 0, 0, 1, 0 WHERE EXISTS (SELECT 1 FROM TiposLavado) " +
                "AND NOT EXISTS (SELECT 1 FROM TiposLavado WHERE LOWER(Nombre) = 'personalizado')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Eliminado",
                table: "TiposLavado");

            migrationBuilder.DropColumn(
                name: "MontoAlFacturar",
                table: "TiposLavado");
        }
    }
}
