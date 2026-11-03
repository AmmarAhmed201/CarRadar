using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace CarRadar.Scraping.Parsing;

/// <summary>
/// Next.js App Router pages carry their data as "flight" chunks in self.__next_f.push([1,"…"]) scripts.
/// Sites that render cards from it (Hatla2ee, ContactCars) have the card data there as plain JSON objects
/// even when the HTML around it is just styling. This decodes the chunks and pulls out whole objects.
/// </summary>
public static partial class NextFlightPayload
{
    /// <summary>All flight chunks of the page decoded and joined, or "" when the page has none.</summary>
    public static string Extract(string html)
    {
        var builder = new StringBuilder();
        foreach (Match match in FlightChunk().Matches(html))
        {
            try
            {
                builder.Append(JsonSerializer.Deserialize<string>("\"" + match.Groups["s"].Value + "\""));
            }
            catch (JsonException)
            {
                // A chunk we cannot decode is skipped; the objects inside it are simply not found.
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// The innermost JSON object around each occurrence of <paramref name="anchor"/> (for example
    /// "\"@type\":\"Car\""), parsed. Objects that are not valid JSON are skipped.
    /// </summary>
    public static List<JsonObject> FindObjects(string payload, string anchor)
    {
        var anchors = new Queue<int>();
        for (var at = payload.IndexOf(anchor, StringComparison.Ordinal); at >= 0; at = payload.IndexOf(anchor, at + 1, StringComparison.Ordinal))
        {
            anchors.Enqueue(at);
        }

        var results = new List<JsonObject>();
        if (anchors.Count == 0)
        {
            return results;
        }

        // Walk the text once, tracking open braces outside strings. When an anchor is reached, the brace on top
        // of the stack opens the object that holds it; that object is cut out when its brace closes.
        var open = new Stack<int>();
        var wanted = new HashSet<int>();
        bool inString = false, escaped = false;
        for (var i = 0; i < payload.Length; i++)
        {
            if (anchors.Count > 0 && i == anchors.Peek())
            {
                anchors.Dequeue();
                if (open.Count > 0)
                {
                    wanted.Add(open.Peek());
                }
            }

            var c = payload[i];
            if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (c == '\\')
                {
                    escaped = true;
                }
                else if (c == '"')
                {
                    inString = false;
                }

                continue;
            }

            switch (c)
            {
                case '"':
                    inString = true;
                    break;
                case '{':
                    open.Push(i);
                    break;
                case '}' when open.Count > 0:
                    var start = open.Pop();
                    if (wanted.Remove(start) && Json.TryParse(payload[start..(i + 1)]) is JsonObject obj)
                    {
                        results.Add(obj);
                    }
                    break;
            }
        }

        return results;
    }

    [GeneratedRegex(@"self\.__next_f\.push\(\[1,""(?<s>(?:[^""\\]|\\.)*)""\]\)")]
    private static partial Regex FlightChunk();
}
