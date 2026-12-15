using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IncidentTracker.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class SlaPorPrioridadComentariosYBaseDeConocimiento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FechaPrimeraRespuesta",
                table: "Tickets",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaVencimientoRespuesta",
                table: "Tickets",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RespuestaVencidaNotificada",
                table: "Tickets",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "SlaVencidoNotificado",
                table: "Tickets",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ComentariosTicket",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TicketId = table.Column<int>(type: "int", nullable: false),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    Texto = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    EsInterno = table.Column<bool>(type: "bit", nullable: false),
                    FechaCreacion = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComentariosTicket", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ComentariosTicket_Tickets_TicketId",
                        column: x => x.TicketId,
                        principalTable: "Tickets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ComentariosTicket_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ComentariosTicket_TicketId",
                table: "ComentariosTicket",
                column: "TicketId");

            migrationBuilder.CreateIndex(
                name: "IX_ComentariosTicket_UsuarioId",
                table: "ComentariosTicket",
                column: "UsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ComentariosTicket");

            migrationBuilder.DropColumn(
                name: "FechaPrimeraRespuesta",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "FechaVencimientoRespuesta",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "RespuestaVencidaNotificada",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "SlaVencidoNotificado",
                table: "Tickets");
        }
    }
}
