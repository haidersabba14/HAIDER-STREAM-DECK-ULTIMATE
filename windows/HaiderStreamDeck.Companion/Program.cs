using System.Diagnostics;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace HaiderStreamDeck.Companion;

internal static class Program
{
    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
    private const uint KeyUp = 0x0002;
    private const byte VkLWin = 0x5B;
    private const byte VkD = 0x44;

    [STAThread]
    private static async Task Main()
    {
        ApplicationConfiguration.Initialize();
        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        var form = new Form {
            Text = "HAIDER STREAM DECK ULTIMATE",
            Width = 590, Height = 300,
            StartPosition = FormStartPosition.CenterScreen,
            BackColor = Color.FromArgb(14,14,17), ForeColor = Color.White
        };
        var label = new Label {
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 13), ForeColor = Color.White,
            Text = $"HAIDER STREAM DECK ULTIMATE\n\nPairing code: {code}\nLocal endpoint: ws://YOUR-PC-IP:8765\n\nKeep this window open. Use only on a trusted Wi-Fi network."
        };
        form.Controls.Add(label);
        _ = RunServerAsync(code);
        Application.Run(form);
    }

    private static async Task RunServerAsync(string pairingCode)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://0.0.0.0:8765");
        var app = builder.Build();
        app.UseWebSockets();
        app.MapGet("/health", () => Results.Json(new {
            app = "HAIDER STREAM DECK ULTIMATE", status = "online", pairingRequired = true
        }));

        app.Map("/ws", async context =>
        {
            if (!context.WebSockets.IsWebSocketRequest) { context.Response.StatusCode = 400; return; }
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            var buffer = new byte[8192];
            var paired = false;
            while (socket.State == WebSocketState.Open)
            {
                var result = await socket.ReceiveAsync(buffer, CancellationToken.None);
                if (result.MessageType == WebSocketMessageType.Close) break;
                if (!result.EndOfMessage) {
                    await Send(socket, new { type = "error", message = "Request too large." });
                    break;
                }
                var raw = Encoding.UTF8.GetString(buffer, 0, result.Count);
                try
                {
                    using var doc = JsonDocument.Parse(raw);
                    var root = doc.RootElement;
                    if (!paired && root.TryGetProperty("type", out var type) &&
                        type.GetString() == "pair" &&
                        root.TryGetProperty("code", out var supplied) &&
                        supplied.GetString() == pairingCode)
                    {
                        paired = true;
                        await Send(socket, new { type = "paired", device = Environment.MachineName });
                        continue;
                    }
                    if (!paired) {
                        await Send(socket, new { type = "error", message = "Pair first using the code shown on the PC." });
                        continue;
                    }
                    if (!root.TryGetProperty("action", out var action)) {
                        await Send(socket, new { type = "error", message = "Missing action." });
                        continue;
                    }
                    var name = action.GetString() ?? "";
                    try {
                        ExecuteApprovedAction(name);
                        await Send(socket, new { type = "ok", action = name });
                    } catch (Exception ex) {
                        await Send(socket, new { type = "error", message = $"Could not run {name}: {ex.Message}" });
                    }
                }
                catch (JsonException) {
                    await Send(socket, new { type = "error", message = "Invalid request." });
                }
            }
        });
        await app.RunAsync();
    }

    private static void ExecuteApprovedAction(string name)
    {
        switch (name)
        {
            case "volume-up": SendKeys.SendWait("{VOLUME_UP}"); break;
            case "volume-down": SendKeys.SendWait("{VOLUME_DOWN}"); break;
            case "volume-mute": SendKeys.SendWait("{VOLUME_MUTE}"); break;
            case "media-play-pause": SendKeys.SendWait("{MEDIA_PLAY_PAUSE}"); break;
            case "media-next": SendKeys.SendWait("{MEDIA_NEXT}"); break;
            case "media-previous": SendKeys.SendWait("{MEDIA_PREV}"); break;
            case "lock-pc":
                Process.Start(new ProcessStartInfo("rundll32.exe", "user32.dll,LockWorkStation") { UseShellExecute = false });
                break;
            case "open-notepad": StartApp("notepad.exe"); break;
            case "open-calculator": StartApp("calc.exe"); break;
            case "open-explorer": StartApp("explorer.exe"); break;
            case "open-browser":
                Process.Start(new ProcessStartInfo("https://www.google.com") { UseShellExecute = true });
                break;
            case "open-task-manager": SendKeys.SendWait("^+{ESC}"); break;
            case "screenshot": SendKeys.SendWait("{PRTSC}"); break;
            case "show-desktop":
                keybd_event(VkLWin, 0, 0, UIntPtr.Zero);
                keybd_event(VkD, 0, 0, UIntPtr.Zero);
                keybd_event(VkD, 0, KeyUp, UIntPtr.Zero);
                keybd_event(VkLWin, 0, KeyUp, UIntPtr.Zero);
                break;
            case "open-settings":
                Process.Start(new ProcessStartInfo("ms-settings:") { UseShellExecute = true });
                break;
            case "open-obs": StartApp("obs64.exe"); break;
            case "obs-start-recording": ObsRequest("StartRecord"); break;
            case "obs-stop-recording": ObsRequest("StopRecord"); break;
            case "obs-start-stream": ObsRequest("StartStream"); break;
            case "obs-stop-stream": ObsRequest("StopStream"); break;
            case "obs-toggle-mic": ObsToggleDefaultMic(); break;
            case "obs-next-scene": ObsNavigateScene(1); break;
            case "obs-previous-scene": ObsNavigateScene(-1); break;
            case "obs-studio-mode": ObsToggleStudioMode(); break;
            default:
                throw new InvalidOperationException("Action is not in the approved allowlist.");
        }
    }

 
 
    private static (ClientWebSocket Client, JsonDocument Hello) ObsConnect()
    {
        var client = new ClientWebSocket();
        client.ConnectAsync(new Uri(Environment.GetEnvironmentVariable("HAIDER_OBS_URL") ?? "ws://127.0.0.1:4455"), CancellationToken.None).GetAwaiter().GetResult();
        var hello = JsonDocument.Parse(ReceiveObsMessage(client));
        var data = hello.RootElement.GetProperty("d");
        var identify = new Dictionary<string, object?> { ["rpcVersion"] = 1 };
        if (data.TryGetProperty("authentication", out var auth)) {
            var password = Environment.GetEnvironmentVariable("HAIDER_OBS_PASSWORD") ?? "";
            if (string.IsNullOrEmpty(password)) { client.Dispose(); hello.Dispose(); throw new InvalidOperationException("Set HAIDER_OBS_PASSWORD to your OBS WebSocket password."); }
            var secret = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password + auth.GetProperty("salt").GetString())));
            identify["authentication"] = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(secret + auth.GetProperty("challenge").GetString())));
        }
        SendObsMessage(client, new { op = 1, d = identify });
        _ = ReceiveObsMessage(client);
        return (client, hello);
    }

    private static JsonDocument ObsCall(ClientWebSocket client, string requestType, object? requestData = null)
    {
        var requestId = Guid.NewGuid().ToString("N");
        SendObsMessage(client, new { op = 6, d = new { requestType, requestId, requestData } });
        while (true) {
            var response = JsonDocument.Parse(ReceiveObsMessage(client));
            var root = response.RootElement;
            if (!root.TryGetProperty("op", out var op) || op.GetInt32() != 7) { response.Dispose(); continue; }
            var d = root.GetProperty("d");
            if (d.GetProperty("requestId").GetString() != requestId) { response.Dispose(); continue; }
            var status = d.GetProperty("requestStatus");
            if (!status.GetProperty("result").GetBoolean()) {
                var comment = status.TryGetProperty("comment", out var cm) ? cm.GetString() : "OBS request failed";
                response.Dispose();
                throw new InvalidOperationException(comment);
            }
            return response;
        }
    }

    private static void ObsNavigateScene(int direction)
    {
        var (client, hello) = ObsConnect();
        using (hello)
        using (client) {
            using var list = ObsCall(client, "GetSceneList");
            var d = list.RootElement.GetProperty("d").GetProperty("responseData");
            var scenes = d.GetProperty("scenes").EnumerateArray().Select(s => s.GetProperty("sceneName").GetString() ?? "").ToList();
            var current = d.GetProperty("currentProgramSceneName").GetString() ?? "";
            var index = scenes.IndexOf(current);
            if (scenes.Count == 0 || index < 0) throw new InvalidOperationException("No OBS scenes were found.");
            var next = (index + direction + scenes.Count) % scenes.Count;
            using var changed = ObsCall(client, "SetCurrentProgramScene", new { sceneName = scenes[next] });
        }
    }

    private static void ObsToggleStudioMode()
    {
        var (client, hello) = ObsConnect();
        using (hello)
        using (client) {
            using var state = ObsCall(client, "GetStudioModeEnabled");
            var enabled = state.RootElement.GetProperty("d").GetProperty("responseData").GetProperty("studioModeEnabled").GetBoolean();
            using var changed = ObsCall(client, "SetStudioModeEnabled", new { studioModeEnabled = !enabled });
        }
    }
