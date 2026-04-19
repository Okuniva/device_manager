using System.Runtime.InteropServices;

namespace EmulatorManager.Utils;

internal static class NativeSqlite
{
    private const int SQLITE_OK = 0;

    [DllImport("libsqlite3")]
    private static extern int sqlite3_open(string filename, out IntPtr db);

    [DllImport("libsqlite3")]
    private static extern int sqlite3_exec(IntPtr db, string sql, IntPtr cb, IntPtr arg, out IntPtr errmsg);

    [DllImport("libsqlite3")]
    private static extern void sqlite3_free(IntPtr ptr);

    [DllImport("libsqlite3")]
    private static extern int sqlite3_close(IntPtr db);

    public static bool ExecuteSql(string dbPath, string sql, out string? error)
    {
        var db = IntPtr.Zero;
        try
        {
            if (sqlite3_open(dbPath, out db) != SQLITE_OK)
            {
                error = "Failed to open database";
                return false;
            }

            var rc = sqlite3_exec(db, sql, IntPtr.Zero, IntPtr.Zero, out var errmsgPtr);
            if (rc != SQLITE_OK)
            {
                error = Marshal.PtrToStringAnsi(errmsgPtr);
                sqlite3_free(errmsgPtr);
                return false;
            }

            error = null;
            return true;
        }
        finally
        {
            if (db != IntPtr.Zero)
                sqlite3_close(db);
        }
    }
}
