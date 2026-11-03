using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CarRadar.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Settings;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace CarRadar.Notifications;

/// <summary>Builds the digest of the last 24 hours and sends it to every configured channel.</summary>
public class DailyDigestSender : ITransientDependency
{
    private readonly DailyDigestBuilder _builder;
    private readonly DailyDigestRenderer _renderer;
    private readonly IEnumerable<IDigestChannel> _channels;
    private readonly ISettingProvider _settingProvider;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IClock _clock;
    private readonly ILogger<DailyDigestSender> _logger;

    public DailyDigestSender(
        DailyDigestBuilder builder,
        DailyDigestRenderer renderer,
        IEnumerable<IDigestChannel> channels,
        ISettingProvider settingProvider,
        IUnitOfWorkManager unitOfWorkManager,
        IClock clock,
        ILogger<DailyDigestSender>? logger = null)
    {
        _builder = builder;
        _renderer = renderer;
        _channels = channels;
        _settingProvider = settingProvider;
        _unitOfWorkManager = unitOfWorkManager;
        _clock = clock;
        _logger = logger ?? NullLogger<DailyDigestSender>.Instance;
    }

    /// <param name="test">
    /// From the Settings page: sent even when the digest is switched off or has nothing new, so the channels can be checked.
    /// </param>
    /// <returns>One line per channel: sent, skipped (and why) or failed (and why).</returns>
    public async Task<List<string>> SendAsync(bool test = false)
    {
        var results = new List<string>();
        if (!test && !await _settingProvider.IsTrueAsync(CarRadarSettings.DigestEnabled))
        {
            results.Add("The daily digest is switched off.");
            return results;
        }

        DailyDigest digest;
        DailyDigestRenderer.Rendered message;
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            digest = await _builder.BuildAsync(_clock.Now.AddHours(-24));
            message = await _renderer.RenderAsync(digest);
            await uow.CompleteAsync();
        }

        if (digest.IsEmpty && !test)
        {
            results.Add("Nothing new in the last 24 hours; no digest sent.");
            return results;
        }

        foreach (var channel in _channels)
        {
            try
            {
                var skipped = await channel.SendAsync(message);
                results.Add(skipped == null ? $"{channel.Name}: sent." : $"{channel.Name}: skipped, {skipped}.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Sending the digest by {Channel} failed", channel.Name);
                results.Add($"{channel.Name}: failed, {ex.Message}");
            }
        }

        _logger.LogInformation("Daily digest: {Results}", string.Join(" ", results));
        return results;
    }
}
