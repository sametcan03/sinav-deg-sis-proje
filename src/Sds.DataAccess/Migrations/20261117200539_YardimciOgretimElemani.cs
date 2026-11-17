using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class YardimciOgretimElemani : Migration
    {
        /// <summary>Derse atamaya görev eklenir (1.4); mevcut atamaların hepsi sorumlu öğretim elemanıdır.</summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "gorev",
                table: "drs_ogretim_uyeleri",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Responsible");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "gorev",
                table: "drs_ogretim_uyeleri");
        }
    }
}
