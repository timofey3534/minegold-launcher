using System.Text;
using MineGold.Core.Models;

namespace MineGold.Core.Services;

/// <summary>
/// Записывает servers.dat в папку игры чтобы сервер сразу был в списке.
/// Формат: GZip(NBT TAG_Compound).
/// </summary>
public static class ServersDatService
{
    public static void EnsureServer(string gameDirectory, ServerProfile server)
    {
        var path = Path.Combine(gameDirectory, "servers.dat");
        var ip   = server.Port == 25565 ? server.Host : $"{server.Host}:{server.Port}";

        List<NbtServer> servers = File.Exists(path)
            ? ReadServers(path)
            : [];

        const string displayName = "MineGold Lobby";

        // Обновляем если уже есть, иначе добавляем первым
        var existing = servers.FirstOrDefault(s => s.Ip == ip);
        if (existing != null)
        {
            existing.Name = displayName;
        }
        else
        {
            servers.Insert(0, new NbtServer { Name = displayName, Ip = ip });
        }

        WriteServers(path, servers);
    }

    // ── NBT read ──────────────────────────────────────────────────────────

    private static List<NbtServer> ReadServers(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            using var br = new BinaryReader(fs);

            // Root TAG_Compound
            if (br.ReadByte() != 10) return [];      // type = Compound
            SkipString(br);                           // root name (empty)
            return ParseRootCompound(br);
        }
        catch { return []; }
    }

    private static List<NbtServer> ParseRootCompound(BinaryReader br)
    {
        var result = new List<NbtServer>();
        while (true)
        {
            var type = br.ReadByte();
            if (type == 0) break;                   // TAG_End

            var name = ReadString(br);

            if (type == 9 && name == "servers")     // TAG_List named "servers"
            {
                var elemType = br.ReadByte();
                var count    = ReadInt32BE(br);
                for (int i = 0; i < count; i++)
                {
                    if (elemType == 10)             // Compound
                        result.Add(ParseServerCompound(br));
                    else
                        SkipTag(br, elemType);
                }
            }
            else
            {
                SkipTag(br, type);
            }
        }
        return result;
    }

    private static NbtServer ParseServerCompound(BinaryReader br)
    {
        var s = new NbtServer();
        while (true)
        {
            var type = br.ReadByte();
            if (type == 0) break;
            var name = ReadString(br);
            if (type == 8)
            {
                var val = ReadString(br);
                if (name == "name") s.Name = val;
                else if (name == "ip") s.Ip = val;
            }
            else SkipTag(br, type);
        }
        return s;
    }

    // ── NBT write ─────────────────────────────────────────────────────────

    private static void WriteServers(string path, List<NbtServer> servers)
    {
        using var ms = new MemoryStream();
        using (var bw = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            // Root TAG_Compound("")
            bw.Write((byte)10);
            WriteString(bw, "");

            // TAG_List("servers") of TAG_Compound
            bw.Write((byte)9);
            WriteString(bw, "servers");
            bw.Write((byte)10);             // element type = Compound
            WriteInt32BE(bw, servers.Count);

            foreach (var s in servers)
            {
                WriteTagString(bw, "name", s.Name);
                WriteTagString(bw, "ip",   s.Ip);
                bw.Write((byte)1);          // TAG_Byte "acceptTextures"
                WriteString(bw, "acceptTextures");
                bw.Write((byte)1);
                bw.Write((byte)0);          // TAG_End
            }

            bw.Write((byte)0); // TAG_End root
        }

        using var fs = File.Create(path);
        ms.Position = 0;
        ms.CopyTo(fs);
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    private static void WriteTagString(BinaryWriter bw, string name, string value)
    {
        bw.Write((byte)8);
        WriteString(bw, name);
        WriteString(bw, value);
    }

    private static void WriteString(BinaryWriter bw, string s)
    {
        var bytes = Encoding.UTF8.GetBytes(s);
        WriteInt16BE(bw, (short)bytes.Length);
        bw.Write(bytes);
    }

    private static string ReadString(BinaryReader br)
    {
        var len   = ReadInt16BE(br);
        var bytes = br.ReadBytes(len);
        return Encoding.UTF8.GetString(bytes);
    }

    private static void SkipString(BinaryReader br) => br.ReadBytes(ReadInt16BE(br));

    private static short ReadInt16BE(BinaryReader br)
    {
        var b = br.ReadBytes(2);
        return (short)((b[0] << 8) | b[1]);
    }

    private static int ReadInt32BE(BinaryReader br)
    {
        var b = br.ReadBytes(4);
        return (b[0] << 24) | (b[1] << 16) | (b[2] << 8) | b[3];
    }

    private static void WriteInt16BE(BinaryWriter bw, short v)
    {
        bw.Write((byte)(v >> 8));
        bw.Write((byte)(v & 0xFF));
    }

    private static void WriteInt32BE(BinaryWriter bw, int v)
    {
        bw.Write((byte)(v >> 24));
        bw.Write((byte)((v >> 16) & 0xFF));
        bw.Write((byte)((v >> 8) & 0xFF));
        bw.Write((byte)(v & 0xFF));
    }

    private static void SkipTag(BinaryReader br, byte type)
    {
        switch (type)
        {
            case 1: br.ReadByte();      break;
            case 2: br.ReadBytes(2);    break;
            case 3: br.ReadBytes(4);    break;
            case 4: br.ReadBytes(8);    break;
            case 5: br.ReadBytes(4);    break;
            case 6: br.ReadBytes(8);    break;
            case 7: br.ReadBytes(ReadInt32BE(br)); break;
            case 8: SkipString(br);     break;
            case 9:
                var et = br.ReadByte();
                var ec = ReadInt32BE(br);
                for (int i = 0; i < ec; i++) SkipTag(br, et);
                break;
            case 10:
                while (true) { var t = br.ReadByte(); if (t == 0) break; SkipString(br); SkipTag(br, t); }
                break;
            case 11: br.ReadBytes(ReadInt32BE(br) * 4); break;
            case 12: br.ReadBytes(ReadInt32BE(br) * 8); break;
        }
    }

    private class NbtServer
    {
        public string Name { get; set; } = "";
        public string Ip   { get; set; } = "";
    }
}
