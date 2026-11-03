using System;

namespace CarRadar.Scraping;

/// <summary>
/// The site refused automated access (401/403, robots.txt disallow, login wall, CAPTCHA).
/// The run is recorded as Blocked with this message; we do not try to get around it.
/// </summary>
public class SourceBlockedException : Exception
{
    public SourceBlockedException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
