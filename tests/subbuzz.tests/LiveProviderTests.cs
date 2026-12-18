using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Controller.Subtitles;
using MediaBrowser.Model.Globalization;
using MediaBrowser.Model.Serialization;
using Microsoft.Extensions.Logging;
using subbuzz.Configuration;
using subbuzz.Helpers;
using subbuzz.Providers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;

namespace subbuzz.tests
{
    // Searches and downloads a subtitle through the provider code against the live services.
    // Skipped unless the API keys are given in SUBBUZZ_SUBDL_API_KEY / SUBBUZZ_SUBSOURCE_API_KEY.
    public class LiveProviderTests
    {
        private const string SubDlKeyVariable = "SUBBUZZ_SUBDL_API_KEY";
        private const string SubSourceKeyVariable = "SUBBUZZ_SUBSOURCE_API_KEY";

        private static readonly Movie TheMatrix = new Movie
        {
            Name = "The Matrix",
            ProductionYear = 1999,
            Path = "/movies/The Matrix (1999)/The.Matrix.1999.1080p.BluRay.x264.mkv",
            ProviderIds = new Dictionary<string, string> { { "Imdb", "tt0133093" } },
        };

        private static readonly ILibraryManager Library = Fake.Of<ILibraryManager>((method, args) =>
            method.Name == nameof(ILibraryManager.FindByPath) ? TheMatrix : throw new NotSupportedException(method.Name));

        private static readonly ILocalizationManager Localization = Fake.Of<ILocalizationManager>((method, args) =>
            method.Name == nameof(ILocalizationManager.FindLanguageInfo)
                ? new CultureDto("English", "English", "en", new[] { "eng" })
                : throw new NotSupportedException(method.Name));

        private static readonly Lazy<Plugin> TestPlugin = new Lazy<Plugin>(CreatePlugin);

        private readonly ITestOutputHelper _output;

        public LiveProviderTests(ITestOutputHelper output) => _output = output;

        [LiveFact(SubDlKeyVariable)]
        public Task SubDl_SearchesAndDownloads()
            => SearchAndDownload(logger => new SubDl(logger, null, Localization, Library), SubDlKeyVariable);

        [LiveFact(SubSourceKeyVariable)]
        public Task SubSource_SearchesAndDownloads()
            => SearchAndDownload(logger => new SubSource(logger, null, Localization, Library), SubSourceKeyVariable);

        private async Task SearchAndDownload(Func<Logger, ISubBuzzProvider> createProvider, string keyVariable)
        {
            _ = TestPlugin.Value;
            string apiKey = Environment.GetEnvironmentVariable(keyVariable)!;
            var provider = createProvider(new Logger(new OutputLogger(_output), keyVariable));
            var request = new SubtitleSearchRequest
            {
                Language = "eng",
                ContentType = VideoContentType.Movie,
                MediaPath = TheMatrix.Path,
                ProductionYear = TheMatrix.ProductionYear,
            };

            var results = (await provider.Search(request, CancellationToken.None)).ToList();

            Assert.NotEmpty(results);
            string id = results[0].Id;
            Assert.DoesNotContain(apiKey, Utils.Base64UrlDecode(id));

            // The subtitle cache is off, so this downloads the archive again with the key the provider re-attaches.
            var subtitle = await provider.GetSubtitles(id, CancellationToken.None);

            Assert.True(subtitle.Stream.Length > 0);
        }

        private static Plugin CreatePlugin()
        {
            var config = new PluginConfiguration
            {
                EnableSubdlCom = true,
                SubdlApiKey = Environment.GetEnvironmentVariable(SubDlKeyVariable) ?? string.Empty,
                EnableSubSource = true,
                SubSourceApiKey = Environment.GetEnvironmentVariable(SubSourceKeyVariable) ?? string.Empty,
                MinScore = 0, // test connectivity and authentication, not scoring
            };
            config.Cache.Search = false;
            config.Cache.Subtitle = false;

            string dir = Path.Combine(Path.GetTempPath(), "subbuzz.tests");
            var paths = Fake.Of<IApplicationPaths>((method, args) => method.ReturnType == typeof(string) ? dir : null);
            var xml = Fake.Of<IXmlSerializer>((method, args) => method.Name == nameof(IXmlSerializer.DeserializeFromFile) ? config : null);
            return new Plugin(paths, xml);
        }

        // Writes the provider log to the test output, with the API keys masked.
        private sealed class OutputLogger : ILoggerFactory, ILogger
        {
            private static readonly string[] Secrets = new[] { SubDlKeyVariable, SubSourceKeyVariable }
                .Select(Environment.GetEnvironmentVariable)
                .Where(key => !string.IsNullOrEmpty(key))
                .ToArray()!;

            private readonly ITestOutputHelper _output;

            public OutputLogger(ITestOutputHelper output) => _output = output;

            public ILogger CreateLogger(string categoryName) => this;
            public void AddProvider(ILoggerProvider provider) { }
            public void Dispose() { }
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                string message = $"{logLevel}: {formatter(state, exception)}";
                _output.WriteLine(Secrets.Aggregate(message, (text, secret) => text.Replace(secret, "***")));
            }
        }
    }

    // A [Fact] that runs only when the given environment variable is set.
    public sealed class LiveFactAttribute : FactAttribute
    {
        public LiveFactAttribute(string variable)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(variable)))
                Skip = $"Live test: set {variable} to run it";
        }
    }

    // Interface fake that answers every call with the given handler.
    public class Fake : DispatchProxy
    {
        private Func<MethodInfo, object?[]?, object?> _handler = null!;

        public static T Of<T>(Func<MethodInfo, object?[]?, object?> handler) where T : class
        {
            T proxy = Create<T, Fake>();
            ((Fake)(object)proxy)._handler = handler;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => _handler(targetMethod!, args);
    }
}
