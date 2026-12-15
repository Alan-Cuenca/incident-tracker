using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IncidentTracker.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AdjuntosCalificacionesPreferenciasYHorarioLaboral : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "NotificarComentarios",
                table: "Usuarios",
                type: "bit",
                nullable: false,
                // Existing users keep receiving everything; the model has no default so new rows are written explicitly.
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "NotificarPorCorreo",
                table: "Usuarios",
                type: "bit",
                nullable: false,
                // Existing users keep receiving everything; the model has no default so new rows are written explicitly.
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaInicioPausaSla",
                table: "Tickets",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "UsaHorarioLaboral",
                table: "Tickets",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "UsaHorarioLaboral",
                table: "SLAs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "NumeroCalificaciones",
                table: "ArticulosBDC",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "AdjuntosTicket",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TicketId = table.Column<int>(type: "int", nullable: false),
                    SubidoPorId = table.Column<int>(type: "int", nullable: false),
                    NombreArchivo = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    TipoContenido = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Tamano = table.Column<long>(type: "bigint", nullable: false),
                    Contenido = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdjuntosTicket", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdjuntosTicket_Tickets_TicketId",
                        column: x => x.TicketId,
                        principalTable: "Tickets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AdjuntosTicket_Usuarios_SubidoPorId",
                        column: x => x.SubidoPorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CalificacionesArticulo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArticuloId = table.Column<int>(type: "int", nullable: false),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    Valor = table.Column<int>(type: "int", nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalificacionesArticulo", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CalificacionesArticulo_ArticulosBDC_ArticuloId",
                        column: x => x.ArticuloId,
                        principalTable: "ArticulosBDC",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CalificacionesArticulo_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdjuntosTicket_SubidoPorId",
                table: "AdjuntosTicket",
                column: "SubidoPorId");

            migrationBuilder.CreateIndex(
                name: "IX_AdjuntosTicket_TicketId",
                table: "AdjuntosTicket",
                column: "TicketId");

            migrationBuilder.CreateIndex(
                name: "IX_CalificacionesArticulo_ArticuloId_UsuarioId",
                table: "CalificacionesArticulo",
                columns: new[] { "ArticuloId", "UsuarioId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CalificacionesArticulo_UsuarioId",
                table: "CalificacionesArticulo",
                column: "UsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdjuntosTicket");

            migrationBuilder.DropTable(
                name: "CalificacionesArticulo");

            migrationBuilder.DropColumn(
                name: "NotificarComentarios",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "NotificarPorCorreo",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "FechaInicioPausaSla",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "UsaHorarioLaboral",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "UsaHorarioLaboral",
                table: "SLAs");

            migrationBuilder.DropColumn(
                name: "NumeroCalificaciones",
                table: "ArticulosBDC");
        }
    }
}
