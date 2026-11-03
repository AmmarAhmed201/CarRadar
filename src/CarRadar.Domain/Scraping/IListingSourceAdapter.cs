using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CarRadar.Scraping;

/// <summary>
/// Reads one marketplace. Register an implementation in DI and add a <c>Source</c> row with the same
/// <see cref="SourceName"/>; the scheduler picks it up without core changes.
/// Implementations must respect robots.txt, throttle, and throw <see cref="SourceBlockedException"/>
/// instead of working around a 401/403, login, CAPTCHA or paywall.
/// </summary>
public interface IListingSourceAdapter
{
    string SourceName { get; }

    Task<IReadOnlyList<RawListing>> FetchAsync(SourceOptions options, CancellationToken cancellationToken);
}
