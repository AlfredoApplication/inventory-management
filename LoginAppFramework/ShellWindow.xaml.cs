using System;
using System.Threading.Tasks;
using System.Windows;

namespace LoginAppFramework
{
    public partial class ShellWindow : Window, INavigationRefreshable
    {
        private readonly DashboardPage _dashboardPage;

        public ShellWindow()
        {
            InitializeComponent();

            _dashboardPage = new DashboardPage();
            PageHost.Content = _dashboardPage;

            Closed += (_, _) =>
            {
                _dashboardPage.Dispose();
            };
        }

        public Task RefreshForNavigationAsync()
            => _dashboardPage.RefreshForNavigationAsync();
    }
}
