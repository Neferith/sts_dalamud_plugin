using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sts.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPerEventCharacteristics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PerEvent",
                table: "Characteristics",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PerEvent",
                table: "Characteristics");
        }
    }
}
