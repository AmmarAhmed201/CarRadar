using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CarRadar.Locations;
using CarRadar.Notifications;
using CarRadar.Permissions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.SettingManagement;
using Volo.Abp.Settings;

namespace CarRadar.Settings;

[Authorize(CarRadarPermissions.Sources.Manage)]
public class CarRadarSettingsAppService : CarRadarAppService, ICarRadarSettingsAppService
{
    private readonly ISettingManager _settingManager;
    private readonly IRepository<Governorate, int> _governorateRepository;
    private readonly DailyDigestSender _digestSender;

    public CarRadarSettingsAppService(
        ISettingManager settingManager,
        IRepository<Governorate, int> governorateRepository,
        DailyDigestSender digestSender)
    {
        _settingManager = settingManager;
        _governorateRepository = governorateRepository;
        _digestSender = digestSender;
    }

    public async Task<CarRadarSettingsDto> GetAsync()
    {
        return new CarRadarSettingsDto
        {
            BudgetMaxEgp = await SettingProvider.GetAsync(CarRadarSettings.BudgetMaxEgp, CarRadarSettings.BudgetMaxEgpDefault),
            DefaultGovernorates = await SettingProvider.GetOrNullAsync(CarRadarSettings.DefaultGovernorates),
            DigestEnabled = await SettingProvider.IsTrueAsync(CarRadarSettings.DigestEnabled),
            DigestEmail = await SettingProvider.GetOrNullAsync(CarRadarSettings.DigestEmail),
            HasTelegramBotToken = !string.IsNullOrEmpty(await SettingProvider.GetOrNullAsync(CarRadarSettings.TelegramBotToken)),
            TelegramChatId = await SettingProvider.GetOrNullAsync(CarRadarSettings.TelegramChatId),
            MissedRunsBeforeRemoved = await SettingProvider.GetAsync(CarRadarSettings.MissedRunsBeforeRemoved, 3),
            BestValueThresholdPercent = await SettingProvider.GetAsync(CarRadarSettings.BestValueThresholdPercent, 15m)
        };
    }

    public async Task UpdateAsync(UpdateCarRadarSettingsDto input)
    {
        var codes = await ValidGovernorateCodesAsync(input.DefaultGovernorates);
        var email = input.DigestEmail?.Trim();
        if (!string.IsNullOrEmpty(email) && !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email))
        {
            throw new UserFriendlyException(L["Settings:InvalidEmail", email]);
        }

        await SetAsync(CarRadarSettings.BudgetMaxEgp, input.BudgetMaxEgp.ToString(CultureInfo.InvariantCulture));
        await SetAsync(CarRadarSettings.DefaultGovernorates, string.Join(',', codes));
        await SetAsync(CarRadarSettings.DigestEnabled, input.DigestEnabled ? "true" : "false");
        await SetAsync(CarRadarSettings.DigestEmail, email);
        await SetAsync(CarRadarSettings.TelegramChatId, input.TelegramChatId?.Trim());
        await SetAsync(CarRadarSettings.MissedRunsBeforeRemoved, input.MissedRunsBeforeRemoved.ToString(CultureInfo.InvariantCulture));
        await SetAsync(CarRadarSettings.BestValueThresholdPercent, input.BestValueThresholdPercent.ToString(CultureInfo.InvariantCulture));

        // Null leaves the stored token alone, so saving the form without retyping it does not erase it.
        if (input.TelegramBotToken != null)
        {
            await SetAsync(CarRadarSettings.TelegramBotToken, input.TelegramBotToken.Trim());
        }
    }

    public Task<List<string>> SendTestDigestAsync() => _digestSender.SendAsync(test: true);

    private Task SetAsync(string name, string? value) => _settingManager.SetGlobalAsync(name, value ?? string.Empty);

    /// <summary>"cai, giz" → ["CAI", "GIZ"]; an unknown code is an error rather than silently dropped.</summary>
    private async Task<List<string>> ValidGovernorateCodesAsync(string? text)
    {
        var codes = (text ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(c => c.ToUpperInvariant())
            .Distinct()
            .ToList();
        if (codes.Count == 0)
        {
            return codes;
        }

        var known = (await _governorateRepository.GetListAsync(g => codes.Contains(g.Code))).Select(g => g.Code).ToHashSet();
        var unknown = codes.Where(c => !known.Contains(c)).ToList();
        if (unknown.Count > 0)
        {
            throw new UserFriendlyException(L["Settings:UnknownGovernorates", string.Join(", ", unknown)]);
        }

        return codes;
    }
}
