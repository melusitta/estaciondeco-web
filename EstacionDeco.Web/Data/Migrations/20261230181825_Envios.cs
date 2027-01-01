using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EstacionDeco.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261230181825_Envios : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "AltoCm",
            table: "Productos",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "AnchoCm",
            table: "Productos",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "LargoCm",
            table: "Productos",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "PesoGramos",
            table: "Productos",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "AjustesEnvio",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                GratisDesde = table.Column<long>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AjustesEnvio", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PedidosEnvio",
            columns: table => new
            {
                PedidoId = table.Column<int>(type: "INTEGER", nullable: false),
                Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                Servicio = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                Precio = table.Column<long>(type: "INTEGER", nullable: false),
                Costo = table.Column<long>(type: "INTEGER", nullable: false),
                EsDePrueba = table.Column<bool>(type: "INTEGER", nullable: false),
                Estimado = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                CodigoPostal = table.Column<string>(type: "TEXT", maxLength: 4, nullable: false),
                Calle = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                Numero = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                Piso = table.Column<string>(type: "TEXT", maxLength: 3, nullable: true),
                Departamento = table.Column<string>(type: "TEXT", maxLength: 3, nullable: true),
                Localidad = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                Provincia = table.Column<string>(type: "TEXT", maxLength: 1, nullable: true),
                SucursalCodigo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                SucursalNombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                SucursalDireccion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                PesoGramos = table.Column<int>(type: "INTEGER", nullable: false),
                LargoCm = table.Column<int>(type: "INTEGER", nullable: false),
                AnchoCm = table.Column<int>(type: "INTEGER", nullable: false),
                AltoCm = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PedidosEnvio", x => x.PedidoId);
                table.ForeignKey(
                    name: "FK_PedidosEnvio_Pedidos_PedidoId",
                    column: x => x.PedidoId,
                    principalTable: "Pedidos",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AjustesEnvio");

        migrationBuilder.DropTable(
            name: "PedidosEnvio");

        migrationBuilder.DropColumn(
            name: "AltoCm",
            table: "Productos");

        migrationBuilder.DropColumn(
            name: "AnchoCm",
            table: "Productos");

        migrationBuilder.DropColumn(
            name: "LargoCm",
            table: "Productos");

        migrationBuilder.DropColumn(
            name: "PesoGramos",
            table: "Productos");
    }
}
