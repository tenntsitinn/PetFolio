using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Drawing;

static class PetSqliteStateTests
{
    static int checks;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_open_v2(byte[] name, out IntPtr db, int flags, IntPtr vfs);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr callback, IntPtr arg, IntPtr error);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_close(IntPtr db);
    static byte[] Bytes(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }
    static void Exec(IntPtr db, string sql) { if (sqlite3_exec(db, Bytes(sql), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) != 0) throw new Exception("Fixture SQL failed"); }
    static object Field(PetStateService p, string field) { return typeof(PetStateService).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(p); }
    static void Read(PetStateService p) { typeof(PetStateService).GetMethod("ReadAnchor", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(p, null); }
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length != 0) { Console.WriteLine(PetSqliteState.Read(args[0])); return 0; }
        string root = Path.Combine(Path.GetTempPath(), "pet-sqlite-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, ".codex-global-state.sqlite");
        IntPtr db = IntPtr.Zero;
        try
        {
            File.WriteAllText(Path.Combine(root, ".codex-global-state.json"), "{\"electron-avatar-overlay-bounds\":{\"x\":9,\"y\":10},\"electron-avatar-overlay-open\":true}");
            using (var pet = new PetStateService(root, "", a => a()))
            {
                Read(pet);
                Check((Point)Field(pet, "savedAnchorDip") == new Point(9, 10), "Legacy JSON works");
                Check(sqlite3_open_v2(Bytes(path), out db, 6, IntPtr.Zero) == 0, "Create fixture");
                Exec(db, "PRAGMA journal_mode=WAL; CREATE TABLE settings(scope TEXT,key TEXT,value TEXT,PRIMARY KEY(scope,key)) WITHOUT ROWID; INSERT INTO settings VALUES('global','electron-avatar-overlay-bounds','{\"x\":600,\"y\":400}'),('global','electron-avatar-overlay-open','true'),('other','electron-avatar-overlay-bounds','{\"x\":99,\"y\":99}');");
                Read(pet);
                Check((Point)Field(pet, "savedAnchorDip") == new Point(600,400), "SQLite supersedes stale JSON, global scope only");
                long count = pet.StateReads;
                Read(pet);
                Check(count == pet.StateReads, "Unchanged state does not republish parsed metadata");
                DateTime stamp = File.GetLastWriteTimeUtc(path);
                Exec(db, "UPDATE settings SET value='{\"x\":1200,\"y\":700}' WHERE scope='global' AND key='electron-avatar-overlay-bounds';");
                Check(stamp == File.GetLastWriteTimeUtc(path), "WAL update leaves database timestamp unchanged");
                Read(pet);
                Check((Point)Field(pet, "savedAnchorDip") == new Point(1200,700), "WAL update observed without notification");
                Exec(db, "UPDATE settings SET value='false' WHERE key='electron-avatar-overlay-open';");
                Read(pet);
                Check(!(bool)Field(pet, "petOpen"), "Closed pet observed");
                Exec(db, "UPDATE settings SET value='invalid json' WHERE scope='global' AND key='electron-avatar-overlay-bounds';");
                Read(pet);
                Check(Field(pet, "stateError") != null && (Point)Field(pet, "savedAnchorDip") == new Point(1200,700), "Corrupt SQLite cannot fall back to stale JSON");
                Exec(db, "DELETE FROM settings WHERE scope='global' AND key='electron-avatar-overlay-bounds';");
                Read(pet);
                Check(!(bool)Field(pet, "anchorKnown") && Field(pet, "stateError") == null, "Missing bounds recover without stale anchor");
            }
            sqlite3_close(db); db = IntPtr.Zero;
            File.Delete(path);
            File.WriteAllText(path, "broken database");
            using (var pet = new PetStateService(root, "", a => a()))
            {
                Read(pet);
                Check(Field(pet, "stateError") != null && !(bool)Field(pet, "anchorKnown"), "Unreadable database does not load obsolete JSON");
            }
            Console.WriteLine(checks + " SQLite state checks passed");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        finally { if (db != IntPtr.Zero) sqlite3_close(db); Directory.Delete(root, true); }
    }
}
