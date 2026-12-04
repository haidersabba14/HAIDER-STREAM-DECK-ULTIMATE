using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace HaiderStreamDeck.Companion;

internal static class Program
{
    [STAThread]
    private static async Task Main()
    {
        ApplicationConfiguration.Initialize();
        var code = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
        var form = new Form { Text = "HAIDER STREAM DECK ULTIMATE", Width = 560, Height = 260, StartPosition = FormStartPosition.CenterScreen, BackColor = Color.FromArgb(14,14,17), ForeColor = Color.White };
        var label = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 14), ForeColor = Color.White, Text = $"HAIDER STREAM DECK ULTIMATE\\n\\nPairing code: {code}\\nLocal endpoint: ws://0.0.0.0:8765\\nKeep this app open on your PC." };
        form.Controls.Add(label);
        var server = RunServerAsync(code, form);
        Application.Run(form);
        await server;
    }

    private static async Task RunServerAsync(string pairingCode, Form form)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://0.0.0.0:8765");
        var app = builder.Build();
        app.UseWebSockets();
        app.MapGet("/health", () => Results.Json(new { app = "HAIDER STREAM DECK ULTIMATE", status = "online", pairingRequired = true }));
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
                var raw = Encoding.UTF8.GetString(buffer, 0, result.Count);
                try
                {
                    using var doc = JsonDocument.Parse(raw);
                    var root = doc.RootElement;
                    if (!paired && root.TryGetProperty("type", out var type) && type.GetString() == "pair" && root.TryGetProperty("code", out var supplied) && supplied.GetString() == pairingCode)
                    {
                        paired = true;
                        await Send(socket, new { type = "paired", device = Environment.MachineName });
                        continue;
                    }
                    if (!paired) { await Send(socket, new { type = "error", message = "Pair first using the code shown on the PC." }); continue; }
                    if (!root.TryGetProperty("action", out var action)) { await Send(socket, new { type = "error", message = "Missing action." }); continue; }
                    var name = action.GetString();
                    // Safe starter allowlist. No arbitrary shell or PowerShell execution.
                    switch (name)
                    {
                        case "volume-up": SendKeys.SendWait("{VOLUME_UP}"); break;
                        case "volume-down": SendKeys.SendWait("{VOLUME_DOWN}"); break;
                        case "volume-mute": SendKeys.SendWait("{VOLUME_MUTE}"); break;
                        case "lock-pc": Process.Start(new ProcessStartInfo("rundll32.exe", "user32.dll,LockWorkStation") { UseShellExecute = false }); break;
                        case "open-notepad": Process.Start(new ProcessStartInfo("notepad.exe") { UseShellExecute = true }); break;
                        default: await Send(socket, new { type = "error", message = "Action is not in the approved allowlist." }); continue;
                    }
                    await Send(socket, new { type = "ok", action = name });
                }
                catch (Exception) { await Send(socket, new { type = "error", message = "Invalid request." }); }
            }
        });
        await app.RunAsync();
    }

    private static Task Send(WebSocket socket, object value)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value));
        return socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
    }
}
