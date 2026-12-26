using System.Windows;
using System.Windows.Media;
using RePkgStudio.Core.Models;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace RePkgStudio.App.Services;

/// <summary>应用主题（浅色 / 深色 / 跟随系统）与 Fluent 2 蓝品牌强调色。</summary>
public static class ThemeService
{
    private static readonly Color LightAccent = Color.FromRgb(0x00, 0x5F, 0xB8);
    private static readonly Color LightAccentHover = Color.FromRgb(0x1A, 0x6F, 0xC4);
    private static readonly Color LightAccentPressed = Color.FromRgb(0x33, 0x82, 0xCE);
    private static readonly Color DarkAccent = Color.FromRgb(0x60, 0xCD, 0xFF);
    private static readonly Color DarkAccentHover = Color.FromRgb(0x4C, 0xBC, 0xF5);
    private static readonly Color DarkAccentPressed = Color.FromRgb(0x3A, 0xA9, 0xE2);

    private static bool _systemEventsHooked;
    private static ThemePreference _preference = ThemePreference.System;

    public static void Apply(ThemePreference preference)
    {
        _preference = preference;
        var isDark = ResolveIsDark(preference);
        if (preference == ThemePreference.System)
        {
            ApplicationThemeManager.ApplySystemTheme(updateAccent: false);
            EnsureSystemEventsHook();
        }
        else
        {
            ApplicationThemeManager.Apply(
                isDark ? ApplicationTheme.Dark : ApplicationTheme.Light,
                WindowBackdropType.Mica,
                updateAccent: false);
        }

        ApplyBrandAccent(isDark);
    }

    private static bool ResolveIsDark(ThemePreference preference)
    {
        if (preference == ThemePreference.Dark)
        {
            return true;
        }

        if (preference == ThemePreference.Light)
        {
            return false;
        }

        var systemTheme = ApplicationThemeManager.GetSystemTheme();
        return systemTheme == SystemTheme.Dark || systemTheme == SystemTheme.HCBlack;
    }

    private static void ApplyBrandAccent(bool isDark)
    {
        var resources = Application.Current?.Resources;
        if (resources is null)
        {
            return;
        }

        var accent = isDark ? DarkAccent : LightAccent;
        var hover = isDark ? DarkAccentHover : LightAccentHover;
        var pressed = isDark ? DarkAccentPressed : LightAccentPressed;
        var onAccent = isDark ? Colors.Black : Colors.White;

        resources["SystemAccentColor"] = accent;
        resources["SystemAccentColorPrimary"] = accent;
        resources["SystemAccentColorSecondary"] = hover;
        resources["SystemAccentColorTertiary"] = pressed;
        SetBrush(resources, "SystemAccentColorBrush", accent);
        SetBrush(resources, "SystemAccentColorPrimaryBrush", accent);
        SetBrush(resources, "SystemAccentColorSecondaryBrush", hover);
        SetBrush(resources, "SystemAccentColorTertiaryBrush", pressed);
        SetBrush(resources, "AccentButtonBackground", accent);
        SetBrush(resources, "AccentButtonBackgroundPointerOver", hover);
        SetBrush(resources, "AccentButtonBackgroundPressed", pressed);
        SetBrush(resources, "AccentButtonBorderBrush", accent);
        SetBrush(resources, "AccentButtonBorderBrushPointerOver", hover);
        SetBrush(resources, "AccentButtonBorderBrushPressed", pressed);
        SetBrush(resources, "AccentButtonForeground", onAccent);
        SetBrush(resources, "AccentButtonForegroundPointerOver", onAccent);
        SetBrush(resources, "AccentButtonForegroundPressed", onAccent);
        SetBrush(resources, "AccentFillColorDefaultBrush", accent);
        SetBrush(resources, "AccentFillColorSecondaryBrush", hover);
        SetBrush(resources, "AccentFillColorTertiaryBrush", pressed);
        SetBrush(resources, "AccentFillColorDisabledBrush", WithAlpha(accent, 0x66));
        SetBrush(resources, "AccentFillColorSelectedTextBackgroundBrush", accent);
        SetBrush(resources, "AccentTextFillColorPrimaryBrush", isDark ? Color.FromRgb(0x9C, 0xE6, 0xFF) : accent);
        SetBrush(resources, "AccentTextFillColorSecondaryBrush", isDark ? Color.FromRgb(0x8A, 0xDD, 0xFA) : hover);
        SetBrush(resources, "AccentTextFillColorTertiaryBrush", isDark ? Color.FromRgb(0x7A, 0xD1, 0xF0) : pressed);
        SetBrush(resources, "TextOnAccentFillColorPrimaryBrush", onAccent);
        SetBrush(resources, "TextOnAccentFillColorSecondaryBrush", WithAlpha(onAccent, 0xB8));
        SetBrush(resources, "TextOnAccentFillColorDisabledBrush", WithAlpha(onAccent, 0x66));
    }

    private static void EnsureSystemEventsHook()
    {
        if (_systemEventsHooked)
        {
            return;
        }

        _systemEventsHooked = true;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category is not (Microsoft.Win32.UserPreferenceCategory.General
                or Microsoft.Win32.UserPreferenceCategory.Color
                or Microsoft.Win32.UserPreferenceCategory.VisualStyle))
            {
                return;
            }

            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null || dispatcher.HasShutdownStarted)
            {
                return;
            }

            dispatcher.BeginInvoke(() =>
            {
                if (_preference == ThemePreference.System)
                {
                    Apply(ThemePreference.System);
                }
            });
        };
    }

    private static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    private static void SetBrush(ResourceDictionary resources, string key, Color color) =>
        resources[key] = new SolidColorBrush(color);
}
