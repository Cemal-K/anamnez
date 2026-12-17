namespace Anamnez.Web.Services.Interfaces;

public interface IDateTimeProvider
{
    DateTime UtcNow { get; }

    DateTime NowLocal { get; }

    DateOnly TodayLocal { get; }

    DateTime ToTurkeyLocal(DateTime value);
}
