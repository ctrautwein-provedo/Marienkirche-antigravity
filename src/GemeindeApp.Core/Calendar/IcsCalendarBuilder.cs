using System.Text;

namespace GemeindeApp.Core.Calendar;

public static class IcsCalendarBuilder
{
    public static string BuildIcs(string calendarName, IEnumerable<CalendarOccurrence> occurrences)
    {
        var sb = new StringBuilder();
        sb.AppendLine("BEGIN:VCALENDAR");
        sb.AppendLine("VERSION:2.0");
        sb.AppendLine("PRODID:-//GemeindeApp//Kirchgemeinde Kalender//DE");
        sb.AppendLine("CALSCALE:GREGORIAN");
        sb.AppendLine($"X-WR-CALNAME:{EscapeText(calendarName)}");

        var stamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'");

        foreach (var occ in occurrences.OrderBy(o => o.StartLocal))
        {
            sb.AppendLine("BEGIN:VEVENT");
            sb.AppendLine($"UID:{EscapeText(occ.SourceKey)}@gemeindeapp.local");
            sb.AppendLine($"DTSTAMP:{stamp}");

            if (occ.AllDay)
            {
                sb.AppendLine($"DTSTART;VALUE=DATE:{occ.StartLocal:yyyyMMdd}");
                sb.AppendLine($"DTEND;VALUE=DATE:{occ.StartLocal.AddDays(1):yyyyMMdd}");
            }
            else
            {
                sb.AppendLine($"DTSTART:{occ.StartLocal:yyyyMMdd'T'HHmmss}");
                sb.AppendLine($"DTEND:{occ.EndLocal:yyyyMMdd'T'HHmmss}");
            }

            sb.AppendLine($"SUMMARY:{EscapeText(occ.Title)}");

            var descParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(occ.Description)) descParts.Add(occ.Description);
            if (!string.IsNullOrWhiteSpace(occ.PastorSummary)) descParts.Add($"Leitung: {occ.PastorSummary}");
            if (!string.IsNullOrWhiteSpace(occ.MusicSummary)) descParts.Add($"Musik: {occ.MusicSummary}");
            if (occ.Badges.Count > 0) descParts.Add($"Hinweise: {string.Join(", ", occ.Badges)}");

            if (descParts.Count > 0)
            {
                sb.AppendLine($"DESCRIPTION:{EscapeText(string.Join("\n", descParts))}");
            }

            if (!string.IsNullOrWhiteSpace(occ.Location))
            {
                sb.AppendLine($"LOCATION:{EscapeText(occ.Location)}");
            }

            sb.AppendLine("END:VEVENT");
        }

        sb.AppendLine("END:VCALENDAR");
        return sb.ToString();
    }

    private static string EscapeText(string input)
    {
        return input
            .Replace("\\", "\\\\")
            .Replace(";", "\\;")
            .Replace(",", "\\,")
            .Replace("\r\n", "\\n")
            .Replace("\n", "\\n");
    }
}
