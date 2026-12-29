using Google.Apis.Gmail.v1;
using Google.Apis.Gmail.v1.Data;
using Google.Apis.Http;
using Google.Apis.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text;
using System.Web;

namespace Almond.Tests;

public class DefaultMailServiceTests
{
    [Fact]
    public async Task FetchAllMessagesAsync_FollowsTokenOnEmptyFirstPage()
    {
        var pages = new Pages("""{"nextPageToken":"next"}""", """{"messages":[{"id":"b"}]}""");

        var messages = await FetchAsync(pages);

        Assert.Equal([null, "next"], pages.Tokens);
        Assert.Equal("b", Assert.Single(messages).Id);
    }

    [Fact]
    public async Task FetchAllMessagesAsync_AdvancesPastPageWithoutMessages()
    {
        var pages = new Pages(
            """{"messages":[{"id":"a"}],"nextPageToken":"second"}""",
            """{"nextPageToken":"third"}""",
            """{"messages":[{"id":"b"}]}""");

        var messages = await FetchAsync(pages);

        Assert.Equal([null, "second", "third"], pages.Tokens);
        Assert.Equal(["a", "b"], messages.Select(message => message.Id));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"messages":null}""")]
    public async Task FetchAllMessagesAsync_StopsAfterEmptyLastPage(string lastPage)
    {
        var pages = new Pages(
            """{"messages":[{"id":"a"}],"nextPageToken":"last"}""",
            lastPage);

        var messages = await FetchAsync(pages);

        Assert.Equal([null, "last"], pages.Tokens);
        Assert.Equal("a", Assert.Single(messages).Id);
    }

    private static async Task<List<Message>> FetchAsync(Pages pages)
    {
        using var gmail = new GmailService(new BaseClientService.Initializer { HttpClientFactory = pages });
        var service = new DefaultMailService(new ConfigurationBuilder().Build(), NullLogger<DefaultMailService>.Instance);
        return await service.FetchAllMessagesAsync(gmail);
    }

    private sealed class Pages(params string[] responses) : HttpMessageHandler, Google.Apis.Http.IHttpClientFactory
    {
        public List<string?> Tokens { get; } = [];

        public ConfigurableHttpClient CreateHttpClient(CreateHttpClientArgs args) =>
            new(new ConfigurableMessageHandler(this));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Tokens.Add(HttpUtility.ParseQueryString(request.RequestUri!.Query)["pageToken"]);
            // Bound the number of requests even if the client keeps asking for the same page.
            if (Tokens.Count > responses.Length)
                throw new InvalidOperationException("Unexpected extra page request");

            return Task.FromResult(new HttpResponseMessage
            {
                Content = new StringContent(responses[Tokens.Count - 1], Encoding.UTF8, "application/json")
            });
        }
    }
}
