using subbuzz.Helpers;
using subbuzz.Providers.Http;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace subbuzz.tests
{
    public class SubDlRequestTests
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
        public void SubDlSubtitleId_ExcludesApiKey_AndRoundTripsWithReattachedKey()
        {
            const string apiKey = "test-key";

            // Mirror SubDl.Search() download link while the key is attached (SubDl.cs).
            var link = new RequestSub
            {
                Url = "https://dl.subdl.com/subtitle/645278.zip",
                Referer = "https://subdl.com/subtitle/645278",
                Type = RequestType.GET,
                Headers = new Dictionary<string, string> { { "x-api-key", apiKey } },
                Lang = "en",
                FpsVideo = 23.976f,
            };

            Assert.Contains("\"x-api-key\":\"test-key\"", Utils.Base64UrlDecode(link.GetId()));

            // SubDl.Search() nulls Headers before producing the client-visible ID (SubDl.cs:252 -> 290).
            link.File = "645278.en.srt";
            link.Headers = null;
            var id = link.GetId();

            // The ID payload is the JSON-serialized RequestSub (Utils.SerializeToUtf8Bytes), so the
            // decoded form is what must stay free of credential content. The "Headers" property name
            // itself serializes as null; only header content would leak.
            var json = Utils.Base64UrlDecode(id);
            Assert.DoesNotContain("x-api-key", json);
            Assert.DoesNotContain(apiKey, json);
            Assert.DoesNotContain("\"Headers\":{", json);

            // Mirrors SubDl.GetSubtitles(): the parsed request carries no key, so the configured
            // x-api-key must be re-attached before the download request is built.
            var parsed = RequestSub.FromId(id);
            Assert.NotNull(parsed);
            Assert.True(parsed.Headers is null || parsed.Headers.Count == 0);

            parsed.Headers = new Dictionary<string, string> { { "x-api-key", apiKey } };

            using var msg = parsed.GetHttpRequestMessage();
            Assert.Equal(apiKey, msg.Headers.GetValues("x-api-key").Single());
        }

        [Fact]
        public void SubSourceSubtitleId_ExcludesApiKey_AndRoundTripsWithReattachedKey()
        {
            const string apiKey = "test-key";

            // Mirror SubSource.Search() download link while the key is attached (SubSource.cs).
            var link = new RequestSub
            {
                Url = "https://api.subsource.net/api/v1/subtitles/1234/download",
                Referer = "https://subsource.net",
                Type = RequestType.GET,
                Headers = new Dictionary<string, string> { { "X-API-Key", apiKey } },
                Lang = "en",
            };

            Assert.Contains("\"X-API-Key\":\"test-key\"", Utils.Base64UrlDecode(link.GetId()));

            // SubSource.Search() nulls Headers before producing the client-visible ID (SubSource.cs).
            link.File = "1234.en.srt";
            link.Headers = null;
            var id = link.GetId();

            var json = Utils.Base64UrlDecode(id);
            Assert.DoesNotContain("X-API-Key", json);
            Assert.DoesNotContain("x-api-key", json);
            Assert.DoesNotContain(apiKey, json);
            Assert.DoesNotContain("\"Headers\":{", json);

            // Mirrors SubSource.GetSubtitles(): re-attach the configured X-API-Key after parsing.
            var parsed = RequestSub.FromId(id);
            Assert.NotNull(parsed);
            Assert.True(parsed.Headers is null || parsed.Headers.Count == 0);

            parsed.Headers = new Dictionary<string, string> { { "X-API-Key", apiKey } };

            using var msg = parsed.GetHttpRequestMessage();
            Assert.Equal(apiKey, msg.Headers.GetValues("X-API-Key").Single());
        }

        [Fact]
        public void RequestSubFromId_BlankId_ReturnsNull()
        {
            // Documents why providers must guard against a null request before use (F6).
            Assert.Null(RequestSub.FromId(""));
            Assert.Null(RequestSub.FromId(null));
        }
    }
}