\n    private static void ObsRequest(string requestType, object? requestData = null)
    {
        using var client = new ClientWebSocket();
        client.ConnectAsync(new Uri(Environment.GetEnvironmentVariable("HAIDER_OBS_URL") ?? "ws://127.0.0.1:4455"), CancellationToken.None).GetAwaiter().GetResult();
        var hello = ReceiveObsMessage(client);
        using var helloDoc = JsonDocument.Parse(hello);
        var data = helloDoc.RootElement.GetProperty("d");
        var identify = new Dictionary<string, object?> { ["rpcVersion"] = 1 };
        if (data.TryGetProperty("authentication", out var auth))
        {
            var password = Environment.GetEnvironmentVariable("HAIDER_OBS_PASSWORD") ?? "";
            if (string.IsNullOrEmpty(password)) throw new InvalidOperationException("Set HAIDER_OBS_PASSWORD to your OBS WebSocket password.");
            var salt = auth.GetProperty("salt").GetString() ?? "";
            var challenge = auth.GetProperty("challenge").GetString() ?? "";
            var secret = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password + salt)));
            var response = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(secret + challenge)));
            identify["authentication"] = response;
        }
        SendObsMessage(client, new { op = 1, d = identify });
        _ = ReceiveObsMessage(client);
        var requestId = Guid.NewGuid().ToString("N");
        SendObsMessage(client, new { op = 6, d = new { requestType, requestId, requestData } });
        var responseText = ReceiveObsMessage(client);
        using var responseDoc = JsonDocument.Parse(responseText);
        var responseData = responseDoc.RootElement.GetProperty("d");
        if (responseData.TryGetProperty("requestStatus", out var status) &&
            status.TryGetProperty("result", out var result) && !result.GetBoolean())
        {
            var comment = status.TryGetProperty("comment", out var c) ? c.GetString() : "OBS request failed";
            throw new InvalidOperationException(comment);
        }
        client.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None).GetAwaiter().GetResult();
    }

    private static string ReceiveObsMessage(ClientWebSocket client)
    {
        var buffer = new byte[16384];
        using var stream = new MemoryStream();
        WebSocketReceiveResult result;
        do {
            result = client.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None).GetAwaiter().GetResult();
            if (result.MessageType == WebSocketMessageType.Close) throw new InvalidOperationException("OBS closed the WebSocket connection.");
            stream.Write(buffer, 0, result.Count);
        } while (!result.EndOfMessage);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void SendObsMessage(ClientWebSocket client, object message)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message);
        client.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None).GetAwaiter().GetResult();
    }

    private static void ObsToggleDefaultMic()
    {
        using var client = new ClientWebSocket();
        client.ConnectAsync(new Uri(Environment.GetEnvironmentVariable("HAIDER_OBS_URL") ?? "ws://127.0.0.1:4455"), CancellationToken.None).GetAwaiter().GetResult();
        var hello = ReceiveObsMessage(client);
        using var helloDoc = JsonDocument.Parse(hello);
        var data = helloDoc.RootElement.GetProperty("d");
        var identify = new Dictionary<string, object?> { ["rpcVersion"] = 1 };
        if (data.TryGetProperty("authentication", out var auth)) {
            var password = Environment.GetEnvironmentVariable("HAIDER_OBS_PASSWORD") ?? "";
            if (string.IsNullOrEmpty(password)) throw new InvalidOperationException("Set HAIDER_OBS_PASSWORD to your OBS WebSocket password.");
            var secret = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password + auth.GetProperty("salt").GetString())));
            identify["authentication"] = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(secret + auth.GetProperty("challenge").GetString())));
        }
        SendObsMessage(client, new { op = 1, d = identify });
        _ = ReceiveObsMessage(client);
        SendObsMessage(client, new { op = 6, d = new { requestType = "GetInputMute", requestId = "haider-mic-state", requestData = new { inputName = "Mic/Aux" } } });
        using var stateDoc = JsonDocument.Parse(ReceiveObsMessage(client));
        var muted = stateDoc.RootElement.GetProperty("d").GetProperty("responseData").GetProperty("inputMuted").GetBoolean();
        SendObsMessage(client, new { op = 6, d = new { requestType = "SetInputMute", requestId = "haider-mic-toggle", requestData = new { inputName = "Mic/Aux", inputMuted = !muted } } });
        _ = ReceiveObsMessage(client);
        client.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None).GetAwaiter().GetResult();
    }
\n    private static void StartApp(string executable)
    {
        Process.Start(new ProcessStartInfo(executable) { UseShellExecute = true });
    }

    private static Task Send(WebSocket socket, object value)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value));
        return socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
    }
}
