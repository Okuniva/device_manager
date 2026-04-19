namespace EmulatorManager.Utils;

public enum JsonTokenType
{
    Key,
    String,
    Number,
    Boolean,
    Null,
    Bracket,
    Punctuation,
    Comment // Added for JSONC support (e.g., // my config note)
}

public readonly record struct JsonToken(int Start, int Length, JsonTokenType Type);

public static class JsonTokenizer
{
    public static List<JsonToken> Tokenize(string text)
    {
        if (string.IsNullOrEmpty(text)) return [];

        var span = text.AsSpan();
        var tokens = new List<JsonToken>(span.Length / 8);
        var i = 0;

        while (i < span.Length)
        {
            var c = span[i];

            // 1. Strings and Keys
            if (c == '"')
            {
                var start = i;
                i++;
                while (i < span.Length)
                {
                    if (span[i] == '\\')
                    {
                        // Safely skip the backslash and the escaped character (if it exists)
                        i++;
                        if (i < span.Length) i++;
                    }
                    else if (span[i] == '"')
                    {
                        i++;
                        break;
                    }
                    else
                    {
                        i++;
                    }
                }

                var len = i - start;
                var isKey = IsKey(span, i);
                tokens.Add(new JsonToken(start, len, isKey ? JsonTokenType.Key : JsonTokenType.String));
                continue;
            }

            // 2. Numbers
            if (char.IsDigit(c) || (c == '-' && i + 1 < span.Length && char.IsDigit(span[i + 1])))
            {
                var start = i;
                if (c == '-') i++;

                while (i < span.Length && (char.IsDigit(span[i]) || span[i] == '.' || span[i] == 'e' || span[i] == 'E' || span[i] == '+' || span[i] == '-'))
                {
                    i++;
                }

                tokens.Add(new JsonToken(start, i - start, JsonTokenType.Number));
                continue;
            }

            // 3. Comments (//) - Great for emulator config files!
            if (c == '/' && i + 1 < span.Length && span[i + 1] == '/')
            {
                var start = i;
                while (i < span.Length && span[i] != '\n' && span[i] != '\r')
                {
                    i++;
                }
                tokens.Add(new JsonToken(start, i - start, JsonTokenType.Comment));
                continue;
            }

            // Slice the remaining text to easily check for exact word matches
            var remaining = span.Slice(i);

            // 4. Booleans
            if (remaining.StartsWith("true") && IsWordBoundary(span, i + 4))
            {
                tokens.Add(new JsonToken(i, 4, JsonTokenType.Boolean));
                i += 4;
                continue;
            }
            if (remaining.StartsWith("false") && IsWordBoundary(span, i + 5))
            {
                tokens.Add(new JsonToken(i, 5, JsonTokenType.Boolean));
                i += 5;
                continue;
            }

            // 5. Null
            if (remaining.StartsWith("null") && IsWordBoundary(span, i + 4))
            {
                tokens.Add(new JsonToken(i, 4, JsonTokenType.Null));
                i += 4;
                continue;
            }

            switch (c)
            {
                // 6. Brackets
                case '{' or '}' or '[' or ']':
                    tokens.Add(new JsonToken(i, 1, JsonTokenType.Bracket));
                    i++;
                    continue;
                // 7. Punctuation
                case ':' or ',':
                    tokens.Add(new JsonToken(i, 1, JsonTokenType.Punctuation));
                    i++;
                    continue;
                default:
                    // Skip whitespaces or unrecognized characters
                    i++;
                    break;
            }
        }

        return tokens;
    }

    private static bool IsKey(ReadOnlySpan<char> span, int afterStringEnd)
    {
        while (afterStringEnd < span.Length && char.IsWhiteSpace(span[afterStringEnd]))
        {
            afterStringEnd++;
        }

        return afterStringEnd < span.Length && span[afterStringEnd] == ':';
    }

    private static bool IsWordBoundary(ReadOnlySpan<char> span, int index)
    {
        // If we are at the end of the text, it is a valid boundary
        if (index >= span.Length) return true;

        // A boundary is anything that isn't a letter or digit (e.g., whitespace, comma, bracket, newline)
        return !char.IsLetterOrDigit(span[index]);
    }
}
