using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using CarRadar.Settings;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Emailing;
using Volo.Abp.Settings;

namespace CarRadar.Notifications;

/// <summary>A place the daily digest goes to (e-mail, Telegram).</summary>
public interface IDigestChannel
{
    string Name { get; }

    /// <returns>Null when sent; otherwise why it was not (for example "no address set").</returns>
    Task<string?> SendAsync(DailyDigestRenderer.Rendered message);
}

[ExposeServices(typeof(IDigestChannel), typeof(EmailDigestChannel))]
public class EmailDigestChannel : IDigestChannel, ITransientDependency
{
    private readonly IEmailSender _emailSender;
    private readonly ISettingProvider _settingProvider;

    public EmailDigestChannel(IEmailSender emailSender, ISettingProvider settingProvider)
    {
        _emailSender = emailSender;
        _settingProvider = settingProvider;
    }

    public string Name => "Email";

    public async Task<string?> SendAsync(DailyDigestRenderer.Rendered message)
    {
        var to = await _settingProvider.GetOrNullAsync(CarRadarSettings.DigestEmail);
        if (string.IsNullOrWhiteSpace(to))
        {
            return "no digest e-mail address is set";
        }

        if (_emailSender is NullEmailSender)
        {
            // Debug builds swap in a sender that only writes to the log; say so rather than claim it was sent.
            return "this build only logs e-mails (debug), nothing was sent";
        }

        // Uses the SMTP settings of Settings > Emailing.
        await _emailSender.SendAsync(to.Trim(), message.Subject, message.Html, isBodyHtml: true);
        return null;
    }
}

[ExposeServices(typeof(IDigestChannel), typeof(TelegramDigestChannel))]
public class TelegramDigestChannel : IDigestChannel, ITransientDependency
{
    public const string HttpClientName = "CarRadar.Telegram";

    /// <summary>Telegram's limit is 4096 characters per message; longer digests go out in parts.</summary>
    public const int MaxMessageLength = 4000;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ISettingProvider _settingProvider;

    public TelegramDigestChannel(IHttpClientFactory httpClientFactory, ISettingProvider settingProvider)
    {
        _httpClientFactory = httpClientFactory;
        _settingProvider = settingProvider;
    }

    public string Name => "Telegram";

    public async Task<string?> SendAsync(DailyDigestRenderer.Rendered message)
    {
        var token = await _settingProvider.GetOrNullAsync(CarRadarSettings.TelegramBotToken);
        var chatId = await _settingProvider.GetOrNullAsync(CarRadarSettings.TelegramChatId);
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(chatId))
        {
            return "no Telegram bot token or chat id is set";
        }

        var client = _httpClientFactory.CreateClient(HttpClientName);
        foreach (var part in Split(message.TelegramHtml, MaxMessageLength))
        {
            using var response = await client.PostAsJsonAsync($"https://api.telegram.org/bot{token.Trim()}/sendMessage", new
            {
                chat_id = chatId.Trim(),
                text = part,
                parse_mode = "HTML",
                disable_web_page_preview = true
            });

            if (!response.IsSuccessStatusCode)
            {
                // Telegram explains failures in "description"; the token is never part of the message.
                var description = await DescriptionAsync(response);
                throw new InvalidOperationException($"Telegram refused the message (HTTP {(int)response.StatusCode}): {description}");
            }
        }

        return null;
    }

    /// <summary>Splits on line breaks so no link or tag is cut in half.</summary>
    public static IEnumerable<string> Split(string text, int maxLength)
    {
        var part = new StringBuilder();
        foreach (var line in text.Split('\n'))
        {
            if (part.Length > 0 && part.Length + line.Length + 1 > maxLength)
            {
                yield return part.ToString().TrimEnd();
                part.Clear();
            }

            part.Append(line.Length > maxLength ? line[..maxLength] : line).Append('\n');
        }

        if (part.ToString().Trim().Length > 0)
        {
            yield return part.ToString().TrimEnd();
        }
    }

    private static async Task<string> DescriptionAsync(HttpResponseMessage response)
    {
        try
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.TryGetProperty("description", out var d) ? d.GetString() ?? "" : "";
        }
        catch (JsonException)
        {
            return "";
        }
    }
}
