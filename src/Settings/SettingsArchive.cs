using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace WinDock
{
    // Only persistent user settings belong in an archive. Recovery markers belong to one session.
    internal static class SettingsArchive
    {
        static readonly string[] Names = { "windock.txt", "dockstate.txt" };
        const int Limit = 8 * 1024 * 1024;

        public static void Backup(string folder, string destination)
        {
            string path = Path.GetFullPath(destination);
            if (!string.Equals(Path.GetExtension(path), ".zip", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Choose a .zip file for the backup.");
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
                {
                    foreach (string name in Names)
                    {
                        string source = Path.Combine(folder, name);
                        if (!File.Exists(source) && name != Names[0]) continue;
                        zip.CreateEntryFromFile(source, name);
                    }
                }
                Read(temp); // an unreadable backup must never replace an existing one
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        // Framework ZipArchive does not check CRCs or expose them. Read the checksums
        // in entry order from the same open file. WinDock writes single-volume ZIP32.
        static uint[] Checksums(Stream stream)
        {
            const int endSize = 22, headerSize = 46;
            int length = (int)Math.Min(stream.Length, endSize + ushort.MaxValue);
            stream.Seek(-length, SeekOrigin.End);
            using (var reader = new BinaryReader(stream, Encoding.UTF8, true))
            {
                byte[] tail = reader.ReadBytes(length);
                for (int i = tail.Length - endSize; i >= 0; i--)
                {
                    if (BitConverter.ToUInt32(tail, i) != 0x06054b50 ||
                        i + endSize + BitConverter.ToUInt16(tail, i + 20) != tail.Length) continue;
                    long end = stream.Length - length + i;
                    long offset = BitConverter.ToUInt32(tail, i + 16);
                    if (BitConverter.ToUInt32(tail, i + 4) != 0 ||
                        offset + BitConverter.ToUInt32(tail, i + 12) != end) break;
                    var sums = new uint[BitConverter.ToUInt16(tail, i + 10)];
                    stream.Position = offset;
                    for (int j = 0; j < sums.Length; j++)
                    {
                        if (stream.Position + headerSize > end || reader.ReadUInt32() != 0x02014b50)
                            throw new InvalidDataException("Invalid backup directory.");
                        stream.Position += 12;
                        sums[j] = reader.ReadUInt32();
                        stream.Position += 8;
                        int variable = reader.ReadUInt16() + reader.ReadUInt16() + reader.ReadUInt16();
                        stream.Position += 12 + variable;
                    }
                    if (stream.Position == end) return sums;
                    break;
                }
            }
            throw new InvalidDataException("Expected a standard, single-volume settings ZIP.");
        }

        static uint Crc32(byte[] bytes)
        {
            uint crc = uint.MaxValue;
            foreach (byte b in bytes)
            {
                crc ^= b;
                for (int i = 0; i < 8; i++)
                    crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0u : 0xedb88320u);
            }
            return ~crc;
        }

        static Dictionary<string, byte[]> Read(string archive)
        {
            var data = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            using (var file = File.OpenRead(archive))
            using (var zip = new ZipArchive(file, ZipArchiveMode.Read))
            {
                var sums = Checksums(file);
                if (sums.Length != zip.Entries.Count) throw new InvalidDataException("Invalid backup entry count.");
                for (int i = 0; i < sums.Length; i++)
                {
                    var entry = zip.Entries[i];
                    string name = Array.Find(Names, n => n.Equals(entry.FullName, StringComparison.OrdinalIgnoreCase));
                    if (name == null) continue;
                    if (data.ContainsKey(name) || entry.Length > Limit)
                        throw new InvalidDataException("Duplicate or oversized settings file.");
                    var bytes = new byte[(int)entry.Length];
                    using (var source = entry.Open())
                    {
                        int n = 0;
                        while (n < bytes.Length)
                        {
                            int count = source.Read(bytes, n, bytes.Length - n);
                            if (count == 0) throw new InvalidDataException("Incomplete settings file.");
                            n += count;
                        }
                        if (source.ReadByte() != -1) throw new InvalidDataException("Unexpected settings data.");
                    }
                    if (Crc32(bytes) != sums[i]) throw new InvalidDataException("Damaged settings file: " + name);
                    string text = new UTF8Encoding(false, true).GetString(bytes);
                    if (text.IndexOf('\0') >= 0) throw new InvalidDataException("Settings must be UTF-8 text.");
                    data.Add(name, bytes);
                }
            }
            if (!data.ContainsKey(Names[0])) throw new InvalidDataException("This backup is missing windock.txt.");
            return data;
        }

        public static void Restore(string folder, string archive)
        {
            var data = Read(archive);
            Directory.CreateDirectory(folder);
            var applied = new Stack<string>();
            string suffix = "." + Guid.NewGuid().ToString("N");
            try
            {
                // Prepare both writes before changing anything the running dock can see.
                foreach (string name in data.Keys)
                    File.WriteAllBytes(Path.Combine(folder, name) + suffix, data[name]);
                foreach (string name in Names)
                {
                    if (!data.ContainsKey(name)) continue;
                    string path = Path.Combine(folder, name);
                    if (File.Exists(path)) File.Replace(path + suffix, path, path + suffix + ".bak");
                    else File.Move(path + suffix, path);
                    applied.Push(path);
                }
            }
            catch
            {
                while (applied.Count != 0)
                {
                    string path = applied.Pop(), backup = path + suffix + ".bak";
                    if (File.Exists(backup)) File.Replace(backup, path, null);
                    else File.Delete(path);
                }
                throw;
            }
            finally
            {
                foreach (string name in data.Keys) Clean(Path.Combine(folder, name) + suffix);
            }
            foreach (string path in applied) Clean(path + suffix + ".bak");
        }

        static void Clean(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
