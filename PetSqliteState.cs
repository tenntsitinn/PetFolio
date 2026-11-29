using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

// Windows ships SQLite. Open the host database read-only, including its live WAL;
// never copy it or fall back to stale JSON when the database exists but is busy.
static class PetSqliteState
{
    internal static string Read(string path)
    {
        IntPtr db = IntPtr.Zero, statement = IntPtr.Zero;
        try
        {
            Check(sqlite3_open_v2(Utf8(path), out db, 1, IntPtr.Zero)); // SQLITE_OPEN_READONLY
            const string query = "SELECT key,value FROM settings WHERE scope='global' AND key IN ('electron-avatar-overlay-bounds','electron-avatar-overlay-open') ORDER BY key";
            Check(sqlite3_prepare_v2(db, Utf8(query), -1, out statement, IntPtr.Zero));
            var values = new Dictionary<string, object>();
            var json = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
            int result;
            while ((result = sqlite3_step(statement)) == 100)
            {
                string key = Marshal.PtrToStringUni(sqlite3_column_text16(statement, 0));
                string value = Marshal.PtrToStringUni(sqlite3_column_text16(statement, 1));
                values[key] = value == null ? null : json.DeserializeObject(value);
            }
            if (result != 101)
                Check(result);
            return json.Serialize(values);
        }
        finally
        {
            if (statement != IntPtr.Zero) sqlite3_finalize(statement);
            if (db != IntPtr.Zero) sqlite3_close(db);
        }
    }

    static byte[] Utf8(string value) { return Encoding.UTF8.GetBytes(value + "\0"); }
    static void Check(int code)
    {
        if (code != 0) throw new IOException("Pet SQLite read failed (" + code + ")");
    }

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr vfs);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int bytes, out IntPtr statement, IntPtr tail);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_step(IntPtr statement);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern IntPtr sqlite3_column_text16(IntPtr statement, int column);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_finalize(IntPtr statement);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_close(IntPtr db);
}
