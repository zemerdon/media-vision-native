#pragma warning disable SA1117
using System;
using System.Data.SQLite;
using System.Diagnostics;

namespace MediaVision.Common.EnvironmentInfo
{
    public static class SqliteSnapshotProgress
    {
        public static void Copy(SQLiteConnection source, SQLiteConnection destination, Action<long, long, bool> report)
        {
            using var command = source.CreateCommand();
            command.CommandText = "pragma page_size";
            var pageSize = Convert.ToInt64(command.ExecuteScalar());
            command.CommandText = "pragma page_count";
            var total = Convert.ToInt64(command.ExecuteScalar()) * pageSize;
            report(0, total, false);
            var timer = Stopwatch.StartNew();
            source.BackupDatabase(destination, "main", "main", 256,
                (src, srcName, dst, dstName, pages, remaining, pageCount, retry) =>
                {
                    if (timer.ElapsedMilliseconds >= 500 || remaining == 0)
                    {
                        report(Math.Max(0L, (long)(pageCount - remaining)) * pageSize,
                            (long)pageCount * pageSize, retry);
                        timer.Restart();
                    }

                    return true;
                }, 500);

            // The actual destination snapshot can differ from the live source.
            using var completed = destination.CreateCommand();
            completed.CommandText = "pragma page_count";
            total = Convert.ToInt64(completed.ExecuteScalar()) * pageSize;
            report(total, total, false);
        }
    }
}
