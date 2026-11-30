using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace LoginAppFramework
{
    public sealed class AuditHistoryQuery
    {
        public string SearchText { get; init; }
        public string Action { get; init; }
        public DateTime? Date { get; init; }
        public int Page { get; init; } = 1;
        public int PageSize { get; init; } = 100;
    }

    public sealed class AuditHistoryRow
    {
        public bool IsAssignment { get; init; }
        public int SourceId { get; init; }
        public DateTime Timestamp { get; init; }
        public string Status { get; init; }
        public string ChangedBy { get; init; }

        public int? AssetId { get; init; }
        public string AssetCode { get; init; }
        public string AssetName { get; init; }
        public string SerialNumber { get; init; }
        public string Category { get; init; }
        public string AssignedWorker { get; init; }
        public string Position { get; init; }
        public string Department { get; init; }
        public string Location { get; init; }
        public string Area { get; init; }
        public string ChangeDetails { get; init; }

        public int? AssignmentActionValue { get; init; }
        public string FromWorkerName { get; init; }
        public string ToWorkerName { get; init; }

        [NotMapped]
        public bool CanRestore { get; set; }
    }

    public sealed class AuditHistoryPageData
    {
        public int TotalCount { get; init; }
        public int Page { get; init; }
        public int PageSize { get; init; }
        public IReadOnlyList<AuditHistoryRow> Rows { get; init; }
            = Array.Empty<AuditHistoryRow>();
    }

    public sealed class AuditHistoryPage
    {
        public int TotalCount { get; init; }
        public int Page { get; init; }
        public int PageSize { get; init; }
        public IReadOnlyList<HistoryLogViewModel> Entries { get; init; }
            = Array.Empty<HistoryLogViewModel>();
    }
}
