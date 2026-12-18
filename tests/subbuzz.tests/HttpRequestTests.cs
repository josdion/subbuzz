using subbuzz.Helpers;
using subbuzz.Providers.Http;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace subbuzz.tests
{
    public class HttpRequestTests
    {
        [Fact]
        public void ResolveRedirect_ResolvesRelativeLocationAgainstCurrentRequest()
        {
            var current = new Uri("https://dl.subdl.com/subtitle/archive.zip");
            var location = new Uri("/subtitle/info?id=123", UriKind.Relative);

            Assert.Equal("https://dl.subdl.com/subtitle/info?id=123", Client.ResolveRedirect(current, location).AbsoluteUri);
        }

        [Fact]
        public void GetHttpRequestMessage_ForwardsApiKeyOnlyToSameOriginRedirects()
        {
            var request = new FormRequest
            {
                Url = "https://dl.subdl.com/subtitle/archive.zip",
                Headers = new Dictionary<string, string>
                {
                    { "x-api-key", "test-key" },
                    { "X-Client", "subbuzz-tests" },
                },
            };

            using var initial = request.GetHttpRequestMessage();
            using var sameOriginRedirect = request.GetHttpRequestMessage("https://dl.subdl.com/subtitle/info");
            using var crossOriginRedirect = request.GetHttpRequestMessage("https://downloads.example.org/archive.zip");

            Assert.Equal("test-key", initial.Headers.GetValues("x-api-key").Single());
            Assert.Equal("test-key", sameOriginRedirect.Headers.GetValues("x-api-key").Single());
            Assert.False(crossOriginRedirect.Headers.Contains("x-api-key"));
            Assert.Equal("subbuzz-tests", crossOriginRedirect.Headers.GetValues("X-Client").Single());
        }

        [Fact]
        public void SubtitleId_NeverContainsHeaders()
        {
            var link = new RequestSub
            {
                Url = "https://dl.subdl.com/subtitle/645278",
                File = "645278.en.srt",
                Headers = new Dictionary<string, string> { { "x-api-key", "test-key" } },
            };

            string id = link.GetId();
            var parsed = RequestSub.FromId(id);

            Assert.DoesNotContain("test-key", Utils.Base64UrlDecode(id));
            Assert.Null(parsed.Headers);
            Assert.Equal(link.Url, parsed.Url);
            Assert.Equal(link.File, parsed.File);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("bnVsbA,,")] // JSON "null"
        public void FromId_RejectsInvalidId(string? id)
        {
            Assert.Throws<FormatException>(() => RequestSub.FromId(id));
        }
    }
}
