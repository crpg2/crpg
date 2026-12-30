using System.Runtime.CompilerServices;
using System.Threading;
using TaleWorlds.Library.Http;

namespace Crpg.Module.SelfTest;

/// <summary>
/// Keeps the servers of <see cref="CaptainSelfTest"/> from calling the TaleWorlds services. They don't need them, and each
/// start counts towards a limit by IP address: a dozen in a row prevent the real servers of this PC from starting for a few
/// minutes.
/// </summary>
internal static class OfflineServer
{
    /// <summary>Runs when the game creates the submodule: later, the game has already made its first call.</summary>
#pragma warning disable CA2255
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Initialize()
    {
        if (!Environment.GetCommandLineArgs().Contains("/crpg_captain_test"))
        {
            return;
        }

        const string defaultDriver = "DotNet";
        HttpDriverManager.AddHttpDriver(defaultDriver, new OfflineHttpDriver());
        HttpDriverManager.SetDefault(defaultDriver);
    }

    private class OfflineHttpDriver : IHttpDriver
    {
        public Task<string> HttpGetString(string url, bool withUserToken) => Fail<string>();
        public Task<string> HttpPostString(string url, string postData, string mediaType, bool withUserToken) => Fail<string>();
        public Task<byte[]> HttpDownloadData(string url) => Fail<byte[]>();
        public Task<HttpSendResponse> HttpSendAsync(HttpSendRequest request) => Fail<HttpSendResponse>();
        public IHttpRequestTask CreateHttpGetRequestTask(string address, bool withUserToken) => new FailedRequest();
        public IHttpRequestTask CreateHttpPostRequestTask(string address, string postData, bool withUserToken, CancellationToken cancellationToken) => new FailedRequest();

        private static Task<T> Fail<T>() => Task.FromException<T>(CreateException());
    }

    private class FailedRequest : IHttpRequestTask
    {
        public HttpRequestTaskState State { get; private set; } = HttpRequestTaskState.NotStarted;
        public bool Successful => false;
        public string ResponseData => string.Empty;
        public Exception Exception { get; } = CreateException();

        public void Start() => State = HttpRequestTaskState.Finished;
    }

    private static InvalidOperationException CreateException() => new("Self-test servers are offline");
}
