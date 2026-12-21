using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.HttpOverrides;

namespace PersonalFinance.API.Extensions;

/// <summary>What the app needs to run behind a hosting platform's proxy and be observable there.</summary>
public static class HostingExtensions
{
    public static IServiceCollection AddHosting(this IServiceCollection services)
    {
        // Behind a proxy, every request seems to come from the proxy's address, over plain HTTP.
        // The proxy passes the real values on in X-Forwarded-* headers. But anyone can SEND those
        // headers, so they are only believed when configuration says how many proxies there are.
        // Reading exactly that many entries, from the right, ignores whatever a client made up.
        services.AddOptions<ForwardedHeadersOptions>().Configure<IConfiguration>((options, configuration) =>
        {
            var proxyCount = configuration.GetValue("ReverseProxy:ProxyCount", 0);
            if (proxyCount <= 0)
            {
                options.ForwardedHeaders = ForwardedHeaders.None;
                return;
            }

            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = proxyCount;

            // By default only a proxy on the same machine is trusted; hosting platforms use changing addresses.
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        // One log line per request. Deliberately no query string, headers or bodies:
        // they contain search terms, amounts, tokens and passwords.
        services.AddHttpLogging(options =>
        {
            options.LoggingFields = HttpLoggingFields.RequestMethod
                | HttpLoggingFields.RequestPath
                | HttpLoggingFields.ResponseStatusCode
                | HttpLoggingFields.Duration;
            options.CombineLogs = true;
        });

        return services;
    }
}
