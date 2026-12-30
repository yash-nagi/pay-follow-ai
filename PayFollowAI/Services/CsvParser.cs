namespace PayFollowAI.Services;

public static class CsvParser
{
    public static List<List<string>> Parse(string csvText)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new System.Text.StringBuilder();
        var inQuotes = false;

        for (var index = 0; index < csvText.Length; index++)
        {
            var character = csvText[index];

            if (character == '"')
            {
                if (inQuotes && IsNextQuote(csvText, index))
                {
                    field.Append('"');
                    index++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }

                continue;
            }

            if (character == ',' && !inQuotes)
            {
                row.Add(field.ToString());
                field.Clear();
                continue;
            }

            if (IsLineBreak(character) && !inQuotes)
            {
                if (character == '\r' && IsNextLineFeed(csvText, index))
                    index++;

                row.Add(field.ToString());
                field.Clear();
                AddRowIfNotEmpty(rows, row);
                row = [];
                continue;
            }

            field.Append(character);
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            AddRowIfNotEmpty(rows, row);
        }

        return rows;
    }

    private static bool IsNextQuote(string csvText, int index) =>
        index + 1 < csvText.Length && csvText[index + 1] == '"';

    private static bool IsNextLineFeed(string csvText, int index) =>
        index + 1 < csvText.Length && csvText[index + 1] == '\n';

    private static bool IsLineBreak(char character) =>
        character is '\n' or '\r';

    private static void AddRowIfNotEmpty(List<List<string>> rows, List<string> row)
    {
        if (row.Any(value => !string.IsNullOrWhiteSpace(value)))
            rows.Add(row);
    }
}
