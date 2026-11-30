using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace LoginAppFramework
{
    public interface IAuditService
    {
        List<AssetLog> GetAssetLogs();
        List<AssignmentHistoryEntry> GetAssignmentHistory();
        HashSet<string> GetCurrentAssetCodes();
        Task<AuditHistoryPage> GetHistoryPageAsync(AuditHistoryQuery query);
        AuditRestoreResult RestoreDeletedAsset(AssetLog log);
    }

    public sealed class AuditService : IAuditService
    {
        private readonly IAuthorizationService _authorization;

        public AuditService(IAuthorizationService authorization = null)
        {
            _authorization = authorization ?? AppServices.Authorization;
        }
        public List<AssetLog> GetAssetLogs() => DataAccess.GetAssetLogs();

        public List<AssignmentHistoryEntry> GetAssignmentHistory()
            => DataAccess.GetAssignmentHistoryEntries();

        public HashSet<string> GetCurrentAssetCodes()
            => DataAccess.GetExistingAssetCodes();

        public async Task<AuditHistoryPage> GetHistoryPageAsync(
            AuditHistoryQuery query)
        {
            var page =
                await DataAccess.GetAuditHistoryPageAsync(query);

            var entries = page.Rows
                .Select(ToViewModel)
                .ToList();

            return new AuditHistoryPage
            {
                TotalCount = page.TotalCount,
                Page = page.Page,
                PageSize = page.PageSize,
                Entries = entries
            };
        }

        private static HistoryLogViewModel ToViewModel(
            AuditHistoryRow row)
        {
            if (row.IsAssignment)
            {
                var assignment = new AssignmentHistoryEntry
                {
                    Id = row.SourceId,
                    AssetId = row.AssetId ?? 0,
                    Action = (AssignmentAction)
                        row.AssignmentActionValue.GetValueOrDefault(),
                    FromWorkerName = row.FromWorkerName,
                    ToWorkerName = row.ToWorkerName,
                    ChangedBy = row.ChangedBy,
                    ChangeDate = row.Timestamp,
                    Asset = new Asset
                    {
                        Id = row.AssetId ?? 0,
                        VesaitinKodu = row.AssetCode,
                        VesaitinAdi = row.AssetName
                    }
                };

                return new HistoryLogViewModel(
                    assignment,
                    row.AssetName ?? row.AssetCode ?? "Vəsait");
            }

            var log = new AssetLog
            {
                Id = row.SourceId,
                VesaitinKodu = row.AssetCode,
                VesaitinAdi = row.AssetName,
                ITAvadanliqlarininSeriyaNomresi = row.SerialNumber,
                Kateqoriya = row.Category,
                TehkimOlunanEmekdas = row.AssignedWorker,
                Vezifesi = row.Position,
                BolmeShobeDepartment = row.Department,
                YerleshmeYeri = row.Location,
                Erazi = row.Area,
                status = row.Status,
                ChangeDate = row.Timestamp,
                ChangeDetails = row.ChangeDetails,
                ChangedBy = row.ChangedBy
            };

            return new HistoryLogViewModel(
                log,
                row.CanRestore);
        }

        public AuditRestoreResult RestoreDeletedAsset(AssetLog log)
        {
            _authorization.RequireEdit();

            if (log == null)
                return AuditRestoreResult.Fail("Audit qeydi tapılmadı.");

            if (!string.Equals(log.status, "Silinən", StringComparison.OrdinalIgnoreCase))
                return AuditRestoreResult.Fail("Yalnız silinmiş vəsait audit qeydi bərpa edilə bilər.");

            var snapshot = AssetAuditSnapshot.FromDeletedLog(log);
            var asset = snapshot.Asset;

            if (string.IsNullOrWhiteSpace(asset.VesaitinKodu))
                return AuditRestoreResult.Fail("Audit snapshot-da vəsait kodu yoxdur.");

            if (DataAccess.AssetCodeExists(asset.VesaitinKodu))
                return AuditRestoreResult.Fail($"'{asset.VesaitinKodu}' kodlu vəsait artıq mövcuddur.");

            Worker worker = null;
            var workers = AppData.GetWorkers();

            if (snapshot.WorkerId.HasValue)
                worker = workers.FirstOrDefault(w => w.Id == snapshot.WorkerId.Value);

            if (worker == null && !string.IsNullOrWhiteSpace(snapshot.WorkerName))
            {
                worker = workers.FirstOrDefault(w =>
                    string.Equals(
                        w.per_adiper_soyadi,
                        snapshot.WorkerName,
                        StringComparison.OrdinalIgnoreCase));
            }

            string originalStatus = asset.Status;

            if (worker != null)
            {
                asset.AssignWorker(worker);
                if (!string.IsNullOrWhiteSpace(originalStatus))
                    asset.Status = originalStatus;

                asset.History.Add(new AssignmentHistoryEntry
                {
                    Action = AssignmentAction.Assigned,
                    FromWorkerName = "Audit bərpası",
                    ToWorkerName = worker.per_adiper_soyadi,
                    ChangedBy = SessionManager.CurrentUser?.FullName ?? "Sistem",
                    ChangeDate = DateTime.Now
                });
            }
            else
            {
                asset.ClearWorkerAssignment();
                if (!string.IsNullOrWhiteSpace(originalStatus) &&
                    !string.Equals(originalStatus, "İstifadədədir", StringComparison.OrdinalIgnoreCase))
                {
                    asset.Status = originalStatus;
                }
            }

            if (string.IsNullOrWhiteSpace(asset.Status))
                asset.Status = worker != null ? "İstifadədədir" : "Anbarda";

            int restoredId = DataAccess.RestoreDeletedAsset(
                asset,
                SessionManager.CurrentUser?.FullName ?? "Sistem");

            AppData.RefreshAssets(new[] { restoredId });

            return AuditRestoreResult.Ok(
                restoredId,
                $"{asset.VesaitinAdi ?? asset.VesaitinKodu} tam audit snapshot-dan bərpa edildi.");
        }
    }
}
