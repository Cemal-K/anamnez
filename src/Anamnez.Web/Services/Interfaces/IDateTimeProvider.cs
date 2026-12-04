namespace Anamnez.Web.Services.Interfaces;

public interface IDateTimeProvider
{
    DateTime UtcNow { get; }

    DateOnly TodayLocal { get; }
}
