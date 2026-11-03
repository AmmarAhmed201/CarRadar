using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace CarRadar.Settings;

/// <summary>The CarRadar tab of Settings. Needs CarRadar.Sources.Manage.</summary>
public interface ICarRadarSettingsAppService : IApplicationService
{
    Task<CarRadarSettingsDto> GetAsync();

    Task UpdateAsync(UpdateCarRadarSettingsDto input);

    /// <summary>Builds today's digest and sends it to every configured channel now, even if switched off or empty.</summary>
    Task<List<string>> SendTestDigestAsync();
}

public class CarRadarSettingsDto
{
    public decimal BudgetMaxEgp { get; set; }

    /// <summary>Governorate codes, comma-separated (CAI,GIZ).</summary>
    public string? DefaultGovernorates { get; set; }

    public bool DigestEnabled { get; set; }
    public string? DigestEmail { get; set; }

    /// <summary>The token itself is never sent back to the browser.</summary>
    public bool HasTelegramBotToken { get; set; }

    public string? TelegramChatId { get; set; }
    public int MissedRunsBeforeRemoved { get; set; }
    public decimal BestValueThresholdPercent { get; set; }
}

public class UpdateCarRadarSettingsDto
{
    [Range(10_000, 100_000_000)]
    public decimal BudgetMaxEgp { get; set; }

    [StringLength(256)]
    public string? DefaultGovernorates { get; set; }

    public bool DigestEnabled { get; set; }

    /// <summary>Empty clears it. (Checked in the service: [EmailAddress] would reject the empty string.)</summary>
    [StringLength(256)]
    public string? DigestEmail { get; set; }

    /// <summary>Null keeps the stored token; an empty string removes it.</summary>
    [StringLength(128)]
    public string? TelegramBotToken { get; set; }

    [StringLength(64)]
    public string? TelegramChatId { get; set; }

    [Range(1, 30)]
    public int MissedRunsBeforeRemoved { get; set; }

    [Range(1, 90)]
    public decimal BestValueThresholdPercent { get; set; }
}
