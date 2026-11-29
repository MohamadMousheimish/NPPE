using System.Globalization;

namespace NPPE.Web.StudyContent;

/// <summary>
/// Official NPPE sitting dates (source: nppexam.ca). Drives the landing-page countdown.
/// Update roughly yearly as the regulator publishes new dates.
/// </summary>
public sealed record NppeSitting(DateOnly Start, DateOnly End, DateOnly RegistrationDeadline)
{
    /// <summary>e.g. "11–13 January 2027" (localized month name; day–day month year).</summary>
    public string DisplayRange(CultureInfo culture)
    {
        if (Start.Month == End.Month)
            return $"{Start.Day}–{End.Day} {Start.ToString("MMMM", culture)} {End.Year}";
        // Spans two months (same year in our calendar): "30 January – 2 February 2027".
        return $"{Start.Day} {Start.ToString("MMMM", culture)} – {End.Day} {End.ToString("MMMM", culture)} {End.Year}";
    }

    /// <summary>"February 12, 2027" in English, "12 février 2027" in French.</summary>
    public string DeadlineDisplay(CultureInfo culture) =>
        RegistrationDeadline.ToString(
            culture.TwoLetterISOLanguageName == "fr" ? "d MMMM yyyy" : "MMMM d, yyyy", culture);

    /// <summary>The countdown target: midnight Eastern time on the sitting's first day,
    /// as an ISO 8601 UTC instant (e.g. 2027-01-11T05:00:00Z).</summary>
    public string StartIsoUtc => NppeExamCalendar.StartUtc(this).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}

public static class NppeExamCalendar
{
    /// <summary>NPPE dates are Canadian calendar days; Eastern time is used for "today" and for
    /// when a sitting starts, so the countdown doesn't flip at UTC midnight (7–8 pm Eastern).</summary>
    public static readonly TimeZoneInfo ExamTimeZone = ResolveEastern();

    public static readonly IReadOnlyList<NppeSitting> Sittings = new[]
    {
        new NppeSitting(new(2026, 11, 2),  new(2026, 11, 4),  new(2026, 9, 18)),
        new NppeSitting(new(2027, 1, 11),  new(2027, 1, 13),  new(2026, 11, 27)),
        new NppeSitting(new(2027, 3, 22),  new(2027, 3, 24),  new(2027, 2, 12)),
        new NppeSitting(new(2027, 6, 7),   new(2027, 6, 9),   new(2027, 4, 23)),
        new NppeSitting(new(2027, 8, 23),  new(2027, 8, 25),  new(2027, 7, 2)),
        new NppeSitting(new(2027, 11, 1),  new(2027, 11, 3),  new(2027, 9, 24)),
    };

    /// <summary>The instant a sitting begins: 00:00 Eastern on its first day, in UTC.</summary>
    public static DateTime StartUtc(NppeSitting s) =>
        TimeZoneInfo.ConvertTimeToUtc(s.Start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), ExamTimeZone);

    /// <summary>The calendar date in Eastern time for a UTC instant.</summary>
    public static DateOnly TodayEastern(DateTime utcNow) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), ExamTimeZone));

    /// <summary>The countdown target: the soonest sitting that hasn't started yet. Once a
    /// sitting's window opens, the countdown moves on to the next one (it never sits at zero).</summary>
    public static NppeSitting? NextExam(DateTime utcNow) =>
        Sittings.FirstOrDefault(s => StartUtc(s) > utcNow);

    /// <summary>The soonest sitting a visitor can still register for (deadline day, Eastern, not past).</summary>
    public static NppeSitting? NextOpenRegistration(DateTime utcNow)
    {
        var today = TodayEastern(utcNow);
        return Sittings.FirstOrDefault(s => s.RegistrationDeadline >= today);
    }

    /// <summary>Whether registration for this sitting is still open (deadline day, Eastern, not past).</summary>
    public static bool IsRegistrationOpen(NppeSitting s, DateTime utcNow) =>
        s.RegistrationDeadline >= TodayEastern(utcNow);

    private static TimeZoneInfo ResolveEastern()
    {
        foreach (var id in new[] { "America/Toronto", "Eastern Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        return TimeZoneInfo.Utc;
    }
}
