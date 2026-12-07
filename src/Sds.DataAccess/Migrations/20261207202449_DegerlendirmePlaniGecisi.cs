using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <summary>
    /// 3.2 Değerlendirme planına geçiş. Planı olmayan her dersin "vize %X, final %(100−X)" kuralı plana yazılır
    /// (AssessmentPlan.Legacy ile aynı: ağırlığı 0 olan bileşen plana girmez, her bileşenin adedi 1). Not kuralları
    /// sürümlerinin varsayılan vize ağırlığı da varsayılan plana çevrilir. Böylece mevcut dönem notları değişmez
    /// (AssessmentPlanTests.Legacy_courses_keep_their_term_grades, scripts/test-plan-migration.sh).
    /// </summary>
    public partial class DegerlendirmePlaniGecisi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "varsayilan_degerlendirme_plani",
                table: "not_kurallari",
                type: "jsonb",
                nullable: true);

            migrationBuilder.Sql($@"
                UPDATE dersler SET degerlendirme_plani = CASE WHEN vize_agirligi <= 0 THEN jsonb_build_array(jsonb_build_object('type','Final','weight',100,'count',1))
                     WHEN vize_agirligi >= 100 THEN jsonb_build_array(jsonb_build_object('type','Midterm','weight',100,'count',1))
                     ELSE jsonb_build_array(jsonb_build_object('type','Midterm','weight',vize_agirligi,'count',1),
                                            jsonb_build_object('type','Final','weight',100 - vize_agirligi,'count',1)) END
                WHERE degerlendirme_plani IS NULL;");
            migrationBuilder.Sql($@"
                UPDATE not_kurallari SET varsayilan_degerlendirme_plani = CASE WHEN varsayilan_vize_agirligi <= 0 THEN jsonb_build_array(jsonb_build_object('type','Final','weight',100,'count',1))
                     WHEN varsayilan_vize_agirligi >= 100 THEN jsonb_build_array(jsonb_build_object('type','Midterm','weight',100,'count',1))
                     ELSE jsonb_build_array(jsonb_build_object('type','Midterm','weight',varsayilan_vize_agirligi,'count',1),
                                            jsonb_build_object('type','Final','weight',100 - varsayilan_vize_agirligi,'count',1)) END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Derslerin planı kalır: eski kodda da plan okunur, vize ağırlığı plandaki vize payıyla aynıdır.
            migrationBuilder.DropColumn(
                name: "varsayilan_degerlendirme_plani",
                table: "not_kurallari");
        }
    }
}
