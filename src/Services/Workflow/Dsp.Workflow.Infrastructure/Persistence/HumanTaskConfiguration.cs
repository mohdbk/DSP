using Dsp.Platform.Domain.Localization;
using Dsp.Platform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Dsp.Workflow.Domain.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dsp.Workflow.Infrastructure.Persistence;

internal sealed class HumanTaskConfiguration : IEntityTypeConfiguration<HumanTask>
{
    private static readonly ValueComparer<LocalizedText?> TextComparer =
        new((a, b) => Equals(a, b), t => t == null ? 0 : t.GetHashCode(), t => t);

    public void Configure(EntityTypeBuilder<HumanTask> builder)
    {
        builder.ToTable("HumanTasks");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.ReferenceNumber).HasMaxLength(30);
        builder.Property(t => t.Queue).HasMaxLength(100);
        builder.Property(t => t.WorkflowInstanceId).HasMaxLength(100);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.AssigneeId).HasMaxLength(200);
        // Rows written before names became per-language hold plain text: read those as the default-language value.
        builder.Property(t => t.AssigneeName)
            .HasConversion(
                t => t == null ? null : t.ToJson(),
                v => ReadAssigneeName(v))
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(TextComparer);
        builder.Property(t => t.Outcome).HasMaxLength(100);
        builder.Property(t => t.Note).HasMaxLength(4000);
        builder.Property(t => t.CompletedBy).HasMaxLength(200);

        // Multi-language texts as JSON objects { "<language>": "<text>" }: new languages need no schema change.
        builder.Property(t => t.ServiceName)
            .HasConversion(t => t.ToJson(), json => LocalizedText.FromJson(json))
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(TextComparer);
        builder.Property(t => t.ServiceCode).HasMaxLength(50);
        builder.HasIndex(t => t.ServiceCode);
        builder.Property(t => t.ApplicantName)
            .HasConversion(v => v == null ? null : v.ToJson(), v => v == null ? null : LocalizedText.FromJson(v))
            .HasColumnType("nvarchar(max)");
        builder.Property(t => t.SearchText).HasMaxLength(400);
        builder.Property(t => t.Title)
            .HasConversion(t => t.ToJson(), json => LocalizedText.FromJson(json))
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(TextComparer);
        builder.Property(t => t.Instructions)
            .HasConversion(t => t == null ? null : t.ToJson(), json => json == null ? null : LocalizedText.FromJson(json))
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(TextComparer);

        builder.Property<List<TaskOutcome>>("_outcomes").HasColumnName("Outcomes").HasJsonConversion();
        builder.Ignore(t => t.Outcomes);
        builder.Property<List<TaskReason>>("_reasons").HasColumnName("Reasons").HasJsonConversion();
        builder.Ignore(t => t.Reasons);
        builder.Property<List<string>>("_correctionFields").HasColumnName("CorrectionFields").HasJsonConversion();
        builder.Ignore(t => t.CorrectionFields);

        builder.HasIndex(t => new { t.Status, t.Queue, t.CreatedAt });
        builder.HasIndex(t => new { t.AssigneeId, t.Status });
        builder.HasIndex(t => t.ApplicationId);

        builder.Property(t => t.EscalateTo).HasMaxLength(100);
        builder.Property(t => t.EscalatedFrom).HasMaxLength(100);
        builder.HasIndex(t => new { t.Status, t.DueAt });

        builder.Property(t => t.StepId).HasMaxLength(64);
        builder.HasIndex(t => new { t.ApplicationId, t.StepId });
        builder.Ignore(t => t.History);
        builder.OwnsMany<TaskEvent>("_history", e =>
        {
            e.ToTable("HumanTaskEvents");
            e.WithOwner().HasForeignKey("TaskId");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Action).HasMaxLength(30);
            e.Property(x => x.By).HasMaxLength(200);
            e.Property(x => x.To).HasMaxLength(200);
            e.Property(x => x.Note).HasMaxLength(500);
        });
    }

    /// <summary>JSON map → LocalizedText; legacy plain-text names (written before names were per-language) → default-language value.</summary>
    private static LocalizedText? ReadAssigneeName(string? value) =>
        value is null ? null
        : value.TrimStart().StartsWith('{') ? LocalizedText.FromJson(value)
        : LocalizedText.From([new KeyValuePair<string, string>("ar", value)]);
}
