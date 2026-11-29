using NPPE.Web.StudyContent;

namespace NPPE.Tests;

public class NppeExamCalendarTests
{
    private static DateTime Utc(int y, int m, int d, int h = 0, int min = 0) =>
        new(y, m, d, h, min, 0, DateTimeKind.Utc);

    [Fact]
    public void During_an_exam_window_the_countdown_moves_on_to_the_next_sitting()
    {
        // 3 Nov 2026 is inside the 2–4 Nov window: previously the page showed that sitting at 0:00:00.
        var next = NppeExamCalendar.NextExam(Utc(2026, 11, 3, 15));

        Assert.NotNull(next);
        Assert.Equal(new DateOnly(2027, 1, 11), next!.Start);
    }

    [Fact]
    public void Countdown_targets_midnight_eastern_not_midnight_utc()
    {
        var jan = NppeExamCalendar.Sittings.Single(s => s.Start == new DateOnly(2027, 1, 11));
        var jun = NppeExamCalendar.Sittings.Single(s => s.Start == new DateOnly(2027, 6, 7));

        Assert.Equal("2027-01-11T05:00:00Z", jan.StartIsoUtc); // EST, UTC-5
        Assert.Equal("2027-06-07T04:00:00Z", jun.StartIsoUtc); // EDT, UTC-4
    }

    [Fact]
    public void Sitting_stays_the_target_until_it_starts_in_eastern_time()
    {
        // 10 Jan 2027 21:00 Eastern = 11 Jan 02:00 UTC: already "exam day" in UTC, not in Canada.
        Assert.Equal(new DateOnly(2027, 1, 11), NppeExamCalendar.NextExam(Utc(2027, 1, 11, 2))!.Start);
        // One second after midnight Eastern it rolls to the following sitting.
        Assert.Equal(new DateOnly(2027, 3, 22), NppeExamCalendar.NextExam(Utc(2027, 1, 11, 5, 1))!.Start);
    }

    [Fact]
    public void Registration_closes_at_the_end_of_the_deadline_day_eastern()
    {
        var jan = NppeExamCalendar.Sittings.Single(s => s.Start == new DateOnly(2027, 1, 11));

        // 27 Nov 2026 22:00 Eastern (28 Nov 03:00 UTC): deadline day, still open.
        Assert.True(NppeExamCalendar.IsRegistrationOpen(jan, Utc(2026, 11, 28, 3)));
        // 28 Nov 01:00 Eastern: closed; the next open registration is the March sitting.
        var after = Utc(2026, 11, 28, 6);
        Assert.False(NppeExamCalendar.IsRegistrationOpen(jan, after));
        Assert.Equal(new DateOnly(2027, 3, 22), NppeExamCalendar.NextOpenRegistration(after)!.Start);
    }

    [Fact]
    public void Deadline_is_formatted_naturally_in_each_language()
    {
        var mar = NppeExamCalendar.Sittings.Single(s => s.Start == new DateOnly(2027, 3, 22));

        Assert.Equal("February 12, 2027", mar.DeadlineDisplay(new System.Globalization.CultureInfo("en")));
        Assert.Equal("12 février 2027", mar.DeadlineDisplay(new System.Globalization.CultureInfo("fr")));
    }

    [Fact]
    public void After_the_last_listed_sitting_there_is_no_countdown()
    {
        Assert.Null(NppeExamCalendar.NextExam(Utc(2027, 11, 2)));
    }
}
