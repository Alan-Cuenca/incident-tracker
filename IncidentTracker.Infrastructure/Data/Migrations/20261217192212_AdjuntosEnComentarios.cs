using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IncidentTracker.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AdjuntosEnComentarios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ComentarioId",
                table: "AdjuntosTicket",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdjuntosTicket_ComentarioId",
                table: "AdjuntosTicket",
                column: "ComentarioId");

            migrationBuilder.AddForeignKey(
                name: "FK_AdjuntosTicket_ComentariosTicket_ComentarioId",
                table: "AdjuntosTicket",
                column: "ComentarioId",
                principalTable: "ComentariosTicket",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AdjuntosTicket_ComentariosTicket_ComentarioId",
                table: "AdjuntosTicket");

            migrationBuilder.DropIndex(
                name: "IX_AdjuntosTicket_ComentarioId",
                table: "AdjuntosTicket");

            migrationBuilder.DropColumn(
                name: "ComentarioId",
                table: "AdjuntosTicket");
        }
    }
}
