using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

internal static class WindowsIcon
{
    private static readonly IntPtr Icon = new IntPtr(3), Group = new IntPtr(14);
    private delegate bool NameCallback(IntPtr m, IntPtr t, IntPtr name, IntPtr arg);
    private delegate bool LanguageCallback(IntPtr m, IntPtr t, IntPtr name, ushort lang, IntPtr arg);
    [DllImport("kernel32", CharSet=CharSet.Unicode, SetLastError=true)]
    private static extern IntPtr LoadLibraryEx(string path, IntPtr reserved, uint flags);
    [DllImport("kernel32", SetLastError=true)] private static extern bool FreeLibrary(IntPtr module);
    [DllImport("kernel32", EntryPoint="EnumResourceNamesW", SetLastError=true)]
    private static extern bool EnumResourceNames(IntPtr m, IntPtr t, NameCallback callback, IntPtr arg);
    [DllImport("kernel32", EntryPoint="EnumResourceLanguagesW", SetLastError=true)]
    private static extern bool EnumResourceLanguages(IntPtr m, IntPtr t, IntPtr name, LanguageCallback callback, IntPtr arg);
    [DllImport("kernel32", CharSet=CharSet.Unicode, SetLastError=true)]
    private static extern IntPtr BeginUpdateResource(string path, bool deleteExisting);
    [DllImport("kernel32", EntryPoint="UpdateResourceW", SetLastError=true)]
    private static extern bool UpdateResource(IntPtr m, IntPtr t, IntPtr name, ushort lang, byte[] bytes, uint size);
    [DllImport("kernel32", CharSet=CharSet.Unicode, SetLastError=true)]
    private static extern bool EndUpdateResource(IntPtr m, bool discard);
    [DllImport("kernel32", EntryPoint="FindResourceExW", SetLastError=true)]
    private static extern IntPtr FindResourceEx(IntPtr module, IntPtr type, IntPtr name, ushort lang);
    [DllImport("kernel32", SetLastError=true)] private static extern uint SizeofResource(IntPtr module, IntPtr item);
    [DllImport("kernel32", SetLastError=true)] private static extern IntPtr LoadResource(IntPtr module, IntPtr item);
    [DllImport("kernel32")] private static extern IntPtr LockResource(IntPtr item);

    private sealed class Entry { public ushort Id; public byte[] Header, Data; }
    private static void Check(bool success) { if (!success) throw new Win32Exception(Marshal.GetLastWin32Error()); }
    private static void Put(IntPtr handle, IntPtr type, ushort id, ushort lang, byte[] data)
    { Check(UpdateResource(handle, type, new IntPtr(id), lang, data, (uint)data.Length)); }
    private static void Verify(IntPtr module, IntPtr type, ushort id, ushort lang, byte[] expected)
    {
        IntPtr item = FindResourceEx(module, type, new IntPtr(id), lang);
        Check(item != IntPtr.Zero);
        if (SizeofResource(module, item) != expected.Length) throw new InvalidDataException("Icon size mismatch.");
        IntPtr data = LockResource(LoadResource(module, item));
        Check(data != IntPtr.Zero);
        for (int i = 0; i < expected.Length; ++i)
            if (Marshal.ReadByte(data, i) != expected[i]) throw new InvalidDataException("Icon content mismatch.");
    }

    private static int Main(string[] args)
    {
        try {
            if (args.Length != 2) throw new ArgumentException("Expected EXE and ICO paths.");
            string exe = Path.GetFullPath(args[0]);
            byte[] ico = File.ReadAllBytes(args[1]);
            if (ico.Length < 22 || BitConverter.ToUInt16(ico, 0) != 0 || BitConverter.ToUInt16(ico, 2) != 1)
                throw new InvalidDataException("Invalid ICO header.");
            int count = BitConverter.ToUInt16(ico, 4);
            if (count < 1 || count > 16 || ico.Length < 6 + 16 * count) throw new InvalidDataException("Invalid ICO directory.");
            var groups = new List<Tuple<ushort, ushort>>();
            var occupied = new HashSet<ushort>();
            IntPtr module = LoadLibraryEx(exe, IntPtr.Zero, 2);
            Check(module != IntPtr.Zero);
            try {
                Check(EnumResourceNames(module, Icon, (m,t,n,p) => {
                    long id = n.ToInt64(); if (id > 0 && id <= 65535) occupied.Add((ushort)id);
                    return true;
                }, IntPtr.Zero));
                Check(EnumResourceNames(module, Group, (m,t,n,p) => {
                    long id = n.ToInt64();
                    if (id < 1 || id > 65535) return false;
                    return EnumResourceLanguages(module, Group, n, (h,q,k,lang,a) => {
                        groups.Add(Tuple.Create((ushort)id, lang)); return true;
                    }, IntPtr.Zero);
                }, IntPtr.Zero));
            } finally { FreeLibrary(module); }
            if (groups.Count == 0) throw new InvalidDataException("Electron icon group missing.");
            var entries = new List<Entry>();
            ushort next = 20000;
            for (int i = 0; i < count; ++i) {
                int pos = 6 + 16 * i, size = BitConverter.ToInt32(ico, pos + 8), offset = BitConverter.ToInt32(ico, pos + 12);
                if (size < 1 || offset < 6 + 16 * count || offset > ico.Length - size) throw new InvalidDataException("Invalid ICO image.");
                while (occupied.Contains(next)) { if (next == 65535) throw new InvalidDataException("No free icon IDs."); next++; }
                ushort id = next; occupied.Add(id);
                var e = new Entry { Id = id, Header = new byte[12], Data = new byte[size] };
                Buffer.BlockCopy(ico, pos, e.Header, 0, e.Header.Length);
                Buffer.BlockCopy(ico, offset, e.Data, 0, size);
                entries.Add(e);
            }
            byte[] group;
            using (var stream = new MemoryStream()) {
                using (var w = new BinaryWriter(stream)) {
                    w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)entries.Count);
                    foreach (var e in entries) { w.Write(e.Header); w.Write(e.Id); }
                    group = stream.ToArray();
                }
            }
            IntPtr handle = BeginUpdateResource(exe, false);
            Check(handle != IntPtr.Zero);
            try {
                var langs = new HashSet<ushort>();
                foreach (var g in groups) {
                    if (langs.Add(g.Item2)) foreach (var e in entries) Put(handle, Icon, e.Id, g.Item2, e.Data);
                    Put(handle, Group, g.Item1, g.Item2, group);
                }
            } catch { EndUpdateResource(handle, true); throw; }
            Check(EndUpdateResource(handle, false));
            module = LoadLibraryEx(exe, IntPtr.Zero, 2); Check(module != IntPtr.Zero);
            try {
                foreach (var g in groups) {
                    Verify(module, Group, g.Item1, g.Item2, group);
                    foreach (var e in entries) Verify(module, Icon, e.Id, g.Item2, e.Data);
                }
            } finally { FreeLibrary(module); }
            Console.WriteLine("PASS: verified branded Windows EXE icon group and all image sizes.");
            return 0;
        } catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }
}
