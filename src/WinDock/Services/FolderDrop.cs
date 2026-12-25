using System.Runtime.InteropServices;

namespace WinDock.Services;

public static class FolderDrop
{
    const uint FoMove = 1, FoCopy = 2;
    const ushort FofAllowUndo = 0x40;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileOp
    {
        public nint Window;
        public uint Func;
        public string From;
        public string To;
        public ushort Flags;
        public bool Aborted;
        public nint Mappings;
        public string? Title;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHFileOperation(ref FileOp op);

    public static bool Copies(string source, string folder, bool ctrl, bool shift) =>
        ctrl || (!shift && !string.Equals(Path.GetPathRoot(source), Path.GetPathRoot(folder), StringComparison.OrdinalIgnoreCase));

    public static bool Accepts(IEnumerable<string> sources, string folder) =>
        sources.All(source => Accepts(source, folder));

    static bool Accepts(string source, string folder)
    {
        var item = Full(source);
        var target = Full(folder);
        if (Key(target).StartsWith(Key(item), StringComparison.OrdinalIgnoreCase)) return false;
        return !string.Equals(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(item)), Path.TrimEndingDirectorySeparator(target), StringComparison.OrdinalIgnoreCase);
    }

    static string Full(string path) => Path.GetFullPath(path);

    static string Key(string path) => Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;

    public static void Transfer(IReadOnlyList<string> sources, string folder, bool copy)
    {
        var from = string.Join('\0', sources) + "\0\0";
        var thread = new Thread(() =>
        {
            var op = new FileOp
            {
                Func = copy ? FoCopy : FoMove,
                From = from,
                To = folder + "\0\0",
                Flags = FofAllowUndo
            };
            SHFileOperation(ref op);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
    }
}
