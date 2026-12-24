using System.Windows.Controls;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System;
using System.Net;
using System.Windows;
using Microsoft.Phone.Controls;
using Microsoft.Phone.Shell;
using NotPipeWP.Core;

namespace NotPipeWP
{
    /// <summary>Counts overlapping operations and drives the system tray progress bar.</summary>
    public class BusyTracker
    {
        private readonly ProgressIndicator indicator;
        private int count;

        public BusyTracker(PhoneApplicationPage page)
        {
            indicator = new ProgressIndicator();
            indicator.IsIndeterminate = true;
            indicator.IsVisible = false;
            SystemTray.SetProgressIndicator(page, indicator);
        }

        public void Begin()
        {
            count++;
            indicator.IsVisible = true;
        }

        public void End()
        {
            if (count > 0) count--;
            indicator.IsVisible = count > 0;
        }
    }

    public static class Ui
    {
        /// <summary>
        /// Fills a list with one layout pass instead of one per item (noticeably smoother on slow phones).
        /// </summary>
        public static void Fill<T>(ItemsControl list, ObservableCollection<T> target, IEnumerable<T> items, bool clear)
        {
            list.ItemsSource = null;
            if (clear) target.Clear();
            foreach (T item in items) target.Add(item);
            list.ItemsSource = target;
        }

        /// <summary>Debug helper: shows the exception text in a message box.</summary>
        public static void ShowError(string where, Exception ex)
        {
            try
            {
                string s = ex == null ? "(null)" : ex.ToString();
                if (s.Length > 900) s = s.Substring(0, 900);
                MessageBox.Show(s, where, MessageBoxButton.OK);
            }
            catch (Exception) { }
        }

        public static Uri VideoUri(string id)
        {
            return new Uri("/VideoPage.xaml?id=" + Uri.EscapeDataString(id), UriKind.Relative);
        }

        public static Uri PlaylistUri(string id)
        {
            return new Uri("/PlaylistPage.xaml?id=" + Uri.EscapeDataString(id), UriKind.Relative);
        }

        public static Uri ChannelUri(string id)
        {
            return new Uri("/ChannelPage.xaml?id=" + Uri.EscapeDataString(id), UriKind.Relative);
        }

        /// <summary>Human readable (Russian) description of a failed request.</summary>
        public static string Describe(Exception ex)
        {
            if (ex is ContentUnavailableException) return "Недоступно: " + ex.Message;
            if (!Net.IsOnline) return "Нет подключения к интернету.";
            if (ex is TimeoutException) return "Сервер не отвечает (таймаут).";
            HttpException he = ex as HttpException;
            if (he != null) return "Ошибка сервера (HTTP " + he.Status + ").";
            return "Ошибка: " + ex.Message;
        }
    }
}
