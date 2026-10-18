using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Auction.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUserToLot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Lots_LeaderUserId",
                table: "Lots",
                column: "LeaderUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Lots_Users_LeaderUserId",
                table: "Lots",
                column: "LeaderUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Lots_Users_LeaderUserId",
                table: "Lots");

            migrationBuilder.DropIndex(
                name: "IX_Lots_LeaderUserId",
                table: "Lots");
        }
    }
}
