using System;
using Volo.Abp.Domain.Entities;

namespace CarRadar.ScrapeRuns;

/// <summary>One execution of a source adapter: what it found, and why it failed if it did.</summary>
public class ScrapeRun : AggregateRoot<Guid>
{
    public Guid SourceId { get; private set; }
    public DateTime StartedAt { get; private set; }
    public DateTime? FinishedAt { get; private set; }
    public ScrapeRunStatus Status { get; private set; }
    public bool TriggeredManually { get; private set; }
    public int PagesFetched { get; private set; }
    public int ListingsFound { get; private set; }
    public int NewCount { get; private set; }
    public int UpdatedCount { get; private set; }
    public int PriceChangedCount { get; private set; }
    public int RemovedCount { get; private set; }
    public string? ErrorMessage { get; private set; }

    protected ScrapeRun()
    {
    }

    public ScrapeRun(Guid id, Guid sourceId, DateTime startedAt, bool triggeredManually)
        : base(id)
    {
        SourceId = sourceId;
        StartedAt = startedAt;
        TriggeredManually = triggeredManually;
        Status = ScrapeRunStatus.Running;
    }

    /// <param name="partialError">Set when some pages failed; the run is then PartiallySucceeded.</param>
    public void Complete(
        DateTime finishedAt,
        int pagesFetched,
        int listingsFound,
        int newCount,
        int updatedCount,
        int priceChangedCount,
        int removedCount,
        string? partialError = null)
    {
        FinishedAt = finishedAt;
        PagesFetched = pagesFetched;
        ListingsFound = listingsFound;
        NewCount = newCount;
        UpdatedCount = updatedCount;
        PriceChangedCount = priceChangedCount;
        RemovedCount = removedCount;
        Status = partialError == null ? ScrapeRunStatus.Succeeded : ScrapeRunStatus.PartiallySucceeded;
        ErrorMessage = Truncate(partialError);
    }

    /// <param name="status">Failed, Blocked or Cancelled.</param>
    public void Fail(DateTime finishedAt, ScrapeRunStatus status, string errorMessage, int pagesFetched = 0)
    {
        if (status is ScrapeRunStatus.Running or ScrapeRunStatus.Succeeded or ScrapeRunStatus.PartiallySucceeded)
        {
            throw new ArgumentException("Use Complete() for a successful run.", nameof(status));
        }

        FinishedAt = finishedAt;
        Status = status;
        PagesFetched = pagesFetched;
        ErrorMessage = Truncate(errorMessage);
    }

    private static string? Truncate(string? s) =>
        s?.Length > ScrapeRunConsts.MaxErrorMessageLength ? s[..ScrapeRunConsts.MaxErrorMessageLength] : s;
}
