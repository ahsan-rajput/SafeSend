using System.Globalization;

namespace SafeSend.Data;

// Stores DateTime values as ISO-8601 UTC text ("O" format), the same format the
// Deliverable 3 Dapper code wrote, so old and new rows compare and sort correctly.
public static class UtcDateConverter
{
    public static string ToStorage(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Utc ? value
            : value.Kind == DateTimeKind.Local ? value.ToUniversalTime()
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return utc.ToString("O", CultureInfo.InvariantCulture);
    }

    public static DateTime FromStorage(string value) =>
        DateTime.Parse(value, CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
}
