using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Nvt.Core.Launcher.Integration;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Infrastructure.VersionManagement.UpdateSourceRegistryDocumentParser;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Verifies bounded fail-closed HTTPS Registry retrieval.</summary>
public sealed class HttpUpdateSourceRegistryTests
{
    private const string RegistryUri = "https://example.test/update-source-registry.json";

    /// <summary>HTTPS bytes pass through the same strict document admission as filesystem bytes.</summary>
    [Fact]
    public async Task ValidHttpsDocumentIsParsedAndHasExactContentDigest()
    {
        string source = OperatingSystem.IsWindows() ? @"G:\updates" : "/updates";
        string catalogPath = Path.Combine(source, "update-catalog.json");
        byte[] bytes = RegistryBytes(catalogPath);
        using HttpClient client = CreateClient((request, _) => Response(
            request,
            HttpStatusCode.OK,
            bytes,
            "application/json"));

        UpdateSourceRegistryLoadResult result = await new UpdateSources.Registry(
            RegistryUri, MaximumRegistryBytes, Decode, client).LoadAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(7, result.Snapshot!.RegistryRevision);
        Assert.Equal("nvt-fw-combiner-production", result.Snapshot.RegistryId);
        UpdateSourceRegistryEntry entry = Assert.Single(result.Snapshot.Entries);
        Assert.Equal(source, entry.SourceRoot);
        Assert.Equal(catalogPath, entry.CatalogPath);
        Assert.Equal(UpdateSourceRegistryEntryStatus.Latest, entry.Status);
        Assert.Matches("^[0-9a-f]{64}$", result.Snapshot.ContentDigest);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), result.Snapshot.ContentDigest);
    }

    /// <summary>A SharePoint sign-in page is never accepted as a Registry document.</summary>
    [Fact]
    public async Task SharePointLoginHtmlRequiresAuthenticationEvenWithHttpSuccess()
    {
        const string sharePoint =
            "https://tenant.sharepoint.com/:u:/g/personal/user/example?e=token";
        using HttpClient client = CreateClient((request, _) => Response(
            request,
            HttpStatusCode.OK,
            "<!doctype html><title>Sign in</title>"u8.ToArray(),
            "text/html"));

        UpdateSourceRegistryLoadResult result = await new UpdateSources.Registry(
            sharePoint, MaximumRegistryBytes, Decode, client).LoadAsync(TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(UpdateSourceRegistryLoadIssue.AuthenticationRequired, result.Issue);
    }

    /// <summary>HTML sniffing remains typed after an authentication-host redirect, BOM, or bad media type.</summary>
    [Fact]
    public async Task RedirectedBomHtmlRequiresAuthenticationWithoutTrustingContentType()
    {
        byte[] bytes = [0xEF, 0xBB, 0xBF, .. "  <html>Sign in</html>"u8.ToArray()];
        int calls = 0;
        using HttpClient client = CreateClient((request, _) => ++calls == 1
            ? Redirect(request, "https://login.microsoftonline.com/login")
            : Response(request, HttpStatusCode.OK, bytes, "application/octet-stream"));

        UpdateSourceRegistryLoadResult result = await new UpdateSources.Registry(
            RegistryUri, MaximumRegistryBytes, Decode, client).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, calls);
        Assert.Equal(UpdateSourceRegistryLoadIssue.AuthenticationRequired, result.Issue);
    }

    /// <summary>Non-HTML markup is invalid Registry content, not a false sign-in diagnosis.</summary>
    [Theory]
    [InlineData("<?xml version=\"1.0\"?><registry />")]
    [InlineData("<svg></svg>")]
    public async Task NonHtmlMarkupIsInvalidManifest(string markup)
    {
        using HttpClient client = CreateClient((request, _) => Response(
            request,
            HttpStatusCode.OK,
            Encoding.UTF8.GetBytes(markup),
            "application/octet-stream"));

        UpdateSourceRegistryLoadResult result = await new UpdateSources.Registry(
            RegistryUri, MaximumRegistryBytes, Decode, client).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateSourceRegistryLoadIssue.InvalidManifest, result.Issue);
    }

    /// <summary>Only five HTTPS redirects are admitted and every hop is executed by the tested reader.</summary>
    [Theory]
    [InlineData(5, true, 6)]
    [InlineData(6, false, 6)]
    public async Task RedirectCountIsBounded(int redirectCount, bool succeeds, int expectedCalls)
    {
        int calls = 0;
        string source = OperatingSystem.IsWindows() ? @"G:\updates" : "/updates";
        byte[] document = RegistryBytes(Path.Combine(source, "update-catalog.json"));
        using HttpClient client = CreateClient((request, _) => ++calls <= redirectCount
            ? Redirect(request, $"https://example.test/hop-{calls}")
            : Response(request, HttpStatusCode.OK, document, "application/json"));

        UpdateSourceRegistryLoadResult result = await new UpdateSources.Registry(
            RegistryUri, MaximumRegistryBytes, Decode, client).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expectedCalls, calls);
        Assert.Equal(succeeds, result.IsSuccess);
        if (!succeeds)
        {
            Assert.Equal(UpdateSourceRegistryLoadIssue.RegistryUnavailable, result.Issue);
        }
    }

    /// <summary>An HTTPS redirect cannot downgrade transport before another request is sent.</summary>
    [Fact]
    public async Task RedirectDowngradeFailsBeforeSendingTheUnsafeHop()
    {
        int calls = 0;
        using HttpClient client = CreateClient((request, _) =>
        {
            calls++;
            return Redirect(request, "http://example.test/registry.json");
        });

        UpdateSourceRegistryLoadResult result = await new UpdateSources.Registry(
            RegistryUri, MaximumRegistryBytes, Decode, client).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, calls);
        Assert.Equal(UpdateSourceRegistryLoadIssue.UnsafeLocator, result.Issue);
    }

    private static byte[] RegistryBytes(string catalogPath)
    {
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 1,
            registryId = "nvt-fw-combiner-production",
            registryRevision = 7,
            publishedAtUtc = "2026-08-27T00:00:00Z",
            catalogPublication = new
            {
                latestVersion = "1.0.1",
                catalogSchemaVersion = 1,
                catalogSha256 = new string('a', 64),
            },
            entries = new[] { new { status = "latest", catalogPath } },
        });
    }

    /// <summary>Remote authorization status is a typed authentication failure.</summary>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task AuthorizationStatusRequiresAuthentication(HttpStatusCode status)
    {
        using HttpClient client = CreateClient((request, _) => Response(
            request,
            status,
            [],
            "application/json"));

        UpdateSourceRegistryLoadResult result = await new UpdateSources.Registry(
            RegistryUri, MaximumRegistryBytes, Decode, client).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateSourceRegistryLoadIssue.AuthenticationRequired, result.Issue);
    }

    /// <summary>Payload size is bounded even when the server omits Content-Length.</summary>
    [Fact]
    public async Task ChunkedPayloadOverLimitFailsBeforeJsonAdmission()
    {
        byte[] bytes = new byte[MaximumRegistryBytes + 1];
        using HttpClient client = CreateClient((request, _) =>
        {
            HttpResponseMessage response = Response(
                request,
                HttpStatusCode.OK,
                bytes,
                "application/json");
            response.Content.Headers.ContentLength = null;
            return response;
        });

        UpdateSourceRegistryLoadResult result = await new UpdateSources.Registry(
            RegistryUri, MaximumRegistryBytes, Decode, client).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateSourceRegistryLoadIssue.RegistryTooLarge, result.Issue);
    }

    /// <summary>An oversized declared body is rejected without opening its content stream.</summary>
    [Fact]
    public async Task DeclaredPayloadOverLimitFailsBeforeJsonAdmission()
    {
        using HttpClient client = CreateClient((request, _) =>
        {
            HttpResponseMessage response = Response(
                request,
                HttpStatusCode.OK,
                [],
                "application/json");
            response.Content.Headers.ContentLength = MaximumRegistryBytes + 1;
            return response;
        });

        UpdateSourceRegistryLoadResult result = await new UpdateSources.Registry(
            RegistryUri, MaximumRegistryBytes, Decode, client).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateSourceRegistryLoadIssue.RegistryTooLarge, result.Issue);
    }

    /// <summary>The Registry request has one bounded timeout distinct from caller cancellation.</summary>
    [Fact]
    public async Task TransportTimeoutIsTypedWithoutEscapingCancellation()
    {
        var clock = new ManualTimeProvider();
        using HttpClient client = CreateClient((_, cancellationToken) =>
        {
            clock.Advance(TimeSpan.FromSeconds(44));
            Assert.False(cancellationToken.IsCancellationRequested);
            clock.Advance(TimeSpan.FromSeconds(1));
            Assert.True(cancellationToken.IsCancellationRequested);
            return Task.FromCanceled<HttpResponseMessage>(cancellationToken);
        });

        UpdateSourceRegistryLoadResult result = await new UpdateSources.Registry(
            RegistryUri, MaximumRegistryBytes, Decode, client, clock)
            .LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateSourceRegistryLoadIssue.RegistryTimedOut, result.Issue);
    }

    /// <summary>Caller cancellation is never rewritten as a transport timeout.</summary>
    [Fact]
    public async Task CallerCancellationPropagates()
    {
        using HttpClient client = CreateClient((request, _) => Response(
            request,
            HttpStatusCode.OK,
            "{}"u8.ToArray(),
            "application/json"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new UpdateSources.Registry(RegistryUri, MaximumRegistryBytes, Decode, client)
                .LoadAsync(cancellation.Token).AsTask());
    }

    /// <summary>Only HTTPS locators are probed by the remote transport.</summary>
    [Theory]
    [InlineData("http://example.test/registry.json")]
    [InlineData("ftp://example.test/registry.json")]
    [InlineData("https://user:secret@example.test/registry.json")]
    public async Task UnsafeRemoteLocatorFailsWithoutSending(string locator)
    {
        int calls = 0;
        using HttpClient client = CreateClient((request, _) =>
        {
            calls++;
            return Response(request, HttpStatusCode.OK, "{}"u8.ToArray(), "application/json");
        });

        UpdateSourceRegistryLoadResult result = await new UpdateSources.Registry(
            locator, MaximumRegistryBytes, Decode, client).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateSourceRegistryLoadIssue.UnsafeLocator, result.Issue);
        Assert.Equal(0, calls);
    }

    /// <summary>A valid HTTPS locator reaches the loopback server before caller cancellation.</summary>
    [Fact]
    public async Task AdapterFactorySelectsOnlyTheDeclaredTransport()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        Task<TcpClient> accepted = listener.AcceptTcpClientAsync(cancellation.Token).AsTask();
        Task<UpdateSourceRegistryLoadResult> load = UpdateSourceRegistryAdapterFactory
            .Create($"https://{listener.LocalEndpoint}/{RegistryFileName}")
            .LoadAsync(cancellation.Token).AsTask();

        Assert.Same(accepted, await Task.WhenAny(accepted, load));
        using TcpClient connection = await accepted;
        cancellation.Cancel();
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => load);
    }

    /// <summary>A local locator loads the exact publication through the production factory and replica reader.</summary>
    [Fact]
    public async Task AdapterFactorySelectsFileRegistryForLocalPublication()
    {
        using var workspace = TempWorkspace.Create();
        string path = workspace.PathFor(RegistryFileName);
        string catalogPath = workspace.PathFor("source/update-catalog.json");
        byte[] bytes = RegistryBytes(catalogPath);
        await File.WriteAllBytesAsync(path, bytes, TestContext.Current.CancellationToken);
        var registry = new ReplicatedUpdateSourceRegistry([UpdateSourceRegistryAdapterFactory.Create(path)]);

        UpdateSourceRegistryLoadResult result = await registry.LoadAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(catalogPath, Assert.Single(result.Snapshot!.Entries).CatalogPath);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), result.Snapshot.ContentDigest);
        Assert.True(Assert.Single(result.Replicas!).IsSelected);
    }

    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The returned HttpClient owns and disposes the test handler.")]
    private static HttpClient CreateClient(
        Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder)
    {
        return new HttpClient(new StubHandler((request, token) =>
            Task.FromResult(responder(request, token))))
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
    }

    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The returned HttpClient owns and disposes the test handler.")]
    private static HttpClient CreateClient(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        return new HttpClient(new StubHandler(responder))
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
    }

    private static HttpResponseMessage Response(
        HttpRequestMessage request,
        HttpStatusCode status,
        byte[] bytes,
        string contentType)
    {
        return new HttpResponseMessage(status)
        {
            RequestMessage = request,
            Content = new ByteArrayContent(bytes)
            {
                Headers = { ContentType = new MediaTypeHeaderValue(contentType) },
            },
        };
    }

    private static HttpResponseMessage Redirect(
        HttpRequestMessage request,
        string location)
    {
        var response = new HttpResponseMessage(HttpStatusCode.Redirect)
        {
            RequestMessage = request,
        };
        response.Headers.Location = new Uri(location, UriKind.Absolute);
        return response;
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return responder(request, cancellationToken);
        }
    }
}
