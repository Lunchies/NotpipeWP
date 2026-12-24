using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Windows;
using System.Windows.Navigation;
using Microsoft.Phone.Controls;
using Microsoft.Phone.Shell;
using NotPipeWP.Core;

namespace NotPipeWP
{
    public partial class App : Application
    {
        public static PhoneApplicationFrame RootFrame { get; private set; }

        public App()
        {
            UnhandledException += Application_UnhandledException;
            InitializeComponent();
            ThemeManager.Apply();
            try { Host.Settings.EnableFrameRateCounter = Config.ShowFps; }
            catch (Exception) { }
            InitializePhoneApplication();
        }

        private void Application_Launching(object sender, LaunchingEventArgs e) { }
        private void Application_Activated(object sender, ActivatedEventArgs e) { }
        private void Application_Deactivated(object sender, DeactivatedEventArgs e) { }
        private void Application_Closing(object sender, ClosingEventArgs e) { }

        private void RootFrame_NavigationFailed(object sender, NavigationFailedEventArgs e)
        {
            e.Handled = true;
            Ui.ShowError("Navigation failed", e.Exception);
        }

        private void Application_UnhandledException(object sender, ApplicationUnhandledExceptionEventArgs e)
        {
            if (Debugger.IsAttached)
            {
                Debugger.Break();
                return;
            }
            // Network errors that slipped out of an async void handler must not kill the app.
            Exception ex = e.ExceptionObject;
            if (ex is IOException || ex is WebException || ex is TimeoutException || ex is HttpException)
                e.Handled = true;
            else
            {
                e.Handled = true;
                Ui.ShowError("Unhandled error", ex);
            }
        }

        #region Phone application initialization (standard template code)

        private bool phoneApplicationInitialized = false;

        private void InitializePhoneApplication()
        {
            if (phoneApplicationInitialized) return;

            RootFrame = new PhoneApplicationFrame();
            ThemeManager.ApplyToFrame(RootFrame);
            RootFrame.Navigated += CompleteInitializePhoneApplication;
            RootFrame.NavigationFailed += RootFrame_NavigationFailed;
            RootFrame.Navigated += CheckForResetNavigation;

            phoneApplicationInitialized = true;
        }

        private void CompleteInitializePhoneApplication(object sender, NavigationEventArgs e)
        {
            if (RootVisual != RootFrame) RootVisual = RootFrame;
            RootFrame.Navigated -= CompleteInitializePhoneApplication;
        }

        private void CheckForResetNavigation(object sender, NavigationEventArgs e)
        {
            if (e.NavigationMode == NavigationMode.Reset)
                RootFrame.Navigated += ClearBackStackAfterReset;
        }

        private void ClearBackStackAfterReset(object sender, NavigationEventArgs e)
        {
            RootFrame.Navigated -= ClearBackStackAfterReset;
            if (e.NavigationMode != NavigationMode.New && e.NavigationMode != NavigationMode.Refresh) return;
            while (RootFrame.RemoveBackEntry() != null) { }
        }

        #endregion
    }
}
