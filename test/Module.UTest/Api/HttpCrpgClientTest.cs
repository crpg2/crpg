using System.Net;
using System.Net.Sockets;
using System.Text;
using Crpg.Module.Api;
using Crpg.Module.Api.Models;
using NUnit.Framework;

namespace Crpg.Module.UTest.Api;

public class HttpCrpgClientTest
{
    [Test]
    public async Task ShouldSendTheRequestAgainAfterRefreshingAnExpiredToken()
    {
        string url = $"http://127.0.0.1:{GetFreePort()}/";
        using HttpListener listener = new();
        listener.Prefixes.Add(url);
        listener.Start();

        List<string> tokens = new();
        List<string> bodies = new();
        Task server = Task.Run(async () =>
        {
            int tokensCount = 0;
            while (bodies.Count < 2)
            {
                HttpListenerContext context = await listener.GetContextAsync();
                if (context.Request.Url!.AbsolutePath == "/connect/token")
                {
                    tokensCount += 1;
                    await RespondAsync(context, HttpStatusCode.OK, $"{{\"access_token\":\"token{tokensCount}\"}}");
                    continue;
                }

                tokens.Add(context.Request.Headers["Authorization"]!);
                using StreamReader reader = new(context.Request.InputStream);
                bodies.Add(await reader.ReadToEndAsync());
                await RespondAsync(context, bodies.Count == 1 ? HttpStatusCode.Unauthorized : HttpStatusCode.OK,
                    "{\"data\":{\"updateResults\":[]}}");
            }
        });

        using HttpCrpgClient client = new(url, "key");
        var res = await client.UpdateUsersAsync(new CrpgGameUsersUpdateRequest());
        await server;

        Assert.That(res.Data, Is.Not.Null);
        Assert.That(tokens, Is.EqualTo(new[] { "Bearer token1", "Bearer token2" }));
        Assert.That(bodies[0], Is.Not.Empty);
        Assert.That(bodies[1], Is.EqualTo(bodies[0]));
    }

    private static async Task RespondAsync(HttpListenerContext context, HttpStatusCode status, string json)
    {
        byte[] body = Encoding.UTF8.GetBytes(json);
        context.Response.StatusCode = (int)status;
        await context.Response.OutputStream.WriteAsync(body);
        context.Response.Close();
    }

    private static int GetFreePort()
    {
        TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
