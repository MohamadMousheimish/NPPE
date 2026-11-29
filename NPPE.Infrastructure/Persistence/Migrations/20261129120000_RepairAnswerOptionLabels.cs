using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NPPE.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Data-only repair: questions created or edited through the admin question form were
    /// saved with a blank (' ') option label. Re-letter every option of any such question
    /// A, B, C, D in creation order so display ordering is deterministic and French imports
    /// (matched by label) line up again. Questions whose labels are already valid are untouched.
    /// No schema change, so there is no model snapshot update.
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261129120000_RepairAnswerOptionLabels")]
    public partial class RepairAnswerOptionLabels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE o
SET o.[Label] = NCHAR(64 + x.rn)
FROM [AnswerOptions] o
JOIN (
    SELECT [Id], ROW_NUMBER() OVER (PARTITION BY [QuestionId] ORDER BY [CreatedAt], [Id]) AS rn
    FROM [AnswerOptions]
) x ON x.[Id] = o.[Id]
WHERE x.rn <= 4
  AND o.[QuestionId] IN (
      SELECT [QuestionId] FROM [AnswerOptions]
      WHERE [Label] NOT IN (N'A', N'B', N'C', N'D')
  );");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Irreversible data repair — the original blank labels carried no information.
        }
    }
}
