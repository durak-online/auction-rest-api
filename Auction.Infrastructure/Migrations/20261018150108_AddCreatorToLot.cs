using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Auction.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCreatorToLot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CreatorUserId",
                table: "Lots",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_Lots_CreatorUserId",
                table: "Lots",
                column: "CreatorUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Lots_Users_CreatorUserId",
                table: "Lots",
                column: "CreatorUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Lots_Users_CreatorUserId",
                table: "Lots");

            migrationBuilder.DropIndex(
                name: "IX_Lots_CreatorUserId",
                table: "Lots");

            migrationBuilder.DropColumn(
                name: "CreatorUserId",
                table: "Lots");
        }
    }
}
