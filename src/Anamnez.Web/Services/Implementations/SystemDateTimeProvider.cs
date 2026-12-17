using Anamnez.Web.Services.Interfaces;

namespace Anamnez.Web.Services.Implementations;

public sealed class SystemDateTimeProvider : IDateTimeProvider
{
    private static readonly TimeZoneInfo TurkeyTimeZone = ResolveTurkeyTimeZone();

    public DateTime UtcNow => DateTime.UtcNow;

    public DateTime NowLocal => TimeZoneInfo.ConvertTimeFromUtc(UtcNow, TurkeyTimeZone);

    public DateOnly TodayLocal => DateOnly.FromDateTime(NowLocal);

    public DateTime ToTurkeyLocal(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => TimeZoneInfo.ConvertTimeFromUtc(value, TurkeyTimeZone),
            DateTimeKind.Local => TimeZoneInfo.ConvertTime(value, TurkeyTimeZone),
            _ => value
        };
    }

    private static TimeZoneInfo ResolveTurkeyTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");
        }
    }
}
