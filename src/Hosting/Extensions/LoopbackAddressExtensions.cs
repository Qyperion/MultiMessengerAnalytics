using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

using System.Net;
using System.Net.Sockets;

namespace MultiMessengerAnalytics.Hosting.Extensions;

public static class LoopbackAddressExtensions
{
    private const string AnyLoopbackPort = "http://127.0.0.1:0";
    private static readonly string[] AddressKeys = [WebHostDefaults.ServerUrlsKey, WebHostDefaults.HttpPortsKey, WebHostDefaults.HttpsPortsKey];

    extension(IConfiguration configuration)
    {
        /// <summary>Whether someone has said where to listen: a launch profile, a container, a command line.</summary>
        public bool NamesAddress =>
            AddressKeys.Any(key => !string.IsNullOrEmpty(configuration[key])) || configuration.GetSection("Kestrel:Endpoints").GetChildren().Any();
    }

    extension(WebApplicationBuilder builder)
    {
        /// <summary>The app's user is the only client, so the server listens on this machine alone. A browser keeps its
        /// cache and the page's own storage per address, so the port stays the same from start to start while it is
        /// free, and is Kestrel's choice only when another program holds it.</summary>
        /// <param name="preferred">With its port: <c>http://localhost:1234</c>.</param>
        public WebApplicationBuilder UseLoopbackAddress(string preferred)
        {
            builder.WebHost.UseUrls(IsFree(new Uri(preferred).Port) ? preferred : AnyLoopbackPort);
            return builder;
        }
    }

    private static bool IsFree(int port)
    {
        try
        {
            using var probe = new TcpListener(IPAddress.Loopback, port);
            probe.Start();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}
