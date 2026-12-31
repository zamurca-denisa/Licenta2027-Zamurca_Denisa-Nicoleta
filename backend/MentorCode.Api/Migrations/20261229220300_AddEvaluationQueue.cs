using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MentorCode.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddEvaluationQueue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EvaluationJobs",
                columns: table => new
                {
                    SubmissionId = table.Column<int>(type: "integer", nullable: false),
                    State = table.Column<int>(type: "integer", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    EvaluationId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvaluationJobs", x => x.SubmissionId);
                    table.ForeignKey(
                        name: "FK_EvaluationJobs_SubmissionEvaluations_EvaluationId",
                        column: x => x.EvaluationId,
                        principalTable: "SubmissionEvaluations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_EvaluationJobs_Submissions_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "Submissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationJobs_EvaluationId",
                table: "EvaluationJobs",
                column: "EvaluationId");

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationJobs_State_SubmissionId",
                table: "EvaluationJobs",
                columns: new[] { "State", "SubmissionId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EvaluationJobs");
        }
    }
}
