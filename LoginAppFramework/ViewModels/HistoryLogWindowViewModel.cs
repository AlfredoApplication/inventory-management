using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace LoginAppFramework
{
    public sealed class AuditRestoreBatchResult
    {
        public int SuccessCount { get; init; }
        public int FailureCount { get; init; }
        public IReadOnlyList<string> Failures { get; init; } = Array.Empty<string>();
    }

    public sealed class HistoryLogWindowViewModel : INotifyPropertyChanged
    {
        private const int PageSize = 100;
        private readonly IAuditService _auditService;

        private string _searchText = string.Empty;
        private string _selectedAction;
        private DateTime? _selectedDate;
        private int _currentPage = 1;
        private int _totalPages = 1;
        private int _filteredCount;
        private bool _hasRestorableItems;
        private int _selectedRestoreCount;
        private int _loadGeneration;

        public event PropertyChangedEventHandler PropertyChanged;

        public ObservableCollection<HistoryLogViewModel> PagedEntries { get; } = new();

        public ObservableCollection<string> ActionTypes { get; } = new()
        {
            "Bütün Əməliyyatlar",
            "Təhkimat",
            "Yaradılan",
            "Dəyişdirilən",
            "Silinən"
        };

        public string SearchText
        {
            get => _searchText;
            set
            {
                value ??= string.Empty;
                if (_searchText == value) return;

                _searchText = value;
                OnPropertyChanged();
                QueueFilterReload();
            }
        }

        public string SelectedAction
        {
            get => _selectedAction;
            set
            {
                if (_selectedAction == value) return;

                _selectedAction = value;
                OnPropertyChanged();
                QueueFilterReload();
            }
        }

        public DateTime? SelectedDate
        {
            get => _selectedDate;
            set
            {
                if (_selectedDate == value) return;

                _selectedDate = value;
                OnPropertyChanged();
                QueueFilterReload();
            }
        }

        public int CurrentPage
        {
            get => _currentPage;
            private set
            {
                if (_currentPage == value) return;

                _currentPage = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PageInfo));
                OnPropertyChanged(nameof(CanGoPrevious));
                OnPropertyChanged(nameof(CanGoNext));
            }
        }

        public int TotalPages
        {
            get => _totalPages;
            private set
            {
                if (_totalPages == value) return;

                _totalPages = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PageInfo));
                OnPropertyChanged(nameof(CanGoPrevious));
                OnPropertyChanged(nameof(CanGoNext));
            }
        }

        public int FilteredCount => _filteredCount;
        public bool HasResults => FilteredCount > 0;
        public string CountText => $"{FilteredCount} qeyd";
        public string PageInfo =>
            $"Səhifə {CurrentPage} / {TotalPages} ({FilteredCount} qeyd)";
        public bool CanGoPrevious => CurrentPage > 1;
        public bool CanGoNext => CurrentPage < TotalPages;

        public bool HasRestorableItems
        {
            get => _hasRestorableItems;
            private set
            {
                if (_hasRestorableItems == value) return;
                _hasRestorableItems = value;
                OnPropertyChanged();
            }
        }

        public int SelectedRestoreCount
        {
            get => _selectedRestoreCount;
            private set
            {
                if (_selectedRestoreCount == value) return;
                _selectedRestoreCount = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SelectedRestoreCountText));
                OnPropertyChanged(nameof(CanRestoreSelected));
            }
        }

        public string SelectedRestoreCountText =>
            $"{SelectedRestoreCount} seçilib";

        public bool CanRestoreSelected =>
            SelectedRestoreCount > 0;

        public HistoryLogWindowViewModel(
            IAuditService auditService = null)
        {
            _auditService =
                auditService ?? AppServices.Audit;

            _selectedAction = ActionTypes[0];
        }

        public Task LoadAsync()
            => LoadPageAsync(
                resetPage: true,
                incrementGeneration: true);

        public async Task ClearFiltersAsync()
        {
            _searchText = string.Empty;
            _selectedAction = ActionTypes[0];
            _selectedDate = null;

            OnPropertyChanged(nameof(SearchText));
            OnPropertyChanged(nameof(SelectedAction));
            OnPropertyChanged(nameof(SelectedDate));

            await LoadPageAsync(
                resetPage: true,
                incrementGeneration: true);
        }

        public Task GoToPreviousPageAsync()
            => CanGoPrevious
                ? GoToPageAsync(CurrentPage - 1)
                : Task.CompletedTask;

        public Task GoToNextPageAsync()
            => CanGoNext
                ? GoToPageAsync(CurrentPage + 1)
                : Task.CompletedTask;

        public Task GoToPageAsync(int page)
        {
            if (page < 1 ||
                page > TotalPages ||
                page == CurrentPage)
            {
                return Task.CompletedTask;
            }

            CurrentPage = page;

            return LoadPageAsync(
                resetPage: false,
                incrementGeneration: true);
        }

        public void SelectAllRestorable(bool selected)
        {
            foreach (var item in PagedEntries.Where(v => v.CanRestore))
                item.IsSelected = selected;

            UpdateRestoreState();
        }

        public IReadOnlyList<HistoryLogViewModel>
            GetSelectedRestoreEntries()
            => PagedEntries
                .Where(v =>
                    v.CanRestore &&
                    v.IsSelected &&
                    v.Log != null)
                .ToList();

        public async Task<AuditRestoreBatchResult>
            RestoreSelectedAsync()
        {
            var selected =
                GetSelectedRestoreEntries();

            if (selected.Count == 0)
                return new AuditRestoreBatchResult();

            var result = await Task.Run(() =>
            {
                int success = 0;
                var failures = new List<string>();

                foreach (var item in selected)
                {
                    try
                    {
                        var restore =
                            _auditService.RestoreDeletedAsset(
                                item.Log);

                        if (restore.Success)
                            success++;
                        else
                            failures.Add(restore.Message);
                    }
                    catch (Exception ex)
                    {
                        failures.Add(
                            $"{item.Log.VesaitinKodu}: {ex.Message}");
                    }
                }

                return new AuditRestoreBatchResult
                {
                    SuccessCount = success,
                    FailureCount = failures.Count,
                    Failures = failures
                };
            });

            await LoadPageAsync(
                resetPage: false,
                incrementGeneration: true);

            return result;
        }

        private async void QueueFilterReload()
        {
            int generation =
                Interlocked.Increment(ref _loadGeneration);

            try
            {
                await Task.Delay(75);

                if (generation !=
                    Volatile.Read(ref _loadGeneration))
                {
                    return;
                }

                await LoadPageAsync(
                    resetPage: true,
                    incrementGeneration: false,
                    expectedGeneration: generation);
            }
            catch (Exception ex)
            {
                DiagnosticService.Log(
                    "History",
                    "Audit history filter reload failed.",
                    ex);
            }
        }

        private async Task LoadPageAsync(
            bool resetPage,
            bool incrementGeneration,
            int? expectedGeneration = null)
        {
            int generation = expectedGeneration ??
                (incrementGeneration
                    ? Interlocked.Increment(ref _loadGeneration)
                    : Volatile.Read(ref _loadGeneration));

            if (resetPage)
                CurrentPage = 1;

            var query = new AuditHistoryQuery
            {
                SearchText = SearchText,
                Action = SelectedAction,
                Date = SelectedDate,
                Page = CurrentPage,
                PageSize = PageSize
            };

            var page =
                await _auditService.GetHistoryPageAsync(query);

            if (generation !=
                Volatile.Read(ref _loadGeneration))
            {
                return;
            }

            ReplacePage(page);
        }

        private void ReplacePage(
            AuditHistoryPage page)
        {
            foreach (var item in PagedEntries)
                item.PropertyChanged -=
                    HistoryItem_PropertyChanged;

            PagedEntries.Clear();

            foreach (var item in page.Entries)
            {
                item.PropertyChanged +=
                    HistoryItem_PropertyChanged;

                PagedEntries.Add(item);
            }

            _filteredCount = page.TotalCount;

            int totalPages = Math.Max(
                1,
                (int)Math.Ceiling(
                    (double)page.TotalCount /
                    Math.Max(1, page.PageSize)));

            CurrentPage = Math.Max(1, page.Page);
            TotalPages = totalPages;

            OnPropertyChanged(nameof(FilteredCount));
            OnPropertyChanged(nameof(HasResults));
            OnPropertyChanged(nameof(CountText));
            OnPropertyChanged(nameof(PageInfo));
            OnPropertyChanged(nameof(CanGoPrevious));
            OnPropertyChanged(nameof(CanGoNext));

            UpdateRestoreState();
        }

        private void HistoryItem_PropertyChanged(
            object sender,
            PropertyChangedEventArgs e)
        {
            if (e.PropertyName ==
                nameof(HistoryLogViewModel.IsSelected))
            {
                UpdateRestoreState();
            }
        }

        private void UpdateRestoreState()
        {
            HasRestorableItems =
                PagedEntries.Any(v => v.CanRestore);

            SelectedRestoreCount =
                PagedEntries.Count(v =>
                    v.CanRestore &&
                    v.IsSelected);
        }

        private void OnPropertyChanged(
            [CallerMemberName] string propertyName = null)
            => PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
    }
}
