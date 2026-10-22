using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddExamDataTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "optical_template_id",
                table: "exams",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "answer_keys",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                    booklet = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_answer_keys", x => x.id);
                    table.ForeignKey(
                        name: "fk_answer_keys_exams_exam_id",
                        column: x => x.exam_id,
                        principalTable: "exams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "booklet_question_maps",
                columns: table => new
                {
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                    booklet = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    question_number = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_booklet_question_maps", x => new { x.exam_id, x.booklet, x.position });
                    table.ForeignKey(
                        name: "fk_booklet_question_maps_exams_exam_id",
                        column: x => x.exam_id,
                        principalTable: "exams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "exam_files",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    original_file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    encoding = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    uploaded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exam_files", x => x.id);
                    table.ForeignKey(
                        name: "fk_exam_files_exams_exam_id",
                        column: x => x.exam_id,
                        principalTable: "exams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_exam_files_users_uploaded_by_user_id",
                        column: x => x.uploaded_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_questions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    max_points = table.Column<decimal>(type: "numeric(8,4)", precision: 8, scale: 4, nullable: false),
                    text = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exam_questions", x => x.id);
                    table.ForeignKey(
                        name: "fk_exam_questions_exams_exam_id",
                        column: x => x.exam_id,
                        principalTable: "exams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "learning_outcomes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_learning_outcomes", x => x.id);
                    table.ForeignKey(
                        name: "fk_learning_outcomes_courses_course_id",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "optical_templates",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    student_no_start = table.Column<int>(type: "integer", nullable: false),
                    student_no_end = table.Column<int>(type: "integer", nullable: false),
                    full_name_start = table.Column<int>(type: "integer", nullable: false),
                    full_name_end = table.Column<int>(type: "integer", nullable: false),
                    booklet_start = table.Column<int>(type: "integer", nullable: false),
                    booklet_end = table.Column<int>(type: "integer", nullable: false),
                    exam_type_start = table.Column<int>(type: "integer", nullable: true),
                    exam_type_end = table.Column<int>(type: "integer", nullable: true),
                    answers_start = table.Column<int>(type: "integer", nullable: false),
                    option_count = table.Column<int>(type: "integer", nullable: false),
                    blank_marker = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: false),
                    multiple_marker = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: false),
                    encoding = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_optical_templates", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "students",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_no = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    full_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_students", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "answer_key_items",
                columns: table => new
                {
                    answer_key_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    correct_options = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_answer_key_items", x => new { x.answer_key_id, x.position });
                    table.ForeignKey(
                        name: "fk_answer_key_items_answer_keys_answer_key_id",
                        column: x => x.answer_key_id,
                        principalTable: "answer_keys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "exam_file_contents",
                columns: table => new
                {
                    exam_file_id = table.Column<Guid>(type: "uuid", nullable: false),
                    data = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exam_file_contents", x => x.exam_file_id);
                    table.ForeignKey(
                        name: "fk_exam_file_contents_exam_files_exam_file_id",
                        column: x => x.exam_file_id,
                        principalTable: "exam_files",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "question_outcomes",
                columns: table => new
                {
                    exam_question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    learning_outcome_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    confidence = table.Column<decimal>(type: "numeric(4,3)", precision: 4, scale: 3, nullable: true),
                    rationale = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ai_model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    reviewed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_question_outcomes", x => new { x.exam_question_id, x.learning_outcome_id });
                    table.ForeignKey(
                        name: "fk_question_outcomes_exam_questions_exam_question_id",
                        column: x => x.exam_question_id,
                        principalTable: "exam_questions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_question_outcomes_learning_outcomes_learning_outcome_id",
                        column: x => x.learning_outcome_id,
                        principalTable: "learning_outcomes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_question_outcomes_users_reviewed_by_user_id",
                        column: x => x.reviewed_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "optical_records",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_file_id = table.Column<Guid>(type: "uuid", nullable: false),
                    row_number = table.Column<int>(type: "integer", nullable: false),
                    raw_student_no = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    raw_full_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    booklet = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true),
                    raw_answers = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    match_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    suggested_student_id = table.Column<Guid>(type: "uuid", nullable: true),
                    match_score = table.Column<double>(type: "double precision", nullable: true),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_optical_records", x => x.id);
                    table.ForeignKey(
                        name: "fk_optical_records_exam_files_exam_file_id",
                        column: x => x.exam_file_id,
                        principalTable: "exam_files",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_optical_records_exams_exam_id",
                        column: x => x.exam_id,
                        principalTable: "exams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_optical_records_students_suggested_student_id",
                        column: x => x.suggested_student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "exam_results",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attendance = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    optical_record_id = table.Column<Guid>(type: "uuid", nullable: true),
                    booklet = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true),
                    raw_score = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    final_score = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exam_results", x => x.id);
                    table.ForeignKey(
                        name: "fk_exam_results_exams_exam_id",
                        column: x => x.exam_id,
                        principalTable: "exams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_exam_results_optical_records_optical_record_id",
                        column: x => x.optical_record_id,
                        principalTable: "optical_records",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_exam_results_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_answers",
                columns: table => new
                {
                    exam_result_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    given_option = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    score = table.Column<decimal>(type: "numeric(8,4)", precision: 8, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exam_answers", x => new { x.exam_result_id, x.exam_question_id });
                    table.ForeignKey(
                        name: "fk_exam_answers_exam_questions_exam_question_id",
                        column: x => x.exam_question_id,
                        principalTable: "exam_questions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_exam_answers_exam_results_exam_result_id",
                        column: x => x.exam_result_id,
                        principalTable: "exam_results",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "score_adjustments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_result_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_score_adjustments", x => x.id);
                    table.ForeignKey(
                        name: "fk_score_adjustments_exam_results_exam_result_id",
                        column: x => x.exam_result_id,
                        principalTable: "exam_results",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_score_adjustments_users_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_exams_optical_template_id",
                table: "exams",
                column: "optical_template_id");

            migrationBuilder.CreateIndex(
                name: "ix_answer_keys_exam_id_booklet",
                table: "answer_keys",
                columns: new[] { "exam_id", "booklet" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_exam_answers_exam_question_id",
                table: "exam_answers",
                column: "exam_question_id");

            migrationBuilder.CreateIndex(
                name: "ix_exam_files_exam_id_kind_sha256",
                table: "exam_files",
                columns: new[] { "exam_id", "kind", "sha256" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_exam_files_uploaded_by_user_id",
                table: "exam_files",
                column: "uploaded_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_exam_questions_exam_id_number",
                table: "exam_questions",
                columns: new[] { "exam_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_exam_results_exam_id_student_id",
                table: "exam_results",
                columns: new[] { "exam_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_exam_results_optical_record_id",
                table: "exam_results",
                column: "optical_record_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_exam_results_student_id",
                table: "exam_results",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "ix_learning_outcomes_course_id_number",
                table: "learning_outcomes",
                columns: new[] { "course_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_optical_records_exam_file_id_row_number",
                table: "optical_records",
                columns: new[] { "exam_file_id", "row_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_optical_records_exam_id",
                table: "optical_records",
                column: "exam_id");

            migrationBuilder.CreateIndex(
                name: "ix_optical_records_suggested_student_id",
                table: "optical_records",
                column: "suggested_student_id");

            migrationBuilder.CreateIndex(
                name: "ix_question_outcomes_learning_outcome_id",
                table: "question_outcomes",
                column: "learning_outcome_id");

            migrationBuilder.CreateIndex(
                name: "ix_question_outcomes_reviewed_by_user_id",
                table: "question_outcomes",
                column: "reviewed_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_score_adjustments_created_by_user_id",
                table: "score_adjustments",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_score_adjustments_exam_result_id",
                table: "score_adjustments",
                column: "exam_result_id");

            migrationBuilder.CreateIndex(
                name: "ix_students_student_no",
                table: "students",
                column: "student_no",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_exams_optical_templates_optical_template_id",
                table: "exams",
                column: "optical_template_id",
                principalTable: "optical_templates",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_exams_optical_templates_optical_template_id",
                table: "exams");

            migrationBuilder.DropTable(
                name: "answer_key_items");

            migrationBuilder.DropTable(
                name: "booklet_question_maps");

            migrationBuilder.DropTable(
                name: "exam_answers");

            migrationBuilder.DropTable(
                name: "exam_file_contents");

            migrationBuilder.DropTable(
                name: "optical_templates");

            migrationBuilder.DropTable(
                name: "question_outcomes");

            migrationBuilder.DropTable(
                name: "score_adjustments");

            migrationBuilder.DropTable(
                name: "answer_keys");

            migrationBuilder.DropTable(
                name: "exam_questions");

            migrationBuilder.DropTable(
                name: "learning_outcomes");

            migrationBuilder.DropTable(
                name: "exam_results");

            migrationBuilder.DropTable(
                name: "optical_records");

            migrationBuilder.DropTable(
                name: "exam_files");

            migrationBuilder.DropTable(
                name: "students");

            migrationBuilder.DropIndex(
                name: "ix_exams_optical_template_id",
                table: "exams");

            migrationBuilder.DropColumn(
                name: "optical_template_id",
                table: "exams");
        }
    }
}
