namespace FrontendSchemeRegistration.UI.Component.UnitTests.Infrastructure;

using System.Globalization;
using Controllers.FrontendSchemeRegistration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Session;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MockServer;
using MockServer.WebApi;
using WireMock.Server;

public class ComponentTestContext : IDisposable
{
    private IWireMockServer _staticMockApiServer;
    private TestServer _server;
    
    public ComponentTestClient Client { get; private set; }

    /// <summary>
    ///     Set to false before <see cref="SetUp" /> to render the packaging pages that otherwise redirect to CDP.
    /// </summary>
    public bool RedirectToCdp { get; set; } = true;

    public void SetUp(
        bool overrideSession = false, 
        Dictionary<string, string?>? additionalConfig = null, 
        WebApiOptions? webApiOptions = null)
    {
        webApiOptions ??= new WebApiOptions();
        ApplyClock(webApiOptions, additionalConfig);
        _staticMockApiServer = MockApiServer.Start(webApiOptions);
        
        var factory = new CustomWebApplicationFactory<FrontendSchemeRegistrationController>();
        factory.ConfigureTestServices = services =>
        {
            if (overrideSession)
                services.AddSingleton<ISessionStore, SessionStore>();
            if (!RedirectToCdp)
                services.Configure<MvcOptions>(options => options.Conventions.Add(new WithoutCdpRedirect()));
        };
        if (additionalConfig is not null)
            factory.AdditionalConfig = additionalConfig;
        
        var webApp = factory
            .WithWebHostBuilder(c =>
                c.UseEnvironment("ComponentTest")
                    .UseConfiguration(ConfigBuilder.GenerateConfiguration(additionalConfig))
            );
        _server = webApp.Server;
        
        Client = new ComponentTestClient(_server);
    }
    
    public SessionStore GetSessionStore() => _server.Services.GetRequiredService<ISessionStore>() as SessionStore;

    private static void ApplyClock(WebApiOptions options, Dictionary<string, string?>? additionalConfig)
    {
        if (additionalConfig is null
            || !additionalConfig.TryGetValue("StartupUtcTimestampOverride", out var value)
            || string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        options.UtcNow = DateTimeOffset.Parse(value, CultureInfo.InvariantCulture);
    }

    public void Dispose()
    {
        _server.Dispose();
        _staticMockApiServer.Stop();
        _staticMockApiServer.Dispose();
        Client.Dispose();
    }
}