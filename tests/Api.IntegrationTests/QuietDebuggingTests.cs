using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KryptoSteuer.Api.IntegrationTests;

/// <summary>Beim Debuggen sollen weder Zeitlimits noch der Browser Anfragen abbrechen; im Betrieb schon.</summary>
public sealed class QuietDebuggingTests
{
    private static async Task<(WebApplication App, HttpClient Client, TaskCompletionSource Started, TaskCompletionSource<bool> Aborted)> StartAsync(bool quiet)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Debugging:Quiet"] = quiet.ToString() });
        builder.Services.AddHttpClient("quelle", c => c.Timeout = TimeSpan.FromSeconds(5));
        builder.Services.AddQuietDebugging(builder.Configuration);
        var app = builder.Build();
        app.UseQuietDebugging();
        var aborted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.MapGet("/langsam", async (CancellationToken token) =>
        {
            started.TrySetResult();
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(2), token);
                aborted.TrySetResult(false);
            }
            catch (OperationCanceledException)
            {
                aborted.TrySetResult(true);
            }
        });
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return (app, new HttpClient { BaseAddress = new Uri(address) }, started, aborted);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Verlaesst_der_Browser_die_Seite_laeuft_die_Anfrage_beim_Debuggen_zu_Ende(bool quiet, bool expected)
    {
        var (app, client, started, aborted) = await StartAsync(quiet);
        await using var _ = app;
        using var __ = client;
        using var leaving = new CancellationTokenSource();
        var request = client.GetAsync("/langsam", leaving.Token);
        // Erst gehen, wenn die Anfrage wirklich läuft: Auf einem ausgelasteten Rechner käme sie sonst nie an.
        await started.Task.WaitAsync(TimeSpan.FromSeconds(60));
        await leaving.CancelAsync();
        await request.Invoking(r => r).Should().ThrowAsync<OperationCanceledException>();
        (await aborted.Task.WaitAsync(TimeSpan.FromSeconds(20))).Should().Be(expected);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Zeitlimits_fremder_Quellen_sind_nur_beim_Debuggen_verlaengert(bool quiet)
    {
        var (app, client, _, _) = await StartAsync(quiet);
        await using var __ = app;
        using var ___ = client;
        app.Services.GetRequiredService<IHttpClientFactory>().CreateClient("quelle").Timeout.Should().Be(quiet ? QuietDebugging.Limit : TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Ohne_Debugger_bleibt_alles_wie_im_Betrieb() =>
        QuietDebugging.IsOn(new ConfigurationBuilder().Build()).Should().Be(Debugger.IsAttached);
}
