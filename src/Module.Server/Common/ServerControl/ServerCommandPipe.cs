using System.Collections.Concurrent;
using System.IO.Pipes;
using Newtonsoft.Json;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Common.ServerControl;

/// <summary>
/// Runs the console commands received on the named pipe <c>crpg-{instance}</c>, so that the deployment can control the
/// server. Each line is a command, possibly empty, and is answered with the status of the server as JSON.
/// </summary>
internal static class ServerCommandPipe
{
    private static readonly TimeSpan ErrorDelay = TimeSpan.FromSeconds(10);
    private static readonly ConcurrentQueue<Request> Requests = new();

    public static void Start()
    {
        _ = Task.Run(ListenAsync);
    }

    public static void Tick()
    {
        while (Requests.TryDequeue(out Request? request))
        {
            try
            {
                if (request.Command.Length > 0)
                {
                    Debug.Print($"Running the command \"{request.Command}\" from the pipe");
                    GameNetwork.HandleConsoleCommand(request.Command);
                }
            }
            catch (Exception e)
            {
                Debug.Print($"Couldn't run the command \"{request.Command}\": {e}", color: Debug.DebugColor.Red);
            }

            request.Status.SetResult(GetStatus());
        }
    }

    private static string GetStatus()
    {
        return JsonConvert.SerializeObject(new
        {
            version = typeof(ServerCommandPipe).Assembly.GetName().Version!.ToString(),
            scene = Mission.Current?.SceneName,
            players = GameNetwork.NetworkPeers?.Count(p => p.IsSynchronized && !p.IsServerPeer) ?? 0,
            closing = ServerShutdown.IsRequested,
        });
    }

    private static async Task ListenAsync()
    {
        while (true)
        {
            try
            {
                using NamedPipeServerStream pipe = new($"crpg-{CrpgServerConfiguration.Instance}", PipeDirection.InOut,
                    1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await pipe.WaitForConnectionAsync();
                await AnswerAsync(pipe);
            }
            catch (Exception e)
            {
                Debug.Print($"Error on the command pipe: {e.Message}", color: Debug.DebugColor.Red);
                await Task.Delay(ErrorDelay);
            }
        }
    }

    private static async Task AnswerAsync(NamedPipeServerStream pipe)
    {
        using StreamReader reader = new(pipe, leaveOpen: true);
        string? command = await reader.ReadLineAsync();
        if (command == null)
        {
            return;
        }

        Request request = new(command.Trim());
        Requests.Enqueue(request);
        string status = await request.Status.Task;

        using (StreamWriter writer = new(pipe, leaveOpen: true))
        {
            await writer.WriteLineAsync(status);
        }

        // Closing the pipe before the client has read the status would lose it.
        await reader.ReadLineAsync();
    }

    private class Request
    {
        public Request(string command)
        {
            Command = command;
        }

        public string Command { get; }
        public TaskCompletionSource<string> Status { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
