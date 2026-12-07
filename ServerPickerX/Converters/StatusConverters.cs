using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using ServerPickerX.Models;
using ServerPickerX.Services.Network;
using System;
using System.Globalization;

namespace ServerPickerX.Converters
{
    internal static class ThemeConverterHelper
    {
        public static IBrush Resolve(string key, IBrush fallback)
        {
            if (Application.Current?.TryFindResource(key, out object? res) == true && res is IBrush brush)
            {
                return brush;
            }

            return fallback;
        }
    }

    public sealed class FirewallStateBrushConverter : IValueConverter
    {
        private static readonly IBrush BlockedBrush = new SolidColorBrush(Color.Parse("#F04455"));
        private static readonly IBrush UnblockedBrush = new SolidColorBrush(Color.Parse("#4ADE80"));
        private static readonly IBrush PartialBrush = new SolidColorBrush(Color.Parse("#FBBF24"));
        private static readonly IBrush MutedBrush = new SolidColorBrush(Color.Parse("#808080"));

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            return value is ServerFirewallState state
                ? state switch
                {
                    ServerFirewallState.Blocked => ThemeConverterHelper.Resolve("SemanticRedBrush", BlockedBrush),
                    ServerFirewallState.Unblocked => ThemeConverterHelper.Resolve("SemanticGreenBrush", UnblockedBrush),
                    ServerFirewallState.Partial => ThemeConverterHelper.Resolve("SemanticAmberBrush", PartialBrush),
                    ServerFirewallState.OperationInProgress => ThemeConverterHelper.Resolve("SemanticAmberBrush", PartialBrush),
                    _ => ThemeConverterHelper.Resolve("OledTextMutedBrush", MutedBrush)
                }
                : ThemeConverterHelper.Resolve("OledTextMutedBrush", MutedBrush);
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    public sealed class FirewallStateTintBrushConverter : IValueConverter
    {
        private static readonly IBrush BlockedTint = new SolidColorBrush(Color.Parse("#1DF04455"));
        private static readonly IBrush UnblockedTint = new SolidColorBrush(Color.Parse("#1A4ADE80"));
        private static readonly IBrush PartialTint = new SolidColorBrush(Color.Parse("#1AFBBF24"));
        private static readonly IBrush MutedTint = new SolidColorBrush(Color.Parse("#1A808080"));

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            return value is ServerFirewallState state
                ? state switch
                {
                    ServerFirewallState.Blocked => ThemeConverterHelper.Resolve("SemanticRedTintBrush", BlockedTint),
                    ServerFirewallState.Unblocked => ThemeConverterHelper.Resolve("SemanticGreenTintBrush", UnblockedTint),
                    ServerFirewallState.Partial => ThemeConverterHelper.Resolve("SemanticAmberTintBrush", PartialTint),
                    ServerFirewallState.OperationInProgress => ThemeConverterHelper.Resolve("SemanticAmberTintBrush", PartialTint),
                    _ => MutedTint
                }
                : MutedTint;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    public sealed class DiagnosticSeverityBrushConverter : IValueConverter
    {
        private static readonly IBrush HealthyBrush = new SolidColorBrush(Color.Parse("#4ADE80"));
        private static readonly IBrush WarningBrush = new SolidColorBrush(Color.Parse("#FBBF24"));
        private static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#F04455"));
        private static readonly IBrush InfoBrush = new SolidColorBrush(Color.Parse("#A3A3A3"));

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            return value is DiagnosticSeverity sev
                ? sev switch
                {
                    DiagnosticSeverity.Healthy => ThemeConverterHelper.Resolve("SemanticGreenBrush", HealthyBrush),
                    DiagnosticSeverity.Warning => ThemeConverterHelper.Resolve("SemanticAmberBrush", WarningBrush),
                    DiagnosticSeverity.Error => ThemeConverterHelper.Resolve("SemanticRedBrush", ErrorBrush),
                    _ => ThemeConverterHelper.Resolve("OledTextSecondaryBrush", InfoBrush)
                }
                : ThemeConverterHelper.Resolve("OledTextSecondaryBrush", InfoBrush);
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    public sealed class CleanupStatusBrushConverter : IValueConverter
    {
        private static readonly IBrush RemovedBrush = new SolidColorBrush(Color.Parse("#4ADE80"));
        private static readonly IBrush FailedBrush = new SolidColorBrush(Color.Parse("#F04455"));
        private static readonly IBrush WarnBrush = new SolidColorBrush(Color.Parse("#FBBF24"));
        private static readonly IBrush MutedBrush = new SolidColorBrush(Color.Parse("#808080"));

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            return value is CleanupCategoryStatus st
                ? st switch
                {
                    CleanupCategoryStatus.Removed => ThemeConverterHelper.Resolve("SemanticGreenBrush", RemovedBrush),
                    CleanupCategoryStatus.Failed => ThemeConverterHelper.Resolve("SemanticRedBrush", FailedBrush),
                    CleanupCategoryStatus.RestartRequired => ThemeConverterHelper.Resolve("SemanticAmberBrush", WarnBrush),
                    _ => ThemeConverterHelper.Resolve("OledTextMutedBrush", MutedBrush)
                }
                : ThemeConverterHelper.Resolve("OledTextMutedBrush", MutedBrush);
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    public sealed class ToastSeverityBrushConverter : IValueConverter
    {
        private static readonly IBrush SuccessBrush = new SolidColorBrush(Color.Parse("#4ADE80"));
        private static readonly IBrush WarningBrush = new SolidColorBrush(Color.Parse("#FBBF24"));
        private static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#F04455"));
        private static readonly IBrush InfoBrush = new SolidColorBrush(Color.Parse("#E5E5E5"));

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            return value is ToastSeverity sev
                ? sev switch
                {
                    ToastSeverity.Success => ThemeConverterHelper.Resolve("SemanticGreenBrush", SuccessBrush),
                    ToastSeverity.Warning => ThemeConverterHelper.Resolve("SemanticAmberBrush", WarningBrush),
                    ToastSeverity.Error => ThemeConverterHelper.Resolve("SemanticRedBrush", ErrorBrush),
                    _ => ThemeConverterHelper.Resolve("OledAccentBrush", InfoBrush)
                }
                : ThemeConverterHelper.Resolve("OledAccentBrush", InfoBrush);
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
