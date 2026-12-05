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

    // Zero-dependency read-only SQLite reader using Windows built-in winsqlite3.dll.
    // Reads ONLY aggregate/usage metrics from proxy_request_logs; never touches provider/auth tables.
    public static class WinSqliteReader
    {
        private const int SQLITE_OK = 0;
        private const int SQLITE_ROW = 100;
        private const int SQLITE_OPEN_READONLY = 0x00000001;

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_open_v2(byte[] filenameUtf8, out IntPtr ppDb, int flags, IntPtr zVfs);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_busy_timeout(IntPtr db, int ms);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_prepare_v2(IntPtr db, byte[] zSqlUtf8, int nByte, out IntPtr ppStmt, IntPtr pzTail);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_bind_int64(IntPtr stmt, int index, long value);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_step(IntPtr stmt);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr sqlite3_column_text(IntPtr stmt, int iCol);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern long sqlite3_column_int64(IntPtr stmt, int iCol);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern double sqlite3_column_double(IntPtr stmt, int iCol);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_finalize(IntPtr stmt);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_close(IntPtr db);

        public static List<CcSwitchLogRow> ReadCcSwitchExtraLogs(long sinceUnixSec, bool skipClaudeApp)
        {
            List<CcSwitchLogRow> rows = new List<CcSwitchLogRow>();
            try
            {
                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string dbPath = Path.Combine(userProfile, @".cc-switch\cc-switch.db");
                if (!File.Exists(dbPath)) return rows;

                IntPtr db = IntPtr.Zero;
                byte[] pathBytes = ToUtf8Z(dbPath);
                int rc = sqlite3_open_v2(pathBytes, out db, SQLITE_OPEN_READONLY, IntPtr.Zero);
                if (rc != SQLITE_OK || db == IntPtr.Zero)
                {
                    if (db != IntPtr.Zero) sqlite3_close(db);
                    return rows;
                }

                try
                {
                    sqlite3_busy_timeout(db, 1500);
                    // Exclude agy & codex (already read natively from their JSONL logs to avoid double-counting)
                    string sql = skipClaudeApp
                        ? "SELECT IFNULL(app_type,''), IFNULL(model,''), IFNULL(input_tokens,0), IFNULL(output_tokens,0), IFNULL(cache_read_tokens,0), IFNULL(cache_creation_tokens,0), IFNULL(CAST(total_cost_usd AS REAL),0.0), IFNULL(created_at,0), IFNULL(data_source,'') FROM proxy_request_logs WHERE created_at >= ?1 AND LOWER(IFNULL(app_type,'')) NOT IN ('agy','codex','claude') AND LOWER(IFNULL(data_source,'')) NOT IN ('agy_session','codex_session')"
                        : "SELECT IFNULL(app_type,''), IFNULL(model,''), IFNULL(input_tokens,0), IFNULL(output_tokens,0), IFNULL(cache_read_tokens,0), IFNULL(cache_creation_tokens,0), IFNULL(CAST(total_cost_usd AS REAL),0.0), IFNULL(created_at,0), IFNULL(data_source,'') FROM proxy_request_logs WHERE created_at >= ?1 AND LOWER(IFNULL(app_type,'')) NOT IN ('agy','codex') AND LOWER(IFNULL(data_source,'')) NOT IN ('agy_session','codex_session')";

                    IntPtr stmt = IntPtr.Zero;
                    byte[] sqlBytes = ToUtf8Z(sql);
                    if (sqlite3_prepare_v2(db, sqlBytes, -1, out stmt, IntPtr.Zero) == SQLITE_OK && stmt != IntPtr.Zero)
                    {
                        try
                        {
                            sqlite3_bind_int64(stmt, 1, sinceUnixSec);
                            while (sqlite3_step(stmt) == SQLITE_ROW)
                            {
                                CcSwitchLogRow r = new CcSwitchLogRow();
                                r.AppType = ReadUtf8(sqlite3_column_text(stmt, 0));
                                r.Model = ReadUtf8(sqlite3_column_text(stmt, 1));
                                r.InputTokens = sqlite3_column_int64(stmt, 2);
                                r.OutputTokens = sqlite3_column_int64(stmt, 3);
                                r.CacheReadTokens = sqlite3_column_int64(stmt, 4);
                                r.CacheCreationTokens = sqlite3_column_int64(stmt, 5);
                                r.TotalCostUsd = sqlite3_column_double(stmt, 6);
                                r.CreatedAtUnix = sqlite3_column_int64(stmt, 7);
                                r.DataSource = ReadUtf8(sqlite3_column_text(stmt, 8));
                                rows.Add(r);
                            }
                        }
                        finally
                        {
                            sqlite3_finalize(stmt);
                        }
                    }
                }
                finally
                {
                    sqlite3_close(db);
                }
            }
            catch
            {
            }
            return rows;
        }

        private static byte[] ToUtf8Z(string s)
        {
            byte[] raw = Encoding.UTF8.GetBytes(s);
            byte[] z = new byte[raw.Length + 1];
            Buffer.BlockCopy(raw, 0, z, 0, raw.Length);
            return z;
        }

        private static string ReadUtf8(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero) return "";
            int len = 0;
            while (Marshal.ReadByte(ptr, len) != 0) len++;
            if (len == 0) return "";
            byte[] buf = new byte[len];
            Marshal.Copy(ptr, buf, 0, len);
            return Encoding.UTF8.GetString(buf);
        }
    }
}
