namespace Anamnez.Web.DTOs.Common;

public sealed record ApiEnvelope<T>(
    bool Success,
    T? Data,
    string? Message = null)
{
    public static ApiEnvelope<T> Ok(T data, string? message = null) =>
        new(true, data, message);

    public static ApiEnvelope<T> Fail(string message) =>
        new(false, default, message);
}
