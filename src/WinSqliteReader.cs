using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace AIQuotaBar
{
    public class CcSwitchLogRow
    {
        public string AppType;
        public string Model;
        public long InputTokens;
        public long OutputTokens;
        public long CacheReadTokens;
        public long CacheCreationTokens;
        public double TotalCostUsd;
        public long CreatedAtUnix;
        public string DataSource;
    }

    // Zero-dependency read-only SQLite reader using Windows built-in winsqlite3.dll (x64).
    // Reads ONLY aggregate/usage metrics from proxy_request_logs; never touches provider/auth tables.
    public static class WinSqliteReader
    {
        private const int SQLITE_OK = 0;
        private const int SQLITE_ROW = 100;
        private const int SQLITE_DONE = 101;
        private const int SQLITE_OPEN_READONLY = 0x00000001;
        private const int SQLITE_OPEN_URI = 0x00000040;
        private const int SQLITE_OPEN_NOMUTEX = 0x00008000;

        // Windows built-in winsqlite3.dll uses x64 fastcall (CallingConvention.Winapi / StdCall on x86).
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern int sqlite3_open_v2(byte[] filenameUtf8, out IntPtr ppDb, int flags, IntPtr zVfs);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern int sqlite3_busy_timeout(IntPtr db, int ms);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern int sqlite3_prepare_v2(IntPtr db, byte[] zSqlUtf8, int nByte, out IntPtr ppStmt, IntPtr pzTail);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern int sqlite3_bind_int64(IntPtr stmt, int index, long value);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern int sqlite3_step(IntPtr stmt);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern IntPtr sqlite3_column_text(IntPtr stmt, int iCol);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern int sqlite3_column_bytes(IntPtr stmt, int iCol);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern long sqlite3_column_int64(IntPtr stmt, int iCol);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern double sqlite3_column_double(IntPtr stmt, int iCol);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern int sqlite3_finalize(IntPtr stmt);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern int sqlite3_close(IntPtr db);

        private static readonly object LastGoodLock = new object();
        private static List<CcSwitchLogRow> _lastGoodRows;

        public static List<CcSwitchLogRow> ReadCcSwitchExtraLogs(long sinceUnixSec, bool skipClaudeApp)
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string dbPath = Path.Combine(userProfile, @".cc-switch\cc-switch.db");
            bool ok;
            List<CcSwitchLogRow> rows = ReadCcSwitchExtraLogsFromPath(dbPath, sinceUnixSec, skipClaudeApp, out ok);
            if (ok)
            {
                lock (LastGoodLock)
                {
                    _lastGoodRows = new List<CcSwitchLogRow>(rows);
                }
                return rows;
            }

            // If a transient SQLITE_BUSY / lock error occurred on an existing DB, fall back to last verified snapshot.
            if (File.Exists(dbPath))
            {
                lock (LastGoodLock)
                {
                    if (_lastGoodRows != null)
                    {
                        List<CcSwitchLogRow> cached = new List<CcSwitchLogRow>();
                        for (int i = 0; i < _lastGoodRows.Count; i++)
                        {
                            if (_lastGoodRows[i].CreatedAtUnix >= sinceUnixSec)
                            {
                                cached.Add(_lastGoodRows[i]);
                            }
                        }
                        return cached;
                    }
                }
            }
            return rows;
        }

        internal static List<CcSwitchLogRow> ReadCcSwitchExtraLogsFromPath(
            string dbPath,
            long sinceUnixSec,
            bool skipClaudeApp,
            out bool readSucceeded)
        {
            readSucceeded = false;
            List<CcSwitchLogRow> rows = new List<CcSwitchLogRow>();
            if (string.IsNullOrEmpty(dbPath) || !File.Exists(dbPath))
            {
                readSucceeded = true;
                return rows;
            }

            // First try direct read-only open (handles active WAL seamlessly when -shm is accessible).
            if (TryQueryDatabase(dbPath, sinceUnixSec, skipClaudeApp, false, rows))
            {
                readSucceeded = true;
                return rows;
            }

            // WAL readonly fallback: copy db + -wal + -shm to a temp folder and query our private snapshot.
            string snapDir = null;
            try
            {
                snapDir = Path.Combine(CacheStore.DataDir, "tmp", "sqlite_snap_" + Guid.NewGuid().ToString("N").Substring(0, 8));
                Directory.CreateDirectory(snapDir);
                string snapDb = Path.Combine(snapDir, "cc-switch.db");
                CopyFileShared(dbPath, snapDb);
                if (File.Exists(dbPath + "-wal")) CopyFileShared(dbPath + "-wal", snapDb + "-wal");
                if (File.Exists(dbPath + "-shm")) CopyFileShared(dbPath + "-shm", snapDb + "-shm");

                rows.Clear();
                if (TryQueryDatabase(snapDb, sinceUnixSec, skipClaudeApp, false, rows))
                {
                    readSucceeded = true;
                    return rows;
                }

                // Final immutable URI fallback if snapshot still cannot create -shm
                rows.Clear();
                if (TryQueryDatabase(snapDb, sinceUnixSec, skipClaudeApp, true, rows))
                {
                    readSucceeded = true;
                    return rows;
                }
            }
            catch
            {
            }
            finally
            {
                if (!string.IsNullOrEmpty(snapDir))
                {
                    try { Directory.Delete(snapDir, true); } catch { }
                }
            }

            rows.Clear();
            return rows;
        }

        private static void CopyFileShared(string src, string dst)
        {
            using (FileStream inp = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (FileStream outp = new FileStream(dst, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                inp.CopyTo(outp);
            }
        }

        private static bool TryQueryDatabase(
            string dbPath,
            long sinceUnixSec,
            bool skipClaudeApp,
            bool useImmutableUri,
            List<CcSwitchLogRow> rows)
        {
            IntPtr db = IntPtr.Zero;
            try
            {
                string openTarget = dbPath;
                int flags = SQLITE_OPEN_READONLY | SQLITE_OPEN_NOMUTEX;
                if (useImmutableUri)
                {
                    openTarget = "file:///" + dbPath.Replace("\\", "/").Replace("?", "%3F").Replace("#", "%23") + "?mode=ro&immutable=1";
                    flags |= SQLITE_OPEN_URI;
                }

                byte[] pathBytes = ToUtf8Z(openTarget);
                int rc = sqlite3_open_v2(pathBytes, out db, flags, IntPtr.Zero);
                if (rc != SQLITE_OK || db == IntPtr.Zero)
                {
                    return false;
                }

                sqlite3_busy_timeout(db, 1500);
                ExecuteSimplePragma(db, "PRAGMA query_only = ON;");

                // Exclude agy/antigravity/codex variants (already read natively from JSONL logs).
                // Claude rows are filtered either here (if skipClaudeApp) or via granular fingerprint dedup in TokenLedger.
                string claudeFilter = skipClaudeApp
                    ? " AND LOWER(IFNULL(app_type,'')) NOT IN ('claude','claude_code','claude-code','claudecode') AND LOWER(IFNULL(data_source,'')) NOT IN ('claude_session','claude_code_session')"
                    : "";

                string sql =
                    "SELECT IFNULL(app_type,''), IFNULL(model,''), IFNULL(input_tokens,0), IFNULL(output_tokens,0), " +
                    "IFNULL(cache_read_tokens,0), IFNULL(cache_creation_tokens,0), IFNULL(CAST(total_cost_usd AS REAL),0.0), " +
                    "IFNULL(created_at,0), IFNULL(data_source,'') " +
                    "FROM proxy_request_logs " +
                    "WHERE created_at >= ?1 " +
                    "AND LOWER(IFNULL(app_type,'')) NOT IN ('agy','antigravity','gemini','codex','openai-codex') " +
                    "AND LOWER(IFNULL(data_source,'')) NOT IN ('agy_session','antigravity_session','codex_session')" +
                    claudeFilter;

                IntPtr stmt = IntPtr.Zero;
                byte[] sqlBytes = ToUtf8Z(sql);
                if (sqlite3_prepare_v2(db, sqlBytes, -1, out stmt, IntPtr.Zero) != SQLITE_OK || stmt == IntPtr.Zero)
                {
                    return false;
                }

                try
                {
                    if (sqlite3_bind_int64(stmt, 1, sinceUnixSec) != SQLITE_OK)
                    {
                        return false;
                    }

                    int stepRc;
                    while ((stepRc = sqlite3_step(stmt)) == SQLITE_ROW)
                    {
                        CcSwitchLogRow r = new CcSwitchLogRow();
                        r.AppType = ReadUtf8Column(stmt, 0);
                        r.Model = ReadUtf8Column(stmt, 1);
                        r.InputTokens = sqlite3_column_int64(stmt, 2);
                        r.OutputTokens = sqlite3_column_int64(stmt, 3);
                        r.CacheReadTokens = sqlite3_column_int64(stmt, 4);
                        r.CacheCreationTokens = sqlite3_column_int64(stmt, 5);
                        r.TotalCostUsd = sqlite3_column_double(stmt, 6);
                        r.CreatedAtUnix = sqlite3_column_int64(stmt, 7);
                        r.DataSource = ReadUtf8Column(stmt, 8);
                        rows.Add(r);
                    }

                    // Strictly verify SQLITE_DONE: reject truncated results if SQLITE_BUSY or SQLITE_ERROR occurred mid-scan.
                    if (stepRc != SQLITE_DONE)
                    {
                        rows.Clear();
                        return false;
                    }
                    return true;
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }
            }
            catch
            {
                rows.Clear();
                return false;
            }
            finally
            {
                if (db != IntPtr.Zero)
                {
                    try { sqlite3_close(db); } catch { }
                }
            }
        }

        private static void ExecuteSimplePragma(IntPtr db, string pragmaSql)
        {
            IntPtr stmt = IntPtr.Zero;
            try
            {
                if (sqlite3_prepare_v2(db, ToUtf8Z(pragmaSql), -1, out stmt, IntPtr.Zero) == SQLITE_OK && stmt != IntPtr.Zero)
                {
                    sqlite3_step(stmt);
                }
            }
            catch
            {
            }
            finally
            {
                if (stmt != IntPtr.Zero) sqlite3_finalize(stmt);
            }
        }

        private static byte[] ToUtf8Z(string s)
        {
            byte[] raw = Encoding.UTF8.GetBytes(s);
            byte[] z = new byte[raw.Length + 1];
            Buffer.BlockCopy(raw, 0, z, 0, raw.Length);
            return z;
        }

        private static string ReadUtf8Column(IntPtr stmt, int iCol)
        {
            IntPtr ptr = sqlite3_column_text(stmt, iCol);
            if (ptr == IntPtr.Zero) return "";
            int len = sqlite3_column_bytes(stmt, iCol);
            if (len <= 0) return "";
            byte[] buf = new byte[len];
            Marshal.Copy(ptr, buf, 0, len);
            return Encoding.UTF8.GetString(buf);
        }
    }
}
