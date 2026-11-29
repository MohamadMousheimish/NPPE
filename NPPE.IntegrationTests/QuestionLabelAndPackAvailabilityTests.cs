using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NPPE.Application.Commands.Payments.CreateExamPackCheckoutSession;
using NPPE.Application.Commands.Questions.CreateQuestion;
using NPPE.Application.Commands.Questions.UpdateQuestion;
using NPPE.Application.DTOs.Questions;
using NPPE.Application.Queries.Payments.GetAvailableNewExamCount;
using NPPE.Infrastructure.Persistence;
using Xunit;

namespace NPPE.IntegrationTests;

public class QuestionLabelAndPackAvailabilityTests : IClassFixture<NppeWebAppFactory>
{
    private readonly NppeWebAppFactory _factory;
    public QuestionLabelAndPackAvailabilityTests(NppeWebAppFactory factory) => _factory = factory;

    private static List<AnswerOptionDto> Opts(params (Guid? Id, string Text, bool Correct)[] o) =>
        o.Select(x => new AnswerOptionDto(x.Id, x.Text, ' ', x.Correct)).ToList();

    private async Task<Dictionary<string, char>> LabelsByTextAsync(Guid questionId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.AnswerOptions.AsNoTracking()
            .Where(o => o.QuestionId == questionId)
            .ToDictionaryAsync(o => o.Text, o => o.Label);
    }

    [Fact]
    public async Task Created_questions_get_A_to_D_labels_and_edits_keep_or_repair_them()
    {
        var examId = await _factory.SeedExamAsync("Label exam", questions: 0);

        // Create: the form posts blank labels — the server assigns A–D by position.
        Guid qId;
        using (var scope = _factory.Services.CreateScope())
        {
            var m = scope.ServiceProvider.GetRequiredService<IMediator>();
            qId = await m.Send(new CreateQuestionCommand(examId, "Q?", "yes", "no",
                Opts((null, "one", true), (null, "two", false), (null, "three", false), (null, "four", false))));
        }
        var labels = await LabelsByTextAsync(qId);
        Assert.Equal(new[] { 'A', 'B', 'C', 'D' }, new[] { labels["one"], labels["two"], labels["three"], labels["four"] });

        // Edit with options posted in a different order (as the editor shows display order)
        // and blank labels: every existing option keeps its stored label.
        Dictionary<string, Guid> ids;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            ids = await db.AnswerOptions.Where(o => o.QuestionId == qId).ToDictionaryAsync(o => o.Text, o => o.Id);
        }
        using (var scope = _factory.Services.CreateScope())
        {
            var m = scope.ServiceProvider.GetRequiredService<IMediator>();
            await m.Send(new UpdateQuestionCommand(qId, "Q?", "yes", "no",
                Opts((ids["four"], "four", false), (ids["two"], "two", true), (ids["one"], "one", false), (ids["three"], "three", false))));
        }
        labels = await LabelsByTextAsync(qId);
        Assert.Equal(new[] { 'A', 'B', 'C', 'D' }, new[] { labels["one"], labels["two"], labels["three"], labels["four"] });

        // Legacy damage: options saved with blank labels get repaired to unique A–D on edit.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.AnswerOptions.Where(o => o.QuestionId == qId)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Label, ' '));
        }
        using (var scope = _factory.Services.CreateScope())
        {
            var m = scope.ServiceProvider.GetRequiredService<IMediator>();
            await m.Send(new UpdateQuestionCommand(qId, "Q?", "yes", "no",
                Opts((ids["one"], "one", true), (ids["two"], "two", false), (ids["three"], "three", false), (ids["four"], "four", false))));
        }
        labels = await LabelsByTextAsync(qId);
        Assert.Equal(new[] { 'A', 'B', 'C', 'D' }, new[] { labels["one"], labels["two"], labels["three"], labels["four"] });
    }

    [Fact]
    public async Task Packs_larger_than_the_remaining_catalogue_cannot_be_bought()
    {
        var student = await _factory.FindUserAsync(WebTest.StudentEmail)
            ?? throw new InvalidOperationException("Seeded student missing.");
        var e1 = await _factory.SeedExamAsync("Avail 1", questions: 1);
        var e2 = await _factory.SeedExamAsync("Avail 2", questions: 1);
        await _factory.UnlockExamAsync(WebTest.StudentEmail, e1);

        using var scope = _factory.Services.CreateScope();
        var m = scope.ServiceProvider.GetRequiredService<IMediator>();

        // Count only active exams the student hasn't unlocked (this class's DB holds these
        // two plus the label-test exam, so compare relative to the baseline).
        var before = await m.Send(new GetAvailableNewExamCountQuery(student.Id));
        await _factory.UnlockExamAsync(WebTest.StudentEmail, e2);
        var after = await m.Send(new GetAvailableNewExamCountQuery(student.Id));
        Assert.Equal(before - 1, after);

        // A pack bigger than what's left is refused before any Stripe call is made.
        Assert.True(after < 3);
        var ex = await Assert.ThrowsAsync<PackUnavailableException>(() => m.Send(
            new CreateExamPackCheckoutSessionCommand { UserId = student.Id, PackId = "pack3", SuccessUrl = "x", CancelUrl = "x" }));
        Assert.Equal(after, ex.Available);
    }
}
