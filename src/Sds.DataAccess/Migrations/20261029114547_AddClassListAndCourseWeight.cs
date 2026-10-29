using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddClassListAndCourseWeight : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "midterm_weight",
                table: "courses",
                type: "integer",
                nullable: false,
                defaultValue: 40);

            migrationBuilder.CreateTable(
                name: "exam_students",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exam_students", x => x.id);
                    table.ForeignKey(
                        name: "fk_exam_students_exams_exam_id",
                        column: x => x.exam_id,
                        principalTable: "exams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_exam_students_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_courses_midterm_weight",
                table: "courses",
                sql: "midterm_weight BETWEEN 0 AND 100");

            migrationBuilder.CreateIndex(
                name: "ix_exam_students_exam_id_student_id",
                table: "exam_students",
                columns: new[] { "exam_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_exam_students_student_id",
                table: "exam_students",
                column: "student_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exam_students");

            migrationBuilder.DropCheckConstraint(
                name: "ck_courses_midterm_weight",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "midterm_weight",
                table: "courses");
        }
    }
}
