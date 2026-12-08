using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class IyilestirmeOranTuru : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "oran_ayrintisi",
                table: "snv_iyilestirme_onerileri",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "oran_turu",
                table: "snv_iyilestirme_onerileri",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "oran_ayrintisi",
                table: "snv_iyilestirme_onerileri");

            migrationBuilder.DropColumn(
                name: "oran_turu",
                table: "snv_iyilestirme_onerileri");
        }
    }
}
