using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EstacionDeco.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261229194245_CatalogoInicial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Categorias",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Nombre = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                Slug = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                Orden = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Categorias", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Productos",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Nombre = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                Slug = table.Column<string>(type: "TEXT", maxLength: 140, nullable: false),
                Descripcion = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                Precio = table.Column<long>(type: "INTEGER", nullable: false),
                Stock = table.Column<int>(type: "INTEGER", nullable: false),
                ImagenUrl = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                Destacado = table.Column<bool>(type: "INTEGER", nullable: false),
                CategoriaId = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Productos", x => x.Id);
                table.ForeignKey(
                    name: "FK_Productos_Categorias_CategoriaId",
                    column: x => x.CategoriaId,
                    principalTable: "Categorias",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Categorias_Slug",
            table: "Categorias",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Productos_CategoriaId",
            table: "Productos",
            column: "CategoriaId");

        migrationBuilder.CreateIndex(
            name: "IX_Productos_Slug",
            table: "Productos",
            column: "Slug",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Productos");

        migrationBuilder.DropTable(
            name: "Categorias");
    }
}
