using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sts.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTraitStances : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Stance",
                table: "Traits",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Stance",
                table: "Traits");
        }
    }
}
