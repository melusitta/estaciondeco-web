using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EstacionDeco.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261229200521_Pedidos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Pedidos",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Codigo = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                CreadoUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                PagadoUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Email = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                Telefono = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                Total = table.Column<long>(type: "INTEGER", nullable: false),
                Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                OrdenMercadoPagoId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                CheckoutUrl = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                DetallePago = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                Revision = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Pedidos", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PedidoItem",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                PedidoId = table.Column<int>(type: "INTEGER", nullable: false),
                ProductoId = table.Column<int>(type: "INTEGER", nullable: false),
                Nombre = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                PrecioUnitario = table.Column<long>(type: "INTEGER", nullable: false),
                Cantidad = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PedidoItem", x => x.Id);
                table.ForeignKey(
                    name: "FK_PedidoItem_Pedidos_PedidoId",
                    column: x => x.PedidoId,
                    principalTable: "Pedidos",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PedidoItem_Productos_ProductoId",
                    column: x => x.ProductoId,
                    principalTable: "Productos",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PedidoItem_PedidoId",
            table: "PedidoItem",
            column: "PedidoId");

        migrationBuilder.CreateIndex(
            name: "IX_PedidoItem_ProductoId",
            table: "PedidoItem",
            column: "ProductoId");

        migrationBuilder.CreateIndex(
            name: "IX_Pedidos_Codigo",
            table: "Pedidos",
            column: "Codigo",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Pedidos_OrdenMercadoPagoId",
            table: "Pedidos",
            column: "OrdenMercadoPagoId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PedidoItem");

        migrationBuilder.DropTable(
            name: "Pedidos");
    }
}
