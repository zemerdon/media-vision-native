using FluentMigrator;
using MediaVision.Core.Datastore.Migration.Framework;

namespace MediaVision.Core.Datastore.Migration
{
    [Migration(276)]
    public class add_library_optimizer_queues : MediaVisionMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Create.TableForModel("SeriesLibraryOptimizerJobs")
                .WithColumn("Manager").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("ProfileId").AsInt32().NotNullable()
                .WithColumn("LocalMediaId").AsInt32().NotNullable()
                .WithColumn("State").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("OriginalFingerprint").AsString().Nullable()
                .WithColumn("CandidateFingerprint").AsString().Nullable()
                .WithColumn("Reason").AsString().Nullable()
                .WithColumn("CreatedAtUtc").AsDateTime().Nullable();

            Create.TableForModel("MovieLibraryOptimizerJobs")
                .WithColumn("Manager").AsInt32().NotNullable().WithDefaultValue(1)
                .WithColumn("ProfileId").AsInt32().NotNullable()
                .WithColumn("LocalMediaId").AsInt32().NotNullable()
                .WithColumn("State").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("OriginalFingerprint").AsString().Nullable()
                .WithColumn("CandidateFingerprint").AsString().Nullable()
                .WithColumn("Reason").AsString().Nullable()
                .WithColumn("CreatedAtUtc").AsDateTime().Nullable();

            Create.TableForModel("SeriesLibraryOptimizerExceptions")
                .WithColumn("Manager").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("JobId").AsInt32().NotNullable()
                .WithColumn("ProfileId").AsInt32().NotNullable()
                .WithColumn("LocalMediaId").AsInt32().NotNullable()
                .WithColumn("Disposition").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("Reason").AsString().NotNullable()
                .WithColumn("CreatedAtUtc").AsDateTime().Nullable();

            Create.TableForModel("MovieLibraryOptimizerExceptions")
                .WithColumn("Manager").AsInt32().NotNullable().WithDefaultValue(1)
                .WithColumn("JobId").AsInt32().NotNullable()
                .WithColumn("ProfileId").AsInt32().NotNullable()
                .WithColumn("LocalMediaId").AsInt32().NotNullable()
                .WithColumn("Disposition").AsInt32().NotNullable().WithDefaultValue(0)
                .WithColumn("Reason").AsString().NotNullable()
                .WithColumn("CreatedAtUtc").AsDateTime().Nullable();
        }
    }
}
