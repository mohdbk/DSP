using Dsp.Platform.Infrastructure.Persistence;
using Dsp.Applications.Domain.Applications;
using Dsp.Platform.Domain.Localization;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dsp.Applications.Infrastructure.Persistence;

internal sealed class ServiceApplicationConfiguration : IEntityTypeConfiguration<ServiceApplication>
{
    private static readonly ValueComparer<LocalizedText> Comparer =
        new((a, b) => Equals(a, b), v => v.GetHashCode(), v => LocalizedText.FromJson(v.ToJson()));

    public void Configure(EntityTypeBuilder<ServiceApplication> builder)
    {
        builder.ToTable("Applications", t => t.HasCheckConstraint("CK_Applications_DataIsJson", "ISJSON([Data]) = 1"));
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        // ---- Projection columns (queues, filters, dashboards) ----
        builder.Property(a => a.ReferenceNumber).HasMaxLength(30);
        builder.HasIndex(a => a.ReferenceNumber).IsUnique();
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(a => a.PaymentStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.WorkflowInstanceId).HasMaxLength(100);
        builder.Property(a => a.LastNote).HasMaxLength(2000);
        builder.Property<List<StatusReason>>("_lastReasons").HasColumnName("LastReasons").HasJsonConversion();
        builder.Ignore(a => a.LastReasons);
        builder.Property(a => a.StatusLabel).HasJsonConversion();
        builder.Property<List<string>>("_correctionFields").HasColumnName("CorrectionFields").HasJsonConversion();
        builder.Ignore(a => a.CorrectionFields);
        builder.HasIndex(a => new { a.Status, a.SubmittedAt });

        // ---- The JSON document ----
        builder.Property(a => a.Data).HasColumnType("nvarchar(max)");

        builder.OwnsOne(a => a.Applicant, applicant =>
        {
            applicant.Property(p => p.UserId).HasColumnName("ApplicantId").HasMaxLength(200);
            applicant.Property(p => p.Name).HasColumnName("ApplicantName").HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v), Comparer).HasColumnType("nvarchar(max)");
            applicant.Property(p => p.EmiratesId).HasColumnName("ApplicantEmiratesId").HasMaxLength(20);
            applicant.Property(p => p.Email).HasColumnName("ApplicantEmail").HasMaxLength(320);
            applicant.HasIndex(p => p.UserId);
        });

        builder.OwnsOne(a => a.OnBehalfOf, org =>
        {
            org.Property(o => o.OrganizationId).HasColumnName("OrganizationId");
            org.Property(o => o.Version).HasColumnName("OrganizationVersion");
            org.Property(o => o.Name).HasColumnName("OrganizationName").HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v), Comparer).HasColumnType("nvarchar(max)");
            org.HasIndex(o => o.OrganizationId);
        });

        builder.OwnsOne(a => a.SubjectItem, item =>
        {
            item.Property(i => i.ItemId).HasColumnName("SubjectItemId");
            item.Property(i => i.Number).HasColumnName("SubjectItemNumber").HasMaxLength(40);
            item.Property(i => i.TypeCode).HasColumnName("SubjectItemType").HasMaxLength(64);
            item.HasIndex(i => i.ItemId);
        });

        builder.OwnsOne(a => a.Service, service =>
        {
            service.Property(s => s.ServiceId).HasColumnName("ServiceId");
            service.Property(s => s.Version).HasColumnName("ServiceVersion");
            service.Property(s => s.Code).HasColumnName("ServiceCode").HasMaxLength(50);
            service.Property(s => s.Name).HasColumnName("ServiceName").HasConversion(v => v.ToJson(), v => LocalizedText.FromJson(v), Comparer).HasColumnType("nvarchar(max)");
            service.Property(s => s.Fee).HasColumnName("Fee");
            service.Property(s => s.Currency).HasColumnName("Currency").HasMaxLength(3);
            service.Property(s => s.IsActive).HasColumnName("ServiceWasActive");
            service.Property(s => s.WorkflowDefinitionId).HasColumnName("WorkflowDefinitionId").HasMaxLength(100);
            service.Property(s => s.FormSchemaJson).HasColumnName("FormSchema").HasColumnType("nvarchar(max)");
            service.Property(s => s.UiSchemaJson).HasColumnName("UiSchema").HasColumnType("nvarchar(max)");
            service.Property(s => s.DocumentGroupsJson).HasColumnName("DocumentGroups").HasColumnType("nvarchar(max)");
            service.Property(s => s.RegistersEntities).HasColumnName("RegistersEntities");
            service.Property(s => s.RulesJson).HasColumnName("SubmissionRules").HasColumnType("nvarchar(max)").HasDefaultValue("[]");
            service.HasIndex(s => s.ServiceId);
        });

        builder.OwnsMany<StatusChange>("_history", history =>
        {
            history.ToTable("ApplicationStatusHistory");
            history.WithOwner().HasForeignKey("ApplicationId");
            history.Property<int>("Id");
            history.HasKey("Id");
            history.Property(h => h.Status).HasConversion<string>().HasMaxLength(30);
            history.Property(h => h.ChangedBy).HasMaxLength(200);
            history.Property(h => h.Note).HasMaxLength(2000);
            history.Property(h => h.Reasons).HasJsonConversion();
            history.Property(h => h.Label).HasJsonConversion();
        });

        builder.OwnsMany<DataRevision>("_revisions", revision =>
        {
            revision.ToTable("ApplicationDataRevisions");
            revision.WithOwner().HasForeignKey("ApplicationId");
            revision.HasKey("ApplicationId", nameof(DataRevision.Revision));
            revision.Property(r => r.Revision).ValueGeneratedNever();
            revision.Property(r => r.Data).HasColumnType("nvarchar(max)");
            revision.Property(r => r.By).HasMaxLength(200);
        });

        // Derived search index: every leaf value of the data, normalised.
        builder.OwnsMany<SearchEntry>("_searchEntries", entry =>
        {
            entry.ToTable("ApplicationSearchIndex");
            entry.WithOwner().HasForeignKey("ApplicationId");
            entry.Property<long>("Id");
            entry.HasKey("Id");
            entry.Property(e => e.Path).HasMaxLength(200);
            entry.Property(e => e.Value).HasMaxLength(SearchIndex.MaxValueLength);
            entry.Property(e => e.Number).HasPrecision(28, 8);
            entry.HasIndex(e => new { e.Path, e.Value });
            entry.HasIndex(e => e.Value);
        });

        builder.Ignore(a => a.History);
        builder.Ignore(a => a.Revisions);
        builder.Ignore(a => a.SearchEntries);
        builder.Ignore(a => a.ActionRequired);
        builder.Ignore(a => a.IsClosed);
    }
}
