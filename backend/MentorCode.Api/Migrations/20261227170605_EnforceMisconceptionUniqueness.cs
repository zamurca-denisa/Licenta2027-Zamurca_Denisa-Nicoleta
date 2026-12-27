using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MentorCode.Api.Migrations
{
    /// <inheritdoc />
    public partial class EnforceMisconceptionUniqueness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Misconceptions_StudentId",
                table: "Misconceptions");

            migrationBuilder.DropIndex(
                name: "IX_MisconceptionEvidence_MisconceptionId",
                table: "MisconceptionEvidence");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:CollationDefinition:concept_case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False");

            // Apply the registration service's trimming rule to existing concept names.
            migrationBuilder.Sql("""
                UPDATE "Misconceptions"
                SET "Concept" = regexp_replace("Concept", '^[[:space:]]+|[[:space:]]+$', '', 'g')
                WHERE "Concept" ~ '^[[:space:]]|[[:space:]]$';
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Concept",
                table: "Misconceptions",
                type: "text",
                nullable: false,
                collation: "concept_case_insensitive",
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.CreateIndex(
                name: "IX_Misconceptions_StudentId_Concept",
                table: "Misconceptions",
                columns: new[] { "StudentId", "Concept" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MisconceptionEvidence_MisconceptionId_SubmissionId",
                table: "MisconceptionEvidence",
                columns: new[] { "MisconceptionId", "SubmissionId" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_MisconceptionEvidence_Confidence",
                table: "MisconceptionEvidence",
                sql: "\"Confidence\" BETWEEN 0 AND 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Misconceptions_StudentId_Concept",
                table: "Misconceptions");

            migrationBuilder.DropIndex(
                name: "IX_MisconceptionEvidence_MisconceptionId_SubmissionId",
                table: "MisconceptionEvidence");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MisconceptionEvidence_Confidence",
                table: "MisconceptionEvidence");

            migrationBuilder.AlterColumn<string>(
                name: "Concept",
                table: "Misconceptions",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text",
                oldCollation: "concept_case_insensitive");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:CollationDefinition:concept_case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False");

            migrationBuilder.CreateIndex(
                name: "IX_Misconceptions_StudentId",
                table: "Misconceptions",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_MisconceptionEvidence_MisconceptionId",
                table: "MisconceptionEvidence",
                column: "MisconceptionId");
        }
    }
}
