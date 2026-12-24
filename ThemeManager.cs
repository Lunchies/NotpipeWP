using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Microsoft.Phone.Controls;
using Microsoft.Phone.Shell;
using NotPipeWP.Core;

namespace NotPipeWP
{
    /// <summary>
    /// Silverlight has no RequestedTheme (that is Windows Runtime only), so the light/dark theme is forced
    /// by changing the colors of the shared Phone* theme brushes. "system" restores the original colors.
    /// </summary>
    public static class ThemeManager
    {
        private static readonly string[] Names =
        {
            "PhoneBackground", "PhoneForeground", "PhoneSubtle", "PhoneChrome", "PhoneContrastForeground",
            "PhoneContrastBackground", "PhoneDisabled", "PhoneInactive", "PhoneBorder",
            "PhoneRadioCheckBox", "PhoneRadioCheckBoxBorder", "PhoneRadioCheckBoxCheck", "PhoneRadioCheckBoxCheckDisabled",
            "PhoneRadioCheckBoxDisabled", "PhoneRadioCheckBoxPressed", "PhoneRadioCheckBoxPressedBorder",
            "PhoneTextBox", "PhoneTextBoxForeground", "PhoneTextBoxEditBackground", "PhoneTextBoxEditBorder",
            "PhoneTextBoxReadOnly"
        };

        private static Dictionary<string, Color> originals;
        private static bool touched;

        private static Color C(uint argb)
        {
            return Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
        }

        private static Dictionary<string, Color> Palette(bool light)
        {
            Dictionary<string, Color> p = new Dictionary<string, Color>();
            p["PhoneBackground"] = light ? C(0xFFFFFFFF) : C(0xFF000000);
            p["PhoneForeground"] = light ? C(0xDE000000) : C(0xFFFFFFFF);
            p["PhoneSubtle"] = light ? C(0x99000000) : C(0x99FFFFFF);
            p["PhoneChrome"] = light ? C(0xFFDDDDDD) : C(0xFF1F1F1F);
            p["PhoneContrastForeground"] = light ? C(0xFFFFFFFF) : C(0xFF000000);
            p["PhoneContrastBackground"] = light ? C(0xFF000000) : C(0xFFFFFFFF);
            p["PhoneDisabled"] = light ? C(0x66000000) : C(0x66FFFFFF);
            p["PhoneInactive"] = light ? C(0x33000000) : C(0x33FFFFFF);
            p["PhoneBorder"] = light ? C(0x99000000) : C(0xBFFFFFFF);
            p["PhoneRadioCheckBox"] = light ? C(0x99000000) : C(0xBFFFFFFF);
            p["PhoneRadioCheckBoxBorder"] = light ? C(0x99000000) : C(0xBFFFFFFF);
            p["PhoneRadioCheckBoxCheck"] = light ? C(0xFFFFFFFF) : C(0xFF000000);
            p["PhoneRadioCheckBoxCheckDisabled"] = light ? C(0x66FFFFFF) : C(0x66000000);
            p["PhoneRadioCheckBoxDisabled"] = light ? C(0x66000000) : C(0x66FFFFFF);
            p["PhoneRadioCheckBoxPressed"] = light ? C(0xFF000000) : C(0xFFFFFFFF);
            p["PhoneRadioCheckBoxPressedBorder"] = light ? C(0xFF000000) : C(0xFFFFFFFF);
            p["PhoneTextBox"] = light ? C(0x99000000) : C(0xBFFFFFFF);
            p["PhoneTextBoxForeground"] = C(0xFF000000);
            p["PhoneTextBoxEditBackground"] = C(0xFFFFFFFF);
            p["PhoneTextBoxEditBorder"] = light ? C(0xFF000000) : C(0xFFFFFFFF);
            p["PhoneTextBoxReadOnly"] = light ? C(0x77000000) : C(0x77000000);
            return p;
        }

        private static SolidColorBrush Brush(string name)
        {
            try { return Application.Current.Resources[name + "Brush"] as SolidColorBrush; }
            catch (Exception) { return null; }
        }

        private static void Remember()
        {
            if (originals != null) return;
            originals = new Dictionary<string, Color>();
            foreach (string n in Names)
            {
                SolidColorBrush b = Brush(n);
                if (b != null) originals[n] = b.Color;
            }
        }

        /// <summary>Applies Config.Theme ("system", "light" or "dark") to the shared theme brushes.</summary>
        public static void Apply()
        {
            try
            {
                Remember();
                string t = Config.Theme;
                Dictionary<string, Color> colors;
                if (t == "light") colors = Palette(true);
                else if (t == "dark") colors = Palette(false);
                else colors = originals;

                if (t != "system") touched = true;
                foreach (string n in Names)
                {
                    Color c;
                    if (!colors.TryGetValue(n, out c)) continue;
                    SolidColorBrush b = Brush(n);
                    if (b != null)
                    {
                        try { b.Color = c; } catch (Exception) { }
                    }
                    try { Application.Current.Resources[n + "Color"] = c; } catch (Exception) { }
                }
            }
            catch (Exception) { /* the system theme stays */ }
        }

        public static void ApplyToFrame(PhoneApplicationFrame frame)
        {
            if (frame == null || !touched) return;
            SolidColorBrush bg = Brush("PhoneBackground");
            if (bg != null) frame.Background = bg;
        }

        /// <summary>Colors of the system tray and the application bar, which do not follow the brushes by themselves.</summary>
        public static void ApplyToPage(PhoneApplicationPage page)
        {
            if (page == null || !touched) return;
            try
            {
                SolidColorBrush bg = Brush("PhoneBackground"), fg = Brush("PhoneForeground"), chrome = Brush("PhoneChrome");
                if (bg != null) SystemTray.SetBackgroundColor(page, bg.Color);
                if (fg != null) SystemTray.SetForegroundColor(page, fg.Color);
                if (page.ApplicationBar != null)
                {
                    if (chrome != null) page.ApplicationBar.BackgroundColor = chrome.Color;
                    if (fg != null) page.ApplicationBar.ForegroundColor = fg.Color;
                }
            }
            catch (Exception) { }
        }
    }
}
