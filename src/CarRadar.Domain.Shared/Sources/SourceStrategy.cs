namespace CarRadar.Sources;

/// <summary>How an adapter reads a source. Prefer structured data (JsonLd / Api) over raw HTML.</summary>
public enum SourceStrategy
{
    Html = 0,
    JsonLd = 1,
    Api = 2,
    Headless = 3
}
