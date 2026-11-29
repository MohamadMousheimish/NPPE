using MediatR;
using NPPE.Application.Repositories;

namespace NPPE.Application.Queries.Payments.GetAvailableNewExamCount;

/// <summary>
/// How many active exams the student has NOT unlocked yet — i.e. the most a new pack
/// could actually deliver. A pack bigger than this must not be sold, or the buyer would
/// pay for exams the granter can't unlock.
/// </summary>
public record GetAvailableNewExamCountQuery(string UserId) : IRequest<int>;

public class GetAvailableNewExamCountQueryHandler : IRequestHandler<GetAvailableNewExamCountQuery, int>
{
    private readonly IExamRepository _exams;
    private readonly IExamUnlockRepository _unlocks;

    public GetAvailableNewExamCountQueryHandler(IExamRepository exams, IExamUnlockRepository unlocks)
    {
        _exams = exams;
        _unlocks = unlocks;
    }

    public async Task<int> Handle(GetAvailableNewExamCountQuery request, CancellationToken ct) =>
        await CountAsync(request.UserId, _exams, _unlocks);

    /// <summary>Shared with the checkout command so the UI and the server-side guard agree.</summary>
    public static async Task<int> CountAsync(string userId, IExamRepository exams, IExamUnlockRepository unlocks)
    {
        var unlocked = (await unlocks.GetUnlockedExamIdsAsync(userId)).ToHashSet();
        return (await exams.GetActiveExamsAsync()).Count(e => !unlocked.Contains(e.Id));
    }
}
