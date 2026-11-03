using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CarRadar.Scraping.Http;

/// <summary>
/// A robots.txt file read the RFC 9309 way: the group naming our bot wins over "*", the longest matching rule
/// decides, Allow wins a tie, and "*" / "$" work as wildcards.
/// </summary>
public class RobotsTxt
{
    public static readonly RobotsTxt AllowAll = new(Array.Empty<Rule>(), null);

    private readonly IReadOnlyList<Rule> _rules;

    private RobotsTxt(IReadOnlyList<Rule> rules, TimeSpan? crawlDelay, string? unreadableReason = null)
    {
        _rules = rules;
        CrawlDelay = crawlDelay;
        UnreadableReason = unreadableReason;
    }

    /// <summary>The site's Crawl-delay for us, if it sets one. We wait at least this long between requests.</summary>
    public TimeSpan? CrawlDelay { get; }

    /// <summary>
    /// Set when robots.txt itself could not be read for a reason other than "there is none" (401/403, 5xx, network).
    /// We then cannot know the rules, so everything counts as off limits (RFC 9309, 2.3.1.4).
    /// </summary>
    public string? UnreadableReason { get; }

    public static RobotsTxt Unreadable(string reason) => new(new[] { new Rule(false, "/") }, null, reason);

    /// <summary>What a robots.txt response means: the rules (2xx), no rules (404 and other 4xx), or "keep out".</summary>
    public static RobotsTxt FromResponse(string host, int status, string? body, string userAgentToken)
    {
        if (status is >= 200 and < 300)
        {
            return Parse(body ?? string.Empty, userAgentToken);
        }

        if (status is 401 or 403 || status >= 500)
        {
            return Unreadable($"{host} refused to serve its robots.txt (HTTP {status}), so its rules cannot be checked and nothing there is fetched.");
        }

        return AllowAll;
    }

    /// <exception cref="SourceBlockedException">robots.txt could not be read.</exception>
    /// <exception cref="RobotsDisallowedException">robots.txt does not allow the URL.</exception>
    public void EnsureAllowed(Uri uri)
    {
        if (UnreadableReason != null)
        {
            throw new SourceBlockedException(UnreadableReason);
        }

        if (!IsAllowed(uri))
        {
            throw new RobotsDisallowedException(uri);
        }
    }

    public static RobotsTxt Parse(string content, string userAgentToken)
    {
        var groups = new List<Group>();
        Group? current = null;
        var lastWasAgent = false;

        foreach (var rawLine in content.Split('\n'))
        {
            var line = rawLine;
            var hash = line.IndexOf('#');
            if (hash >= 0)
            {
                line = line[..hash];
            }

            var colon = line.IndexOf(':');
            if (colon < 0)
            {
                continue;
            }

            var key = line[..colon].Trim().ToLowerInvariant();
            var value = line[(colon + 1)..].Trim();

            if (key == "user-agent")
            {
                if (current == null || !lastWasAgent)
                {
                    current = new Group();
                    groups.Add(current);
                }

                current.Agents.Add(value.ToLowerInvariant());
                lastWasAgent = true;
                continue;
            }

            lastWasAgent = false;
            if (current == null)
            {
                continue;
            }

            switch (key)
            {
                case "allow":
                    if (value.Length > 0)
                    {
                        current.Rules.Add(new Rule(true, value));
                    }
                    break;
                case "disallow":
                    // An empty Disallow means "nothing is disallowed".
                    if (value.Length > 0)
                    {
                        current.Rules.Add(new Rule(false, value));
                    }
                    break;
                case "crawl-delay":
                    if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && seconds > 0)
                    {
                        current.CrawlDelay = TimeSpan.FromSeconds(Math.Min(seconds, 300));
                    }
                    break;
            }
        }

        var token = userAgentToken.ToLowerInvariant();
        var matching = groups.Where(g => g.Agents.Any(a => a != "*" && token.Contains(a, StringComparison.Ordinal))).ToList();
        if (matching.Count == 0)
        {
            matching = groups.Where(g => g.Agents.Contains("*")).ToList();
        }

        return new RobotsTxt(
            matching.SelectMany(g => g.Rules).ToList(),
            matching.Select(g => g.CrawlDelay).Where(d => d.HasValue).Max());
    }

    public bool IsAllowed(Uri uri)
    {
        var path = uri.PathAndQuery;
        Rule? best = null;
        foreach (var rule in _rules)
        {
            if (!rule.Matches(path))
            {
                continue;
            }

            if (best == null
                || rule.Pattern.Length > best.Pattern.Length
                || (rule.Pattern.Length == best.Pattern.Length && rule.Allow))
            {
                best = rule;
            }
        }

        return best?.Allow ?? true;
    }

    private sealed class Group
    {
        public List<string> Agents { get; } = new();
        public List<Rule> Rules { get; } = new();
        public TimeSpan? CrawlDelay { get; set; }
    }

    private sealed class Rule
    {
        private readonly Regex _regex;

        public Rule(bool allow, string pattern)
        {
            Allow = allow;
            Pattern = pattern;

            var builder = new StringBuilder("^");
            foreach (var c in pattern)
            {
                builder.Append(c switch
                {
                    '*' => ".*",
                    _ => Regex.Escape(c.ToString())
                });
            }

            // "$" is only special at the very end.
            var regex = builder.ToString();
            if (regex.EndsWith(@"\$", StringComparison.Ordinal))
            {
                regex = regex[..^2] + "$";
            }

            _regex = new Regex(regex, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
        }

        public bool Allow { get; }
        public string Pattern { get; }

        public bool Matches(string path) => _regex.IsMatch(path);
    }
}
