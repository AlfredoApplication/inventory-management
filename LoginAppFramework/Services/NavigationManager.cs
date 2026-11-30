using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace LoginAppFramework
{
    public static class NavigationManager
    {
        private static readonly Dictionary<Type, Window> _pageCache = new();

        private static Window _currentWindow;
        private static bool _isShuttingDown;

        private static bool IsCachedPage(Window window)
            => window is ShellWindow
                or DashboardWindow
                or AssetWindow
                or WorkerListWindow
                or HistoryLogWindow
                or LifecycleReportWindow;

        private static async Task<T> NavigateAsync<T>(
            Window callingWindow = null,
            Func<T> factory = null)
            where T : Window, new()
        {
            Window previousWindow =
                callingWindow ??
                _currentWindow ??
                Application.Current.Windows
                    .OfType<Window>()
                    .FirstOrDefault(window => window.IsActive);

            if (previousWindow is T currentTarget)
            {
                _currentWindow = currentTarget;

                if (!currentTarget.IsVisible)
                    currentTarget.Show();

                currentTarget.Activate();

                if (currentTarget.IsLoaded)
                    await RefreshCachedPageAsync(currentTarget);

                return currentTarget;
            }

            if (!_pageCache.TryGetValue(typeof(T), out Window cachedWindow))
            {
                var next = factory != null ? factory() : new T();
                RegisterCachedPage(next);
                cachedWindow = next;
            }

            var nextWindow = (T)cachedWindow;
            bool firstShow = !nextWindow.IsLoaded;

            TaskCompletionSource<bool> loadedTcs = null;
            if (firstShow)
            {
                loadedTcs = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

                RoutedEventHandler loadedHandler = null;
                loadedHandler = (_, _) =>
                {
                    nextWindow.Loaded -= loadedHandler;
                    loadedTcs.TrySetResult(true);
                };

                nextWindow.Loaded += loadedHandler;
            }

            if (!nextWindow.IsVisible)
                nextWindow.Show();

            _currentWindow = nextWindow;

            if (Application.Current.MainWindow == null ||
                ReferenceEquals(Application.Current.MainWindow, previousWindow))
            {
                Application.Current.MainWindow = nextWindow;
            }

            nextWindow.Activate();

            if (previousWindow != null &&
                !ReferenceEquals(previousWindow, nextWindow))
            {
                if (IsCachedPage(previousWindow))
                    previousWindow.Hide();
                else
                    previousWindow.Close();
            }

            // Give WPF one render pass so the target page becomes visible
            // before any refresh work starts.
            await nextWindow.Dispatcher.InvokeAsync(
                () => { },
                DispatcherPriority.ContextIdle);

            if (loadedTcs != null)
                await loadedTcs.Task;
            else
                await RefreshCachedPageAsync(nextWindow);

            return nextWindow;
        }

        private static async Task RefreshCachedPageAsync(Window window)
        {
            if (window is not INavigationRefreshable refreshable)
                return;

            try
            {
                await refreshable.RefreshForNavigationAsync();
            }
            catch (Exception ex)
            {
                DialogService.Error(
                    window,
                    "Yeniləmə Xətası",
                    $"Səhifə məlumatları yenilənərkən xəta baş verdi:\n\n{ex.Message}");
            }
        }

        private static void RegisterCachedPage(Window window)
        {
            _pageCache[window.GetType()] = window;

            window.Closed += (_, _) =>
            {
                _pageCache.Remove(window.GetType());

                if (ReferenceEquals(_currentWindow, window))
                    _currentWindow = null;

                if (!_isShuttingDown &&
                    !Application.Current.Windows
                        .OfType<Window>()
                        .Any(other =>
                            other.IsVisible &&
                            !ReferenceEquals(other, window)))
                {
                    Application.Current.Shutdown();
                }
            };
        }

        public static void GoToReportsWindow(Window owner = null)
        {
            var reportsWindow = new ReportsWindow
            {
                Owner =
                    owner ??
                    _currentWindow ??
                    Application.Current.MainWindow
            };

            reportsWindow.ShowDialog();
        }

        public static async Task GoToDashboard(
            Window callingWindow = null)
            => await NavigateAsync<ShellWindow>(callingWindow);

        public static async Task GoToAssetWindow(
            Window callingWindow = null)
            => await NavigateAsync<AssetWindow>(callingWindow);

        public static async Task GoToAssetWindow(
            Window callingWindow,
            int assetId)
        {
            var window = await NavigateAsync<AssetWindow>(
                callingWindow,
                () => new AssetWindow(assetId));

            window.NavigateToAsset(assetId);
        }

        public static async Task GoToWorkerListWindow(
            Window callingWindow = null)
            => await NavigateAsync<WorkerListWindow>(callingWindow);

        public static async Task GoToWorkerListWindow(
            Window callingWindow,
            int workerId)
        {
            var window = await NavigateAsync<WorkerListWindow>(callingWindow);
            window.NavigateToWorker(workerId);
        }

        public static async Task GoToRecycleBin(
            Window owner = null)
        {
            Window resolvedOwner =
                owner ??
                _currentWindow ??
                Application.Current.MainWindow;

            var recycleWindow = new RecycleBinWindow
            {
                Owner = resolvedOwner
            };

            recycleWindow.ShowDialog();

            if (resolvedOwner is INavigationRefreshable refreshable &&
                resolvedOwner.IsLoaded)
            {
                await refreshable.RefreshForNavigationAsync();
            }
        }

        public static void GoToNotificationCenter(
            Window owner = null)
        {
            var notificationWindow = new NotificationCenterWindow
            {
                Owner =
                    owner ??
                    _currentWindow ??
                    Application.Current.MainWindow
            };

            notificationWindow.ShowDialog();
        }

        public static void GoToGlobalSearch(Window owner = null)
        {
            var searchWindow = new GlobalSearchWindow
            {
                Owner =
                    owner ??
                    _currentWindow ??
                    Application.Current.MainWindow
            };

            searchWindow.ShowDialog();
        }

        public static async Task GoToHistoryLogWindow(
            Window callingWindow = null)
            => await NavigateAsync<HistoryLogWindow>(callingWindow);

        public static async Task GoToLifecycleReportWindow(
            Window callingWindow = null)
            => await NavigateAsync<LifecycleReportWindow>(callingWindow);

        public static void SwitchUser()
        {
            ConnectionHealthService.StopMonitoring();
            ConnectionHealthService.ResetHrState();
            SessionManager.Logout();

            var loginWindow = new MainWindow();
            Application.Current.MainWindow = loginWindow;

            _isShuttingDown = true;
            try
            {
                loginWindow.Show();

                var windowsToClose = Application.Current.Windows
                    .OfType<Window>()
                    .Where(window => !ReferenceEquals(window, loginWindow))
                    .ToList();

                foreach (var window in windowsToClose)
                    window.Close();

                _pageCache.Clear();
                _currentWindow = loginWindow;
            }
            finally
            {
                _isShuttingDown = false;
            }

            loginWindow.Activate();
        }

        public static void ExitApplication()
        {
            _isShuttingDown = true;
            ConnectionHealthService.StopMonitoring();
            SessionManager.Logout();
            Application.Current.Shutdown();
        }

        public static void RestartApplication()
        {
            _isShuttingDown = true;
            ConnectionHealthService.StopMonitoring();
            SessionManager.Logout();

            Process.Start(
                new ProcessStartInfo
                {
                    FileName =
                        Environment.ProcessPath ??
                        Application.ResourceAssembly.Location,
                    UseShellExecute = true
                });

            Application.Current.Shutdown();
        }
    }
}
