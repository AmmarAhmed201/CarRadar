using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using CarRadar.Settings;
using NSubstitute;
using Shouldly;
using Volo.Abp.Settings;
using Xunit;

namespace CarRadar.Notifications;

public class TelegramDigestChannelTests
{
    private static readonly DailyDigestRenderer.Rendered Message = new("Subject", "<p>html</p>", "<b>Digest</b>\n• line one\n• line two");

    private static TelegramDigestChannel Channel(FakeHandler handler, string? token = "123:secret", string? chatId = "42")
    {
        var settings = Substitute.For<ISettingProvider>();
        settings.GetOrNullAsync(CarRadarSettings.TelegramBotToken).Returns(token);
        settings.GetOrNullAsync(CarRadarSettings.TelegramChatId).Returns(chatId);
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler, disposeHandler: false));
        return new TelegramDigestChannel(factory, settings);
    }

    [Fact]
    public async Task Posts_the_message_as_html_without_link_previews()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, "{\"ok\":true}");

        (await Channel(handler).SendAsync(Message)).ShouldBeNull();

        var request = handler.Requests.ShouldHaveSingleItem();
        request.Url.ShouldBe("https://api.telegram.org/bot123:secret/sendMessage");
        request.Body.ShouldContain("\"chat_id\":\"42\"");
        request.Body.ShouldContain("\"parse_mode\":\"HTML\"");
        request.Body.ShouldContain("\"disable_web_page_preview\":true");
    }

    [Fact]
    public async Task Is_skipped_without_a_token_or_chat()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, "{}");

        (await Channel(handler, token: null).SendAsync(Message)).ShouldNotBeNull();
        (await Channel(handler, chatId: "").SendAsync(Message)).ShouldNotBeNull();
        handler.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_refusal_names_the_reason_but_never_the_token()
    {
        var handler = new FakeHandler(HttpStatusCode.Unauthorized, "{\"ok\":false,\"description\":\"Unauthorized\"}");

        var ex = await Should.ThrowAsync<InvalidOperationException>(() => Channel(handler).SendAsync(Message));

        ex.Message.ShouldContain("Unauthorized");
        ex.Message.ShouldNotContain("secret");
    }

    [Fact]
    public void Long_messages_are_split_on_line_breaks()
    {
        var text = string.Join('\n', Enumerable.Range(1, 300).Select(i => $"• line {i} <a href=\"https://x.test/{i}\">ad</a>"));

        var parts = TelegramDigestChannel.Split(text, 1000).ToList();

        parts.Count.ShouldBeGreaterThan(1);
        parts.ShouldAllBe(p => p.Length <= 1000);
        string.Join('\n', parts).ShouldBe(text);
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _body;

        public FakeHandler(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        public List<(string Url, string Body)> Requests { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri!.AbsoluteUri, request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken)));
            return new HttpResponseMessage(_status) { Content = new StringContent(_body) };
        }
    }
}
