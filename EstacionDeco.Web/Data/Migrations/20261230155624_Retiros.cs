using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EstacionDeco.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261230155624_Retiros : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "ListoUtc",
            table: "Pedidos",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RetiroDireccion",
            table: "Pedidos",
            type: "TEXT",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RetiroHorario",
            table: "Pedidos",
            type: "TEXT",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RetiroNombre",
            table: "Pedidos",
            type: "TEXT",
            maxLength: 80,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "PuntosRetiro",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Nombre = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                Direccion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Horario = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Activo = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PuntosRetiro", x => x.Id);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PuntosRetiro");

        migrationBuilder.DropColumn(
            name: "ListoUtc",
            table: "Pedidos");

        migrationBuilder.DropColumn(
            name: "RetiroDireccion",
            table: "Pedidos");

        migrationBuilder.DropColumn(
            name: "RetiroHorario",
            table: "Pedidos");

        migrationBuilder.DropColumn(
            name: "RetiroNombre",
            table: "Pedidos");
    }
}
