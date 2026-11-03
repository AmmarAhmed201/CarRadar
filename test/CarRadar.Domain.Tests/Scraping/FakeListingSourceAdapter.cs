using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CarRadar.Sources;

namespace CarRadar.Scraping;

/// <summary>Stands in for the Biddex adapter in tests; each test says what the "site" returns.</summary>
public class FakeListingSourceAdapter : IListingSourceAdapter
{
    public string SourceName => SourceNames.Biddex;

    public Func<SourceOptions, IReadOnlyList<RawListing>> Behaviour { get; set; } = _ => Array.Empty<RawListing>();

    public int Calls { get; private set; }

    public Task<IReadOnlyList<RawListing>> FetchAsync(SourceOptions options, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(Behaviour(options));
    }
}
