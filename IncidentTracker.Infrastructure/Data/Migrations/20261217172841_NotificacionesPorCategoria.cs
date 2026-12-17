using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IncidentTracker.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class NotificacionesPorCategoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SinAviso",
                table: "Usuarios",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SinCorreo",
                table: "Usuarios",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Whoever had switched comment notices off keeps them off (Comentarios = 8).
            migrationBuilder.Sql("UPDATE [Usuarios] SET [SinAviso] = 8 WHERE [NotificarComentarios] = 0");

            migrationBuilder.DropColumn(
                name: "NotificarComentarios",
                table: "Usuarios");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "NotificarComentarios",
                table: "Usuarios",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.Sql("UPDATE [Usuarios] SET [NotificarComentarios] = 0 WHERE ([SinAviso] & 8) = 8");

            migrationBuilder.DropColumn(
                name: "SinAviso",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "SinCorreo",
                table: "Usuarios");
        }
    }
}
