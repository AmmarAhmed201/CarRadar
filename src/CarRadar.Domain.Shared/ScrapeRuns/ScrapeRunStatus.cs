namespace CarRadar.ScrapeRuns;

public enum ScrapeRunStatus
{
    Running = 0,
    Succeeded = 1,
    /// <summary>Some pages failed but listings were still collected.</summary>
    PartiallySucceeded = 2,
    Failed = 3,
    /// <summary>The source refused automated access (401/403/robots.txt). We do not try to evade it.</summary>
    Blocked = 4,
    Cancelled = 5
}
