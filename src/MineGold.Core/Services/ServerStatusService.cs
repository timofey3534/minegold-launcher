using System.Net.Sockets;
using System.Text;

namespace MineGold.Core.Services;

public record ServerStatus(bool Online, int Players, int MaxPlayers);

public class ServerStatusService
{
    public async Task<ServerStatus> PingAsync(string host, int port, CancellationToken ct = default)
    {
        try
        {
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(host, port, ct);
            using var stream = tcp.GetStream();

            var handshake = BuildHandshake(host, port);
            await stream.WriteAsync(handshake, ct);

            var statusRequest = new byte[] { 0x01, 0x00 };
            await stream.WriteAsync(statusRequest, ct);

            var buf = new byte[4096];
            var read = await stream.ReadAsync(buf, ct);

            var (players, max) = ParseStatus(buf, read);
            return new ServerStatus(true, players, max);
        }
        catch
        {
            return new ServerStatus(false, 0, 0);
        }
    }

    private static byte[] BuildHandshake(string host, int port)
    {
        var hostBytes = Encoding.UTF8.GetBytes(host);
        var data = new List<byte>();
        data.Add(0x00);
        WriteVarInt(data, 765);
        WriteVarInt(data, hostBytes.Length);
        data.AddRange(hostBytes);
        data.AddRange(BitConverter.GetBytes((ushort)port));
        WriteVarInt(data, 1);

        var packet = new List<byte>();
        WriteVarInt(packet, data.Count);
        packet.AddRange(data);
        return [.. packet];
    }

    private static (int players, int max) ParseStatus(byte[] buf, int len)
    {
        try
        {
            var json = Encoding.UTF8.GetString(buf, 0, len);
            var start = json.IndexOf('{');
            if (start < 0) return (0, 0);
            json = json[start..];
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var root = doc.RootElement;
            var players = root.GetProperty("players");
            return (players.GetProperty("online").GetInt32(), players.GetProperty("max").GetInt32());
        }
        catch { return (0, 0); }
    }

    private static void WriteVarInt(List<byte> buf, int value)
    {
        while ((value & ~0x7F) != 0)
        {
            buf.Add((byte)((value & 0x7F) | 0x80));
            value >>= 7;
        }
        buf.Add((byte)value);
    }
}
