using System;
using System.Collections.Generic;
using Dapper;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Messaging.Commands
{
    public interface ICommandRepository : IBasicRepository<CommandModel>
    {
        void Trim();
        void OrphanStarted();
        int ClearOptimizationHistory(string name);
        List<CommandModel> Queued();
        void Start(CommandModel command);
        void End(CommandModel command);
    }

    public class CommandRepository : BasicRepository<CommandModel>, ICommandRepository
    {
        public CommandRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public void Trim()
        {
            // Keep a bounded server-side history of Optimize sessions so the
            // dedicated Library Optimize pages still work after a restart.
            // Ordinary background command records retain the 1-day policy.
            var ordinaryCutoff = DateTime.UtcNow.AddDays(-1);
            var optimizeCutoff = DateTime.UtcNow.AddDays(-30);

            Delete(c => c.EndedAt < ordinaryCutoff &&
                        c.Name != "OptimizeMovie" &&
                        c.Name != "OptimizeSeries");
            Delete(c => c.EndedAt < optimizeCutoff &&
                        (c.Name == "OptimizeMovie" || c.Name == "OptimizeSeries"));
        }

        // Never delete normal command history or an in-flight/queued
        // optimization. The SQL is scoped to ONE manager command name.
        public int ClearOptimizationHistory(string name)
        {
            if (name != "OptimizeMovie" && name != "OptimizeSeries")
            {
                throw new ArgumentException("Invalid optimization command", nameof(name));
            }

            using (var connection = _database.OpenConnection())
            using (var transaction = connection.BeginTransaction())
            {
                var busy = connection.ExecuteScalar<int>(
                    @"SELECT COUNT(*) FROM ""Commands""
                      WHERE ""Name"" = @Name AND ""Status"" IN (@Started, @Queued)",
                    new
                    {
                        Name = name,
                        Started = (int)CommandStatus.Started,
                        Queued = (int)CommandStatus.Queued
                    },
                    transaction);
                if (busy > 0)
                {
                    throw new InvalidOperationException(
                        "Cannot clear optimization history while a run is active.");
                }

                var removed = connection.Execute(
                    @"DELETE FROM ""Commands""
                      WHERE ""Name"" = @Name",
                    new { Name = name },
                    transaction);
                transaction.Commit();
                return removed;
            }
        }

        public void OrphanStarted()
        {
            var sql = @"UPDATE ""Commands"" SET ""Status"" = @Orphaned, ""EndedAt"" = @Ended WHERE ""Status"" = @Started";
            var args = new
                {
                    Orphaned = (int)CommandStatus.Orphaned,
                    Started = (int)CommandStatus.Started,
                    Ended = DateTime.UtcNow
                };

            using (var conn = _database.OpenConnection())
            {
                conn.Execute(sql, args);
            }
        }

        public List<CommandModel> Queued()
        {
            return Query(x => x.Status == CommandStatus.Queued);
        }

        public void Start(CommandModel command)
        {
            SetFields(command, c => c.StartedAt, c => c.Status);
        }

        public void End(CommandModel command)
        {
            SetFields(command, c => c.EndedAt, c => c.Status, c => c.Duration, c => c.Exception);
        }
    }
}
