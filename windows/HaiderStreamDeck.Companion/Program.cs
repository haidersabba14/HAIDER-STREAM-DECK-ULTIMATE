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
            default:
                throw new InvalidOperationException("Action is not in the approved allowlist.");
        }
    }

    private static void StartApp(string executable)
    {
        Process.Start(new ProcessStartInfo(executable) { UseShellExecute = true });
    }

    private static Task Send(WebSocket socket, object value)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value));
        return socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
    }
}
